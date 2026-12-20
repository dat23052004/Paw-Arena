using PawArena.Gameplay.Inventory;
using UnityEngine;
using UnityEngine.UI;
using static PawArena.UI.PlazaStyle;

namespace PawArena.Bootstrap
{
    /// <summary>Isolated R06 actors. No network, colliders, audio listeners or gameplay input.</summary>
    public sealed class KrampusTheatre : MonoBehaviour
    {
        private GameObject _stage;
        private Camera _camera;
        private RawImage _screen;
        private RenderTexture _texture;
        public Texture Feed => _texture;
        private WinterPerformer _lead, _other;
        private RectTransform _stageRect, _hook, _flash, _ground, _second;
        private readonly RectTransform[] _links = new RectTransform[24];
        private readonly RectTransform[] _stars = new RectTransform[16];
        private bool _fur;
        private float _start;
        private const int Layer = 30;

        public static KrampusTheatre Create(Transform parent, GameObject prefab, Material black, Material white,
            CatSkinDefinition costume, bool fur, bool large)
        {
            var area=Rect(parent,"Theatre",0,large?-25:-13,large?1280:247,large?693:218);
            var theatre=area.gameObject.AddComponent<KrampusTheatre>();
            theatre.Build(prefab,black,white,costume,fur,large);
            return theatre;
        }

        private void Build(GameObject model,Material black,Material white,CatSkinDefinition costume,bool fur,bool large)
        {
            _stageRect=(RectTransform)transform;
            _fur=fur;
            _stage=new GameObject("Krampus • studio");
            _stage.transform.position=new Vector3(fur?100:0,large?-4800:-4500,0);
            _camera=_stage.AddComponent<Camera>();
            _camera.orthographic=true;
            _camera.orthographicSize=fur ? 1.56f : large ? 1.84f : 2.04f;
            _camera.backgroundColor=Color.clear;
            _camera.clearFlags=CameraClearFlags.SolidColor;
            _camera.cullingMask=1<<Layer;
            _camera.nearClipPlane=.2f;
            _camera.farClipPlane=16;
            _camera.depth=-12;
            _camera.allowHDR=false;
            _camera.useOcclusionCulling=false;
            _lead=Actor(model,black,fur ? costume : null);
            if (!fur) _other=Actor(model,white,null);
            var size=_stageRect.sizeDelta;
            _ground=Shadow();
            if (!fur) _second=Shadow();
            _screen=Rect(transform,"Actors",0,0,size.x,size.y).gameObject.AddComponent<RawImage>();
            _screen.raycastTarget=false;
            if (!fur)
            {
                for(int i=0;i<_links.Length;i++)
                {
                    var link=Graphic(transform,"Lacing",Art("RoundClose"),0,0,0,0);
                    link.preserveAspect=false;
                    if (i%2==0) link.sprite=null;
                    _links[i]=link.rectTransform;
                }
                _hook=Graphic(transform,"Hook",Art("Hook"),0,0,1,1).rectTransform;
            }
            var glow=Graphic(transform,"Strike",Art("Halo"),0,0,1,1);
            glow.color=new Color(1,.48f,.14f);
            _flash=glow.rectTransform;
            for(int i=0;i<_stars.Length;i++)
            {
                var star=Graphic(transform,"Ember",Art("FrostSpark"),0,0,1,1);
                star.color=i%3==0 ? Color.white : new Color(1,.65f,.17f);
                _stars[i]=star.rectTransform;
            }
            OnEnable();
        }

        // Reuse the inventory material loader and its disable/destroy cleanup on this isolated rig.
        internal bool ApplyWheelFur(CatSkinDefinition fur)
        {
            var body = _lead.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!body) return false;
            // The display prefab uses the original R06 body. Only the isolated copy wears the playable mesh.
            if (!fur.IsValid || fur.CompatibleMesh.bindposeCount != body.bones.Length) return false;
            body.sharedMesh = fur.CompatibleMesh;
            var wardrobe = body.gameObject.AddComponent<CatSkinController>();
            if (!wardrobe.TryApply(fur)) return false;
            _flash.GetComponent<Image>().color = new Color(.22f,.85f,1);
            for (int i = 0; i < _stars.Length; i++)
                _stars[i].GetComponent<Image>().color = i % 3 == 0 ? Color.white : new Color(.42f,.87f,1);
            return true;
        }

        private RectTransform Shadow()
        {
            var shade=Graphic(transform,"Contact",Art("Halo"),0,0,1,1);
            shade.preserveAspect=false;
            shade.color=new Color(.05f,.015f,.12f,.9f);
            return shade.rectTransform;
        }

        private WinterPerformer Actor(GameObject model,Material coat,CatSkinDefinition look)
        {
            var pivot=new GameObject("Mannequin");
            pivot.transform.SetParent(_stage.transform,false);
            var cat=Instantiate(model,pivot.transform,false);
            cat.SetActive(true);
            var body=cat.GetComponentInChildren<SkinnedMeshRenderer>();
            body.updateWhenOffscreen=true;
            var mats=body.sharedMaterials;
            if (coat) mats[0]=coat;
            body.sharedMaterials=mats;
            if (look) look.AttachOrnaments(body,new System.Collections.Generic.List<GameObject>());
            foreach(var child in pivot.GetComponentsInChildren<Transform>(true)) child.gameObject.layer=Layer;
            var player=pivot.AddComponent<WinterPerformer>();
            player.enabled=false;
            return player;
        }

