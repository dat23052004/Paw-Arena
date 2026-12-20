using UnityEngine;
using UnityEngine.UI;
using static PawArena.UI.PlazaStyle;

namespace PawArena.Bootstrap
{
    // Rays taper to transparent before the card edge. Different speeds avoid a rigid rotating disk.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PlazaRadiance : MaskableGraphic
    {
        private float _seed;
        private RectTransform _halo;
        private Image[] _sparks;
        private float _time;

        public static PlazaRadiance Create(Transform parent, float x,float y,float w,float h,Color tint, float phase)
        {
            var root=Rect(parent,"Aurora",x,y,w,h);
            var fx=root.gameObject.AddComponent<PlazaRadiance>();
            fx.raycastTarget=false;
            fx.color=tint;
            fx._seed=phase;
            var halo=Graphic(root,"Bloom",Art("Halo"),0,0,w*.94f,h*.94f);
            halo.preserveAspect=false;
            halo.color=tint;
            fx._halo=halo.rectTransform;
            var core=Graphic(halo.transform,"Light",Art("Halo"),0,0,w*.58f,h*.73f);
            core.preserveAspect=false;
            core.color=new Color(1,1,.95f,.89f);
            fx._sparks=new Image[9];
            for (int i=0;i<fx._sparks.Length;i++)
                fx._sparks[i]=Graphic(root,"Glimmer",Art("FrostSpark"),0,0,w*.07f,w*.08f);
            return fx;
        }

        private void Update()
        {
            _time=Time.unscaledTime+_seed;
            _halo.localScale=Vector3.one*(.96f+.085f*Mathf.Sin(_time*2.65f));
            var size=rectTransform.rect.size;
            for(int i=0;i<_sparks.Length;i++)
            {
                float u=Mathf.Repeat(_time*(.28f+.042f*(i%4))+i*.613f,1);
                float wave=Mathf.Sin(Mathf.PI*u);
                float x=(i%2==0 ? -1 : 1)*(.16f+.071f*(i%4))+.043f*Mathf.Sin(i+u*5);
                var rt=_sparks[i].rectTransform;
                rt.anchoredPosition=new Vector2(x*size.x,(u-.5f)*.81f*size.y);
                rt.localScale=Vector3.one*(wave*wave*(.49f+.4f*Mathf.Sin(9*u+i))+.07f);
                rt.localRotation=Quaternion.Euler(0,0,22*wave);
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var extent=rectTransform.rect.size*.49f;
            for(int i=0;i<28;i++)
            {
                float t=_time*(i%2==0?.22f:-.135f);
                float a=i*2.39996f+t+.036f*Mathf.Sin(i+_time*1.22f);
                float pulse=.5f+.5f*Mathf.Sin(i*12.31f+_time*1.95f);
                float length=.78f+.21f*pulse;
                float arc=.045f+.063f*Mathf.Sin(i*3.71f)*Mathf.Sin(i*3.71f);
                var c=color;
                c.a*=.18f+pulse*.32f;
                int n=vh.currentVertCount;
                vh.AddVert(Vector3.zero,c,Vector2.zero);
                for(int k=-1;k<=1;k++)
                {
                    float theta=a+arc*k;
                    var pos=Vector2.Scale(extent,new Vector2(Mathf.Cos(theta),Mathf.Sin(theta)));
                    vh.AddVert(pos*.37f,k==0 ? c : Color.clear,Vector2.zero);
                    vh.AddVert(pos*length,Color.clear,Vector2.zero);
                }
                for(int k=n+1;k<=n+3;k+=2)
                {
                    vh.AddTriangle(n,k,k+2);
                    vh.AddTriangle(k,k+1,k+2);
                    vh.AddTriangle(k+2,k+1,k+3);
                }
            }
        }
    }
}
