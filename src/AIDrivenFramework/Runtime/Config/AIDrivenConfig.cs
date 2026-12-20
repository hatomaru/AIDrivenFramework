using UnityEngine;

namespace AIDrivenFW.Config
{
    [System.Serializable]
    public class AIDrivenConfig : ScriptableObject
    {
        public const bool s_isDeepDebug = true;
        public const bool s_isAllaiveOllama = true;    // Ollamaをサポートするか
        // Auto Detect Constant
        public static bool isUseOllama = false;
        public const string autoDetect = "Auto";
        public static string defaultArguments => $"-m {{ModelPath}} --system-prompt {{sysPrompt}} --gpu-layers {RecommendedGpuLayers} --batch-size {RecommendedBatchSize} --prio 2 --keep 0 -cnv";

        // File Paths
        // Static fallbacks to avoid calling Resources.Load during field initialization / constructor time
        private static string s_baseFilePath = "AIDrivenFreameWork";
        private static string s_aiSoftwareFileName = "llama-cli";
        private static string s_tempFilePath = "Temp";
        private static string s_modelSubPath = "Models";
        private static string s_softwareLink = "https://github.com/ggml-org/llama.cpp/releases/";
        private static string[] s_aiSoftwareFileFilters = { "*.zip", "*.tar.gz", "*.tar" };
        private static string[] s_modelFileFilters = { "*.gguf" };
        // Player-setup defaults reviewed 2026-10-17. Existing serialized catalogs remain untouched.
        // VRAM bands assume short text contexts and Q4-class weights, with room for Unity.
        private static ModelInfoConfig[] s_ollamaRecommendModelInfos = CreateRecommendedModels(true);
        private static ModelInfoConfig[] s_recommendModelInfos = CreateRecommendedModels(false);

        public static ModelInfoConfig[] CreateRecommendedModels(bool ollama)
        {
            return new ModelInfoConfig[]
            {
                new ModelInfoConfig(
                    modelName: "qwen3:0.6b",
                    downloadUrl: ollama
                        ? "https://ollama.com/library/qwen3:0.6b"
                        : "https://huggingface.co/Qwen/Qwen3-0.6B-GGUF",
                    minVRAM: 2048,
                    maxVRAM: 6143,
                    level: ModelLevel.Light
                ) { EstimatedDownloadBytes = ollama ? 523000000 : 639000000, LicenseUrl = "https://huggingface.co/Qwen/Qwen3-0.6B/blob/main/LICENSE" },
                new ModelInfoConfig(
                    modelName: "qwen3:1.7b",
                    downloadUrl: ollama
                        ? "https://ollama.com/library/qwen3:1.7b"
                        : "https://huggingface.co/Qwen/Qwen3-1.7B-GGUF",
                    minVRAM: 6144,
                    maxVRAM: 12287,
                    level: ModelLevel.Balanced
                ) { EstimatedDownloadBytes = ollama ? 1400000000 : 1830000000, LicenseUrl = "https://huggingface.co/Qwen/Qwen3-1.7B/blob/main/LICENSE" },
                new ModelInfoConfig(
                    modelName: "qwen3:4b",
                    downloadUrl: ollama
                        ? "https://ollama.com/library/qwen3:4b"
                        : "https://huggingface.co/Qwen/Qwen3-4B-GGUF",
                    minVRAM: 12288,
                    maxVRAM: 65536,
                    level: ModelLevel.Powerful
                ) { EstimatedDownloadBytes = ollama ? 2500000000 : 4280000000, LicenseUrl = "https://huggingface.co/Qwen/Qwen3-4B/blob/main/LICENSE" }
            };
        }

        // Link Settings
        [SerializeField] private bool _isDeepDebug = s_isDeepDebug;
        [SerializeField] private bool _isAllaiveOllama = s_isAllaiveOllama;
        [SerializeField] private string _aiSoftwareLink = "https://github.com/ggml-org/llama.cpp/releases/";
        [SerializeField] private string _baseFilePath = s_baseFilePath;
        [SerializeField] private string _aiSoftwareFileName = s_aiSoftwareFileName;
        [SerializeField] private string _tempFilePath = s_tempFilePath;
        [SerializeField] private string _modelSubPath = s_modelSubPath;
        [Header("File Filter")]
        [SerializeField] private string[] _aiSoftwareFileFilters = s_aiSoftwareFileFilters;
        [SerializeField] private string[] _modelFileFilters = s_modelFileFilters;
        [Header("Model")]
        // Model Settings
        [SerializeField] private ModelInfoConfig[] _ollamaRecommendModelInfos = CreateRecommendedModels(true);
        [SerializeField] private ModelInfoConfig[] _recommendModelInfos = CreateRecommendedModels(false);

