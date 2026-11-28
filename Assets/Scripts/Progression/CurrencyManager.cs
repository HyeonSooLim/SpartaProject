using System;
using GameArch.EventBus;
using SpartaGame.Core;
using SpartaGame.Data;

namespace SpartaGame.Progression
{
    /// <summary>
    /// 골드·환생 포인트·보석 재화를 관리하고, MonsterDefeatedEvent를 구독해 처치 골드를 지급하며
    /// 재화 변동 시 CurrencyChangedEvent를 발행하는 매니저.
    /// </summary>
    public sealed class CurrencyManager : IDisposable
    {
        private bool _disposed;

        public double Gold { get; private set; }
        public double TotalEarnedGoldThisRun { get; private set; }
        public double RebirthPoints { get; private set; }
        public double Gems { get; private set; }

        public CurrencyManager()
        {
            EventManager.AddListener<MonsterDefeatedEvent>(OnMonsterDefeated);
        }

        public void LoadFromSave(RunSaveData run, MetaSaveData meta)
        {
            Gold = run != null ? Math.Max(0.0, run.Gold) : 0.0;
            TotalEarnedGoldThisRun = run != null ? Math.Max(0.0, run.TotalEarnedGoldThisRun) : 0.0;
            RebirthPoints = meta != null ? Math.Max(0.0, meta.RebirthPoints) : 0.0;
            Gems = meta != null ? Math.Max(0.0, meta.Gems) : 0.0;

            BroadcastAll();
        }

        public void BroadcastAll()
        {
            Publish(CurrencyType.Gold, Gold, Gold);
            Publish(CurrencyType.RebirthPoint, RebirthPoints, RebirthPoints);
            Publish(CurrencyType.Gem, Gems, Gems);
        }

        public void AddGold(double amount)
        {
            if (amount <= 0.0) return;
            double prev = Gold;
            Gold += amount;
            TotalEarnedGoldThisRun += amount;
            Publish(CurrencyType.Gold, prev, Gold);
        }

        public bool TrySpendGold(double amount)
        {
            if (amount < 0.0 || Gold < amount) return false;
            double prev = Gold;
            Gold -= amount;
            Publish(CurrencyType.Gold, prev, Gold);
            return true;
        }

        public void AddRebirthPoints(double amount)
        {
            if (amount <= 0.0) return;
            double prev = RebirthPoints;
            RebirthPoints += amount;
            Publish(CurrencyType.RebirthPoint, prev, RebirthPoints);
        }

        public bool TrySpendRebirthPoints(double amount)
        {
            if (amount < 0.0 || RebirthPoints < amount) return false;
            double prev = RebirthPoints;
            RebirthPoints -= amount;
            Publish(CurrencyType.RebirthPoint, prev, RebirthPoints);
            return true;
        }

        public void AddGems(double amount)
        {
            if (amount <= 0.0) return;
            double prev = Gems;
            Gems += amount;
            Publish(CurrencyType.Gem, prev, Gems);
        }

        public bool TrySpendGems(double amount)
        {
            if (amount < 0.0 || Gems < amount) return false;
            double prev = Gems;
            Gems -= amount;
            Publish(CurrencyType.Gem, prev, Gems);
            return true;
        }

        public void ResetRunCurrenciesForRebirth()
        {
            double prevGold = Gold;
            Gold = 0.0;
            TotalEarnedGoldThisRun = 0.0;
            Publish(CurrencyType.Gold, prevGold, Gold);
        }

        private void OnMonsterDefeated(MonsterDefeatedEvent evt)
        {
            if (_disposed || evt == null || evt.GoldDropped <= 0.0)
                return;
            AddGold(evt.GoldDropped);
        }

        private void Publish(CurrencyType type, double previous, double current)
        {
            var evt = EventPool<CurrencyChangedEvent>.GetEvent();
            evt.CurrencyType = type;
            evt.PreviousAmount = previous;
            evt.CurrentAmount = current;
            evt.TotalEarnedGoldThisRun = TotalEarnedGoldThisRun;
            EventManager.Broadcast(evt);
            EventPool<CurrencyChangedEvent>.ReturnEvent(evt);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            EventManager.RemoveListener<MonsterDefeatedEvent>(OnMonsterDefeated);
        }
    }
}
