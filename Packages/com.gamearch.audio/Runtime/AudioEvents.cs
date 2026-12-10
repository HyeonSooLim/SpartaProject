using GameArch.EventBus;

namespace GameArch.Audio
{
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