        public enum FrameworkLanguage
        {
            System,
            English,
            Japanese
        }

        // Missing fields in older assets deserialize to System and normal motion.
        // Keep the revision at zero until the editor has persisted those defaults.
        [SerializeField, HideInInspector] private int _configFormatVersion;

#if UNITY_EDITOR
        private const int CurrentConfigFormat = 1;

        public bool UpgradeConfigFormat()
        {
            if (_configFormatVersion >= CurrentConfigFormat) return false;
            _configFormatVersion = CurrentConfigFormat;
            return true;
        }
#endif

        [Header("Language")]
        [Tooltip("Default language for framework UI. System follows the device language when supported.")]
        [SerializeField] private FrameworkLanguage _defaultLanguage;

        [Header("AI Status Display")]
        [Tooltip("Show and hide player AI status immediately, without fades or slides.")]
        [SerializeField] private bool _reducePlayerStatusMotion;

        public static SystemLanguage DefaultLanguage
        {
            get
            {
                switch (Instance?._defaultLanguage)
                {
                    case FrameworkLanguage.English: return SystemLanguage.English;
                    case FrameworkLanguage.Japanese: return SystemLanguage.Japanese;
                    default: return Application.systemLanguage == SystemLanguage.Japanese
                        ? SystemLanguage.Japanese : SystemLanguage.English;
                }
            }
        }
        public bool ReducePlayerStatusMotion => _reducePlayerStatusMotion;

        // Keep the serialized default at zero so assets from before this migration are detected.
        // Increment only when a new recommended-model catalog should be offered to existing users.
        public const int RecommendedModelsRevision = 0;
        [SerializeField, HideInInspector] private int _reviewedRecommendedModelsRevision;
        public bool HasPendingRecommendedModelsUpdate =>
            _reviewedRecommendedModelsRevision < RecommendedModelsRevision;

        /// <summary>
        /// Records the one-time catalog decision. Declining preserves both customized model lists.
        /// The caller is responsible for saving the asset.
        /// </summary>
        public void ReviewRecommendedModelsUpdate(bool updateModels)
        {
            if (!HasPendingRecommendedModelsUpdate) return;
            if (updateModels)
            {
                _recommendModelInfos = CreateRecommendedModels(false);
                _ollamaRecommendModelInfos = CreateRecommendedModels(true);
            }
            _reviewedRecommendedModelsRevision = RecommendedModelsRevision;
        }

        // Instance properties for direct access
        public bool IsDeepDebug => _isDeepDebug;
        public bool IsAllaiveOllama => _isAllaiveOllama;

        public string BaseFilePath => _baseFilePath;
        public string AiSoftwareFileName
        {
            get => _aiSoftwareFileName;
            set => _aiSoftwareFileName = value;
        }
        public string TempFilePath => _tempFilePath;
        public string ModelSubPath => _modelSubPath;
        public string[] AiSoftwareFileFilters => _aiSoftwareFileFilters;
        public string[] ModelFileFilters => _modelFileFilters;
        public string SoftwareLink => _aiSoftwareLink;
        public ModelInfoConfig[] OllamaRecommendModelInfos => _ollamaRecommendModelInfos;
        public ModelInfoConfig[] RecommendModelInfos => _recommendModelInfos;
        // Static accessors for backward compatibility
        public static string baseFilePath => instance != null ? instance._baseFilePath : s_baseFilePath;
        public static string aiSoftwareFileName
        {
            get => instance != null ? instance._aiSoftwareFileName : s_aiSoftwareFileName;
            set
            {
                if (instance != null) instance._aiSoftwareFileName = value;
                else s_aiSoftwareFileName = value;
            }
        }
        public static string tempFilePath => instance != null ? instance._tempFilePath : s_tempFilePath;
        public static string modelSubPath => instance != null ? instance._modelSubPath : s_modelSubPath;
        public static string[] aiSoftwareFileFilters => instance != null ? instance._aiSoftwareFileFilters : s_aiSoftwareFileFilters;
        public static string[] modelFileFilters => instance != null ? instance._modelFileFilters : s_modelFileFilters;
        public static string aiSoftwareLink => instance != null ? instance._aiSoftwareLink : s_softwareLink;
        public static ModelInfoConfig[] recommendModelInfos => instance != null ? instance._recommendModelInfos : s_recommendModelInfos;

