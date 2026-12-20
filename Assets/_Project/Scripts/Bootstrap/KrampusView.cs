using System;
using PawArena.Core.Economy;
using PawArena.Core.Eggs;
using PawArena.Core.Profiles;
using PawArena.Core.Services;
using PawArena.Gameplay.Inventory;
using PawArena.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PawArena.UI.PlazaStyle;

namespace PawArena.Bootstrap
{
    public sealed class KrampusView : MonoBehaviour
    {
        private static readonly Color Gold=new Color32(255,222,91,255), Coral=new Color32(255,92,108,255);
        private static readonly Vector2[] Locations={
            new(-660,14),new(-442,-141),new(-462,181),new(462,181),new(442,-141),new(684,28)
        };
        private static readonly string[] Frames={"Ice","Rare","Epic","Rare","Legendary","Legendary"};
        private static readonly string[] Prizes={"Coins","Coins","MidnightEgg","Coins","MidnightEgg","Basket"};
        private static readonly int[] Route={0,2,3,5,4,1};
        private ProfileService _profile;
        private KrampusEvent _event;
        private KrampusProgress State => _event.State;
        private TMP_Text _font,_clock,_ticket,_prime,_message,_speed,_pity;
        private RectTransform _root,_content,_modal,_focus,_switch,_backdrop;
        private Button _fastSwitch;
        private RectTransform _fastKnob;
        private Image _veil;
        private GameObject _model;
        private Material _black;
        private CatSkinDefinition _outfit;
        private Sprite _coin;
        private UIManager _ui;
        private readonly RectTransform[] _prizes=new RectTransform[6],_cards=new RectTransform[2],_snow=new RectTransform[68];
        private readonly GameObject[] _dim=new GameObject[2];
        private readonly Image[] _bars=new Image[10],_dots=new Image[10],_glints=new Image[18];
        private Image _target,_flare;
        private RawImage _comet;
        private KrampusTheatre _furPreview;
        private readonly Image[] _trail=new Image[14];
        private float _rollAt=-100, _duration=1, _pickAt=-100, _tick, _opened;
        private int _won=-1;
        private bool _spinning;
        private IEggCatalog _eggs;

