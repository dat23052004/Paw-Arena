using System;
using DG.Tweening;
using PawArena.Core.Profiles;
using PawArena.Core.Services;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Hud
{
    /// <summary>Drives the five authored PF_RewardCard instances in the existing Rewards window.</summary>
    public sealed class DailyRewardView : MonoBehaviour
    {
        [SerializeField] private Sprite _claim;
        [SerializeField] private Sprite _waiting;
        [SerializeField] private Sprite _highlight;
        private readonly Button[] _buttons = new Button[5];
        private readonly Image[] _cards = new Image[5];
        private readonly Image[] _headers = new Image[5];
        private readonly Sprite[] _headerSprites = new Sprite[5];
        private readonly Sprite[] _backs = new Sprite[5];
        private readonly TMP_Text[] _labels = new TMP_Text[5];
        private readonly GameObject[] _claimedShades = new GameObject[5];
        private readonly Graphic[] _checks = new Graphic[5];
        private TMP_Text _count, _heading;
        private DailyRewards _daily;
        private float _nextCheck;
        private readonly Image[] _icons = new Image[5];
        private string _message;
        private int _last = -1;
        private bool _retry;
        private IProfileService _profile;

        private void Start()
        {
            var panel = transform.Find("RewardsContentPanel");
            _heading = panel.Find("RewardHeading").GetComponent<TMP_Text>();
            _heading.enableAutoSizing = true;
            _heading.fontSizeMin = 20;
            _heading.fontSizeMax = 32;
            _count = panel.Find("Image/RewardCount").GetComponent<TMP_Text>();
            for (int i = 0; i < 5; i++)
            {
                var index = i;
                var card = panel.Find("RewardCard_" + i);
                _cards[i] = card.GetComponent<Image>();
                _backs[i] = _cards[i].sprite;
                _buttons[i] = card.GetComponentInChildren<Button>(true);
                _claimedShades[i] = card.Find("Panel").gameObject;
                _buttons[i].transition = Selectable.Transition.None;
                _buttons[i].onClick.AddListener(() => Claim(index));
                _labels[i] = _buttons[i].GetComponentInChildren<TMP_Text>(true);
                foreach (var text in card.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text.name == "RewardDay")
                    {
                        text.gameObject.SetActive(true);
                        text.text = "Day " + (i + 1);
                        text.transform.SetAsLastSibling();
                    }
                    if (text.name == "RewardName" && i >= 3)
                    {
                        text.text = i == 3 ? "Emote Egg x2" : "Fur Egg Tier 4 x3";
                        text.enableAutoSizing = true;
                        text.fontSizeMin = 15;
                        text.fontSizeMax = i == 4 ? 28 : 24;
                        if (i == 4) text.color = new Color32(255,214,82,255);
                    }
                }
                foreach (var image in card.GetComponentsInChildren<Image>(true))
                {
                    if (image.name == "RewardDayBackground")
                    {
                        _headers[i] = image;
                        _headerSprites[i] = image.sprite;
                    }
                    if (image.name == "RewardIcon") { _icons[i] = image; }
                    if (image.name == "RewardClaimCheck") { _checks[i] = image; }
                }
                _claimedShades[i].transform.SetAsLastSibling();
                _checks[i].transform.SetAsLastSibling();
            }
            _profile = ServiceRegistry.GetRequired<IProfileService>();
            _daily = (_profile as ProfileService)?.DailyRewards;
            Refresh();
        }

        private void OnEnable() { _nextCheck = 0; }
        private void Update()
        {
            if (Time.unscaledTime >= _nextCheck) { Refresh(); }
        }

        private void Claim(int index)
        {
            try
            {
                if (_retry) { _profile.Save(); _retry = false; }
                else if (!_daily.TryClaim(index, out _message)) { return; }
            }
            catch (Exception error)
            {
                _retry = true;
                Debug.LogException(error, this);
                Refresh();
                return;
            }

            Refresh();
            var icon = _icons[index];
            RewardFeedback.Show(this, _message, icon ? icon.sprite : null,
                index == 0 || index == 2 ? _cards[index].transform : null);
            var tick = _checks[index].rectTransform;
            tick.DOKill();
            tick.DOScale(Vector3.one, .38f).From(.25f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
        }

        private void Refresh()
        {
            _nextCheck = Time.unscaledTime + .5f;
            if (_daily == null) { return; }
            var n = _daily.Completed;
            var ready = _daily.Ready;
            _heading.text = _retry ? "Save failed. Tap Retry."
                : ready ? "Return every day for a bigger reward!" : "Next reward in " + _daily.Remaining.ToString(@"hh\:mm\:ss");
            int active = _retry ? Math.Max(0, _daily.Claimed - 1) : ready ? n : -1;
            _count.text = n + " / 5";
            for (var i = 0; i < 5; i++)
            {
                var current = active == i;
                if (i != 4 && _headers[i] != null)
                {
                    _headers[i].sprite = current ? _headerSprites[3] : _headerSprites[i == 3 ? 1 : i];
                }
                _cards[i].sprite = i == 4 ? _backs[i] : current ? _highlight : _backs[i == 3 ? 1 : i];
                bool claimed = i < n && !current;
                _checks[i].gameObject.SetActive(claimed);
                _claimedShades[i].SetActive(claimed);
                _buttons[i].interactable = current;
                _buttons[i].image.sprite = current ? _claim : i == 2 ? _headerSprites[2] : _waiting;
                _buttons[i].image.color = current || claimed ? Color.white : new Color(.79f,.86f,.99f);
                _labels[i].text = current ? (_retry ? "Retry" : "Claim") : i < n ? "Claimed" :
                    i == n ? "Tomorrow" : i == 4 ? "Best reward!" : "Locked";
                if (_last != active)
                {
                    var t = _cards[i].rectTransform;
                    t.DOKill();
                    t.DOScale(current && i != 4 ? 1.045f : 1f, .18f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
                }
            }
            _last = active;
        }
    }
}
