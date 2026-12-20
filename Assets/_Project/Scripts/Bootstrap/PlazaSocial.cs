using System;
using System.Collections.Generic;
using System.Linq;
using PawArena.Core.Economy;
using PawArena.Core.Inventory;
using PawArena.Core.Match;
using PawArena.Core.Profiles;
using PawArena.Gameplay.Combat;
using PawArena.Gameplay.Inventory;
using PawArena.Gameplay.Maps;
using PawArena.UI;
using PawArena.UI.Events;
using PawArena.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PawArena.UI.PlazaStyle;

namespace PawArena.Bootstrap
{
    public sealed partial class PlazaSocial : MonoBehaviour
    {
        private LocalMatchSession _session;
        private UIManager _ui;
        private SeasonHud _hud;
        private ProfileService _profile;
        private RankSeason Season => _profile.Season;
        private AuthoritativeMatchServer Server => _session.Server;
        private ItemCatalog _items;
        private ArenaMapCatalog _maps;
        private RectTransform _screen, _panel, _wallet, _queue;
        private TMP_Text _font, _coins, _queueLabel;
        private Button _tradeButton;
        private CanvasGroup _lower;
        private Image _coinIcon;
        private Action _back;
        private bool _showSocial;
        private float _queuedAt;
        private int _seconds = -1;
        private static readonly Color Gold = new Color32(255,220,64,255);
        private static readonly Color Ice = new Color32(169,224,255,255);
        private static readonly Color Mint = new Color32(143,255,103,255);
        private static readonly string[] Players = { "Mochi", "Tofu", "Luna", "Pip", "Coco", "Pepper", "Miso" };
        private static readonly string[] Portraits = { "fur_ginger", "fur_siamese", "fur_black", "fur_pinecone", "fur_candy_corn", "fur_glitch", "fur_porcelain" };