        public void Setup(UIManager ui,ProfileService profile,ItemCatalog catalog,TMP_Text font,Sprite coin)
        {
            _ui=ui;
            _profile=profile;
            _event=profile.Krampus;
            _font=font;
            _coin=coin;
            _eggs=ServiceRegistry.GetRequired<IEggCatalog>();
            _model=ui.GetComponentInChildren<NoelShowcase>(true).VisualModel;
            foreach(var actor in FindObjectsByType<WinterPerformer>(FindObjectsInactive.Include))
            {
                if (actor.name!="Black mannequin") continue;
                _black=actor.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial;
                break;
            }
            catalog.TryGetDefinition(KrampusEvent.Fur,out var fur);
            _outfit=fur as CatSkinDefinition;
            _root=(RectTransform)transform;
            _backdrop=Rect(_root,"Solstice",0,0,1920,1080);
            var bg=Graphic(_backdrop,"Village",Art("SolsticeSoft"),0,0,1920,1080);
            bg.raycastTarget=true;
            _veil=Graphic(_backdrop,"Twilight",null,0,0,1920,1080);
            _veil.color=new Color(.058f,.018f,.18f,.46f);
            var flake=Art("FrostSpark");
            for(int i=0;i<_snow.Length;i++)
            {
                int s=i%7==0?23:5+i%9;
                var snow=Graphic(_backdrop,"Snow",flake,0,0,s,s);
                snow.color=new Color(1,1,1,.5f+i%4*.12f);
                _snow[i]=snow.rectTransform;
            }
            _content=Rect(_root,"Revenge",0,0,1920,1080);
            var title=Label(_content,"Krampus's Revenge",-470,349,660,90,65);
            title.alignment=TextAlignmentOptions.MidlineLeft;
            title.enableVertexGradient=true;
            title.colorGradient=new VertexGradient(Color.white,Color.white,new Color(1,.67f,.74f),new Color(1,.67f,.74f));
            Label(_content,"LIMITED EVENT",-643,418,326,49,34,Coral);
            var clock=Plate(_content,"Countdown","Night",529,382,348,110);
            Label(clock,"Ends in",0,23,295,50,35,Coral);
            _clock=Label(clock,"",0,-23,327,51,32);
            var wallet=Plate(_content,"Prime","Night",-673,487,201,63);
            Graphic(wallet,"Prime",Art("Prime"),-65,0,53,53);
            _prime=Label(wallet,"",23,0,132,54,33);
            ButtonAt(_content,"RevengeOdds","Odds","Blue",-718,261,159,62,Odds);
            Label(_content,"Fast spin",-747,190,151,54,29);
            _fastSwitch=ButtonAt(_content,"FastSpin","","Navy",-615,190,93,47,Speed).GetComponent<Button>();
            _fastKnob=Graphic(_fastSwitch.transform,"Handle",null,0,0,36,36).rectTransform;
            _speed=Label(_fastSwitch.transform,"",0,0,44,38,21);
            _focus=Rect(_content,"Winning glow",0,0,301,301);
            var burst=Graphic(_focus,"Bloom",Art("Halo"),0,0,365,365);
            burst.color=Gold;
            Graphic(_focus,"Rays",Art("Halo"),0,0,270,270).color=new Color(1,.86f,.35f,.7f);
            _focus.gameObject.SetActive(false);
            for(int i=0;i<_prizes.Length;i++) BuildDrop(i);
            BuildCard(false);
            BuildCard(true);
            _switch=ButtonAt(_content,"Switch","","Gold",0,29,79,80,()=>Choose(!State.Fur));
            Label(_switch,"< >",0,0,71,71,36);
            Label(_content,"Switch",0,-42,127,49,28,Gold);
            for(int i=0;i<10;i++)
            {
                _bars[i]=Plate(_content,"Pity","Night",-241+i*49,-212,43,38).GetComponent<Image>();
                _dots[i]=Graphic(_content,"Bonus",Art("RoundClose"),-187+i*41,-468,29,29);
            }
            _dots[9].sprite=Art("Gold");
            _dots[9].preserveAspect=false;
            _dots[9].rectTransform.localRotation=Quaternion.Euler(0,0,45);
            _target=Graphic(_content,"Choice",null,262,-207,80,80);
            _pity=Label(_content,"",0,-255,463,49,31);
            _message=Label(_content,"",0,-302,1250,51,36,Gold);
            var spin=ButtonAt(_content,"RevengeSpin","","Green",0,-385,386,103,Spin);
            _ticket=Label(spin,"",0,17,355,59,48);
            Label(spin,"2 KOs = 1 Spin",0,-25,354,42,29);
            BuyButton(1,-337);
            BuyButton(10,337);
            _flare=Graphic(_content,"Flash",Art("Halo"),0,0,530,530);
            for(int i=0;i<_glints.Length;i++) _glints[i]=Graphic(_content,"Prize spark",flake,0,0,1,1);
            BuildComet();
            CloseAt(_content,"CloseKrampus",800,421,()=>_ui.CloseAll());
            _opened=Time.unscaledTime;
            Refresh();
        }

        private TMP_Text Label(Transform parent,string title,float x,float y,float w,float h,float size,Color? color=null)
        {
            var t=Text(parent,title,x,y,w,h,size);
            t.font=_font.font;
            t.fontSharedMaterial=_font.fontSharedMaterial;
            t.color=color??Color.white;
            return t;
        }

        private static RectTransform Plate(Transform parent,string name,string sprite,float x,float y,float w,float h)
        {
            var rt=Graphic(parent,name,null,x,y,w,h);
            rt.preserveAspect=false;
            Skin(rt,sprite,Mathf.Max(1,145/Mathf.Min(w,h)));
            return rt.rectTransform;
        }

