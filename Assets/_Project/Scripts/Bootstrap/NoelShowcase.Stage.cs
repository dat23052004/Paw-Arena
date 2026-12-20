using PawArena.Gameplay.Inventory;
using UnityEngine;
using UnityEngine.UI;
using static PawArena.UI.PlazaStyle;
using static UnityEngine.Mathf;

namespace PawArena.Bootstrap
{
    // Render only the R06 skeletons and costume meshes. A preview never spawns a live actor.
    public sealed partial class NoelShowcase
    {
        private GameObject _stage;
        private Camera _lens;
        private RenderTexture _target;
        private RawImage _actors;
        private Sprite _snowOrb;
        private Material _sky;
        private WinterPerformer _lead, _other;
        private SkinnedMeshRenderer _body, _trim;
        private readonly Transform[] _props = new Transform[3];
        private readonly Image[] _particles = new Image[42];
        private readonly Image[] _rings = new Image[4];
        private Image _shadow, _shade, _ball, _hit;
        private const int StageLayer = 30;
        private const float Ground = -1.36f;
        private float _start;

        private WinterPerformer Cast(Material coat, bool hero)
        {
            var pivot = new GameObject(hero ? "Performer" : "Sparring partner");
            pivot.transform.SetParent(_stage.transform, false);
            var cat = Instantiate(_model, pivot.transform, false);
            cat.SetActive(true);
            var body = cat.GetComponentInChildren<SkinnedMeshRenderer>();
            body.updateWhenOffscreen = true;
            var mats = body.sharedMaterials;
            mats[0] = coat;
            body.sharedMaterials = mats;
            if (hero)
            {
                _body = body;
                _trim = new GameObject("Finery").AddComponent<SkinnedMeshRenderer>();
                _trim.transform.SetParent(body.transform, false);
                _trim.bones = body.bones;
                _trim.rootBone = body.rootBone;
                _trim.updateWhenOffscreen = true;
            }
            var rig = pivot.AddComponent<WinterPerformer>();
            rig.enabled = false;
            return rig;
        }

