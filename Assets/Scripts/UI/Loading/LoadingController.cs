using System;
using GameArch.EventBus;
using SpartaGame.Core;

namespace SpartaGame.UI
{
    /// <summary>
    /// EventBus(LoadingStartedEvent, LoadingProgressEvent, LoadingCompletedEvent, LoadingFailedEvent)만 구독해
    /// LoadingView를 제어하는 순수 이벤트 기반 로딩 컨트롤러.
    /// LoadingService나 GameBootstrap에 대한 직접 참조 없이 초기 부팅 및 Additive 씬 전환 시 재사용됨.
    /// </summary>
    public sealed class LoadingController : IDisposable
    {
        private readonly LoadingView _view;
        private bool _disposed;

        public LoadingController(LoadingView view)
        {
            _view = view;

            EventManager.AddListener<LoadingStartedEvent>(OnLoadingStarted);
            EventManager.AddListener<LoadingProgressEvent>(OnLoadingProgress);
            EventManager.AddListener<LoadingCompletedEvent>(OnLoadingCompleted);
            EventManager.AddListener<LoadingFailedEvent>(OnLoadingFailed);
        }

        private void OnLoadingStarted(LoadingStartedEvent evt)
        {
            if (_disposed || _view == null || evt == null) return;
            _view.Show(evt.InitialMessage, 0f);
        }

        private void OnLoadingProgress(LoadingProgressEvent evt)
        {
            if (_disposed || _view == null || evt == null) return;
            _view.SetProgress(evt.Progress, evt.StatusMessage);
        }

        private void OnLoadingCompleted(LoadingCompletedEvent evt)
        {
            if (_disposed || _view == null || evt == null) return;
            _view.SetProgress(1f, evt.FinalMessage);
            _view.BeginFadeOut(evt.FadeOutDuration);
        }

        private void OnLoadingFailed(LoadingFailedEvent evt)
        {
            if (_disposed || _view == null || evt == null) return;
            _view.ShowError(evt.ErrorMessage);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            EventManager.RemoveListener<LoadingStartedEvent>(OnLoadingStarted);
            EventManager.RemoveListener<LoadingProgressEvent>(OnLoadingProgress);
            EventManager.RemoveListener<LoadingCompletedEvent>(OnLoadingCompleted);
            EventManager.RemoveListener<LoadingFailedEvent>(OnLoadingFailed);
        }
    }
}
