using GameArch.EventBus;

namespace GameArch.Samples
{
    public sealed class PlayerScoredEvent : GameEvent
    {
        public int ScoreDelta;

        public override void Reset()
        {
            base.Reset();
            ScoreDelta = 0;
        }
    }

    public static class SampleEventUsage
    {
        public static void PublishScore(int delta)
        {
            var evt = EventPool<PlayerScoredEvent>.GetEvent();
            evt.ScoreDelta = delta;
            EventManager.Broadcast(evt);
            EventPool<PlayerScoredEvent>.ReturnEvent(evt);
        }
    }
}