        private static Sprite SnowOrb()
        {
            const int size = 128;
            var tex = new Texture2D(size,size,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size*size];
            for (int y=0;y<size;y++)
            for (int x=0;x<size;x++)
            {
                float u=(x-63.5f)/62, v=(y-63.5f)/62;
                float r=u*u+v*v;
                float d=Sqrt(Max(0,1-r));
                float light=Clamp01(.32f-.28f*u+.51f*v+.67f*d+.11f*PerlinNoise(36*u,36*v));
                Color c=Color.Lerp(new Color32(71,175,251,255),Color.white,light);
                c.a=Clamp01((1-r)*28);
                pixels[y*size+x]=c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false,true);
            return Sprite.Create(tex,new Rect(0,0,size,size),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        }

        private void BuildStage()
        {
            _snowOrb = SnowOrb();
            // Extend the set past the 16:9 action area without stretching the actors or HUD.
            var backdrop = Rect(_root,"Winter skies",0,0,3840,2160).gameObject.AddComponent<RawImage>();
            backdrop.uvRect = new Rect(-.5f,-.5f,2,2);
            backdrop.texture = Resources.Load<Texture2D>("Plaza/WinterStages");
            _sky = new Material(Resources.Load<Shader>("Plaza/Showroom"));
            backdrop.material = _sky;
            _stage = new GameObject("Noel • dressing room");
            _stage.transform.position = new Vector3(0,-5450,0);
            _lens = _stage.AddComponent<Camera>();
            _lens.orthographic = true;
            _lens.orthographicSize = 3;
            _lens.nearClipPlane = .05f;
            _lens.farClipPlane = 18;
            _lens.backgroundColor = Color.clear;
            _lens.clearFlags = CameraClearFlags.SolidColor;
            _lens.allowHDR = _lens.useOcclusionCulling = false;
            _lens.cullingMask = 1 << StageLayer;
            _lens.depth = -14;
            _lead = Cast(_coat,true);
            _other = Cast(_gingerCoat,false);
            for (int i=0; i<3; i++)
            {
                var prop = new GameObject(Props[i]);
                prop.transform.SetParent(_stage.transform,false);
                prop.AddComponent<MeshFilter>().sharedMesh = Resources.Load<Mesh>("Plaza/" + Props[i]);
                prop.AddComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Plaza/Lustre");
                _props[i] = prop.transform;
            }
            foreach (var child in _stage.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = StageLayer;
            _shadow = Graphic(_root,"Footlight",Art("Glow"),0,0,540,106);
            _shade = Graphic(_root,"Shadow",Art("Glow"),0,0,450,84);
            _shadow.preserveAspect = _shade.preserveAspect = false;
            _shade.color = new Color(.005f,.009f,.04f,.92f);
            _actors = Rect(_root,"Runway",0,0,1920,1080).gameObject.AddComponent<RawImage>();
            _actors.raycastTarget = true;
            _ball = Graphic(_root,"Snowball",_snowOrb,0,0,92,92);
            _hit = Graphic(_root,"Impact",Art("Halo"),0,0,1,1);
            for (int i=0;i<_rings.Length;i++)
            {
                var line = Graphic(_root,"Sound wave",Art("Glow"),0,0,1,1);
                line.preserveAspect = false;
                _rings[i] = line;
            }
            for (int i=0;i<_particles.Length;i++)
                _particles[i] = Graphic(_root,"Spark",Art(i%3==0?"Star":"FrostSpark"),0,0,1,1);
        }

        private void ChangeLook()
        {
            var look = Theme == 0 ? _skin : Theme == 1 ? _frost : _beats;
            var mats = _body.sharedMaterials;
            mats[0] = Theme == 0 ? _coat : Theme == 1 ? _frostCoat : _beatsCoat;
            _body.sharedMaterials = mats;
            _trim.sharedMesh = look.DetailMesh;
            _trim.sharedMaterial = look.DetailMaterial;
            _shadow.color = Accent;
            for (int i=0;i<3;i++) _props[i].gameObject.SetActive(i==Theme);
            _start = Time.unscaledTime;
            _feature.text = _skillName.text;
            _feature.color = Accent;
        }

        private static float Ramp(float a,float b,float t) => SmoothStep(0,1,InverseLerp(a,b,t));
        private static float Pulse(float a,float peak,float b,float t) => Ramp(a,peak,t)*(1-Ramp(peak,b,t));

        private void Perform()
        {
            float elapsed = Time.unscaledTime-_start;
            float t = Repeat(elapsed,5.65f);
            bool bass = Theme==2, ice = Theme==1;
            float wind = Pulse(.82f,1.53f,1.89f,t);
            float reach = Ramp(1.48f,1.88f,t)*(1-Ramp(ice?2.84f:2.27f,3.21f,t));
            float fire = t-1.78f;
            float flight = bass ? .27f : ice ? .35f : .49f;
            float impact = fire-flight;
            float kick = Pulse(-.02f,.15f,.54f,impact);
            float fallen = Ramp(0,.38f,impact)*(1-Ramp(1.25f,1.98f,impact));
            float show = Ramp(0,.48f,elapsed);
            float face = Ramp(.48f,1.43f,t)*(1-Ramp(2.98f,4.69f,t));
            float dance = bass ? Sin(9.2f*t) : Sin(2.91f*t);
            float left = -.39f-.21f*wind+.21f*reach;
            float right = 2.36f+(ice?.31f:.55f)*fallen;
            float bounce = bass ? .12f*Abs(dance) : .04f*dance;
            float lift = Sin(PI*Clamp01(impact/.62f))*(bass?1.19f:ice?.23f:.75f);
            var a = _lead.transform;
            a.localScale = Vector3.one* .76f*(.77f+.23f*show);
            a.localPosition = new Vector3(left,Ground+bounce-.16f*wind,8);
            a.localRotation = Quaternion.Euler(0,186-61*face+8*Sin(t*1.2f)+(1-show)*32,
                -3*dance+11*wind-reach*7);
            _lead.Act(elapsed,wind,bass?.31f+.58f*reach+.17f*dance:reach,bass||ice);
            var b = _other.transform;
            right -= .46f*fallen*(ice?0:1);
            b.localScale = Vector3.one*.74f;
            b.localRotation = Quaternion.AngleAxis(-(ice?18:84)*fallen, Vector3.forward) * Quaternion.Euler(0,-134-28*kick,0);
            b.localPosition = new Vector3(right,Ground+lift+(ice?.09f:.4f)*fallen,8.3f);
            _other.Act(elapsed*.84f,0,.14f+.72f*kick,true);
            _shadow.rectTransform.anchoredPosition = new Vector2(180*left,-247);
            _shade.rectTransform.anchoredPosition = new Vector2(180*(right+(ice?0:.84f)*fallen),-246);
            _sky.SetVector("_Show",new Vector4(Theme,fire,kick,.5f+left/10.667f));
            _sky.SetFloat("_Clock",elapsed);
            var prop = _props[Theme];
            float appear = ice?Pulse(-.08f,.41f,1.76f,impact):Ramp(bass?.73f:1.16f,bass?1.31f:1.52f,t)*(1-Ramp(2.52f,3.07f,t));
            prop.localScale = Vector3.one*appear*(bass?.68f+.064f*dance:ice?.96f:.88f);
            prop.localPosition = ice ? new Vector3(right,Ground,7.75f)
                : bass ? new Vector3(left+1.33f,-.68f+Abs(dance)*.055f,7.8f)
                : _stage.transform.InverseTransformPoint(_lead.Paw) + new Vector3(.24f-.1f*Pulse(0,.07f,.32f,fire),.17f,-.08f);
            prop.localRotation = Quaternion.Euler(0,bass?-17:0,ice?0:bass?dance*5:11*wind+6*kick);
            Burst(fire,impact,flight,left,right,kick,ice,bass);
        }

        private void Burst(float fire,float impact,float flight,float left,float right,float kick,bool ice,bool bass)
        {
            float u = Clamp01(fire/flight);
            var from = new Vector2(180*(left+(ice?.58f:1.21f)),ice?-22:-42);
            if (!ice && !bass) from = (Vector2)_props[0].localPosition*180+Vector2.right*94;
            var to = new Vector2(180*right,-83);
            var projectile = Vector2.Lerp(from,to,u)+Vector2.up*(54*Sin(u*PI));
            _ball.color = new Color(.84f,.97f,1);
            _ball.enabled = !ice && !bass && fire>=0 && impact<0;
            _ball.rectTransform.anchoredPosition = projectile;
            _hit.rectTransform.anchoredPosition = to;
            _hit.rectTransform.sizeDelta = Vector2.one*(570*kick);
            _hit.color = Accent;
            for (int i=0;i<_rings.Length;i++)
            {
                var ring = _rings[i];
                float v = Clamp01((fire-i*.094f)/.68f);
                ring.rectTransform.anchoredPosition = Vector2.Lerp(from,to,v);
                ring.color = i%2==0?Accent:Color.white;
                ring.rectTransform.sizeDelta = new Vector2(bass?99:ice?183:68, (bass?650:ice?230:97)*Sin(PI*v));
                ring.enabled = v>0 && v<1;
            }
            for (int i=0;i<_particles.Length;i++)
            {
                float age = (impact-.045f*(i%4))/.86f;
                bool trail = i<20;
                if (trail) age = (fire-.033f*i)/(ice?.62f:.46f);
                var p = _particles[i];
                p.enabled = age>0 && age<1;
                if (!p.enabled) continue;
                float phase = i*2.39996f;
                float glow = Sin(PI*age);
                float radius = (140+19*(i%7))*(1-(1-age)*(1-age));
                p.rectTransform.anchoredPosition = trail ?
                    Vector2.Lerp(from,to,age)+Vector2.up*(Sin(phase)*age*(ice?158:64)+38*glow)
                    : to+new Vector2(Cos(phase)*radius,Sin(phase)*radius+116*glow-age*age*145);
                p.rectTransform.localRotation = Quaternion.Euler(0,0,phase*35+age*204);
                p.rectTransform.sizeDelta = Vector2.one*((i%3==0?63:33)*glow);
                p.color = i%3==0?Color.white:Accent;
            }
        }

        private void OnDisable()
        {
            if (_stage) _stage.SetActive(false);
            if (_lens) _lens.targetTexture = null;
            if (_actors) _actors.texture = null;
            if (_target) RenderTexture.ReleaseTemporary(_target);
            _target = null;
        }

        private void OnDestroy()
        {
            if (_stage) Destroy(_stage);
            if (_sky) Destroy(_sky);
            if (_snowOrb) { Destroy(_snowOrb.texture); Destroy(_snowOrb); }
        }
    }
}
