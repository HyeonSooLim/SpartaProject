using System;
using GameArch.EventBus;
using SpartaGame.Data;

namespace SpartaGame.Core
{
    /// <summary>
    /// EventPool 기반 이벤트 대여·초기화·발행·반납 보일러플레이트를 캡슐화하는 정적 디스패처.
    /// </summary>
    public static class GameEventDispatcher
    {
        public static void Publish<T>(Action<T> initializer) where T : GameEvent, new()
        {
            var evt = EventPool<T>.GetEvent();
            try
            {
                initializer?.Invoke(evt);
                EventManager.Broadcast(evt);
            }
            finally
            {
                EventPool<T>.ReturnEvent(evt);
            }
        }

        public static void PublishUiSfx(UiSfxType type)
        {
            var evt = EventPool<UiSfxEvent>.GetEvent();
            try
            {
                evt.SfxType = type;
                EventManager.Broadcast(evt);
            }
            finally
            {
                EventPool<UiSfxEvent>.ReturnEvent(evt);
            }
        }
    }
}
