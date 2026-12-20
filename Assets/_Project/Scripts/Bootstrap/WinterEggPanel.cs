using System;
using System.Collections.Generic;
using PawArena.Core.Economy;
using PawArena.Core.Eggs;
using PawArena.Core.Inventory;
using PawArena.Core.Services;
using PawArena.Core.Time;
using PawArena.Gameplay.Inventory;
using PawArena.UI.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PawArena.Bootstrap
{
    /// <summary>Non-modal egg preview. Walking out always dismisses pending purchases.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class WinterEggPanel : MonoBehaviour
    {
        [Serializable]
        public struct Art
        {
            public TMP_FontAsset Font;
            public Material Face;
            public Sprite Panel, Blue, Gold, Green, Coins, Prime;
            public Sprite[] Cards;
        }

        private static readonly char[] Keys = { 'E','R','T' };
        private static readonly string[] Options = {
            EggHatchOptionIds.CoinsSingle, EggHatchOptionIds.PremiumTriple, EggHatchOptionIds.PremiumTen
        };
        private readonly List<Button> _actions = new();
        private Art _art;
        private WinterKiosk _kiosk;
        private IEggCatalog _catalog;
        private ItemCatalog _items;
        private IEggHatchService _hatch;
        private IWalletService _wallet;
        private IClock _clock;
        private RectTransform _root;
        private Canvas _canvas;
        private Camera _camera;
        private GraphicRaycaster _raycaster;
        private Transform _body, _dialog;
        private TMP_Text _deadline;
        private EggDescriptor _egg;
        private EggTierDescriptor _tier;
        private EggHatchOptionDescriptor _pending;
        private float _nextRefresh;
        private bool _ready;

        public void Initialize(WinterKiosk kiosk, Art art)
        {
            _kiosk = kiosk;
            _art = art;
            _root = (RectTransform)transform;
            _canvas = GetComponent<Canvas>();
            _raycaster = GetComponent<GraphicRaycaster>();
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.worldCamera = _camera = Camera.main;
            _root.sizeDelta = new Vector2(1360, 640);
            LateUpdate();
            _catalog = ServiceRegistry.GetRequired<IEggCatalog>();
            _items = ServiceRegistry.GetRequired<IItemCatalog>() as ItemCatalog;
            _hatch = ServiceRegistry.GetRequired<IEggHatchService>();
            _wallet = ServiceRegistry.GetRequired<IWalletService>();
            _clock = ServiceRegistry.GetRequired<IClock>();
            _ready = true;
        }

        private void OnEnable()
        {
            if (_ready) ShowEgg();
        }

        private void OnDisable()
        {
            _pending = null;
            if (_dialog) _dialog.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_deadline && Time.unscaledTime >= _nextRefresh) UpdateDeadline();
        }

        private void UpdateDeadline()
        {
            _nextRefresh = Time.unscaledTime + 1;
            var now = _clock.UtcNow;
            var left = _egg.EndsAtUtc.GetValueOrDefault()-now;
            bool open = _egg.IsAvailable(now);
            _deadline.text = !open ? "Unavailable" : left.TotalDays >= 1
                ? $"Ends in  <color=#FF7769>{left.Days}d {left.Hours}h</color>"
                : $"Ends in  <color=#FF7769>{left.Hours}h {left.Minutes}m</color>";
            foreach (var button in _actions) button.interactable = open;
        }

        private static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
        {
            var rect = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.sizeDelta = new Vector2(w,h);
            rect.anchoredPosition = new Vector2(x,y);
            return rect;
        }

        private static Image ArtAt(Transform parent,Sprite sprite,float x,float y,float w,float h,bool sliced=false)
        {
            var image = Rect(parent,sprite ? sprite.name : "Backdrop",x,y,w,h).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 2;
            return image;
        }

        private TMP_Text TextAt(Transform parent,string text,float x,float y,float w,float h,float size)
        {
            var label = Rect(parent,"Label",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = _art.Font;
            label.fontSharedMaterial = _art.Face;
            label.extraPadding = true;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = label.fontSize = size;
            label.text = text;
            return label;
        }

        private Button ActionAt(Transform parent,string name,Sprite sprite,float x,float y,float w,float h,UnityAction action)
        {
            var image = ArtAt(parent,sprite,x,y,w,h,true);
            image.name = name;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(action);
            return button;
        }

        private void ShowEgg()
        {
            if (_body)
            {
                _body.gameObject.SetActive(false);
                Destroy(_body.gameObject);
            }
            _actions.Clear();
            _deadline = null;
            _tier = null;
            _pending = null;
            _dialog = null;
            _body = Rect(_root,"Egg offers",0,0,1300,520);
            if (!_catalog.TryGet(_kiosk.EggId,out _egg) || !_items)
            {
                TextAt(_body,"Egg unavailable",0,0,850,65,48);
                return;
            }
            _tier = _egg.Tiers[0];
            const float center = -163;
            var panel = ArtAt(_body,_art.Panel,center,0,974,466,true);
            panel.raycastTarget = true;
            panel.color = new Color(.85f,.88f,1f);
            TextAt(_body,_egg.DisplayName,center,276,939,77,61);
            var clock = ArtAt(panel.transform,_art.Blue,-253,169,406,77,true);
            clock.color = new Color(.37f,.43f,.58f);
            _deadline = TextAt(clock.transform,"",0,0,364,57,32);
            var odds = ActionAt(panel.transform,"Egg odds",_art.Blue,70,169,203,77,ShowOdds);
            TextAt(odds.transform,"Odds",0,0,173,61,34);
            var next = ActionAt(panel.transform,"View Next",_art.Blue,-332,89,251,71,Next);
            TextAt(next.transform,"View Next",0,0,221,59,30);
            if (_tier.TryGetHatchOption(Options[0],out var single))
            {
                var price = ArtAt(panel.transform,_art.Gold,326,169,260,77,true);
                ArtAt(price.transform,_art.Coins,-79,0,54,54);
                TextAt(price.transform,single.Price.ToString("N0"),31,0,160,60,36);
            }
            int count = _tier.RarityPools.Count;
            float step = 922f / count;
            for (int i=0;i<count;i++)
            {
                var pool = _tier.RarityPools[i];
                var x = (i-(count-1)*.5f)*step;
                float height = Mathf.Lerp(182,289,i/(float)Math.Max(1,count-1));
                Reward(panel.transform,pool.ItemIds[0],x,-191+height/2,step-16,height,
                    pool.ItemIds.Count>1 ? pool.ItemIds.Count+" Skins" : null,
                    (pool.ChanceBasisPoints/100f).ToString("0.##")+"%", pool);
            }
            for(int i=0;i<Keys.Length;i++)
            {
                if (!_tier.TryGetHatchOption(Options[i],out var option)) continue;
                bool premium = option.Currency==CurrencyType.Premium;
                var b = ActionAt(_body,"Hatch "+option.Quantity,premium?_art.Green:_art.Gold,
                    485,149-i*154,301,108,()=>Confirm(option));
                _actions.Add(b);
                TextAt(b.transform,b.name,-7,20,226,46,33);
                ArtAt(b.transform,premium?_art.Prime:_art.Coins,-52,-22,40,40);
                TextAt(b.transform,option.Price.ToString("N0"),16,-22,91,45,30);
                var key = ArtAt(b.transform,_art.Blue,134,0,57,57,true);
                key.color = new Color(.48f,.64f,.76f);
                TextAt(key.transform,Keys[i].ToString(),0,0,46,46,32);
            }
            if (_tier.TryGetHatchOption(Options[1],out var triple) &&
                _tier.TryGetHatchOption(Options[2],out var ten) && ten.Currency==triple.Currency &&
                ten.Price*triple.Quantity < triple.Price*ten.Quantity)
                TextAt(_body,"Best value",485,-82,226,36,24).color = new Color32(255,230,91,255);
            UpdateDeadline();
        }

        // A physical billboard. Project the plane along the camera ray to keep
        // the player and the shell from cutting through text at close range.
        private void LateUpdate()
        {
            if (!_camera || !_kiosk) return;
            Transform eye = _camera.transform;
            Vector3 anchor = _kiosk.transform.TransformPoint(new Vector3(0, 1.28f, -.65f));
            Vector3 toEgg = anchor - eye.position;
            float depth = Vector3.Dot(eye.forward, toEgg);
            bool visible = depth > _camera.nearClipPlane + .15f;
            if (_canvas.enabled != visible)
            {
                _canvas.enabled = visible;
                _raycaster.enabled = visible;
            }
            if (!visible) return;

            float fraction = Mathf.Clamp((_camera.nearClipPlane + .7f) / depth, .16f, 1);
            float frustum = 2 * depth * Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad * .5f);
            float scale = Mathf.Min(.0056f, frustum * Mathf.Min(.00091f, _camera.aspect * .00056f));
            _root.SetPositionAndRotation(eye.position + fraction * toEgg, eye.rotation);
            _root.localScale = Vector3.one * (scale * fraction);
        }

        private void Reward(Transform parent,string id,float x,float y,float w,float h,string label,string badge, EggRarityPoolDescriptor pool = null)
        {
            if (!_items.TryGetDefinition(id,out var item)) return;
            var card = ArtAt(parent,_art.Cards[(int)item.Rarity],x,y,w,h,true);
            card.pixelsPerUnitMultiplier = 8;
            float size = Mathf.Min(w*1.02f,h-(badge==null ? 14 : 43));
            var icon = ArtAt(card.transform,item.Icon,0,badge==null ? 11 : -3,size,size);
            icon.preserveAspect = true;
            if (pool != null)
            {
                var variants = new Sprite[pool.ItemIds.Count];
                for (int i = 0; i < variants.Length; i++)
                {
                    variants[i] = _items.TryGetDefinition(pool.ItemIds[i], out var variant) ? variant.Icon : item.Icon;
                }
                EggPreviewMotion.Attach(icon, variants, (int)item.Rarity * 1.5f);
            }
            TextAt(card.transform,label ?? item.DisplayName,0,19-h*.5f,w-6,41,27);
            if (badge!=null)
            {
                TextAt(card.transform,badge,w*.5f-58,h*.5f-28,89,39,29).alignment = TextAlignmentOptions.MidlineRight;
                if (pool != null && pool.ItemIds.Count > 1)
                {
                    var help = ActionAt(card.transform,"Group details",_art.Blue,0,h*.5f+29,46,46,()=>ShowGroup(pool));
                    TextAt(help.transform,"?",0,0,42,42,32);
                }
            }
        }

        private void ShowGroup(EggRarityPoolDescriptor pool)
        {
            if (_dialog) return;
            Dialog(pool.Rarity + " skins");
            float pitch = Mathf.Min(245, 970f / pool.ItemIds.Count);
            for (int i = 0; i < pool.ItemIds.Count; i++)
                Reward(_dialog, pool.ItemIds[i], (i - (pool.ItemIds.Count-1)*.5f) * pitch, 5, pitch-16, 224, null, null);
        }

        private void Next()
        {
            if (_dialog) return;
            _kiosk.NextEgg();
            ShowEgg();
        }

        public void Shortcut(char key)
        {
            if (!isActiveAndEnabled || !_canvas.enabled || _dialog || _tier==null) return;
            int i = Array.IndexOf(Keys,key);
            if(i>=0 && _tier.TryGetHatchOption(Options[i],out var option)) Confirm(option);
        }

        private void CloseDialog()
        {
            _pending = null;
            if (!_dialog) return;
            _dialog.gameObject.SetActive(false);
            Destroy(_dialog.gameObject);
            _dialog = null;
        }

        private void Dialog(string title,bool purchase=false)
        {
            CloseDialog();
            var block = ArtAt(_body,null,0,0,1360,524);
            block.raycastTarget = true;
            block.color = new Color(.01f,.025f,.09f,.85f);
            _dialog = block.transform;
            var panel = ArtAt(_dialog,_art.Panel,0,0,1090,475,true);
            TextAt(panel.transform,title,0,169,1000,66,44);
            var back = ActionAt(panel.transform,"Return to egg",_art.Blue,purchase ? -175 : 0,-169,279,77,CloseDialog);
            TextAt(back.transform,purchase ? "Cancel" : "Back",0,0,237,64,33);
        }

        private void ShowOdds()
        {
            if (_dialog) return;
            var shade = ArtAt(_body,null,0,20,1380,628);
            shade.raycastTarget = true;
            shade.color = new Color(.02f,.04f,.12f,.94f);
            _dialog = shade.transform;
            EggOddsPanel.Build(shade.rectTransform,_egg,_tier,_items,CloseDialog,true);
        }

        private void Confirm(EggHatchOptionDescriptor option)
        {
            if (_dialog || !_egg.IsAvailable(_clock.UtcNow)) return;
            Dialog("Hatch "+option.Quantity+"   •   "+_egg.DisplayName,true);
            _pending=option;
            string unit = option.Currency==CurrencyType.Premium ? "Prime" : "Coins";
            TextAt(_dialog,$"Spend {option.Price:N0} {unit}?",0,52,968,99,57);
            TextAt(_dialog,$"Balance   {_wallet.GetBalance(option.Currency):N0} {unit}",0,-40,940,63,33);
            var buy=ActionAt(_dialog,"Confirm hatch",_art.Green,175,-169,279,77,Hatch);
            TextAt(buy.transform,"Confirm",0,0,237,64,33);
        }

        private void Hatch()
        {
            if (_pending==null || !isActiveAndEnabled || _egg.EggId!=_kiosk.EggId) return;
            var request=new EggHatchRequest(Guid.NewGuid().ToString("N"),_egg.EggId,_tier.TierId,_pending.OptionId);
            _pending=null;
            var result=_hatch.TryHatch(request);
            if (!result.IsSuccess)
            {
                Dialog("Hatch unavailable");
                TextAt(_dialog,result.Status==EggHatchStatus.InsufficientFunds ?
                    "Insufficient balance" : "This egg is unavailable.",0,0,936,86,42);
                return;
            }
            Dialog(result.TotalRefundCoins>0 ? $"Duplicate refund   +{result.TotalRefundCoins:N0} Coins" : "New skins!");
            int count=result.Rewards.Count;
            float step = Mathf.Min(200,1020f/count);
            for(int i=0;i<count;i++)
                Reward(_dialog,result.Rewards[i].ItemId,step*(i-(count-1)*.5f),0,step-8,Mathf.Min(211,step+34),null,null);
        }
    }
}
