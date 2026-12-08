using System;
using SpartaGame.Core;
using SpartaGame.Data;

namespace SpartaGame.UI
{
    /// <summary>
    /// TitleView의 시작 버튼 입력을 받아 중복 클릭을 방지하며 전투 진입 콜백을 호출하는 컨트롤러.
    /// </summary>
    public sealed class TitleController : IDisposable
    {
        private readonly TitleView _view;
        private readonly Action _onStartGame;
        private bool _triggered;
        private bool _disposed;

        public TitleController(TitleView view, Action onStartGame)
        {
            _view = view;
            _onStartGame = onStartGame;

            if (_view != null)
                _view.OnStartButtonClicked += HandleStartButtonClicked;
        }

        private void HandleStartButtonClicked()
        {
            if (_disposed || _triggered) return;
            _triggered = true;

            GameEventDispatcher.PublishUiSfx(UiSfxType.Confirm);
            _onStartGame?.Invoke();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_view != null)
                _view.OnStartButtonClicked -= HandleStartButtonClicked;
        }
    }
}
