using AIDrivenFW.Config;
using UnityEngine;
using UnityEngine.UI;

namespace AIDrivenFW.API
{
    /// <summary>Shows player-facing activity on an editable Canvas prefab.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(GenerationStatusIndicator))]
    public sealed class PlayerAIStatus : MonoBehaviour
    {
        [SerializeField] private GameObject badge;
        [SerializeField] private Text message;
        [SerializeField] private DisplayLanguage language;
        [SerializeField, HideInInspector] private bool japanese; // Legacy prefab override.

        public enum DisplayLanguage
        {
            ProjectDefault,
            English,
            Japanese
        }

        [Header("Animation")]
        [SerializeField, Min(0f)] private float showDuration = 0.18f;
        [SerializeField, Min(0f)] private float hideDuration = 0.14f;
        [SerializeField, Min(0f)] private float slideDistance = 8f;

        [Header("English")]
        [SerializeField] private string setupMessage = "Getting AI ready…";
        [SerializeField] private string workingMessage = "Working on your response…";
        [SerializeField] private string onlineMessage = "Waiting for an online AI response…";
        [SerializeField] private string retryMessage = "Trying again…";
        [SerializeField] private string onlineRetryMessage = "Retrying the online AI request…";

        [Header("Japanese")]
        [SerializeField] private string setupMessageJa = "AI を準備しています…";
        [SerializeField] private string workingMessageJa = "返答を作成しています…";
        [SerializeField] private string onlineMessageJa = "オンライン AI の返答を待っています…";
        [SerializeField] private string retryMessageJa = "もう一度試しています…";
        [SerializeField] private string onlineRetryMessageJa = "オンライン AI に再接続しています…";

        private GenerationStatusIndicator indicator;
        private CanvasGroup badgeOpacity;
        private RectTransform badgeTransform;
        private Vector2 shownPosition;
        private float visibility;
        private bool reduceMotion;

        private GenerationStatusIndicator Indicator =>
            indicator != null ? indicator : indicator = GetComponent<GenerationStatusIndicator>();

        /// <summary>Bind on the Unity main thread before starting generation.</summary>
        public void Bind(GenAI genAI) => Indicator.Bind(genAI);

        private void Awake()
        {
            if (badge == null || badge == gameObject) return;
            reduceMotion = Resources.Load<AIDrivenConfig>("AIDrivenConfig")?.ReducePlayerStatusMotion == true;
            badgeTransform = badge.GetComponent<RectTransform>();
            badgeOpacity = badge.GetComponent<CanvasGroup>();
            if (badgeOpacity == null) badgeOpacity = badge.AddComponent<CanvasGroup>();
            if (badgeTransform != null) shownPosition = badgeTransform.anchoredPosition;
            ApplyVisibility();
        }

        private void OnDisable()
        {
            visibility = 0f;
            if (badgeOpacity != null) ApplyVisibility();
        }

        private void LateUpdate()
        {
            if (badgeOpacity == null || message == null) return;

            bool useJapanese = language == DisplayLanguage.Japanese ||
                (language == DisplayLanguage.ProjectDefault &&
                 (japanese || AIDrivenConfig.DefaultLanguage == SystemLanguage.Japanese));
            string currentMessage = null;
            if (Indicator.HasActiveRequests)
            {
                if (Indicator.UsesExternalEndpoint)
                    currentMessage = Indicator.IsRetrying
                        ? (useJapanese ? onlineRetryMessageJa : onlineRetryMessage)
                        : (useJapanese ? onlineMessageJa : onlineMessage);
                else
                    currentMessage = Indicator.IsRetrying
                        ? (useJapanese ? retryMessageJa : retryMessage)
                        : (useJapanese ? workingMessageJa : workingMessage);
            }
            else if (AIDrivenInitializer.IsPreparing)
            {
                currentMessage = useJapanese ? setupMessageJa : setupMessage;
            }

            if (currentMessage != null && message.text != currentMessage)
                message.text = currentMessage;

            float target = currentMessage != null ? 1f : 0f;
            if (visibility == target) return;

            float duration = target > visibility ? showDuration : hideDuration;
            visibility = !reduceMotion && duration > 0f
                ? Mathf.MoveTowards(visibility, target, Time.unscaledDeltaTime / duration)
                : target;
            ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            float eased = Mathf.SmoothStep(0f, 1f, visibility);
            badgeOpacity.alpha = eased;
            if (badgeTransform != null)
                badgeTransform.anchoredPosition = shownPosition + Vector2.up * (slideDistance * (1f - eased));
            badge.SetActive(visibility > 0f);
        }
    }
}
