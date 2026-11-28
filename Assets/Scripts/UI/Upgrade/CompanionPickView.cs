using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// 동료 영입 시 랜덤 2종 중 1종을 선택하는 모달 팝업 View.
    /// </summary>
    public sealed class CompanionPickView : MonoBehaviour
    {
        [Serializable]
        public sealed class OfferCard
        {
            public GameObject Root;
            public Button SelectButton;
            public Text TitleText;
            public Text StatsText;
        }

        public struct OfferDisplayData
        {
            public string Name;
            public string RoleText;
            public double Damage;
            public float Cooldown;
            public float Range;
            public float AoeRadius;
        }

        [SerializeField] private GameObject modalRoot;
        [SerializeField] private OfferCard[] offerCards;
        [SerializeField] private Button cancelButton;

        public event Action<int> OnOfferSelected;
        public event Action OnCancelClicked;

        private void Awake()
        {
            if (offerCards != null)
            {
                for (int i = 0; i < offerCards.Length; i++)
                {
                    int idx = i;
                    if (offerCards[i]?.SelectButton != null)
                        offerCards[i].SelectButton.onClick.AddListener(() => OnOfferSelected?.Invoke(idx));
                }
            }

            if (cancelButton != null)
                cancelButton.onClick.AddListener(() => OnCancelClicked?.Invoke());
        }

        public void Show(IReadOnlyList<OfferDisplayData> offers)
        {
            if (modalRoot != null)
                modalRoot.SetActive(true);
            else
                gameObject.SetActive(true);

            if (offerCards == null) return;
            int count = offers != null ? offers.Count : 0;

            for (int i = 0; i < offerCards.Length; i++)
            {
                var card = offerCards[i];
                if (card == null || card.Root == null) continue;

                if (i >= count)
                {
                    card.Root.SetActive(false);
                    continue;
                }

                var d = offers[i];
                card.Root.SetActive(true);
                if (card.TitleText != null)
                    card.TitleText.text = $"{d.Name}\n[{d.RoleText}]";
                if (card.StatsText != null)
                {
                    string aoeText = d.AoeRadius > 0f ? $"범위 {d.AoeRadius:F1}" : "단일";
                    card.StatsText.text = $"공격력: {d.Damage:N0}\n쿨타임: {d.Cooldown:F1}초\n사거리: {d.Range:F1} ({aoeText})";
                }
            }
        }

        public void Hide()
        {
            if (modalRoot != null)
                modalRoot.SetActive(false);
            else
                gameObject.SetActive(false);
        }
    }
}
