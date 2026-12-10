namespace GameArch.Audio
{
    /// <summary>
    /// AudioManager/BgmPlayer/SfxPlayer가 게임별 사운드 마스터 데이터를 읽기 위한 경량 계약.
    /// </summary>
    public interface ISoundData
    {
        string SoundKey { get; }
        int VariationIndex { get; }
        AudioChannel Channel { get; }
        string ClipAddress { get; }
        float Volume { get; }
        float MinPitch { get; }
        float MaxPitch { get; }
        float MinInterval { get; }
    }
}
