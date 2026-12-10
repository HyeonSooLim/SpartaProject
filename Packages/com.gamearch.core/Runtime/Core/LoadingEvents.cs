using GameArch.EventBus;

namespace GameArch.Core
{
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
}