        private static AIDrivenConfig instance;

        public static AIDrivenConfig Instance
        {
            get
            {
                if (instance == null)
                {
                    bool loadThrew = false;
                    try
                    {
                        instance = Resources.Load<AIDrivenConfig>("AIDrivenConfig");
                    }
                    catch (UnityEngine.UnityException)
                    {
                        // Resources.Load is not allowed in this context (e.g., during a MonoBehaviour constructor).
                        // Avoid throwing; caller should retry later (e.g., in Awake/Start).
                        loadThrew = true;
                        return null;
                    }

#if UNITY_EDITOR
                    if (instance == null && !loadThrew)
                    {
                        instance = CreateInstance<AIDrivenConfig>();
                        // Newly created assets already contain the current catalog.
                        instance.UpgradeConfigFormat();
                        instance.ReviewRecommendedModelsUpdate(false);

                        string folder = "Assets/AIDrivenFW/Resources";
                        if (!System.IO.Directory.Exists(folder))
                        {
                            System.IO.Directory.CreateDirectory(folder);
                        }

                        UnityEditor.AssetDatabase.CreateAsset(
                            instance,
                            $"{folder}/AIDrivenConfig.asset"
                        );

                        UnityEditor.AssetDatabase.SaveAssets();
                    }
#endif
                }

                return instance;
            }
        }

        /// <summary>
        /// VRAM を MB 単位で返す
        /// </summary>
        /// <returns>VRAMメモリ</returns>
        public static int GetVRAM()
        {
            return UnityEngine.SystemInfo.graphicsMemorySize;
        }

        /// <summary>
        /// GPU メモリに応じた推奨 GPU レイヤー数を返す
        /// Apple Silicon Mac では統合メモリを OS と共有するため余裕を持って設定
        /// </summary>
        public static int RecommendedGpuLayers
        {
            get
            {
                int vramMB = GetVRAM();
                if (vramMB <= 0) return 0;

#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
                if (vramMB < 8192)  return 0;   // 8GB 未満は CPU のみ
                if (vramMB < 16384) return 10;  // 8-16GB: 最小限の GPU オフロード
                if (vramMB < 32768) return 30;  // 16-32GB
                return 60;                      // 32GB 以上
#else
                // Windows/Linux: 専用 VRAM
                if (vramMB < 4096) return 40;
                if (vramMB < 8192) return 60;
                if (vramMB < 16384) return 80;
                return 100;
#endif
            }
        }

        /// <summary>
        /// GPU メモリに応じた推奨バッチサイズを返す
        /// </summary>
        public static int RecommendedBatchSize
        {
            get
            {
                int vramMB = GetVRAM();
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
                if (vramMB < 16384) return 8;
#endif
                return 16;
            }
        }

        /// <summary>
        /// 設定をデフォルトにリセット
        /// </summary>
        public void ResetToDefaults()
        {
            _defaultLanguage = FrameworkLanguage.System;
            _reducePlayerStatusMotion = false;
            _baseFilePath = s_baseFilePath;
            _aiSoftwareFileName = s_aiSoftwareFileName;
            _tempFilePath = s_tempFilePath;
            _modelSubPath = s_modelSubPath;
            _aiSoftwareFileFilters = (string[])s_aiSoftwareFileFilters.Clone();
            _modelFileFilters = (string[])s_modelFileFilters.Clone();
            _aiSoftwareLink = s_softwareLink;
            _recommendModelInfos = CreateRecommendedModels(false);
            _ollamaRecommendModelInfos = CreateRecommendedModels(true);

            _reviewedRecommendedModelsRevision = RecommendedModelsRevision;

#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.AssetDatabase.SaveAssets();
            UnityEditor.AssetDatabase.Refresh();
#endif
        }
    }
}
