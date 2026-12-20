using PawArena.Core.Inventory;
using PawArena.Core.Services;
using PawArena.Gameplay.Inventory;
using PawArena.LiveEvents;
using PawArena.UI.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PawArena.UI.PlazaStyle;
using PawArena.UI;

namespace PawArena.Bootstrap
{
    public sealed partial class NoelShowcase : MonoBehaviour
    {
        [SerializeField] private GameObject _model;
        [SerializeField] private CatSkinDefinition _skin, _frost, _beats;
        [SerializeField] private Material _coat, _frostCoat, _beatsCoat, _gingerCoat;
        internal GameObject VisualModel => _model;
        private static readonly string[] Props = { "FrostBarrel", "Glacier", "Subwoofer" };
        private EventScreenView _event;
        private ILiveEventService _live;
        private LiveEventBundleDefinition _offer;
        private RectTransform _root;
        private TMP_Text _title, _price, _discount, _furName, _skillName, _feature, _otherTime;
        private TMP_Text _nextTitle, _nextPrice, _confirmPrice, _coins;
        private readonly TMP_Text[] _digits = new TMP_Text[4];
        private Image[] _dots = System.Array.Empty<Image>();
        private RectTransform _carousel, _banner;
        private LiveEventBundleDefinition _browsed;
        private float _slide;
        private Image _prime, _fur, _skill, _next, _skillCard, _nextSkill;
        private RawImage _nextBackdrop;
        private Button _buy;
        private GameObject _confirm;
        private float _tick;
        private int Theme => _offer.BundleId switch { "noel-yeti" => 1, "noel-equalizer" => 2, _ => 0 };
        private Color Accent => Theme == 0 ? new Color32(83,246,255,255) :
            Theme == 1 ? new Color32(186,161,255,255) : new Color32(255,100,201,255);

        private void OnEnable()
        {
            if (!_model) return;
            if (!_root)
            {
                _event = GetComponentInParent<EventScreenView>();
                _root = Rect(transform,"Noel collection",0,0,1920,1080);
                var curtain = Graphic(_root,"Curtain",null,0,0,8000,8000);
                curtain.color = new Color32(3,8,26,255);
                curtain.raycastTarget = true;
                BuildStage();
                Controls();
            }
            _root.SetAsLastSibling();
            _offer = null;
            _confirm.SetActive(false);
            _target = RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32);
            _actors.texture = _lens.targetTexture = _target;
            _stage.SetActive(true);
        }

        private void Update()
        {
            if (!_root || (_live == null && !ServiceRegistry.TryGet(out _live))) return;
            if (_event.ActiveBundle == null) return;
            if (_offer != _event.ActiveBundle) Bind(_event.ActiveBundle);
            if (_browsed != _event.GetFeaturedBundle() || _dots.Length != _event.OtherBundleCount)
                ShowAlternative();
            if (_slide != 0)
            {
                _slide = Mathf.MoveTowards(_slide,0,Time.unscaledDeltaTime*6);
                _banner.anchoredPosition = new Vector2(45*_slide*Mathf.Abs(_slide),0);
            }
            if (Time.unscaledTime>=_tick)
            {
                _tick = Time.unscaledTime+.25f;
                var span = _live.GetAvailabilityTimeRemaining(_offer.EndHourOffset);
                _digits[0].text = span.Days.ToString("00");
                _digits[1].text = span.Hours.ToString("00");
                _digits[2].text = span.Minutes.ToString("00");
                _digits[3].text = span.Seconds.ToString("00");
                if (_browsed != null && _event.OtherBundleCount > 0)
                {
                    var left = _live.GetAvailabilityTimeRemaining(_browsed.EndHourOffset);
                    _otherTime.text = $"{left.Days:00}d  {left.Hours:00}h  {left.Minutes:00}m";
                }
                bool sold = _live.IsBundlePurchased(_offer.BundleId);
                bool open = _live.IsAvailable(_offer.StartHourOffset,_offer.EndHourOffset);
                _buy.interactable = !sold && open;
                _price.rectTransform.anchoredPosition = new Vector2(_buy.interactable?25:0,0);
                _prime.enabled = _buy.interactable;
                _price.text = sold ? "Owned" : !open ? "Ended" : _offer.SalePrice.ToString("N0");
                _discount.transform.parent.gameObject.SetActive(_buy.interactable && _offer.OriginalPrice>_offer.SalePrice);
            }
            Perform();
        }

