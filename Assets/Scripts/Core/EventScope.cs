using System;
using System.Collections.Generic;
using GameArch.EventBus;

namespace SpartaGame.Core
{
    /// <summary>
    /// EventManager 구독 및 임의의 정리 액션/IDisposable 수명주기를 묶어
    /// Dispose() 호출 한 번으로 역순(LIFO) 일괄 해제하는 구독 범위 컨테이너.
    /// </summary>
    public sealed class EventScope : IDisposable
    {
        private readonly List<Action> _unsubscribers = new();
        private bool _disposed;

        public int Count => _unsubscribers.Count;

        public EventScope Subscribe<T>(Action<T> listener) where T : GameEvent
        {
            if (listener == null)
                throw new ArgumentNullException(nameof(listener));
            if (_disposed)
                throw new ObjectDisposedException(nameof(EventScope));

            EventManager.AddListener(listener);
            _unsubscribers.Add(() => EventManager.RemoveListener(listener));
            return this;
        }

        public EventScope Add(Action disposeAction)
        {
            if (disposeAction == null)
                return this;
            if (_disposed)
                throw new ObjectDisposedException(nameof(EventScope));

            _unsubscribers.Add(disposeAction);
            return this;
        }

        public EventScope Add(IDisposable disposable)
        {
            if (disposable == null)
                return this;
            return Add(disposable.Dispose);
        }

        public void Clear()
        {
            for (int i = _unsubscribers.Count - 1; i >= 0; i--)
                _unsubscribers[i]?.Invoke();

            _unsubscribers.Clear();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Clear();
        }
    }
}
