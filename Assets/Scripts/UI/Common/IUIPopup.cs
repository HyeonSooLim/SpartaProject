using System;
using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// UIManager가 열기/닫기, 스택 관리, 뒤로가기/ESC 키 처리를 일원화하기 위한 팝업 계약.
    /// </summary>
    public interface IUIPopup : IDisposable
    {
        bool IsOpen { get; }
        bool CloseOnBackKey { get; }
        Transform ViewTransform { get; }

        bool CanOpen();
        void Open();
        void Close();
        bool HandleBackKey();
    }
}