        private void Bind(LiveEventBundleDefinition offer)
        {
            _offer = offer;
            _tick = 0;
            _confirm.SetActive(false);
            _title.text = offer.Title;
            _fur.sprite = offer.Banner;
            _furName.text = offer.Title.Replace(" Bundle","");
            _coins.text = offer.Grants[2].Amount.ToString("N0")+" Coins";
            var id = offer.Grants[1].ItemId;
            _skill.sprite = Art(Props[Theme]);
            if (ServiceRegistry.TryGet<IItemCatalog>(out var catalog) && catalog.TryGet(id,out var ability))
            {
                _skillName.text = ability.DisplayName;
                _skillCard.sprite = Art("Card"+RaritySkin(ability.Rarity));
            }
            _discount.text = offer.OriginalPrice==0 ? "" : Mathf.RoundToInt(100f*(1f-(float)offer.SalePrice/offer.OriginalPrice))+"% off";
            _confirmPrice.text = $"Buy {offer.Title} for {offer.SalePrice:N0} Prime?";
            ChangeLook();
            _slide = 0;
            _banner.anchoredPosition = Vector2.zero;
            ShowAlternative();
        }

        private void ShowAlternative()
        {
            var next = _browsed = _event.GetFeaturedBundle();
            int count = _event.OtherBundleCount;
            _carousel.gameObject.SetActive(count > 0 && next != null);
            if (_dots.Length != count)
            {
                foreach (var dot in _dots) Destroy(dot.gameObject);
                _dots = new Image[count];
                for(int i=0;i<count;i++)
                    _dots[i]=Graphic(_carousel,"Page",_snowOrb,(i-(count-1)*.5f)*19,-115,12,12);
            }
            if (count == 0 || next == null) return;
            _tick = 0;
            _nextTitle.text = next.Title;
            _nextPrice.text = next.SalePrice.ToString("N0");
            _next.sprite = next.Banner;
            _nextSkill.sprite = Art(Props[next.BundleId=="noel-yeti"?1:next.BundleId=="noel-equalizer"?2:0]);
            _nextBackdrop.uvRect = new Rect(0,next.BundleId=="noel-equalizer"?.005f:.507f,1,.485f);
            _nextBackdrop.color = next.BundleId=="noel-yeti"?new Color(.56f,.39f,.88f):new Color(.51f,.66f,.8f);
            for(int i=0;i<_dots.Length;i++)
                _dots[i].color = i == _event.OtherBundleIndex ? Color.white : new Color(.74f,.83f,1,.46f);
        }

        private void Browse(int direction)
        {
            if (_event.OtherBundleCount < 2) return;
            _event.MoveFeaturedBundle(direction);
            ShowAlternative();
            _slide = direction;
        }

        private void ViewAlternative()
        {
            if (_browsed != null && _browsed == _event.GetFeaturedBundle())
                _event.SelectBundle(_browsed.BundleId);
        }

        private static Image Panel(Transform parent,string name,string skin,float x,float y,float w,float h)
        {
            var panel = Graphic(parent,name,null,x,y,w,h);
            panel.preserveAspect = false;
            Skin(panel,skin,Mathf.Max(1,150f/h));
            return panel;
        }

