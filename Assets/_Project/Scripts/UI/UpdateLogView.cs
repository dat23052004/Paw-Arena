using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PawArena.UI.PlazaStyle;

namespace PawArena.UI.Updates
{
    /// <summary>Reuses the authored window, tabs, scroll view and navigation controls.</summary>
    [DisallowMultipleComponent]
    public sealed partial class UpdateLogView : MonoBehaviour
    {
        private readonly Button[] _tabs = new Button[Releases.Length];
        private ScrollRect _scroll;
        private RectTransform _page;
        private float _cursor;
        private const float Width = 907;
        private static readonly Color Card = new Color32(24,47,100,255);
        private static readonly Color Detail = new Color32(217,234,255,255);

        private void Awake() => Initialize();

        public bool Initialize()
        {
            if (_scroll) return true;
            var root = transform.name == "Window_Updates" ? transform : Find("Window_Updates");
            if (!root) return false;
            var panel = root.Find("UpdateMainPanel");
            if (!panel) return false;
            var layout = panel.Find("UpdatesContentPanel");
            var sidebar = layout.Find("UpdateSidebar");
            var viewport = layout.Find("UpdateContentViewport");
            var window = root.GetComponent<Image>();
            if (window) window.enabled = false;
            Place(panel,0,3,1220,724);
            Skin(panel.GetComponent<Image>(),"Panel",1.4f);
            var title = root.Find("UpdatesHeaderPanel/Title_Updates");
            Place(title,-350,437,510,84);
            Style(title.GetComponent<TMP_Text>(),53,TextAlignmentOptions.Left);
            Place(root.Find("UpdatesHeaderPanel/Close_Updates"),597,370,94,94);
            var okay = root.Find("UpdatesFooterPanel/Btn_OkayUpdates");
            Place(okay,0,-429,291,85);
            Skin(okay.GetComponent<Image>(),"Green",2.2f);
            Style(okay.GetComponentInChildren<TMP_Text>(true),42,TextAlignmentOptions.Center);

            sidebar.GetComponent<VerticalLayoutGroup>().enabled=false;
            Place(sidebar,-468,0,249,688);
            Skin(sidebar.GetComponent<Image>(),"Frame",2);
            sidebar.GetComponent<Image>().color = new Color32(14,39,86,255);
            for (int i=0; i<_tabs.Length; i++)
            {
                var tab = sidebar.Find("VersionButton_"+i);
                if (!tab)
                {
                    tab = Instantiate(_tabs[0].transform,sidebar,false);
                    tab.name="VersionButton_"+i;
                }
                Place(tab,0,293-90*i,221,81);
                var label=tab.GetComponentInChildren<TMP_Text>(true);
                Place(label.transform,0,0,216,78);
                Style(label,31,TextAlignmentOptions.Center);
                label.text=$"Update {Releases[i].Version}\n<size=21>{Releases[i].Date}</size>";
                int index=i;
                _tabs[i]=tab.GetComponent<Button>();
                _tabs[i].transition=Selectable.Transition.None;
                _tabs[i].onClick.AddListener(()=>SelectVersion(index));
            }

            Place(viewport,124,0,Width+5,688);
            _scroll=viewport.GetComponent<ScrollRect>();
            _scroll.viewport=(RectTransform)viewport;
            var content=_scroll.content;
            content.GetComponent<VerticalLayoutGroup>().enabled=false;
            content.GetComponent<ContentSizeFitter>().enabled=false;
            foreach(Transform child in content) child.gameObject.SetActive(false);
            content.anchorMin=content.anchorMax=content.pivot=new Vector2(.5f,1);
            content.anchoredPosition=Vector2.zero;
            var hit=viewport.GetComponent<Image>() ?? viewport.gameObject.AddComponent<Image>();
            hit.color=Color.clear;
            hit.raycastTarget=true;
            _scroll.horizontal=false;
            _scroll.vertical=true;
            _scroll.movementType=ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity=59;
            _scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
            var track=layout.Find("UpdateScrollbar");
            Place(track,590,0,10,683);
            track.gameObject.SetActive(true);
            var trackImage=track.GetComponent<Image>();
            if(trackImage) trackImage.color=new Color(.03f,.11f,.27f,.23f);
            var bar=track.GetComponent<Scrollbar>() ?? track.gameObject.AddComponent<Scrollbar>();
            var thumb=Graphic(track,"Handle",null,0,0,0,0);
            thumb.preserveAspect=false;
            Skin(thumb,"Thumb",4);
            thumb.color=new Color32(134,193,255,255);
            thumb.raycastTarget=true;
            bar.handleRect=thumb.rectTransform;
            bar.targetGraphic=thumb;
            bar.direction=Scrollbar.Direction.BottomToTop;
            _scroll.verticalScrollbar=bar;
            SelectVersion(0);
            return true;
        }

        private Transform Find(string name)
        {
            foreach (var child in GetComponentsInChildren<Transform>(true))
                if (child.name==name) return child;
            return null;
        }

        private static void Place(Transform tr,float x,float y,float width,float height)
        {
            var rect=(RectTransform)tr;
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;
            rect.anchoredPosition=new Vector2(x,y);
            rect.sizeDelta=new Vector2(width,height);
        }

