using PawArena.Core.Inventory;
using PawArena.Core.Services;
using PawArena.LiveEvents;
using PawArena.UI.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using static PawArena.UI.PlazaStyle;

namespace PawArena.UI.Shop
{
    /// <summary>Shared showcase for the live preview offers and the catalog's Voltage pack.</summary>
    public sealed class SeasonalBundleCard : MonoBehaviour
    {
        private ILiveEventService _live;
        private LiveEventBundleDefinition _offer;
        private readonly TMP_Text[] _units = new TMP_Text[4];
        private TMP_Text _price;
        private Button _buy, _gift;
        private RectTransform _design;
        private RectTransform _root;
        private RectTransform _hero;
        private readonly Transform[] _glints = new Transform[3];
        private Button _preview;
        private bool _beats;

        public static SeasonalBundleCard Create(Transform parent, ILiveEventService service,
            LiveEventBundleDefinition offer, SeasonHud hud, UnityAction gift)
        {
            var card = NewCard(parent, offer.BundleId);
            card._live = service;
            card._offer = offer;
            card._beats = offer.BundleId == "noel-equalizer";
            card.Build(hud, gift);
            card.Tick();
            return card;
        }

        private static SeasonalBundleCard NewCard(Transform parent, string id)
        {
            var root = Rect(parent, "Bundle_" + id, 0,0,1080,240);
            var layout = root.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = layout.minHeight = 240;
            layout.flexibleWidth = 1;
            var card = root.gameObject.AddComponent<SeasonalBundleCard>();
            card._root = root;
            return card;
        }

        public static SeasonalBundleCard CreateVoltage(Transform parent, ShopCatalog.BundleOffer pack,
            System.Action<ShopPurchaseRequest> request)
        {
            var card = NewCard(parent, pack.Id);
            card.Build(null, () => request(new ShopPurchaseRequest(ShopPurchaseKind.Bundle,
                pack.Id, 1, pack.Currency, pack.Price, true)), pack,
                () => request(new ShopPurchaseRequest(ShopPurchaseKind.Bundle,
                    pack.Id, 1, pack.Currency, pack.Price, false)));
            return card;
        }

        private void Build(SeasonHud hud, UnityAction gift, ShopCatalog.BundleOffer pack = null, UnityAction purchase = null)
        {
            bool voltage = pack != null;
            string id = voltage ? pack.Id : _offer.BundleId;
            _design = Rect(_root,"Bundle showcase",0,0,1080,240);
            OnRectTransformDimensionsChange();
            Color accent = voltage ? new Color32(255,216,60,255) : _beats ? new Color32(255,86,205,255) : new Color32(98,251,241,255);
            var edge = Graphic(_design,"Outline",null,0,0,1090,250);
            Skin(edge,"Frame");
            edge.color = new Color32(6,14,37,255);
            var outer = Graphic(_design,"Frame",null,0,0,1080,240);
            Skin(outer,"Frame");
            outer.color = accent;
            var clip = Graphic(_design,"Window",Art("Frame"),0,0,1065,225);
            clip.type = Image.Type.Sliced;
            clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var scene = Rect(clip.transform,"Scene",0,0,1065,225).gameObject.AddComponent<RawImage>();
            scene.texture = Resources.Load<Texture2D>(voltage ? "Plaza/Voltage" : "Plaza/WinterStages");
            if (!voltage) scene.uvRect = new Rect(0,_beats ? .004f : .508f,1,.488f);
            scene.raycastTarget = false;
            scene.color = id == "noel-yeti" ? new Color(.77f,.49f,1) : new Color(.66f,.68f,.84f);
            Graphic(clip.transform,"Shade",Art("Shade"),0,0,1065,225).preserveAspect = false;
            var halo = Graphic(clip.transform,"Spotlight",Art("Glow"),-342,28,314,314);
            halo.color = new Color(accent.r,accent.g,accent.b,.68f);
            var dais = Graphic(clip.transform,"Reflected light",Art("Glow"),-342,-49,177,23);
            dais.preserveAspect = false;
            dais.color = accent;
            Text(_design,voltage ? pack.Title : _offer.Title,-23,74,369,60,41);
            if (voltage)
            {
                var discount = Graphic(_design,"Savings",null,316,64,229,67);
                Skin(discount,"Gold",2);
                Text(discount.transform, pack.DiscountPercent + "% OFF",0,0,202,60,41);
                Text(_design,pack.Subtitle,317,8,384,38,24);
            }
            else
            {
                Text(_design,"Ends in",313,95,225,40,30).color = new Color32(255,119,119,255);
                string[] labels = { "Days","Hrs","Mins","Secs" };
                for(int i = 0; i < labels.Length; i++)
                {
                    float x = 199 + i * 77;
                    var box = Graphic(_design,"Time",Art("Tile"),x,50,70,55);
                    box.preserveAspect = false;
                    _units[i] = Text(box.transform,"00",0,0,62,54,39);
                    Text(_design,labels[i],x,9,74,32,24);
                }
            }
            _buy = Action(_design,"View "+id,"Green",275,-59,295,76,purchase ?? (()=>hud.ShowBundle(id)));
            Graphic(_buy.transform,"Prime",Art("Prime"),-76,0,52,52);
            _price = Text(_buy.transform,"",23,0,155,62,48);
            _gift = Action(_design,"Gift "+id,"Pink",469,-59,76,76,gift);
            Graphic(_gift.transform,"Gift mark",Art("Gift"),0,0,46,46);
            if (voltage) _price.text = pack.Price.ToString("N0");
            ServiceRegistry.TryGet<IItemCatalog>(out var catalog);
            float[] centers = { -317, -463, -162 };
            for(int i = 0; i < centers.Length && i < (voltage ? pack.Rewards.Count : _offer.Grants.Count); i++)
            {
                if (voltage)
                {
                    var reward = pack.Rewards[i];
                    var ink = reward.Rarity == ItemRarity.Rare ? RareInk : new Color32(255,218,67,255);
                    AddReward(centers[i],i==0,reward.Icon,reward.Title,reward.Subtitle.ToUpperInvariant(),ink,null);
                    continue;
                }
                var grant = _offer.Grants[i];
                bool coins = string.IsNullOrEmpty(grant.ItemId);
                bool hero = i == 0;
                float x = centers[i];
                string label = grant.Amount.ToString("N0");
                string type = "COINS";
                var color = new Color32(255,213,54,255);
                if (!coins && catalog != null && catalog.TryGet(grant.ItemId,out var item))
                {
                    label = item.DisplayName;
                    type = item.Rarity.ToString().ToUpperInvariant()+" "+item.Category.ToString().ToUpperInvariant();
                    color = item.Rarity switch
                    {
                        ItemRarity.Mythic => new Color32(255,92,150,255),
                        ItemRarity.Legendary => new Color32(255,207,68,255),
                        ItemRarity.Epic => new Color32(220,147,255,255),
                        _ => new Color32(95,231,255,255)
                    };
                }
                var icon = hero ? _offer.Banner
                    : coins ? Art("Coins") : Art(id=="noel-yeti"?"Glacier":_beats?"Subwoofer":"FrostBarrel");
                AddReward(x,hero,icon,label,type,color,()=>hud.ShowBundle(id));
            }
            foreach(float x in new[]{-397f,-237f}) Text(_design,"+",x,-12,40,53,39);
            var star = Art("Star");
            _glints[0] = Graphic(_design,"Glint",star,-414,65,26,30).transform;
            _glints[1] = Graphic(_design,"Glint",star,-276,-33,22,26).transform;
            _glints[2] = Graphic(_design,"Glint",star,-37,35,20,21).transform;
        }