        private void Controls()
        {
            PlazaStyle.Close(_root,864,438,67,_event.CloseCollection);
            Text(_root,"Ends in",405,429,340,55,38).color=new Color32(255,93,113,255);
            var labels = new[]{"Days","Hrs","Mins","Sec"};
            for(int i=0;i<4;i++)
            {
                float x=405+(i-1.5f)*118;
                Panel(_root,"Timer","Navy",x,354,104,87);
                _digits[i]=Text(_root,"00",x,354,94,80,61);
                Text(_root,labels[i],x,284,110,45,31);
            }
            Text(_root,"Now Showing",-65,267,353,42,26);
            _feature=Text(_root,"",-65,216,472,61,48);
            Text(_root,"Ability",-65,169,359,41,26);
            var left = Rect(_root,"Collection",-664,0,512,580);
            _title=Text(left,"",0,198,474,70,45);
            _buy=Action(left,"Offer price","Green",-58,126,265,73,()=>_confirm.SetActive(true));
            _prime=Graphic(_buy.transform,"Prime",Art("Prime"),-61,0,44,44);
            _price=Text(_buy.transform,"",25,0,143,69,47);
            var sale = Panel(left,"Savings","Red",124,127,125,45);
            sale.transform.localRotation=Quaternion.Euler(0,0,9);
            _discount=Text(sale.transform,"",0,0,119,41,24);

            var skin=Panel(left,"Fur card","CardMythic",-114,17,106,113);
            _fur=Graphic(skin.transform,"Fur",null,0,15,103,103);
            _furName=Text(skin.transform,"",0,-38,102,31,21);
            _skillCard=Panel(left,"Ability card","CardLegendary",0,17,106,113);
            _skill=Graphic(_skillCard.transform,"Ability",null,0,14,86,86);
            _skillName=Text(_skillCard.transform,"",0,-38,102,31,20);
            var coins=Panel(left,"Paw coins","CardRare",114,17,106,113);
            Graphic(coins.transform,"Reward",Art("Coins"),0,13,81,81);
            skin.type=_skillCard.type=coins.type=Image.Type.Simple;
            _coins=Text(coins.transform,"",0,-38,102,31,20);

            _carousel=Rect(left,"Other bundles",0,-162,473,194);
            var banner=Action(_carousel,"View next","Panel",0,0,460,194,ViewAlternative);
            _banner=(RectTransform)banner.transform;
            var mask=Panel(_banner,"Next","Frame",0,0,452,186);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            _nextBackdrop=Rect(mask.transform,"Stage",0,0,452,186).gameObject.AddComponent<RawImage>();
            _nextBackdrop.texture=Resources.Load<Texture2D>("Plaza/WinterStages");
            _nextBackdrop.raycastTarget=false;
            Panel(mask.transform,"Tint","Frame",0,0,460,194).color=new Color(.02f,.055f,.16f,.39f);
            _nextTitle=Text(_banner,"",0,65,401,45,26);
            _next=Graphic(_banner,"Next fur",null,-103,-18,119,119);
            _nextSkill=Graphic(_banner,"Skill",null,-180,-17,61,61);
            Graphic(_banner,"Coins",Art("Coins"),-17,-24,69,69);
            Text(_banner,"Ends in",118,23,151,29,20).color=new Color32(255,116,128,255);
            _otherTime=Text(_banner,"",118,-3,184,28,19);
            Panel(_banner,"Price","Green",118,-36,161,39);
            Graphic(_banner,"Prime",Art("Prime"),85,-36,27,27);
            _nextPrice=Text(_banner,"",139,-36,79,38,28);
            Panel(_banner,"View","Blue",118,-72,161,27);
            Text(_banner,"View",118,-72,153,27,19);
            for(int side=-1;side<=1;side+=2)
            {
                int dir=side;
                var arrow=Action(_carousel,side<0?"Previous bundle":"Next bundle","Blue",side*237,0,69,69,()=>Browse(dir));
                arrow.image.sprite=_snowOrb;
                arrow.image.type=Image.Type.Simple;
                arrow.image.color=new Color32(64,141,255,255);
                var rim=arrow.gameObject.AddComponent<Outline>();
                rim.effectDistance=new Vector2(2,-2);
                rim.effectColor=new Color32(4,15,42,255);
                Text(arrow.transform,side<0?"<":">",-side*2,1,60,58,49);
            }
            var dim=Graphic(_root,"Confirm purchase",null,0,0,4000,4000);
            dim.color=new Color(0,.01f,.04f,.74f);
            dim.raycastTarget=true;
            _confirm=dim.gameObject;
            var dialog=Panel(dim.transform,"Order","Panel",0,0,800,313);
            _confirmPrice=Text(dialog.transform,"",0,58,693,133,44);
            _confirmPrice.textWrappingMode=TextWrappingModes.Normal;
            Text(Action(dialog.transform,"Cancel order","Red",-166,-73,268,86,()=>_confirm.SetActive(false)).transform,"Cancel",0,0,255,77,38);
            Text(Action(dialog.transform,"Confirm order","Green",166,-73,268,86,()=>
            {
                _confirm.SetActive(false);
                if (_offer.BundleId==_event.SelectedBundleId && _buy.interactable) _event.BuyCollection();
                _tick=0;
            }).transform,"Buy",0,0,255,77,38);
            foreach(var label in _root.GetComponentsInChildren<TMP_Text>(true))
                label.fontStyle=FontStyles.Bold;
        }
    }
}
