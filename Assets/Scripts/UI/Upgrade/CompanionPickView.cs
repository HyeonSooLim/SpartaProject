using System;
using System.Collections.Generic;
using GameArch.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// 동료 영입 시 RecycledScrollView를 사용해 설정된 수만큼 후보 카드를 표시하고 선택하는 모달 팝업 View.
    /// </summary>
    public sealed class CompanionPickView : MonoBehaviour
    {
        public struct OfferDisplayData
        {
            public string Name;
            public string RoleText;
            public double Damage;
            public float Cooldown;
            public float Range;
            public float AoeRadius;
            public Sprite Icon;
        }

        [SerializeField] private GameObject modalRoot;
        [SerializeField] private RecycledScrollView scrollView;
        [SerializeField] private Button cancelButton;

        private readonly List<OfferDisplayData> _offersBuffer = new(4);
        private Action<int, GameObject> _cachedBindAction;
        private bool _isScrollInitialized;

        public event Action<int> OnOfferSelected;
        public event Action OnCancelClicked;

        private void Awake()
        {
            EnsureInitialized();

            if (cancelButton != null)
                cancelButton.onClick.AddListener(() => OnCancelClicked?.Invoke());
        }

        /// <summary>
        /// 스크롤 뷰 바인딩 콜백을 1회만 초기화함.
        /// </summary>
        private void EnsureInitialized()
        {
            if (_isScrollInitialized) return;
            _isScrollInitialized = true;

            _cachedBindAction = BindCell;
            if (scrollView != null)
                scrollView.Initialize(_cachedBindAction);
        }

        /// <summary>
        /// 영입 후보 목록을 스크롤 뷰에 바인딩하고 모달을 표시함.
        /// </summary>
        public void Show(IReadOnlyList<OfferDisplayData> offers)
        {
            _offersBuffer.Clear();
            if (offers != null)
            {
                for (int i = 0; i < offers.Count; i++)
                    _offersBuffer.Add(offers[i]);
            }

            if (modalRoot != null)
                modalRoot.SetActive(true);
            else
                gameObject.SetActive(true);

            EnsureInitialized();

            if (scrollView == null) return;

            Canvas.ForceUpdateCanvases();
            scrollView.SetItemCount(_offersBuffer.Count, resetScrollPosition: true);
            scrollView.RefreshVisible();
        }

        /// <summary>
        /// 영입 모달을 숨김.
        /// </summary>
        public void Hide()
        {
            if (modalRoot != null)
                modalRoot.SetActive(false);
            else
                gameObject.SetActive(false);
        }

        /// <summary>
        /// 재활용 셀 게임오브젝트에 해당 인덱스의 후보 동료 정보를 바인딩함.
        /// </summary>
        private void BindCell(int index, GameObject cellGo)
        {
            if (index < 0 || index >= _offersBuffer.Count || cellGo == null) return;

            var item = cellGo.GetComponent<CompanionOfferItem>();
            if (item != null)
                item.Bind(index, _offersBuffer[index], HandleOfferSelected);
        }

        private void HandleOfferSelected(int index) => OnOfferSelected?.Invoke(index);
    }
}