        private static TMP_Text Style(TMP_Text text,float size,TextAlignmentOptions align,bool bold=true)
        {
            text.alignment=align;
            text.fontStyle=bold ? FontStyles.Bold : FontStyles.Normal;
            text.characterSpacing=0;
            text.enableAutoSizing=true;
            text.fontSizeMax=text.fontSize=size;
            text.fontSizeMin=size*.75f;
            text.textWrappingMode=TextWrappingModes.Normal;
            text.color=bold ? Color.white : Detail;
            return text;
        }

        private static TMP_Text Label(Transform parent,string value,float x,float y,float w,float h,float size,
            TextAlignmentOptions align=TextAlignmentOptions.Left,bool bold=true) =>
            Style(Text(parent,value,x,y,w,h,size),size,align,bold);

        private static Image Tile(Transform parent,string name,float x,float y,float w,float h,Color tint,string art="Frame")
        {
            var image=Graphic(parent,name,null,x,y,w,h);
            image.preserveAspect=false;
            Skin(image,art,Mathf.Max(1.55f,154/h));
            image.color=tint;
            return image;
        }

        private void SelectVersion(int index)
        {
            for(int i=0;i<_tabs.Length;i++)
                Skin(_tabs[i].image,i==index?"Green":"Navy",2.4f);
            _scroll.StopMovement();
            if (_page)
            {
                _page.gameObject.SetActive(false);
                Destroy(_page.gameObject);
            }
            var release=Releases[index];
            _page=Rect(_scroll.content,"Update "+release.Version,0,0,Width,0);
            _page.anchorMin=_page.anchorMax=_page.pivot=new Vector2(.5f,1);
            _page.anchoredPosition=Vector2.zero;
            Banner(release);
            Section("New","Green",117);
            for(int i=0;i<release.News.Length;i++)
            {
                var entry=release.News[i];
                float y=_cursor+120;
                var card=Tile(_page,"Feature "+i,(i%3-1)*307,-y,292,239,Card).transform;
                Icon(card,entry.Icon,"Green",-91,63,78);
                Label(card,entry.Title,44,63,177,82,24);
                Label(card,entry.Body,0,-44,260,131,21,TextAlignmentOptions.TopLeft,false);
                if(i%3==2 || i==release.News.Length-1) _cursor+=253;
            }
            Section("Changes","Gold",154);
            foreach(var entry in release.Changes)
            {
                var row=Tile(_page,entry.Title,0,-_cursor-61,Width,122,Card).transform;
                Icon(row,entry.Icon,"Gold",-399,0,79);
                Label(row,entry.Title,42,28,778,46,29);
                Label(row,entry.Body,42,-24,778,65,22,TextAlignmentOptions.Left,false);
                _cursor+=136;
            }
            if(release.Fixes.Length>0) Section("Fixes","Blue",119);
            foreach(var fix in release.Fixes)
            {
                Label(_page,"•", -428,-_cursor-23,33,42,35).color=new Color32(123,209,255,255);
                Label(_page,fix,12,-_cursor-24,844,51,22,TextAlignmentOptions.Left,false);
                _cursor+=53;
            }
            // Children are positioned down from the top edge. Only the scroll content needs height.
            _scroll.content.sizeDelta=new Vector2(Width,_cursor+12);
            _scroll.content.anchoredPosition=Vector2.zero;
            _scroll.verticalNormalizedPosition=1;
        }

        private static void Icon(Transform parent,string name,string skin,float x,float y,float size)
        {
            Tile(parent,"Icon frame",x,y,size,size,Color.white,skin);
            Graphic(parent,"Icon",Art(name),x,y,size*.91f,size*.91f);
        }

        private void Section(string text,string sprite,float width)
        {
            var tag=Tile(_page,text,-Width/2+width/2,-_cursor-24,width,44,Color.white,sprite);
            Label(tag.transform,text,0,0,width-8,45,26,TextAlignmentOptions.Center);
            _cursor+=56;
        }

        private void Banner(Release release)
        {
            var frame=Tile(_page,"Banner",0,-118,Width,236,Color.white);
            frame.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            var scene=Rect(frame.transform,"Winter panorama",0,0,Width,236).gameObject.AddComponent<RawImage>();
            scene.texture=Resources.Load<Texture2D>("Plaza/"+release.Scene);
            scene.uvRect=release.Scene=="WinterStages" ? new Rect(0,.004f,1,.485f) : new Rect(0,.27f,1,.56f);
            scene.raycastTarget=false;
            scene.color=new Color(.76f,.83f,1);
            Graphic(frame.transform,"Hero",Art(release.Hero),73,-39,339,339);
            if(release.Hero=="Krampus")
            {
                var hook=Graphic(frame.transform,"Cane",Art("Hook"),267,-19,184,184);
                hook.transform.localRotation=Quaternion.Euler(0,0,-14);
            }
            Graphic(frame.transform,"Shade",Art("Shade"),0,0,Width,236).preserveAspect=false;
            Label(frame.transform,release.Title,-10,-72,838,79,49);
            Label(frame.transform,release.Date,356,74,145,54,29,TextAlignmentOptions.Right);
            _cursor=249;
        }
    }
}