        private void AddReward(float x, bool hero, Sprite icon, string label, string type,
            Color32 color, UnityAction preview)
        {
            float size = hero ? 168 : 91;
            if (!hero)
            {
                var light = Graphic(_design,"Item light",Art("Glow"),x,1,121,121);
                light.color = new Color(color.r/255f,color.g/255f,color.b/255f,.45f);
            }
            var image = Graphic(_design,"Item "+label,icon,x,hero ? 22 : 1,size,size);
            if (hero)
            {
                _hero = image.rectTransform;
                if (preview != null)
                {
                    var target = _preview = image.gameObject.AddComponent<Button>();
                    target.targetGraphic = image;
                    image.raycastTarget = true;
                    target.onClick.AddListener(preview);
                }
            }
            Text(_design,label,x,-71,hero ? 137 : 119,35,hero ? 30 : 23);
            Text(_design,type,x,-98,117,25,20).color = color;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_design) _design.localScale = Vector3.one * Mathf.Min(_root.rect.width / 1080f, _root.rect.height / 240f);
        }

        private void Update()
        {
            if (!_hero) return;
            float t = Time.unscaledTime * (_beats ? 3.4f : 2f);
            _hero.anchoredPosition = new Vector2(_offer == null ? -342 : -317,22 + Mathf.Sin(t)*4);
            for (int i=0; i<_glints.Length; i++)
            {
                float pulse = Mathf.Max(0, Mathf.Sin(t * 1.26f + i * 2.1f));
                _glints[i].localScale = Vector3.one * (pulse * pulse);
            }
            _hero.localRotation = Quaternion.Euler(0,0,Mathf.Sin(t+.4f)*2.4f);
        }

        public void Tick()
        {
            if (_live == null) return;
            var time = _live.GetAvailabilityTimeRemaining(_offer.EndHourOffset);
            _units[0].text = time.Days.ToString("00");
            _units[1].text = time.Hours.ToString("00");
            _units[2].text = time.Minutes.ToString("00");
            _units[3].text = time.Seconds.ToString("00");
            bool active = _live.IsAvailable(_offer.StartHourOffset,_offer.EndHourOffset);
            _preview.interactable = _buy.interactable = active;
            _gift.interactable = active;
            _price.text = !active ? "Ended" : _live.IsBundlePurchased(_offer.BundleId) ? "Owned" : _offer.SalePrice.ToString("N0");
        }
    }
}