        private RectTransform ButtonAt(Transform parent,string id,string text,string art,float x,float y,float w,float h,Action go)
        {
            var btn=PawArena.UI.PlazaStyle.Action(parent,id,art,x,y,w,h,()=>go());
            if (text.Length>0) Label(btn.transform,text,0,0,w-18,h-7,Mathf.Min(35,h*.54f));
            return btn.image.rectTransform;
        }

        private void CloseAt(Transform parent,string name,float x,float y,Action close)
        {
            Graphic(parent,"Close glow",Art("Halo"),x,y,197,197).color=Color.red;
            var exit=ButtonAt(parent,name,"","RoundClose",x,y,91,91,close);
            exit.GetComponent<Image>().type=Image.Type.Simple;
            Graphic(exit,"X",Art("Cross"),0,0,54,54);
        }

        private void BuildDrop(int i)
        {
            var pos=Locations[i];
            var drop=_prizes[i]=Rect(_content,"Prize "+i,pos.x,pos.y,205,196);
            var badge=Plate(drop,"Jewel",Frames[i],0,0,124,124);
            badge.localRotation=Quaternion.Euler(0,0,45);
            var sprite=Prizes[i]=="Coins"?_coin:Art(Prizes[i]);
            Graphic(drop,"Reward",sprite,0,0,116,116);

            Label(drop,KrampusEvent.Names[i],0,85,234,51,35);
            var chip=Plate(drop,"Odds","Night",0,-75,130,40);
            Label(chip,KrampusEvent.Chance(i),0,0,126,42,28);
        }

        private void BuildCard(bool fur)
        {
            int i=fur?1:0;
            var card=_cards[i]=Rect(_content,fur?"Krampaws":"Cane",fur?183:-183,45,257,267);
            var select=ButtonAt(card,fur?"PickFur":"PickHook","",fur?"Mythic":"Blue",0,0,258,275,()=>Choose(fur));
            Plate(select,"Stage","Night",0,0,245,262).GetComponent<Image>().color=fur?new Color(1,.46f,.86f):Color.white;
            PlazaRadiance.Create(card,0,-14,241,230,fur?Coral:new Color(.3f,.86f,1),i+3);
            var live=KrampusTheatre.Create(card,_model,_black,null,_outfit,fur,false);
            if (fur) _furPreview=live;
            Label(card,fur?"Krampaws":"Candy Cane Hook",0,148,344,59,42);
            Label(card,fur?"Mythic • Fur":"Mythic • Ability",0,104,250,42,28,fur?new Color(1,.65f,.84f):new Color(.55f,.92f,1));
            var dim=Plate(card,"Unselected","Night",0,0,251,263);
            dim.GetComponent<Image>().color=new Color(.24f,.19f,.45f,.4f);
            _dim[i]=dim.gameObject;
            Label(Plate(dim,"Select","Night",0,-81,207,47),"Tap to choose",0,0,196,40,25);
            ButtonAt(card,fur?"PreviewFur":"PreviewHook","Preview","Blue",0,-176,187,59,()=>Preview(fur));
        }

        private void BuyButton(int count,float x)
        {
            var slot=ButtonAt(_content,"BuySpins"+count,"","Gold",x,-385,252,99,()=>Confirm(count));
            Graphic(slot,"Prime",Art("Prime"),-67,0,68,68);
            Label(slot,KrampusEvent.Price(count).ToString(),42,0,136,70,52);
            Label(slot,count==1?"1 Spin":"10 Spins",0,-82,207,53,34);
        }

