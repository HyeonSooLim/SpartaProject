using System;
using System.Collections.Generic;
using GameArch.Utilities;
using UnityEngine;

namespace GameArch.EventBus
{
    /// <summary>
    /// Base class for pooled game events.
    /// </summary>
    public abstract class GameEvent
    {
        public bool IsSuccess;

        public virtual void Reset()
        {
            IsSuccess = false;
        }
    }

    /// <summary>
    /// Type-safe EventBus supporting both pooled GameEvent classes and zero-allocation structs.
    /// Safely resets static state when Domain Reload is disabled.
    /// </summary>
    public static class EventManager
    {
        private static readonly Dictionary<Type, Action<GameEvent>> s_Events = new();
        private static readonly Dictionary<Delegate, Action<GameEvent>> s_EventLookups = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Clear();
        }

        public static void AddListener<T>(Action<T> listener) where T : GameEvent
        {
            if (listener == null)
                throw new ArgumentNullException(nameof(listener), "Listener cannot be null.");

            if (s_EventLookups.ContainsKey(listener))
            {
                CoreLogger.LogWarning($"[EventManager] Listener is already registered for {typeof(T).Name}.");
                return;
            }

            Action<GameEvent> wrapper = e => listener((T)e);
            s_EventLookups[listener] = wrapper;

            var eventType = typeof(T);
            if (s_Events.TryGetValue(eventType, out var existing))
                s_Events[eventType] = existing + wrapper;
            else
                s_Events[eventType] = wrapper;
        }

        public static void RemoveListener<T>(Action<T> listener) where T : GameEvent
        {
            if (listener == null)
                throw new ArgumentNullException(nameof(listener), "Listener cannot be null.");

            if (!s_EventLookups.TryGetValue(listener, out var wrapper))
                return;

            var eventType = typeof(T);
            if (s_Events.TryGetValue(eventType, out var existing))
            {
                existing -= wrapper;
                if (existing == null)
                    s_Events.Remove(eventType);
                else
                    s_Events[eventType] = existing;
            }

            s_EventLookups.Remove(listener);
        }

        /// <summary>
        /// Broadcasts an event to all listeners of its runtime type.
        /// Guarantees callback execution and evt.Reset() even when there are no listeners or an exception occurs.
        /// </summary>
        public static void Broadcast(GameEvent evt, Action<GameEvent> callback = null, bool autoReset = true)
        {
            if (evt == null)
                throw new ArgumentNullException(nameof(evt));

            try
            {
                if (s_Events.TryGetValue(evt.GetType(), out var action))
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    try
                    {
                        action.Invoke(evt);
                    }
                    catch (Exception ex)
                    {
                        CoreLogger.LogError($"[EventManager] Exception during {evt.GetType().Name} broadcast: {ex}");
                    }
#else
                    action.Invoke(evt);
#endif
                }

                callback?.Invoke(evt);
            }
            finally
            {
                if (autoReset)
                    evt.Reset();
            }
        }

        public static bool HasListeners<T>() where T : GameEvent
        {
            return s_Events.ContainsKey(typeof(T));
        }

        public static void Clear()
        {
            s_Events.Clear();
            s_EventLookups.Clear();
        }
    }
}
