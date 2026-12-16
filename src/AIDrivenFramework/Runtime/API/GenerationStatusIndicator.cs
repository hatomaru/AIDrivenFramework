using AIDrivenFW.Core;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

namespace AIDrivenFW.API
{
    /// <summary>Displays runtime setup and active generation requests from a bound GenAI instance.</summary>
    [DisallowMultipleComponent]
    public sealed class GenerationStatusIndicator : MonoBehaviour
    {
        [SerializeField] private bool japanese;
        [SerializeField] private bool showDeveloperOverlay = true;

        private readonly Dictionary<long, GenerationPhase> active = new Dictionary<long, GenerationPhase>();
        private ConcurrentQueue<(long Id, GenerationPhase Phase)> pending;
        private Action<long, GenerationPhase> listener;
        private GenAI source;
        private bool showDetails;

        internal bool HasActiveRequests => active.Count > 0;
        internal bool IsRetrying => active.ContainsValue(GenerationPhase.Retrying);
        internal bool UsesExternalEndpoint =>
            source != null && source.GenerationRoute.Item2 is Uri endpoint && !endpoint.IsLoopback;

        /// <summary>Bind on the Unity main thread before starting generation.</summary>
        public void Bind(GenAI genAI)
        {
            if (ReferenceEquals(source, genAI)) return;
            Unsubscribe();
            source = genAI;
            if (isActiveAndEnabled) Subscribe();
        }

        private void OnEnable() => Subscribe();
        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            if (source == null || listener != null) return;

            // A callback already in flight can only write to this subscription's queue.
            var queue = new ConcurrentQueue<(long Id, GenerationPhase Phase)>();
            pending = queue;
            listener = (id, phase) => queue.Enqueue((id, phase));
            source.GenerationPhaseChanged += listener;
        }

        private void Unsubscribe()
        {
            if (listener != null) source.GenerationPhaseChanged -= listener;
            listener = null;
            pending = null;
            active.Clear();
            showDetails = false;
        }

        private void Update()
        {
            if (pending == null) return;

            while (pending.TryDequeue(out var change))
            {
                switch (change.Phase)
                {
                    case GenerationPhase.Preparing:
                    case GenerationPhase.Generating:
                    case GenerationPhase.Retrying:
                        active[change.Id] = change.Phase;
                        break;
                    default:
                        active.Remove(change.Id);
                        break;
                }
            }

            if (active.Count == 0) showDetails = false;
        }

        private void OnGUI()
        {
            if (!showDeveloperOverlay) return;

            bool preparing = AIDrivenInitializer.IsPreparing;
            if (active.Count == 0 && !preparing) return;

            float height = 8 + (preparing ? 23 : 0) + (active.Count > 0 ? 24 : 0);
            if (showDetails) height += 22 + active.Count * 24;
            GUI.Box(new Rect(12, 12, 320, height), GUIContent.none);
            float y = 16;
            if (preparing)
            {
                GUI.Label(new Rect(16, y, 312, 22), japanese ? "AI セットアップ中" : "AI setup in progress");
                y += 23;
            }

            if (active.Count > 0)
            {
                DrawGenerationStatus(y);
            }
        }

        private void DrawGenerationStatus(float y)
        {
            string label = japanese ? $"AI 処理中（{active.Count} 件）" : $"AI working ({active.Count})";
            showDetails = GUI.Toggle(new Rect(16, y, 312, 22), showDetails, label, GUI.skin.button);

            if (showDetails)
            {
                y += 24;
                GUI.Label(new Rect(16, y, 312, 22), RouteLabel());
                y += 22;
                foreach (var request in active)
                {
                    GUI.Label(new Rect(16, y, 240, 22), $"#{request.Key}  {PhaseLabel(request.Value)}");
                    if (GUI.Button(new Rect(260, y, 68, 22), japanese ? "停止" : "Stop"))
                        source.TryCancelGeneration(request.Key);
                    y += 24;
                }
            }
        }

        private string RouteLabel()
        {
            var (backend, endpoint) = source.GenerationRoute;
            if (backend == null) return japanese ? "処理先不明" : "Processing destination unknown";
            if (endpoint == null)
                return japanese ? $"ローカル処理 · {backend}" : $"Local processing · {backend}";

            // Display the configured host and port without credentials, paths, or query strings.
            string destination = endpoint.IsLoopback
                ? (japanese ? "ループバック HTTP" : "Loopback HTTP")
                : (japanese ? "外部送信" : "External request");
            return $"{destination} · {backend} · {endpoint.Authority}";
        }

        private string PhaseLabel(GenerationPhase phase)
        {
            if (!japanese) return phase.ToString();

            switch (phase)
            {
                case GenerationPhase.Preparing: return "準備中";
                case GenerationPhase.Generating: return "生成中";
                default: return "再試行中";
            }
        }
    }
}
