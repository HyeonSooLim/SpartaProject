using GameArch.EventBus;
using SpartaGame.Data;
using UnityEngine;

namespace SpartaGame.Core
{
    public sealed class CurrencyChangedEvent : GameEvent
    {
        public CurrencyType CurrencyType;
        public double PreviousAmount;
        public double CurrentAmount;
        public double TotalEarnedGoldThisRun;

        public override void Reset()
        {
            base.Reset();
            CurrencyType = CurrencyType.Gold;
            PreviousAmount = 0;
            CurrentAmount = 0;
            TotalEarnedGoldThisRun = 0;
        }
    }

    public sealed class StageChangedEvent : GameEvent
    {
        public int StageId;
        public string StageDisplayName;
        public string BgmSoundKey;
        public int RemainingMonsters;
        public int TotalMonsters;
        public bool CanRebirth;

        public override void Reset()
        {
            base.Reset();
            StageId = 0;
            StageDisplayName = null;
            BgmSoundKey = null;
            RemainingMonsters = 0;
            TotalMonsters = 0;
            CanRebirth = false;
        }
    }

    public sealed class CompanionAttackedEvent : GameEvent
    {
        public int CompanionId;
        public CompanionRole Role;
        public AttackType AttackType;
        public Vector3 StartPosition;
        public Vector3 TargetPosition;
        public string EffectAddress;
        public string AttackSoundKey;
        public float AoeRadius;

        public override void Reset()
        {
            base.Reset();
            CompanionId = 0;
            Role = CompanionRole.Hero;
            AttackType = AttackType.Single;
            StartPosition = Vector3.zero;
            TargetPosition = Vector3.zero;
            EffectAddress = null;
            AttackSoundKey = null;
            AoeRadius = 0f;
        }
    }

    public sealed class MonsterDamagedEvent : GameEvent
    {
        public int MonsterId;
        public Vector3 WorldPosition;
        public double Damage;
        public double RemainingHp;
        public double MaxHp;
        public bool IsCritical;

        public override void Reset()
        {
            base.Reset();
            MonsterId = 0;
            WorldPosition = Vector3.zero;
            Damage = 0;
            RemainingHp = 0;
            MaxHp = 0;
            IsCritical = false;
        }
    }

    public sealed class MonsterDefeatedEvent : GameEvent
    {
        public int MonsterId;
        public Vector3 WorldPosition;
        public double GoldDropped;

        public override void Reset()
        {
            base.Reset();
            MonsterId = 0;
            WorldPosition = Vector3.zero;
            GoldDropped = 0;
        }
    }

    public sealed class CompanionRecruitedEvent : GameEvent
    {
        public int CompanionId;
        public int GridRow;
        public int GridCol;

        public override void Reset()
        {
            base.Reset();
            CompanionId = 0;
            GridRow = 0;
            GridCol = 0;
        }
    }

    public sealed class CompanionLevelUpEvent : GameEvent
    {
        public int CompanionId;
        public int NewLevel;

        public override void Reset()
        {
            base.Reset();
            CompanionId = 0;
            NewLevel = 1;
        }
    }

    public sealed class FormationChangedEvent : GameEvent
    {
        public int MovedCompanionId;
        public int FromRow;
        public int FromCol;
        public int ToRow;
        public int ToCol;

        public override void Reset()
        {
            base.Reset();
            MovedCompanionId = 0;
            FromRow = 0;
            FromCol = 0;
            ToRow = 0;
            ToCol = 0;
        }
    }

    public sealed class PassiveUpgradedEvent : GameEvent
    {
        public bool IsPlayerPassive;
        public int PassiveId;
        public bool IsUnlocked;
        public int NewLevel;

        public override void Reset()
        {
            base.Reset();
            IsPlayerPassive = false;
            PassiveId = 0;
            IsUnlocked = false;
            NewLevel = 0;
        }
    }

    public sealed class RebirthExecutedEvent : GameEvent
    {
        public double EarnedRebirthPoints;
        public int TotalRebirthCount;

        public override void Reset()
        {
            base.Reset();
            EarnedRebirthPoints = 0;
            TotalRebirthCount = 0;
        }
    }

    public sealed class OfflineRewardReadyEvent : GameEvent
    {
        public long ElapsedSeconds;
        public double RewardGold;

        public override void Reset()
        {
            base.Reset();
            ElapsedSeconds = 0;
            RewardGold = 0;
        }
    }

    public sealed class LoadingStartedEvent : GameEvent
    {
        public string InitialMessage;

        public override void Reset()
        {
            base.Reset();
            InitialMessage = null;
        }
    }

    public sealed class LoadingProgressEvent : GameEvent
    {
        public float Progress;
        public string StatusMessage;

        public override void Reset()
        {
            base.Reset();
            Progress = 0f;
            StatusMessage = null;
        }
    }

    public sealed class LoadingCompletedEvent : GameEvent
    {
        public string FinalMessage;
        public float FadeOutDuration;

        public override void Reset()
        {
            base.Reset();
            FinalMessage = null;
            FadeOutDuration = 0f;
        }
    }

    public sealed class LoadingFailedEvent : GameEvent
    {
        public string ErrorMessage;

        public override void Reset()
        {
            base.Reset();
            ErrorMessage = null;
        }
    }

    public sealed class UiSfxEvent : GameEvent
    {
        public UiSfxType SfxType;

        public override void Reset()
        {
            base.Reset();
            SfxType = UiSfxType.Click;
        }
    }

    public sealed class AudioVolumeChangedEvent : GameEvent
    {
        public AudioChannel Channel;
        public float Volume;
        public bool IsMuted;

        public override void Reset()
        {
            base.Reset();
            Channel = AudioChannel.Master;
            Volume = 1f;
            IsMuted = false;
        }
    }
}
