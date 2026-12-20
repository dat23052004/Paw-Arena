using System;
using PawArena.Core.Services;
using PawArena.Core.Profiles;
using PawArena.LiveEvents;
using PawArena.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PawArena.UI.Events
{
    [DefaultExecutionOrder(300)]
    public sealed class SeasonHud : MonoBehaviour
    {
        [SerializeField] private EventScreenView _event;
        [SerializeField] private Button _pass, _bundle, _plus, _rank;
        [SerializeField] private Image _currency, _portrait;
        [SerializeField] private RawImage _passIcon;
        [SerializeField] private TMP_Text _balance, _bundleLabel;
        private UIManager _ui;
        private ILiveEventService _live;
        public event Action<char> StationKey;
        public event Action RankRequested;
        public event Action DirectoryRequested;
        public RectTransform DirectoryRoot => _directory;
        public Button RankButton => _rank;
        public bool WheelHasBalance => _ui && _ui.CurrentScreen == UIScreenId.Event && _event.ShowingCoins;
        public bool EventBack() => _event.HandleEventBack();
        private float _refreshAt;
        private long _lastBalance = -1;
        [SerializeField] private RectTransform _directory;
        private TMP_Text _title, _body, _detail;

        private TMP_Text Label(Transform parent,string text,float y,float size,float height)
        {
            var label = Instantiate(_balance,parent,false);
            label.text = text;
            label.color = Color.white;
            label.fontSizeMax = label.fontSize = size;
            label.fontSizeMin = 16;
            label.enableAutoSizing = true;
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Center;
            var rt = label.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one * .5f;
            rt.anchoredPosition = Vector2.up * y;
            rt.sizeDelta = new Vector2(704,height);
            return label;
        }

        private void BuildDirectory()
        {
            var card = new GameObject("Notice",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            card.transform.SetParent(_directory,false);
            card.rectTransform.sizeDelta = new Vector2(804,570);
            card.sprite = PlazaStyle.Art("Panel");
            card.type = Image.Type.Sliced;
            card.color = new Color(.49f,.74f,.93f);
            _title = Label(card.transform,"",201,55,85);
            _title.color = new Color32(255,223,83,255);
            _body = Label(card.transform,"",35,39,200);
            _detail = Label(card.transform,"",-109,27,66);
            _detail.color = new Color32(148,255,255,255);
            var close = new GameObject("Return",typeof(RectTransform),typeof(Image),typeof(Button)).GetComponent<Button>();
            close.transform.SetParent(card.transform,false);
            close.targetGraphic = close.GetComponent<Image>();
            close.image.sprite = PlazaStyle.Art("Blue");
            close.image.type = Image.Type.Sliced;
            close.image.pixelsPerUnitMultiplier = 1.85f;
            close.image.rectTransform.sizeDelta = new Vector2(315,81);
            close.image.rectTransform.anchoredPosition = new Vector2(0,-198);
            var label = Label(close.transform,"Back",0,36,64);
            label.rectTransform.sizeDelta = new Vector2(270,64);
            close.onClick.AddListener(() => _ui.GoBack());
        }

        public void Directory(string title,string body,string detail)
        {
            DirectoryRequested?.Invoke();
            if (_title == null) BuildDirectory();
            _title.transform.parent.gameObject.SetActive(true);
            _title.text = title;
            _body.text = body;
            _detail.text = detail;
            _ui.Replace(UIScreenId.PlazaDirectory);
        }

        public void OpenRecords()
        {
            if (!ServiceRegistry.TryGet<IProfileService>(out var profile)) return;
            var stats = profile.Stats;
            Directory("Personal records",
                $"Wins   {stats.Wins:N0}\nKnockouts   {stats.Knockouts:N0}\nBest win streak   {stats.BestWinStreak:N0}",
                $"Current win streak   {stats.CurrentWinStreak:N0}");
        }

        public void OpenNews()
        {
            if (_live == null || !_live.IsActive) return;
            var left = _live.EventTimeRemaining;
            Directory(_live.Definition.DisplayName,
                $"Winter Wheel    {_live.FreeSpinsRemaining} free spins\nGift Shop    {_live.ActiveShopOffers.Count} offers\nEarn {_live.Definition.CurrencyDisplayName} in Quests",
                $"Ends in {left.Days}d {left.Hours}h {left.Minutes}m");
        }

        private void Start()
        {
            _ui = GetComponent<UIManager>();
            if (!ServiceRegistry.TryGet(out _live)) return;
            _live.Changed += Refresh;
            _pass.onClick.AddListener(OpenPass);
            _bundle.onClick.AddListener(OpenKrampus);
            _plus.onClick.AddListener(OpenShop);
            _rank.onClick.AddListener(OpenStats);
            var counter = _bundle.transform.Find("Badge_Count");
            if (counter != null)
            {
                // EventScreenView owns this counter and updates it as spins and quests change.
                counter.SetParent(_pass.transform,false);
                counter.SetAsLastSibling();
            }
            Refresh();
        }

        private void OnDestroy()
        {
            if (_live == null) return;
            _live.Changed -= Refresh;
            _pass.onClick.RemoveListener(OpenPass);
            _bundle.onClick.RemoveListener(OpenKrampus);
            _plus.onClick.RemoveListener(OpenShop);
            _rank.onClick.RemoveListener(OpenStats);
        }

        private void Refresh()
        {
            _refreshAt = Time.unscaledTime + 1;
            bool active = _live.IsActive;
            var def = _live.Definition;
            _pass.gameObject.SetActive(active);
            _currency.transform.parent.gameObject.SetActive(active);
            _bundle.gameObject.SetActive(ServiceRegistry.TryGet<IProfileService>(out var profile) && profile is ProfileService local && local.Krampus.Active);
            if (!_krampusReady)
            {
                _krampusReady = true;
                _bundleLabel.text = "Krampus";
                _portrait.sprite = PlazaStyle.Art("Krampus");
                _portrait.preserveAspect = true;
                _pass.image.sprite = PlazaStyle.Art("Pass");
                _pass.image.type = Image.Type.Simple;
                _pass.image.color = Color.white;
            }
            if (!active) return;
            if (_lastBalance != _live.EventCurrencyBalance)
            {
                _lastBalance = _live.EventCurrencyBalance;
                _balance.text = _lastBalance.ToString("N0");
            }
            _currency.sprite = def.CurrencyIcon;
            if (def.CurrencyIcon != null && _passIcon.texture != def.CurrencyIcon.texture)
            {
                var tex = def.CurrencyIcon.texture;
                var r = def.CurrencyIcon.rect;
                _passIcon.texture = tex;
                _passIcon.uvRect = new Rect(r.x / tex.width,r.y / tex.height,r.width / tex.width,r.height / tex.height);
            }
        }

        private void Update()
        {
            if (_live != null && Time.unscaledTime >= _refreshAt) Refresh();
            var keys = Keyboard.current;
            if (keys == null || _ui.CurrentScreen != UIScreenId.None || !Application.isFocused) return;
            if (keys.eKey.wasPressedThisFrame) StationKey?.Invoke('E');
            else if (keys.rKey.wasPressedThisFrame) StationKey?.Invoke('R');
            else if (keys.tKey.wasPressedThisFrame) StationKey?.Invoke('T');
        }

        public void ShowPage(int page)
        {
            if (_live == null || !_live.IsActive) return;
            bool direct = _ui.CurrentScreen != UIScreenId.Event;
            if (direct) _ui.Replace(UIScreenId.Event);
            if (page == 3 && direct) _event.OpenLobbyWheel(() => _ui.CloseAll());
            else _event.OpenPage(page);
        }
        private void OpenPass() => ShowPage(0);
        public void ShowBundle(string id)
        {
            if (_live == null || !_live.IsActive) return;
            var from = _ui.CurrentScreen;
            ShowPage(4);
            _event.SelectBundle(id);
            if (from == UIScreenId.Shop) _event.CollectionReturn = () => _ui.Replace(UIScreenId.Shop);
            else if (from != UIScreenId.Event) _event.CollectionReturn = () => _ui.CloseAll();
        }
        private bool _krampusReady;
        public Sprite ItemIcon(string id) => _event.ResolveItemIcon?.Invoke(id);

        public event Action KrampusRequested;
        public void OpenKrampus() => KrampusRequested?.Invoke();

        private void OpenShop() => ShowPage(2);
        public void HideNotice()
        {
            if (_title) _title.transform.parent.gameObject.SetActive(false);
        }

        private void OpenStats()
        {
            if (RankRequested != null) RankRequested.Invoke();
            else OpenRecords();
        }
    }
}