        private void Refresh()
        {
            _prime.text=_profile.Wallet.GetBalance(CurrencyType.Premium).ToString("N0");
            PawArena.UI.LobbySwitch.Set(_fastSwitch,_fastSwitch.image,_fastKnob,_speed,State.Fast);
            _ticket.text=$"Spin ({State.Spins})";
            _pity.text=$"{State.Pity} / {KrampusEvent.Limit}";
            _target.sprite=Art(State.Fur?"Krampus":"Hook");
            _dim[0].SetActive(State.Fur);
            _dim[1].SetActive(!State.Fur);
            for(int i=0;i<10;i++)
            {
                bool filled=State.Pity>i*15;
                Skin(_bars[i],filled?"Green":"Night",3.8f);
                _bars[i].color=filled ? Color.Lerp(new Color(.42f,.45f,.55f),Color.white,Mathf.Clamp01((State.Pity-i*15)/15f)):Color.white;
                _dots[i].color=i==9 || i<State.Total%10 ? Color.white : new Color(.17f,.35f,.65f,.84f);
            }
            _message.text=string.IsNullOrEmpty(State.LastReward) ? "" : "Received   "+State.LastReward;
        }

        private void Speed()
        {
            if (_spinning) return;
            State.Fast=!State.Fast;
            _profile.Save();
            Refresh();
        }

        private void Choose(bool fur)
        {
            if (_spinning) return;
            _event.Select(fur);
            _pickAt=Time.unscaledTime;
            Refresh();
        }

        private void Spin()
        {
            if (_spinning || _modal) return;
            if (!_event.Spin(_eggs,out _won))
            {
                _message.text=State.Spins==0 ? $"Earn a spin in matches   •   {State.Knockouts}/2 KOs" : "Spin unavailable";
                return;
            }
            _message.text="";
            _spinning=true;
            _rollAt=Time.unscaledTime;
            _duration=State.Fast?.61f:2.45f;
            _focus.gameObject.SetActive(true);
        }

        private RectTransform Dialog(string title)
        {
            _modal=Rect(_root,"Dialog",0,0,1920,1080);
            var shade=Graphic(_modal,"Shade",null,0,0,4800,2500);
            shade.raycastTarget=true;
            shade.color=new Color(.02f,.01f,.09f,.81f);
            var sheet=Plate(_modal,"Panel","Night",0,0,878,770);
            Label(sheet,title,0,312,742,90,55);
            CloseAt(sheet,"CloseDialog",409,352,Return);
            return sheet;
        }

        private void Odds()
        {
            if (_spinning || _modal) return;
            var sheet=Dialog("Krampus odds");
            for(int i=0;i<=6;i++)
            {
                float y=217-i*67;
                var line=Plate(sheet,"Odds","Wallet",0,y,764,61);
                var name=i==6?_event.Target:KrampusEvent.Names[i];
                Label(line,name,-95,0,543,51,31,i==6?Gold:Color.white).alignment=TextAlignmentOptions.MidlineLeft;
                Label(line,KrampusEvent.Chance(i),274,0,173,49,30,Gold);
            }
            Label(sheet,"Every 10th spin excludes coins. The basket opens 5 eggs.",0,-251,810,54,26);
            Label(sheet,"150 spins guarantee your pick. Switching keeps progress.",0,-304,810,46,26,Gold);
            Label(sheet,"Duplicates convert to 200 Coins per fur or 1,500 for the grand prize.",0,-345,815,39,22);
        }

        private void Confirm(int count)
        {
            if (_spinning || _modal) return;
            var sheet=Dialog("Buy spins");
            sheet.sizeDelta=new Vector2(878,708);
            Graphic(sheet,"Currency",Art("Prime"),0,133,157,157);
            Label(sheet,$"{count} spin{(count==1?"":"s")}   •   {KrampusEvent.Price(count)} Prime",0,0,734,84,52);
            Label(sheet,"Your balance    "+_prime.text+" Prime",0,-74,693,65,33,Gold);
            ButtonAt(sheet,"CancelPurchase","Cancel","Navy",-176,-175,301,94,Return);
            ButtonAt(sheet,"ConfirmPurchase","Confirm","Green",176,-175,301,94,()=>{
                bool paid=_event.Purchase(count);
                Return();
                Refresh();
                _message.text=paid?"Spins added":"Not enough Prime";
            });
        }

