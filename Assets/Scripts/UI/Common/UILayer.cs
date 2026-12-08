namespace SpartaGame.UI
{
    /// <summary>
    /// UIManager가 관리하는 UI 계층 및 갱신 주기별 서브 Canvas 분리 순서. 숫자가 클수록 화면 위에 렌더링됨.
    /// </summary>
    public enum UILayer
    {
        HUDStatic = 0,
        HUDDynamic = 1,
        Popup = 2,
        Modal = 3,
        Overlay = 4
    }
}
