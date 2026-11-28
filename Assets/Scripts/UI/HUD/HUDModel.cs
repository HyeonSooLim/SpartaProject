namespace SpartaGame.UI
{
    /// <summary>
    /// 레퍼런스 기본 화면 상단 HUD 및 하단 슬롯 요약 표시용 MVC 모델.
    /// </summary>
    public sealed class HUDModel
    {
        public string StageText = "1-1";
        public int DefeatedMonsters;
        public int TotalMonsters;
        public double Gold;
        public double Gems;
        public double GoldMultiplier = 1.0;
        public double PartyDps;
        public int CurrentSlots;
        public int MaxSlots;
        public double RecruitCost;
        public bool CanRecruit;
        public bool CanAffordRecruit;
        public bool CanRebirth;
    }
}
