using AIDrivenFW.Config;
using AIDrivenFW.Core;
using Cysharp.Threading.Tasks;
using System;
using System.Collections.Concurrent;
using System.Threading;
using UnityEngine;

namespace AIDrivenFW.API
{
    /// <summary>
    /// AI生成処理を管理するAPI。
    /// </summary>
    /// <remarks>
    /// <para>
    /// このクラスは、渡された<see cref="AIExecutorContext"/>を排他的に所有する前提でライフサイクルを管理します。
    /// </para>
    /// <para>
    /// 同じ実行器オブジェクトを複数の<see cref="GenAI"/>で共有すると、一方の<see cref="SetExecutor"/>または
    /// <see cref="KillProcess"/>が他方の生成資源も停止する可能性があるため、共有は推奨されません。
    /// </para>
    /// </remarks>
    public class GenAI
    {
        private AIExecutorContext executor;
        private GenAICore core;
        internal (string Backend, Uri Endpoint) GenerationRoute
        {
            get
            {
                switch (executor?.GenerateExecutor)
                {
                    case LlamaCliExecutor _: return ("llama.cpp CLI", null);
                    case LlamaHTTPExecutor llama: return ("llama.cpp Server", llama.GenerationEndpoint);
                    case OllamaHTTPExecutor ollama: return ("Ollama", ollama.GenerationEndpoint);
                    case HttpJsonExecutor http: return ("HTTP", http.Endpoint);
                    default: return default;
                }
            }
        }

        private long nextRequestId;
        private readonly ConcurrentDictionary<long, CancellationTokenSource> activeRequests =
            new ConcurrentDictionary<long, CancellationTokenSource>();

        /// <summary>Requests cancellation of an active generation by its notification ID.</summary>
        /// <returns>Whether this call claimed the request for cancellation.</returns>
        public bool TryCancelGeneration(long requestId)
        {
            if (!activeRequests.TryRemove(requestId, out var cancellation)) return false;

            cancellation.Cancel();
            return true;
        }

        /// <summary>Reports each accepted request by ID, scoped to this GenAI instance.</summary>
        /// <remarks>Callbacks run on the reporting thread. Unsubscribe when the listener is disabled.</remarks>
        public event Action<long, GenerationPhase> GenerationPhaseChanged;