        internal void Initialize(LocalMatchSession session, UIManager ui, ProfileService profile, ItemCatalog items, ArenaMapCatalog maps)
        {
            _session = session;
            _profile = profile;
            _ui = ui;
            _items = items;
            _maps = maps;
            _hud = ui.GetComponent<SeasonHud>();
            if (!_hud || !_hud.DirectoryRoot) return;
            var root = _hud.DirectoryRoot;
            var buttons = ui.GetComponentsInChildren<Button>(true);
            _tradeButton = buttons.FirstOrDefault(t => t.name == "Nav_Trading");
            var images = ui.GetComponentsInChildren<Image>(true);
            _coinIcon = images.First(t => t.name == "HUD_CoinIcon");
            _font = ui.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "HUD_CoinText");
            var lower = ui.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "HUD_CurrencyPanel");
            if (!lower.TryGetComponent(out _lower)) _lower = lower.gameObject.AddComponent<CanvasGroup>();
            _wallet = Box(root,"SocialWallet","Wallet",0,0,272,73);
            _wallet.anchorMin = _wallet.anchorMax = new Vector2(0,1);
            _wallet.pivot = new Vector2(0,1);
            _wallet.anchoredPosition = new Vector2(18,-55);
            Graphic(_wallet,"Coin",_coinIcon.sprite,-96,0,66,66);
            _coins = Txt(_wallet,"",33,0,180,58,40,Gold);
            _wallet.gameObject.SetActive(false);
            _queue = Box(ui.transform,"RankQueue","Panel",0,0,470,88);
            _queue.anchorMin = _queue.anchorMax = new Vector2(.5f,0);
            _queue.anchoredPosition = new Vector2(0,207);
            _queueLabel = Txt(_queue,"",-72,0,307,75,28);
            Btn(_queue,"QueueCancel","Cancel","Navy",153,0,136,58,CancelQueue);
            _queue.gameObject.SetActive(false);
            _hud.RankRequested += OpenRanked;
            _hud.KrampusRequested += OpenKrampus;
            _hud.DirectoryRequested += HideSocial;
            _session.InviteFriendsRequested += OpenInvite;
            _tradeButton?.onClick.AddListener(OpenTrading);
            _ui.ScreenChanged += OnNavigation;
            _ui.BackHandler = Back;
            _profile.Wallet.BalanceChanged += Balance;
        }

        private void OnDestroy()
        {
            if (!_wallet) return;
            _hud.RankRequested -= OpenRanked;
            _hud.KrampusRequested -= OpenKrampus;
            _hud.DirectoryRequested -= HideSocial;
            _session.InviteFriendsRequested -= OpenInvite;
            _tradeButton?.onClick.RemoveListener(OpenTrading);
            _ui.ScreenChanged -= OnNavigation;
            if (_ui.BackHandler == Back) _ui.BackHandler = null;
            _profile.Wallet.BalanceChanged -= Balance;
            HideSocial();
            ShowLower(true);
            Destroy(_wallet.gameObject);
            Destroy(_queue.gameObject);
        }

        private void Balance(CurrencyType currency, long value)
        {
            if (currency == CurrencyType.Coins && _coins) _coins.text = value.ToString("N0");
        }

        private void OnNavigation(UIScreenId previous, UIScreenId current)
        {
            if (previous == UIScreenId.PlazaDirectory) HideSocial();
        }

        private KrampusView _krampus;

        private void OpenKrampus()
        {
            if (!_profile.Krampus.Active) return;
            HideSocial();
            _hud.HideNotice();
            _ui.Replace(UIScreenId.PlazaDirectory);
            _showSocial=true;
            _screen=Rect(_hud.DirectoryRoot,"Krampus",0,0,1920,1080);
            _krampus=_screen.gameObject.AddComponent<KrampusView>();
            _krampus.Setup(_ui,_profile,_items,_font,_coinIcon.sprite);
        }

        private void HideSocial()
        {
            _krampus = null;
            _showSocial = false;
            _back = null;
            if (_screen)
            {
                _screen.gameObject.SetActive(false);
                Destroy(_screen.gameObject);
                _screen = null;
            }
            if (_wallet) _wallet.gameObject.SetActive(false);
        }

        private void ShowLower(bool visible)
        {
            if (!_lower || (_lower.alpha > .5f) == visible) return;
            _lower.alpha = visible ? 1 : 0;
            _lower.interactable = _lower.blocksRaycasts = visible;
        }

        private void LateUpdate()
        {
            if (!_wallet) return;
            ShowLower(!_krampus && !_hud.WheelHasBalance && !_wallet.gameObject.activeInHierarchy);
            if (_screen) _screen.localScale = Vector3.one * Mathf.Min(_hud.DirectoryRoot.rect.width / 1920, _hud.DirectoryRoot.rect.height / 1080);
            bool queued = Server.Ranked && Server.CanQueue && _ui.CurrentScreen == UIScreenId.None;
            if (_queue.gameObject.activeSelf != queued) _queue.gameObject.SetActive(queued);
            if (!queued) return;
            int seconds = (int)(Time.unscaledTime - _queuedAt);
            if (_seconds == seconds) return;
            _seconds = seconds;
            _queueLabel.text = $"Finding match  •  {seconds/60}:{seconds%60:00}\n<color=#FFE673>{Server.CurrentAssignment.Mode}</color>";
        }

        private bool Back()
        {
            if (_krampus) return _krampus.Back();
            if (_ui.CurrentScreen == UIScreenId.Event) return _hud.EventBack();
            if (_ui.CurrentScreen != UIScreenId.PlazaDirectory || !_showSocial || _back == null) return false;
            _back();
            return true;
        }

        private void Close()
        {
            if (!Back()) _ui.GoBack();
        }

        private void Page(string name, string title, float width, float height, Action back = null, bool wallet = true, float titleOffset = 0)
        {
            HideSocial();
            _hud.HideNotice();
            if (_ui.CurrentScreen != UIScreenId.PlazaDirectory) _ui.Replace(UIScreenId.PlazaDirectory);
            _showSocial = true;
            _back = back;
            _wallet.gameObject.SetActive(wallet);
            Balance(CurrencyType.Coins,_profile.Wallet.GetBalance(CurrencyType.Coins));
            _screen = Rect(_hud.DirectoryRoot, name, 0, 0, 1920, 1080);
            _screen.localScale = Vector3.one * Mathf.Min(_hud.DirectoryRoot.rect.width / 1920, _hud.DirectoryRoot.rect.height / 1080);
            _panel = Box(_screen,"Window","Panel",0,-57,width,height);
            _panel.GetComponent<Image>().raycastTarget = true;
            Txt(_panel,title,-width/2+titleOffset+367,height/2+59,720,96,65,null,true);
            PlazaStyle.Close(_panel,width/2-7,height/2+30,99,Close);
        }

        private static RectTransform Box(Transform parent,string name,string skin,float x,float y,float w,float h)
        {
            var img = Graphic(parent,name,null,x,y,w,h);
            img.preserveAspect = false;
            Skin(img,skin,Mathf.Max(1,135/h));
            return img.rectTransform;
        }

        private TMP_Text Txt(Transform parent,string text,float x,float y,float w,float h,float size,Color? tint=null,bool left=false)
        {
            var t = Text(parent,text,x,y,w,h,size);
            t.font = _font.font;
            t.fontSharedMaterial = _font.fontSharedMaterial;
            t.color = tint ?? Color.white;
            if (left) t.alignment = TextAlignmentOptions.MidlineLeft;
            return t;
        }

        private Button Btn(Transform parent,string name,string label,string skin,float x,float y,float w,float h,Action click)
        {
            var btn = PlazaStyle.Action(parent,name,skin,x,y,w,h,()=>click());
            if (!string.IsNullOrEmpty(label)) Txt(btn.transform,label,0,0,w-18,h-7,Mathf.Min(44,h*.49f));
            return btn;
        }

        private RectTransform Scroll(Transform parent,string name,float x,float y,float w,float h,float length,bool across=false)
        {
            var view = Rect(parent,name,x,y,w,h);
            view.gameObject.AddComponent<Image>().color = Color.clear;
            view.gameObject.AddComponent<RectMask2D>();
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            var content = Rect(view,"Content",0,0,across?length:w,across?h:length);
            content.pivot = content.anchorMin = content.anchorMax = new Vector2(0,1);
            content.anchoredPosition = Vector2.zero;
            scroll.viewport = view;
            scroll.content = content;
            scroll.horizontal = across;
            scroll.vertical = !across;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 53;
            if (length > (across?w:h))
            {
                var track = Rect(parent,"Track",x+(across?0:w/2+9),y-(across?h/2+8:0),across?w:10,across?9:h);
                var bar = track.gameObject.AddComponent<Scrollbar>();
                var thumb = Graphic(track,"Thumb",Art("Thumb"),0,0,0,0);
                thumb.type = Image.Type.Sliced;
                thumb.preserveAspect = false;
                thumb.pixelsPerUnitMultiplier = 4;
                thumb.color = Ice;
                thumb.raycastTarget = true;
                bar.handleRect = thumb.rectTransform;
                bar.targetGraphic = thumb;
                bar.direction = across ? Scrollbar.Direction.LeftToRight : Scrollbar.Direction.BottomToTop;
                if (across) scroll.horizontalScrollbar = bar;
                else scroll.verticalScrollbar = bar;
            }
            return content;
        }

        private Sprite Icon(string id) => !string.IsNullOrEmpty(id) && _items.TryGetDefinition(id,out var def) ? def.Icon : null;

        internal Sprite MatchPortrait(string playerId)
        {
            if (_items == null || _profile == null) { return null; }
            if (playerId == "local-player") { return Avatar(-1); }
            for (int i = 0; i < Portraits.Length; i++)
            {
                if (playerId == RankSeason.BotId(i + 1)) { return Avatar(i); }
            }
            return null;
        }

        private Sprite Avatar(int index)
        {
            if (index < 0 && _profile.Inventory.TryGetEquipped(new EquipmentSlotId(EquipmentSlotType.Fur,0),out var id) && Icon(id)) return Icon(id);
            return Icon(index < 0 ? "fur_ginger" : Portraits[index]) ?? Icon("fur_candy_corn") ?? _hud.RankButton.image.sprite;
        }

        private void Notice(string title,string text,Action back)
        {
            Page("SocialNotice",title,878,446,back);
            Txt(_panel,text,0,62,797,215,39);
            Btn(_panel,"Continue","OK","Green",0,-132,318,88,Close);
        }

        public void OpenArenas()
        {
            Page("Arenas","Arenas",1210,512,null,false);
            var maps = _maps.Maps.Concat(_maps.Ranked).Distinct().Where(m=>m && m.EnabledForMatchmaking).ToArray();
            var list = Scroll(_panel,"Maps",0,0,1124,428,Mathf.CeilToInt(maps.Length / 2f)*205);
            for (int i=0;i<maps.Length;i++)
            {
                var map = maps[i];
                var row = Box(list,map.MapId,"Navy",i%2==0?-281:281,list.rect.height/2-102-i/2*205,546,190);
                if (map.Thumbnail) Graphic(row,"Map",map.Thumbnail,-154,0,207,155);
                Txt(row,map.DisplayName,100,43,308,66,39);
                Txt(row,$"{map.MinimumPlayers} - {map.MaximumPlayers} players",100,-8,288,49,29,Ice);
                Txt(row,Server.CurrentAssignment?.MapId==map.MapId ? "Selected" : _maps.Ranked.Contains(map) ? "Ranked   •   Solo / Duo" : "Casual",100,-60,300,45,25,Gold);
            }
        }
    }
}
