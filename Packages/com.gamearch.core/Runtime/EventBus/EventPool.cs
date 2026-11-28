using System;
using System.Collections.Generic;
using GameArch.Utilities;
using UnityEngine;

namespace GameArch.EventBus
{
    /// <summary>
    /// Object pool for GameEvent instances with null-safety, double-return protection, and max capacity.
    /// </summary>
    public static class EventPool<T> where T : GameEvent, new()
    {
        private static readonly Stack<T> s_Pool = new();
        private static readonly HashSet<T> s_InPool = new();
        private const int DefaultMaxCapacity = 64;

        private static bool s_RegisteredReset;

        private static void EnsureResetRegistered()
        {
            if (s_RegisteredReset) return;
            s_RegisteredReset = true;
            EventPoolRegistry.Register(ReleaseAll);
        }

        public static T GetEvent()
        {
            EnsureResetRegistered();

            if (s_Pool.Count > 0)
            {
                var evt = s_Pool.Pop();
                s_InPool.Remove(evt);
                return evt;
            }

            return new T();
        }

        public static void ReturnEvent(T evt)
        {
            if (evt == null)
            {
                CoreLogger.LogWarning($"[EventPool<{typeof(T).Name}>] Attempted to return a null event.");
                return;
            }

            EnsureResetRegistered();

            if (!s_InPool.Add(evt))
            {
                CoreLogger.LogWarning($"[EventPool<{typeof(T).Name}>] Event instance was already returned to the pool.");
                return;
            }

            evt.Reset();

            if (s_Pool.Count < DefaultMaxCapacity)
            {
                s_Pool.Push(evt);
            }
            else
            {
                s_InPool.Remove(evt);
            }
        }

        public static void ReleaseAll()
        {
            s_Pool.Clear();
            s_InPool.Clear();
        }
    }

    internal static class EventPoolRegistry
    {
        private static readonly List<Action> s_ClearActions = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAllPools()
        {
            for (int i = 0; i < s_ClearActions.Count; i++)
            {
                s_ClearActions[i]?.Invoke();
            }
            s_ClearActions.Clear();
        }

        internal static void Register(Action clearAction)
        {
            if (clearAction != null)
                s_ClearActions.Add(clearAction);
        }
    }
}