        private void Preview(bool fur)
        {
            if (_spinning || _modal) return;
            _content.gameObject.SetActive(false);
            _backdrop.Find("Village").GetComponent<Image>().sprite=Art("Solstice");
            _veil.color=new Color(.055f,.01f,.13f,.13f);
            _modal=Rect(_root,"Preview",0,0,1920,1080);
            KrampusTheatre.Create(_modal,_model,_black,null,_outfit,fur,true);
            Label(_modal,fur?"Krampaws":"Candy Cane Hook",0,387,1357,114,81);
            Label(_modal,fur?"MYTHIC FUR":"MYTHIC ABILITY",0,323,704,69,37,Gold);
            Label(_modal,fur?"Ember horns   •   Midnight mantle   •   Gilded cuffs":"Cast the hook to pull the first opponent hit towards you.",0,-351,1419,77,39);
            ButtonAt(_modal,"PreviewBack","Back","Blue",0,-446,316,85,Return);
            CloseAt(_modal,"ClosePreview",800,421,Return);
        }

        private void Return()
        {
            _modal.gameObject.SetActive(false);
            Destroy(_modal.gameObject);
            _modal=null;
            _backdrop.Find("Village").GetComponent<Image>().sprite=Art("SolsticeSoft");
            _veil.color=new Color(.058f,.018f,.18f,.46f);
            _content.gameObject.SetActive(true);
        }

        public bool Back()
        {
            if (!_modal) return false;
            Return();
            return true;
        }
        private void BuildComet()
        {
            for(int i=0;i<_trail.Length;i++)
            {
                var star=Graphic(_content,"Trail",Art(i==0?"Halo":"FrostSpark"),0,0,1,1);
                star.color=i%3==0?Gold:Color.white;
                _trail[i]=star;
            }
            _comet=Rect(_content,"Leap",0,0,155,137).gameObject.AddComponent<RawImage>();
            _comet.raycastTarget=false;
        }

        private static Vector2 Arc(float u,Vector2 destination)
        {
            float fall=Mathf.SmoothStep(0,1,(u-.68f)/.32f);
            return Vector2.Lerp(new Vector2(-132+264*u,315+118*Mathf.Sin(u*Mathf.PI)),destination,fall);
        }

        private void AnimateComet(float t,Vector2 dest)
        {
            float elapsed=t-_rollAt;
            float change=t-_pickAt;
            bool spin=_spinning && elapsed<change;
            float u=Mathf.Clamp01(spin ? elapsed/_duration : change/.76f);
            bool visible=u<1 && (spin || change<.76f);
            if (_comet.gameObject.activeSelf!=visible)
            {
                _comet.gameObject.SetActive(visible);
                foreach (var star in _trail) star.gameObject.SetActive(visible);
            }
            if (!visible) return;
            _comet.texture=_furPreview.Feed;
            var rt=_comet.rectTransform;
            float k=Mathf.Min(1,Mathf.Sin(u*Mathf.PI)*4);
            rt.anchoredPosition=Arc(u,dest);
            rt.localRotation=Quaternion.Euler(0,0,-720*u);
            rt.localScale=Vector3.one*k;
            for(int i=0;i<_trail.Length;i++)
            {
                float f=1-i/(float)_trail.Length;
                var glint=_trail[i].rectTransform;
                glint.anchoredPosition=Arc(Mathf.Max(0,u-i*.013f),dest)+Vector2.right*(i*1.8f*Mathf.Sin(t*8+i));
                glint.sizeDelta=Vector2.one*((i==0?222:26)*k*f);
            }
        }

