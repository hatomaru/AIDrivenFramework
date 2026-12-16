using AIDrivenFW.Config;
using AIDrivenFW.Core;
using Cysharp.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using UnityEngine;

[Serializable]
public class OllamaRequest
{
    public GenAIConfig Config;
    public string Prompt;
}

[Serializable]
internal class OllamaGenerateResponse
{
    public string response;
    public bool done;
}

public class OllamaHTTPExecutor : IProcessExecutor, IGenerateExecutor, IArgumentsExecutor, IExtractExecutor, IStructuredOutputExecutor
{
    private static readonly HttpClient httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
    private const string ServerHost = "127.0.0.1";
    private const int ServerPort = 11434;
    private string ServerUrl => $"http://{ServerHost}:{ServerPort}";
    internal Uri GenerationEndpoint => new Uri($"{ServerUrl}/api/generate");

    private const string DefaultModel = "llama3";
    private string modelName = DefaultModel;

    private AIProcess _ollamaProcess;
    private GenAIConfig _ownedServerConfig;
    private bool _serverReady = false;
    private string _ollamaFormatJson;
    private string _lastResponse = "";
    string AISoftwarePath = "";

    public OllamaHTTPExecutor()
    {
        var saved = ModelInfo.LoadFromFile();
        AISoftwarePath = saved?.Mode == "Ollama" && File.Exists(saved.RuntimePath) ? saved.RuntimePath : "ollama";
    }

    public async UniTask StartProcessAsync(CancellationToken ct, GenAIConfig config = null, IProgress<float> progress = null, int timeoutMs = 120000)
    {
        ct.ThrowIfCancellationRequested();
        // Reuse an installed service without launching or taking ownership of it.
        try
        {
            using var probe = await httpClient.GetAsync($"{ServerUrl}/api/version", ct);
            if (probe.IsSuccessStatusCode)
            {
                _serverReady = true;
                progress?.Report(1f);
                return;
            }
        }
        catch (HttpRequestException) { }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
        if (_ollamaProcess != null && _ollamaProcess.IsProcessAlive())
        {
            _ollamaProcess.KillProcess();
            if (AIDrivenConfig.Instance.IsDeepDebug)
            {
                UnityEngine.Debug.Log("Existing process killed.");
            }
        }
        if (AIDrivenConfig.Instance.IsDeepDebug)
        {
            UnityEngine.Debug.Log("Starting new process...");
        }
        GenAIConfigLifecycle.DestroyOwned(ref _ownedServerConfig);

        try
        {
            // Start Ollama via AIProcess so we have unified process management.
            _ownedServerConfig = GenAIConfigLifecycle.CreateOwned();
            var gen = _ownedServerConfig;
            gen.aiSoftwarePath = AISoftwarePath;
            gen.arguments = "serve";
            // Ollama serve does not use stdio for streaming, so disable redirection.
            var environment = new Dictionary<string, string> { ["OLLAMA_HOST"] = "127.0.0.1:11434" };
            if (AISoftwarePath.StartsWith(Path.Combine(Application.persistentDataPath, "AIDrivenFramework", "Runtime"), StringComparison.OrdinalIgnoreCase))
            {
                environment["OLLAMA_MODELS"] = Path.Combine(Application.persistentDataPath, "AIDrivenFramework", "OllamaModels");
                environment["OLLAMA_NO_CLOUD"] = "1";
            }
            _ollamaProcess = new AIDrivenFW.Core.AIProcess(gen, redirectStdIn: false, redirectStdOut: false, redirectStdErr: true, environment: environment);
            UnityEngine.Debug.Log($"[AIProcess] VRAM={UnityEngine.SystemInfo.graphicsMemorySize}MB, gpu-layers={AIDrivenConfig.RecommendedGpuLayers}, batch-size={AIDrivenConfig.RecommendedBatchSize}");
            UnityEngine.Debug.Log($"Starting process with command: {AISoftwarePath} serve");
        }
        catch (Exception e)
        {
            KillProcess();
            throw new GenAIConfigurationException($"Ollama could not start: {e.Message}");
        }

        await WaitUntilReadyAsync(ct, progress, timeoutMs);
    }

    public async UniTask WaitUntilReadyAsync(CancellationToken ct, IProgress<float> progress = null, int timeoutMs = 120000)
    {
        await WaitModelLoadAsync(ct, progress, timeoutMs);
    }