        private void ReportGenerationPhase(long requestId, GenerationPhase phase)
        {
            var listeners = GenerationPhaseChanged;
            if (listeners == null) return;

            foreach (Action<long, GenerationPhase> listener in listeners.GetInvocationList())
            {
                try
                {
                    listener(requestId, phase);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        // Accept a raw executor used in tests and for convenience. Wrap into AIProcessCoordinator.
        public GenAI(IGenerateExecutor generateExecutor)
            : this(new AIExecutorContext(generateExecutor))
        {
        }

        // Convenience overload for tests/internals that pass AIExecutorContext as a named argument.
        public GenAI(AIExecutorContext executorContext, bool _ = false)
            : this(executorContext)
        {
        }

        /// <summary>
        /// 指定したAI実行クラスを所有する生成APIを作成する。
        /// </summary>
        /// <param name="aiExecutor">
        /// このインスタンスが排他的に所有するAI実行クラス。<see langword="null"/>の場合は
        /// <see cref="LlamaCliExecutor"/>を作成する。
        /// </param>
        /// <remarks>
        /// 同じ実行器オブジェクトを複数の<see cref="GenAI"/>へ渡すと、一方のライフサイクル操作が
        /// 他方の生成資源を停止する可能性があるため、インスタンスごとに異なる実行器を渡してください。
        /// </remarks>
        public GenAI()
            : this((AIExecutorContext)null)
        {
        }

        public GenAI(AIExecutorContext aiExecutor)
        {
            // aiExecutor が指定されていない場合は保存された設定を読み込み、実行モードに応じてルーティングする
            if (aiExecutor == null)
            {
                try
                {
                    Debug.Log("Auto routing AI executor based on saved configuration.");
                    var saved = AIDrivenFW.Config.ModelInfo.LoadFromFile();
                    if (saved != null && !string.IsNullOrEmpty(saved.Mode) && saved.Mode.Equals("Ollama", StringComparison.OrdinalIgnoreCase))
                    {
                        // Ollama モード
                        SetExecutor(new AIExecutorContext(new OllamaHTTPExecutor()));
                    }
                    else
                    {
                        // デフォルトは llama.cpp
                        SetExecutor(new AIExecutorContext(new LlamaHTTPExecutor()));
                    }

                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning($"Failed to auto routing: {ex.Message}");
                    // フォールバック
                    SetExecutor(new AIExecutorContext(new LlamaHTTPExecutor()));
                }
                return;   
            }
            SetExecutor(aiExecutor);
        }

        /// <summary>
        /// AI実行クラスをセットする
        /// </summary>
        /// <param name="aiExecutor">このインスタンスが排他的に所有する変更先のAI実行クラス。</param>
        /// <exception cref="ArgumentNullException"><paramref name="aiExecutor"/>が<see langword="null"/>の場合。</exception>
        /// <remarks>
        /// <para>
        /// 現在の実行器と同じオブジェクトを渡した場合は何もしません。異なるオブジェクトを渡した場合は、
        /// 旧実行器の<see cref="AIExecutorContext.ProcessExecutor.KillProcess"/>を同期的に実行し、成功した後に実行器を切り替えて生成コアを破棄します。
        /// </para>
        /// <para>
        /// 旧実行器の<see cref="AIExecutorContext.ProcessExecutor.KillProcess"/>が例外を送出した場合、例外をそのまま伝播し、実行器と生成コアの参照は
        /// 旧状態のまま維持します。ただし、例外までに旧実行器が外部プロセスなどへ与えた副作用はロールバックできません。
        /// </para>
        /// <para>
        /// 同じ実行器オブジェクトを他の<see cref="GenAI"/>と共有すると、その生成資源も停止する可能性があります。
        /// また、<see cref="Generate"/>の実行中に呼び出した場合の動作は保証されません。
        /// </para>
        /// </remarks>
        public void SetExecutor(AIExecutorContext aiExecutor)
        {
            if (aiExecutor == null)
            {
                throw new ArgumentNullException(nameof(aiExecutor));
            }

            if (ReferenceEquals(executor, aiExecutor))
            {
                return;
            }

            executor?.ProcessExecutor?.KillProcess();
            core?.Dispose();
            executor = aiExecutor;
            core = null;
        }

        // Convenience overload for tests/internals that pass AIExecutorContext as a named argument.
        public void SetExecutor(AIExecutorContext executorContext, bool _ = false)
        {
            SetExecutor(executorContext);
        }

        // Convenience overload used by tests and callers that hold a raw executor implementation.
        public void SetExecutor(IGenerateExecutor aiExecutor)
        {
            if (aiExecutor == null)
            {
                throw new ArgumentNullException(nameof(aiExecutor));
            }

            // If the currently owned executor already wraps the same underlying
            // IGenerateExecutor instance, treat this as a no-op (do not kill or
            // replace the underlying resources). Tests expect setting the same
            // executor instance to be ignored.
            if (executor != null && ReferenceEquals(executor.GenerateExecutor, aiExecutor))
            {
                return;
            }

            SetExecutor(new AIExecutorContext(aiExecutor));
        }

        /// <summary>
        /// 実際の生成部分
        /// </summary>
        /// <param name="input">プロンプト</param>
        /// <param name="genAIConfig">GenAIオプション</param>
        /// <param name="onUpdate">生成途中のテキストを受け取るコールバック</param>
        /// <param name="progress">生成の進行度を受け取るコールバック</param>
        /// <param name="timeoutMs">初回生成、必要な初期化、再試行を含む呼び出し全体の実時間タイムアウト（ミリ秒）。ゲームのtime scaleには依存しない。</param>
        /// <param name="retryAfterInitialization"><see cref="GenAIExecutionException"/>発生時に初期化を実行後、1回再試行するかどうか (デフォルト:true)</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeoutMs"/>が0以下の場合。</exception>
        /// <exception cref="OperationCanceledException"><paramref name="ct"/>がキャンセルされた場合。</exception>
        /// <exception cref="TimeoutException">生成処理が<paramref name="timeoutMs"/>以内に完了しなかった場合。</exception>
        /// <exception cref="GenAIExecutionException">Executorでの生成が規定回数の試行後も失敗した場合。</exception>
        /// <remarks>
        /// <para>
        /// 初期化後の再試行はExecutorの通常失敗にだけ適用されます。呼び出し元からのキャンセルとタイムアウトは再試行しません。
        /// </para>
        /// <para>
        /// 生成中に<see cref="SetExecutor"/>または<see cref="KillProcess"/>を呼び出した場合の動作は保証されません。
        /// </para>
        /// </remarks>
        public async UniTask<string> Generate(string input, GenAIConfig genAIConfig = null, Action<string> onUpdate = null, IProgress<float> progress = null, CancellationToken ct = default, int timeoutMs = 120000, bool retryAfterInitialization = true, StructuredOutputOptions structuredOutput = null)
        {
            if (timeoutMs <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(timeoutMs), timeoutMs, "The generation timeout must be greater than zero.");
            }

            ct.ThrowIfCancellationRequested();

            GenAICore activeCore = core;
            if (activeCore == null)
            {
                activeCore = new GenAICore(executor);
                core = activeCore;
            }

            // A stop caller can retain this source after the request exits. The linked
            // source owns and disposes the registration; this source has no wait handle.
            var stop = new CancellationTokenSource();
            using var requestCts = CancellationTokenSource.CreateLinkedTokenSource(ct, stop.Token);
            using var timeoutRegistration = requestCts.CancelAfterSlim(timeoutMs, DelayType.Realtime);
            CancellationToken requestToken = requestCts.Token;
            long requestId = Interlocked.Increment(ref nextRequestId);
            activeRequests[requestId] = stop;
            void Report(GenerationPhase phase)
            {
                if (phase == GenerationPhase.Completed || phase == GenerationPhase.Canceled ||
                    phase == GenerationPhase.Failed)
                {
                    activeRequests.TryRemove(requestId, out _);
                }
                ReportGenerationPhase(requestId, phase);
            }
            Report(GenerationPhase.Preparing);

            try
            {
                string result;
                try
                {
                    result = await activeCore.GenerateWithStatusAsync(input, genAIConfig, onUpdate, progress, requestToken, timeoutMs, structuredOutput, Report);
                }
                catch (GenAIExecutionException ex) when (retryAfterInitialization && executor.ProcessExecutor != null && executor.ArgumentsExecutor != null)
                {
                    Debug.LogWarning($"AI generation failed after {ex.Attempts} attempts. Initializing and retrying once: {ex.Message}");
                    Report(GenerationPhase.Preparing);
                    if (!await AIDrivenInitializer.Initialize(requestToken, this))
                        throw; // Respect refusal instead of generating again after setup closes.
                    result = await activeCore.GenerateWithStatusAsync(input, genAIConfig, onUpdate, progress, requestToken, timeoutMs, structuredOutput, Report);
                }

                requestToken.ThrowIfCancellationRequested();
                Debug.Log("AI generation result: " + result);
                Report(GenerationPhase.Completed);
                return result;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested || stop.IsCancellationRequested)
            {
                Report(GenerationPhase.Canceled);
                ct.ThrowIfCancellationRequested();
                stop.Token.ThrowIfCancellationRequested();
                throw;
            }
            catch (OperationCanceledException ex) when (requestToken.IsCancellationRequested)
            {
                Report(GenerationPhase.Failed);
                throw new TimeoutException($"AI generation timed out after {timeoutMs} ms.", ex);
            }
            catch
            {
                Report(GenerationPhase.Failed);
                throw;
            }
        }

        /// <summary>Generates JSON and converts it to a caller-defined result type.</summary>
        /// <remarks>The converter validates fields required by the result type.</remarks>
        public async UniTask<T> GenerateStructured<T>(string input, StructuredOutputOptions options,
            Func<string, T> converter, Func<string, string> preprocess = null,
            GenAIConfig genAIConfig = null, CancellationToken ct = default, int timeoutMs = 120000)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            if (converter == null) throw new ArgumentNullException(nameof(converter));

            string response = await Generate(input, genAIConfig, ct: ct, timeoutMs: timeoutMs,
                structuredOutput: options);
            ct.ThrowIfCancellationRequested();
            return StructuredOutputFormatConverter.ConvertResponse(response, converter, preprocess);
        }

        /// <summary>
        /// Validates and snapshots a custom serialized request once, before any backend call.
        /// The resulting string is forwarded unchanged; the executor defines its wire format.
        /// </summary>
        public UniTask<string> GenerateInput(IExecutorInput input, GenAIConfig genAIConfig = null,
            Action<string> onUpdate = null, IProgress<float> progress = null, CancellationToken ct = default,
            int timeoutMs = 120000, bool retryAfterInitialization = true, StructuredOutputOptions structuredOutput = null)
        {
            if (timeoutMs <= 0) throw new ArgumentOutOfRangeException(nameof(timeoutMs));
            ct.ThrowIfCancellationRequested();
            if (input == null) throw new ArgumentNullException(nameof(input));
            input.Validate();
            string serialized = input.Serialize() ?? throw new ArgumentException("Input serialization returned null.", nameof(input));
            ct.ThrowIfCancellationRequested();
            return Generate(serialized, genAIConfig, onUpdate, progress, ct, timeoutMs, retryAfterInitialization, structuredOutput);
        }

        /// <summary>
        /// 所有するAI実行クラスのプロセスを強制終了する
        /// </summary>
        /// <remarks>
        /// <para>
        /// 所有する実行器の<see cref="AIExecutorContext.ProcessExecutor.KillProcess"/>を同期的に実行します。同じ実行器オブジェクトを
        /// 他の<see cref="GenAI"/>と共有している場合、その生成資源も停止する可能性があります。
        /// </para>
        /// <para>
        /// 実行器からの例外はそのまま伝播し、生成コアの参照は維持します。ただし、例外までに実行器が外部プロセスなどへ
        /// 与えた副作用はロールバックできません。<see cref="Generate"/>の実行中に呼び出した場合の動作は保証されません。
        /// </para>
        /// </remarks>
        public void KillProcess()
        {
            executor.ProcessExecutor?.KillProcess();
            core?.Dispose();
            core = null;
        }

        /// <summary>
        /// 出力がエラーかどうか確認する
        /// </summary>
        /// <param name="response">GenAIからの出力</param>
        public static bool isResponseError(string response)
        {
            if (string.IsNullOrEmpty(response))
            {
                return true;
            }

            if (response.Contains("Exception") || response.Contains("issue") || response.Contains("❌") || response.Contains("⚠️"))
            {
                return true;
            }
            return false;
        }

        public string IsFoundAISoftware()
        {
            return executor.ArgumentsExecutor?.IsFoundAISoftware() ?? string.Empty;
        }
    }
}