        private void Update()
        {
            float t=Time.unscaledTime;
            if (t>=_tick)
            {
                if (!_event.Active) { _ui.CloseAll(); return; }
                var left=_event.Remaining;
                _clock.text=$"{left.Days}d {left.Hours:00}h {left.Minutes:00}m {left.Seconds:00}s";
                _tick=t+.5f;
            }
            var size=((RectTransform)_root.parent).rect.size;
            float x=size.x/1920, y=size.y/1080;
            _backdrop.localScale=Vector3.one*(Mathf.Max(x,y)/Mathf.Max(.001f,Mathf.Min(x,y)));
            for(int i=0;i<_snow.Length;i++)
            {
                var rt=_snow[i];
                rt.anchoredPosition=new Vector2(Mathf.Repeat(i*547+t*18,2010)-1005+22*Mathf.Sin(t+i),
                    567-Mathf.Repeat(i*251+t*(33+i%6*13),1134));
                rt.localRotation=Quaternion.Euler(0,0,t*37+i*12);
            }
            if (!_content.gameObject.activeSelf) return;
            _content.localScale=Vector3.one*Mathf.SmoothStep(.89f,1,(t-_opened)/.32f);
            float swap=Mathf.Clamp01((t-_pickAt)/.38f);
            _switch.localRotation=Quaternion.Euler(0,0,180*Mathf.SmoothStep(0,1,swap));
            for(int i=0;i<2;i++)
            {
                bool active=(i==1)==State.Fur;
                float s=active ? 1+.044f*Mathf.Sin(swap*Mathf.PI) : .89f;
                _cards[i].localScale=Vector3.one*s;
                _cards[i].anchoredPosition=new Vector2(i==0?-183:183,45+(active?6*Mathf.Sin(t*2.4f):0));
            }
            float u=(t-_rollAt)/_duration;
            if (_spinning && u>=1)
            {
                _spinning=false;
                Refresh();
            }
            int hit=_won;
            if (_spinning)
            {
                int last=Array.IndexOf(Route,_won);
                float moves=(State.Fast?6:18)+Mathf.Max(0,last);
                hit=Route[Mathf.FloorToInt(moves*(1-(1-u)*(1-u)))%6];
            }
            float reveal=Mathf.Clamp01((t-_rollAt-_duration)/1.12f);
            for(int i=0;i<_prizes.Length;i++)
            {
                _prizes[i].anchoredPosition=Locations[i]+Vector2.up*(5*Mathf.Sin(t*1.9f+i*.82f));
                _prizes[i].localScale=Vector3.one*(i==hit && reveal<1 ? 1+.108f*(1-reveal):1);
            }
            _focus.gameObject.SetActive(reveal<1 && hit>=0);
            var dest=hit==6 ? _cards[State.Fur?1:0].anchoredPosition : hit>=0 ? _prizes[hit].anchoredPosition : Vector2.zero;
            var final=_won>=0 && _won<6?_prizes[_won].anchoredPosition:_cards[State.Fur?1:0].anchoredPosition;
            AnimateComet(t,_spinning ? final : _cards[State.Fur?1:0].anchoredPosition);
            _focus.anchoredPosition=dest;
            _focus.localRotation=Quaternion.Euler(0,0,t*77);
            _focus.localScale=Vector3.one*(1-reveal*reveal);
            float intensity=reveal>=1 ? 0 : Mathf.Sin(reveal*Mathf.PI);
            _flare.rectTransform.anchoredPosition=dest;
            _flare.color=new Color(1,.82f,.4f,intensity*.46f*(1-reveal));
            for(int i=0;i<_glints.Length;i++)
            {
                var rt=_glints[i].rectTransform;
                float a=i*2.4f+reveal;
                rt.anchoredPosition=dest+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*((1-(1-reveal)*(1-reveal))*(149+i%5*16));
                rt.sizeDelta=Vector2.one*(intensity*(29+7*(i%5)));
                rt.localRotation=Quaternion.Euler(0,0,i*15+t*134);
            }
        }
    }
}
