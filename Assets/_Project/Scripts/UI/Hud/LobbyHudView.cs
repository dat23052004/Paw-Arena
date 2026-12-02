using System;
using PawArena.Core.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PawArena.UI.Hud
{
    /// <summary>Connects lobby HUD controls to wallet state and local AFK presentation.</summary>
    [DisallowMultipleComponent]
    public sealed class LobbyHudView : MonoBehaviour
    {
        private const long CoinTestGrant = 500L;
        private const float ToggleHandleInset = 27f;
        private const float ToggleStateLabelOffset = 18f;
        private static readonly Color ToggleOnColor = new(0.28f, 0.9f, 0.42f, 1f);
        private static readonly Color ToggleOffColor = new(0.22f, 0.31f, 0.47f, 1f);
        [Header("Currency")]
        [SerializeField] private TMP_Text _coinText = null;
        [SerializeField] private Button _addCoinButton = null;

        [Header("AFK")]
        [SerializeField] private Button _afkToggleButton = null;
        [SerializeField] private Image _afkToggleBackground = null;
        [SerializeField] private RectTransform _afkToggleKnob = null;
        [SerializeField] private TMP_Text _afkStateText = null;
        [SerializeField] private Sprite _toggleOnSprite = null;
        [SerializeField] private Sprite _toggleOffSprite = null;

        private IWalletService _wallet;
        private Action _save;
        private bool _isAfk;
        private bool _isBound;

        /// <summary>Raised whenever the local player changes AFK state.</summary>
        public event Action<bool> AfkChanged;

        /// <summary>True while the local player has enabled AFK mode.</summary>
        public bool IsAfk => _isAfk;

        /// <summary>Binds wallet-backed counters and lobby-only controls.</summary>
        public void Bind(IWalletService wallet, Action save)
        {
            Unbind();
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            _save = save;
            _wallet.BalanceChanged += HandleBalanceChanged;
            _addCoinButton?.onClick.AddListener(HandleAddCoinRequested);
            _afkToggleButton?.onClick.AddListener(HandleAfkToggleRequested);
            _isBound = true;
            RefreshCurrency();
            RefreshAfk();
        }

        /// <summary>Disconnects wallet and button callbacks.</summary>
        public void Unbind()
        {
            if (!_isBound)
            {
                return;
            }

            if (_wallet != null)
            {
                _wallet.BalanceChanged -= HandleBalanceChanged;
            }

            _addCoinButton?.onClick.RemoveListener(HandleAddCoinRequested);
            _afkToggleButton?.onClick.RemoveListener(HandleAfkToggleRequested);
            _wallet = null;
            _save = null;
            _isBound = false;
        }

        private void OnDestroy() => Unbind();

        private void HandleAddCoinRequested() => Grant(CurrencyType.Coins, CoinTestGrant);

        private void Grant(CurrencyType currency, long amount)
        {
            if (_wallet == null)
            {
                return;
            }

            var result = _wallet.TryApply(
                "hud-test-grant:" + Guid.NewGuid().ToString("N"),
                currency,
                amount,
                "hud_test_grant",
                nameof(LobbyHudView),
                out _);
            if (result == WalletTransactionResult.Success)
            {
                _save?.Invoke();
            }
        }

        private void HandleAfkToggleRequested()
        {
            _isAfk = !_isAfk;
            RefreshAfk();
            AfkChanged?.Invoke(_isAfk);
        }

        private void HandleBalanceChanged(CurrencyType currency, long balance)
        {
            switch (currency)
            {
                case CurrencyType.Coins when _coinText != null:
                    _coinText.text = balance.ToString("N0");
                    break;
            }
        }

        private void RefreshCurrency()
        {
            if (_wallet == null)
            {
                return;
            }

            HandleBalanceChanged(CurrencyType.Coins, _wallet.GetBalance(CurrencyType.Coins));
        }

        private void RefreshAfk()
        {
            if (_afkStateText != null)
            {
                _afkStateText.text = _isAfk ? "On" : "Off";
                var statePosition = _afkStateText.rectTransform.anchoredPosition;
                statePosition.x = _isAfk ? -ToggleStateLabelOffset : ToggleStateLabelOffset;
                _afkStateText.rectTransform.anchoredPosition = statePosition;
            }

            if (_afkToggleBackground != null)
            {
                var sprite = _isAfk
                    ? _toggleOnSprite ?? _toggleOffSprite
                    : _toggleOffSprite ?? _toggleOnSprite;
                if (sprite != null)
                {
                    _afkToggleBackground.sprite = sprite;
                }

                _afkToggleBackground.color = _isAfk ? ToggleOnColor : ToggleOffColor;
            }

            if (_afkToggleKnob != null)
            {
                var anchorX = _isAfk ? 1f : 0f;
                _afkToggleKnob.anchorMin = new Vector2(anchorX, 0.5f);
                _afkToggleKnob.anchorMax = new Vector2(anchorX, 0.5f);
                _afkToggleKnob.anchoredPosition = new Vector2(
                    _isAfk ? -ToggleHandleInset : ToggleHandleInset,
                    0f);
            }
        }
    }
}
