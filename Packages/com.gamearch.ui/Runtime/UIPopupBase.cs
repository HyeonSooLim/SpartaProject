using System;
using GameArch.EventBus;
using UnityEngine;

namespace GameArch.UI
{
    /// <summary>
    /// 팝업 컨트롤러의 공통 수명주기(열기/닫기, 닫힌 상태 Dirty 가드, EventScope, 뒤로가기, 해제)를 제공하는 기반 클래스.
    /// </summary>
    public abstract class UIPopupBase<TView> : IUIPopup where TView : Component
    {
        protected readonly TView View;
        protected readonly UIManager UIManager;
        protected readonly EventScope Events = new();

        private bool _isOpen;
        private bool _isDirty = true;
        private bool _disposed;

        public bool IsOpen => _isOpen;
        public virtual bool CloseOnBackKey => true;
        public Transform ViewTransform => View != null ? View.transform : null;
        protected bool IsDisposed => _disposed;

        protected UIPopupBase(TView view, UIManager uiManager = null)
        {
            View = view;
            UIManager = uiManager;
        }

        public virtual bool CanOpen() => !_disposed && View != null;

        public void Open()
        {
            if (_disposed || View == null)
                return;

            _isOpen = true;
            OnOpen();

            if (!_isOpen || _disposed)
                return;

            if (_isDirty)
            {
                _isDirty = false;
                OnRefresh();
            }
        }

        public void Close()
        {
            if (!_isOpen)
                return;

            _isOpen = false;
            OnClose();
        }

        public virtual bool HandleBackKey()
        {
            RequestClose();
            return true;
        }

        /// <summary>
        /// 팝업이 열려 있을 때만 즉시 뷰를 갱신하고, 닫혀 있으면 Dirty 표시만 남겨 다음 Open 시 1회 일괄 갱신함.
        /// </summary>
        protected void RequestRefresh()
        {
            if (_disposed || View == null)
                return;

            if (!_isOpen)
            {
                _isDirty = true;
                return;
            }

            _isDirty = false;
            OnRefresh();
        }

        protected void MarkDirty() => _isDirty = true;

        protected void RequestClose()
        {
            if (UIManager != null)
                UIManager.Close(this);
            else
                Close();
        }

        protected abstract void OnOpen();
        protected abstract void OnClose();
        protected virtual void OnRefresh() { }
        protected virtual void OnDispose() { }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _isOpen = false;

            OnDispose();
            Events.Dispose();
        }
    }
}
