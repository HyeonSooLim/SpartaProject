#if GAMEARCH_UNITASK
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameArch.EventBus;
using UnityEngine;

namespace GameArch.Core
{
    /// <summary>
    /// 큐에 등록된 초기화·로딩 작업(Func&lt;UniTask&gt; 또는 Action)을 순서대로 실행하고
    /// EventBus로 진행률과 완료/오류 이벤트를 발행하는 로딩 서비스.
    /// </summary>
    public sealed class LoadingService
    {
        private readonly Queue<(string message, Func<UniTask> task, float weight)> _tasks = new();
        private float _totalWeight;

        public bool IsLoading { get; private set; }
        public float FadeOutDuration { get; set; } = 0.3f;

        public void Enqueue(string message, Func<UniTask> task, float weight = 1f)
        {
            if (task == null) return;
            float clampedWeight = Mathf.Max(0.01f, weight);
            _tasks.Enqueue((message ?? string.Empty, task, clampedWeight));
            if (IsLoading)
                _totalWeight += clampedWeight;
        }

        public void Enqueue(string message, Action action, float weight = 1f)
        {
            if (action == null) return;
            float clampedWeight = Mathf.Max(0.01f, weight);
            _tasks.Enqueue((message ?? string.Empty, () =>
            {
                action();
                return UniTask.CompletedTask;
            }, clampedWeight));
            if (IsLoading)
                _totalWeight += clampedWeight;
        }

        public void Clear()
        {
            if (!IsLoading)
                _tasks.Clear();
        }

        public async UniTask<bool> RunAsync(
            CancellationToken ct = default,
            string startMessage = "게임을 준비하는 중",
            string completeMessage = "모험을 시작합니다!",
            Action onBeforeFadeOut = null)
        {
            if (IsLoading)
            {
                Debug.LogWarning("[LoadingService] Loading is already in progress.");
                return false;
            }

            IsLoading = true;
            try
            {
                BroadcastStarted(startMessage);
                // 첫 프레임에 로딩 UI가 먼저 그려지도록 한 프레임 양보함.
                await UniTask.NextFrame(ct);

                _totalWeight = 0f;
                foreach (var item in _tasks)
                    _totalWeight += item.weight;
                if (_totalWeight <= 0f) _totalWeight = 1f;

                float completedWeight = 0f;

                while (_tasks.Count > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    var (message, task, weight) = _tasks.Dequeue();

                    float denom = _totalWeight > 0f ? _totalWeight : 1f;
                    BroadcastProgress(Mathf.Clamp01(completedWeight / denom), message);
                    await task();
                    ct.ThrowIfCancellationRequested();

                    completedWeight += weight;
                    denom = _totalWeight > 0f ? _totalWeight : 1f;
                    BroadcastProgress(Mathf.Clamp01(completedWeight / denom), message);
                }

                BroadcastProgress(1f, completeMessage);
                onBeforeFadeOut?.Invoke();
                BroadcastCompleted(completeMessage, FadeOutDuration);
                return true;
            }
            catch (OperationCanceledException)
            {
                _tasks.Clear();
                throw;
            }
            catch (Exception ex)
            {
                _tasks.Clear();
                Debug.LogException(ex);
                string message = string.IsNullOrEmpty(ex.Message)
                    ? "리소스를 불러오지 못했습니다."
                    : ex.Message;
                BroadcastFailed(message);
                return false;
            }
            finally
            {
                IsLoading = false;
                _totalWeight = 0f;
            }
        }

        private static void BroadcastStarted(string initialMessage)
        {
            var evt = EventPool<LoadingStartedEvent>.GetEvent();
            evt.InitialMessage = initialMessage;
            EventManager.Broadcast(evt);
            EventPool<LoadingStartedEvent>.ReturnEvent(evt);
        }

        private static void BroadcastProgress(float progress, string statusMessage)
        {
            var evt = EventPool<LoadingProgressEvent>.GetEvent();
            evt.Progress = progress;
            evt.StatusMessage = statusMessage;
            EventManager.Broadcast(evt);
            EventPool<LoadingProgressEvent>.ReturnEvent(evt);
        }

        private static void BroadcastCompleted(string finalMessage, float fadeOutDuration)
        {
            var evt = EventPool<LoadingCompletedEvent>.GetEvent();
            evt.FinalMessage = finalMessage;
            evt.FadeOutDuration = fadeOutDuration;
            EventManager.Broadcast(evt);
            EventPool<LoadingCompletedEvent>.ReturnEvent(evt);
        }

        private static void BroadcastFailed(string errorMessage)
        {
            var evt = EventPool<LoadingFailedEvent>.GetEvent();
            evt.ErrorMessage = errorMessage;
            EventManager.Broadcast(evt);
            EventPool<LoadingFailedEvent>.ReturnEvent(evt);
        }
    }
}
#endif