        private void OnEnable()
        {
            if (!_stage || _texture) return;
            _start=Time.unscaledTime;
            _stage.SetActive(true);
            var size=_stageRect.sizeDelta;
            int mult=size.x<400?2:1;
            _texture=RenderTexture.GetTemporary((int)size.x*mult,(int)size.y*mult,24,RenderTextureFormat.ARGB32);
            _screen.texture=_camera.targetTexture=_texture;
        }

        private void OnDisable()
        {
            if (!_stage) return;
            _stage.SetActive(false);
            _screen.texture=null;
            _camera.targetTexture=null;
            if (_texture) RenderTexture.ReleaseTemporary(_texture);
            _texture=null;
        }

        private void OnDestroy()
        {
            if (_stage) Destroy(_stage);
        }

        private Vector2 Point(Vector3 world)
        {
            Vector2 point=_camera.WorldToViewportPoint(world);
            return Vector2.Scale(point-Vector2.one*.5f,_stageRect.sizeDelta);
        }

        private static float Ease(float t,float at,float duration) => Mathf.SmoothStep(0,1,(t-at)/duration);

        private void LateUpdate()
        {
            float time=Time.unscaledTime-_start;
            float t=Mathf.Repeat(time,4.2f);
            float unit=_stageRect.sizeDelta.y/(_camera.orthographicSize*2);
            float wind=Ease(t,.25f,.52f)-Ease(t,.79f,.23f);
            float reach=Ease(t,.76f,.25f)-Ease(t,1.43f,.42f);
            float pull=Ease(t,1.35f,.57f);
            float back=Ease(t,2.51f,1.25f);
            float hop=Mathf.Sin(pull*Mathf.PI);
            Vector2 center;
            float burst;
            if (_fur)
            {
                float lift=.085f*Mathf.Sin(t*2.994f)+hop*.28f;
                float spin=Ease(t,1.06f,1.62f)*360f;
                _lead.transform.localPosition=new Vector3(0,-1.07f+lift,8);
                _lead.transform.localRotation=Quaternion.Euler(0,180+spin+25*Mathf.Sin(time*1.5f),0);
                _lead.Act(t,wind,reach,true);
                center=Point(_lead.transform.position+Vector3.up*.99f);
                burst=Mathf.Clamp01((t-1.4f)/1.25f);
            }
            else
            {
                float gap=_stageRect.sizeDelta.x>400 ? 2.08f : 1.28f;
                _lead.transform.localPosition=new Vector3(-gap-.13f*wind+.14f*reach,-.98f,8);
                _lead.transform.localRotation=Quaternion.Euler(0,117+wind*24-18*reach,6*wind-7*reach);
                _lead.Act(t,wind,reach,false);
                _other.transform.localPosition=new Vector3(gap-(gap*2-1.22f)*(pull-back),-.98f+.65f*hop+.18f*Mathf.Sin(back*Mathf.PI),8);
                _other.transform.localRotation=Quaternion.Euler(0,-124-34*hop,37*hop+12*(pull-back));
                _other.Act(t,0,hop,true);
                var from=Point(_lead.Paw);
                var to=Point(_other.transform.position+Vector3.up*1.03f);
                float cast=Ease(t,.94f,.39f)-Ease(t,1.87f,.31f);
                var end=Vector2.Lerp(from,to,cast);
                var offset=end-from;
                float angle=Mathf.Atan2(offset.y,offset.x)*Mathf.Rad2Deg;
                int count=Mathf.Clamp(Mathf.CeilToInt(offset.magnitude/(unit*.142f)),0,_links.Length);
                for(int i=0;i<_links.Length;i++)
                {
                    var rt=_links[i];
                    rt.localScale=i<count ? Vector3.one : Vector3.zero;
                    if (i>=count) continue;
                    rt.anchoredPosition=from+offset*((i+.5f)/count)+Vector2.up*(unit*.033f*Mathf.Sin(t*25+i));
                    rt.sizeDelta=new Vector2(offset.magnitude/count*1.17f,unit*.094f);
                    rt.localRotation=Quaternion.Euler(0,0,angle-16);
                }
                _hook.anchoredPosition=end;
                _hook.localRotation=Quaternion.Euler(0,0,angle-44);
                _hook.sizeDelta=Vector2.one*(unit*.65f*(Ease(t,.25f,.4f)-Ease(t,2.05f,.25f)));
                center=to;
                burst=Mathf.Clamp01((t-1.27f)/.71f);
                _second.anchoredPosition=Point(_other.transform.position-Vector3.up*(hop*.65f));
                _second.sizeDelta=new Vector2(1.72f,.36f)*unit;
            }
            _ground.anchoredPosition=Point(_lead.transform.position)-Vector2.up*(_fur?_lead.transform.localPosition.y+1.07f:0)*unit;
            _ground.sizeDelta=new Vector2(1.85f,.4f)*unit;
            _flash.anchoredPosition=center;
            _flash.sizeDelta=Vector2.one*(unit*1.74f*Mathf.Max(0,Mathf.Sin(Mathf.PI*burst)* (1-burst)));
            for(int i=0;i<_stars.Length;i++)
            {
                float a=2.4f*i+burst*.8f;
                float u=_fur?Mathf.Repeat(time*.52f+i*.379f,1):burst;
                var ray=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                var rt=_stars[i];
                rt.anchoredPosition=center+unit*(_fur ? new Vector2(Mathf.Sin(a+u*2)*.96f,1.97f*u-.92f) :
                    ray*((1-(1-u)*(1-u))*(.63f+i%4*.16f)));
                rt.sizeDelta=Vector2.one*(Mathf.Max(0,Mathf.Sin(u*Mathf.PI))*unit*(i%2==0?.22f:.13f));
                rt.localRotation=Quaternion.Euler(0,0,80*u);
            }
        }
    }
}
