using System;
using GameArch.Core;
using GameArch.EventBus;

namespace GameArch.UI
{
    /// <summary>
    /// EventBus(LoadingStartedEvent, LoadingProgressEvent, LoadingCompletedEvent, LoadingFailedEvent)만 구독해
    /// LoadingView를 제어하는 순수 이벤트 기반 로딩 컨트롤러.
    /// </summary>
    public sealed class LoadingController : IDisposable
    {
        private readonly LoadingView _view;
        private readonly EventScope _events = new();
        private bool _disposed;

        public LoadingController(LoadingView view)
        {
            _view = view;

            _events
                .Subscribe<LoadingStartedEvent>(OnLoadingStarted)
                .Subscribe<LoadingProgressEvent>(OnLoadingProgress)
                .Subscribe<LoadingCompletedEvent>(OnLoadingCompleted)
                .Subscribe<LoadingFailedEvent>(OnLoadingFailed);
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

            _events.Dispose();
        }
    }
}