    private async UniTask WaitModelLoadAsync(CancellationToken ct, IProgress<float> progress = null, int timeoutMs = 180000)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(timeoutMs);
        try
        {
            while (true)
            {
                timeout.Token.ThrowIfCancellationRequested();
                try
                {
                    using var response = await httpClient.GetAsync($"{ServerUrl}/", timeout.Token);
                    if (response.IsSuccessStatusCode)
                    {
                        _serverReady = true;
                        progress?.Report(1f);
                        return;
                    }
                }
                catch (HttpRequestException) { }
                catch (OperationCanceledException) when (!timeout.IsCancellationRequested)
                {
                    // A readiness probe's own timeout may be retried within the startup deadline.
                }
                await UniTask.Delay(1000, ignoreTimeScale: true, cancellationToken: timeout.Token);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"Ollama startup timed out ({timeoutMs}ms).");
        }
    }

    public async UniTask<string> GenerateAsync(string sysInput, string input, CancellationToken ct, Action<string> onUpdate = null, IProgress<float> progress = null, int timeoutMs = 120000)
    {
        if (timeoutMs <= 0) throw new ArgumentOutOfRangeException(nameof(timeoutMs));
        ct.ThrowIfCancellationRequested();
        _lastResponse = string.Empty;
        // Ensure server/process is running
        if ((_ollamaProcess == null || !_ollamaProcess.IsProcessAlive()) && !_serverReady)
        {
            UnityEngine.Debug.LogWarning("Ollama process is not initialized. Call StartProcessAsync first.");
            await StartProcessAsync(ct, null, progress, timeoutMs);
        }
        // モデル指定
        ModelInfo modelInfo = ModelInfo.LoadFromFile();
        if (!string.IsNullOrWhiteSpace(modelInfo?.Name))
        {
            modelName = modelInfo.Name;
        }
        else
        {
            // AISetup.json may not exist on first use or may be unreadable.
            // Keep the documented fallback instead of failing before the request.
            modelName = DefaultModel;
            UnityEngine.Debug.LogWarning($"Model configuration was not found. Falling back to '{DefaultModel}'.");
        }

        string model = modelName;
        string prompt = input;
        string system = sysInput;

        try
        {
            var request = JsonUtility.FromJson<OllamaRequest>(input);
            if (request != null)
            {
                prompt = request.Prompt ?? input;
                if (request.Config != null)
                {
                    system = request.Config.sysPrompt ?? "";
                    if (!string.IsNullOrEmpty(request.Config.modelFilePath) &&
                        request.Config.modelFilePath != AIDrivenConfig.autoDetect)
                        model = request.Config.modelFilePath;
                }
            }
        }
        catch (Exception)
        {
            // inputがJSONでない場合はそのままプロンプトとして使用
        }

        bool stream = onUpdate != null;
        // Ollama APIに送るペイロードを構築
        string requestJson = BuildRequestJson(model, prompt, system, stream, _ollamaFormatJson);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);

        var responseBuilder = new StringBuilder();
        var url = GenerationEndpoint.AbsoluteUri;

        try
        {
            if (stream)
                await HttpApiClient.SendStreamingAsync(url, requestJson,
                    (body, token) => ReadStreamingBodyAsync(body, token, responseBuilder, onUpdate), cts.Token);
            else
                responseBuilder.Append(ParseResponse(await HttpApiClient.SendAsync(url, requestJson, cts.Token)));

            if (string.IsNullOrWhiteSpace(responseBuilder.ToString()))
                throw new GenAIRetryableException("Ollama returned no generated text.");

            _lastResponse = responseBuilder.ToString();
            return _lastResponse;
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            throw new TimeoutException("Ollama generation timed out.");
        }
        catch (OperationCanceledException)
        {
            if (AIDrivenConfig.Instance.IsDeepDebug)
            {
                UnityEngine.Debug.Log("Generation was cancelled");
            }
            throw;
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError($"Error during generation: {ex.Message}");
            throw;
        }
    }

    internal static string BuildRequestJson(
        string model,
        string prompt,
        string system,
        bool stream,
        string formatJson)
    {
        var builder = new StringBuilder();
        builder.Append('{')
            .Append("\"model\":").Append(StructuredOutputJson.Quote(model))
            .Append(",\"prompt\":").Append(StructuredOutputJson.Quote(prompt))
            .Append(",\"system\":").Append(StructuredOutputJson.Quote(system))
            .Append(",\"stream\":").Append(stream ? "true" : "false");
        if (!string.IsNullOrEmpty(formatJson))
        {
            builder.Append(",\"format\":").Append(formatJson);
        }
        return builder.Append('}').ToString();
    }

    public bool ConfigureStructuredOutput(StructuredOutputDefinition definition)
    {
        _ollamaFormatJson = StructuredOutputFormatConverter.ToOllamaFormatJson(definition);
        return false;
    }

    internal static string ParseResponse(string json)
    {
        var result = ParseChunk(json);
        if (!result.done || string.IsNullOrWhiteSpace(result.response))
            throw new GenAIRetryableException("Ollama returned an incomplete or empty response.");
        return result.response;
    }

    private static OllamaGenerateResponse ParseChunk(string json)
    {
        try { return JsonUtility.FromJson<OllamaGenerateResponse>(json) ?? throw new GenAIRetryableException("Null Ollama chunk."); }
        catch (ArgumentException ex) { throw new GenAIRetryableException("Invalid Ollama JSON.", ex); }
    }

    internal static async UniTask ReadStreamingBodyAsync(Stream body, CancellationToken ct, StringBuilder output, Action<string> onUpdate)
    {
        using var reader = new StreamReader(body, Encoding.UTF8);
        while (true)
        {
            var line = await HttpApiClient.ReadLineAsync(reader, ct);
            if (line == null) throw new GenAIRetryableException("Ollama stream ended before done.");
            if (string.IsNullOrWhiteSpace(line)) continue;
            var chunk = ParseChunk(line);
            if (!string.IsNullOrEmpty(chunk.response))
            {
                output.Append(chunk.response);
                onUpdate?.Invoke(chunk.response);
            }
            if (chunk.done)
            {
                if (string.IsNullOrWhiteSpace(output.ToString()))
                    throw new GenAIRetryableException("Ollama stream completed without generated text.");
                return;
            }
        }
    }

    public UniTask<string> ReceiveAsync(CancellationToken ct)
    {
        return UniTask.FromResult(_lastResponse);
    }

    public async UniTask<bool> IsGenerated(CancellationToken token, Action<string> onUpdate = null)
    {
        try
        {
            using var response = await httpClient.GetAsync($"{ServerUrl}/", token);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public bool IsProcessAlive()
    {
        if (_ollamaProcess != null && _ollamaProcess.IsProcessAlive())
            return true;
        return _serverReady;
    }

    public bool IsDifferentAIConfig(GenAIConfig newAiConfig)
    {
        return _ollamaProcess != null && _ollamaProcess.aiConfig.arguments != newAiConfig.arguments;
    }

    public string SetDefaultArguments()
    {
        return "serve";
    }

    public string SetArguments(string raw, GenAIConfig genAIConfig)
    {
        string args = raw;
        args = args.Replace("{ModelPath}", $"\"{ModelRepository.GetModelExecutablePath()}\"");
        args = args.Replace("{sysPrompt}", $"\"{genAIConfig.sysPrompt}\"");
        return args;
    }

    public void KillProcess()
    {
        try
        {
            _ollamaProcess?.KillProcess();
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogWarning($"Failed to kill ollama process: {ex.Message}");
        }
        _ollamaProcess = null;
        _serverReady = false;
        GenAIConfigLifecycle.DestroyOwned(ref _ownedServerConfig);
    }

    public string IsFoundAISoftware()
    {
        return File.Exists(AISoftwarePath) ? AISoftwarePath : "null";
    }

    public string IsFoundModelFile()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            using var response = httpClient.GetAsync($"{ServerUrl}/api/tags", cts.Token).GetAwaiter().GetResult();
            if (response.IsSuccessStatusCode)
            {
                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                return json.Contains(modelName) ? modelName : "null";
            }
        }
        catch { }
        return "null";
    }

    public string ExtractAssistantOutput(string raw)
    {
        return raw;
    }

    public string SetArguments(string raw)
    {
        throw new NotImplementedException();
    }

    public string GetDefaultArguments()
    {
        throw new NotImplementedException();
    }

}
