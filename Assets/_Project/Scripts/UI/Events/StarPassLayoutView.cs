using TMPro;
using UnityEngine;

namespace PawArena.UI.Events
{
    /// <summary>Owns the authored Pass shell; content presenters never reposition its chrome.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class StarPassLayoutView : MonoBehaviour
    {
        [SerializeField] private RectTransform _shell;
        [SerializeField] private GameObject _mainPanel;
        [SerializeField] private GameObject _countdownPanel;
        [SerializeField] private GameObject _shopTimer;
        [SerializeField] private GameObject _rewardsFooter;
        [SerializeField] private TMP_Text _grandPrizeHeader;
        [SerializeField] private TMP_Text _grandPrizeRarity;
        [SerializeField] private TMP_Text _grandPrizeDay;
        [SerializeField] private TMP_Text _claimAllPrice;
        [SerializeField] private TMP_Text _jumpRemaining;
        private static readonly Vector2 ReferenceSize = new(1920f, 992f);

        private RectTransform _standalone;
        private RectTransform _dialog;

        internal void FitOverlay(RectTransform panel, bool isDialog = false)
        {
            if (isDialog) { _dialog = panel; }
            else { _standalone = panel; }
            Fit();
        }

        private void OnEnable() => Fit();
        private void OnRectTransformDimensionsChange() => Fit();

        /// <summary>Uniformly fits the entire composition, preserving every reference aspect ratio.</summary>
        public void Fit()
        {
            if (_shell == null || transform is not RectTransform host) return;
            var scale = Mathf.Min(host.rect.width / ReferenceSize.x, host.rect.height / ReferenceSize.y);
            if (scale > 0f) _shell.localScale = Vector3.one * scale;
            float pageScale = Mathf.Min(host.rect.width / 1920f, host.rect.height / 1080f);
            if (pageScale <= 0f) return;
            if (_standalone != null) _standalone.localScale = Vector3.one * pageScale;
            if (_dialog != null) _dialog.localScale = Vector3.one * pageScale;
        }

        /// <summary>Switches only visibility; currency and navigation never shift between pages.</summary>
        public void ShowPage(int index)
        {
            _shell.gameObject.SetActive(index <= 2);
            if (_mainPanel != null)
            {
                _mainPanel.SetActive(index <= 2);
            }

            if (_countdownPanel != null)
            {
                _countdownPanel.SetActive(index == 0);
            }

            if (_shopTimer != null)
            {
                _shopTimer.SetActive(index == 2);
            }

            if (_rewardsFooter != null)
            {
                _rewardsFooter.SetActive(index == 0);
            }

            Fit();
        }

        /// <summary>Displays definition/catalog data, without inventing prices or rarity.</summary>
        public void SetRewardDetail(string heading, string rarity, Color color, int day, bool showPrice)
        {
            _grandPrizeHeader.text = heading;
            _grandPrizeHeader.color = color;
            _grandPrizeRarity.color = color;
            _grandPrizeDay.transform.parent.gameObject.SetActive(!showPrice);
            _grandPrizeRarity.text = rarity;
            _grandPrizeRarity.gameObject.SetActive(!string.IsNullOrEmpty(rarity));
            _grandPrizeDay.text = "Day " + day;
        }

        public void SetClaimAllPrice(long price) => _claimAllPrice.text = price.ToString("N0");

        public void SetJumpRemaining(int count)
        {
            _jumpRemaining.text = "+" + count;
            _jumpRemaining.gameObject.SetActive(count > 0);
        }
    }
}
