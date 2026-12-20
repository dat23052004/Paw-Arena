using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using TMPro;
using PawArena.Bootstrap;
using PawArena.LiveEvents;
using PawArena.Gameplay.Inventory;
using PawArena.Gameplay.Maps;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

/// <summary>Builds a modular snow plaza. Geometry is batched per landmark, never generated in gameplay.</summary>
public static partial class WinterPlazaBaker
{
    const string Base = "Assets/_Project/";
    const string Out = Base + "Prefabs/Maps/";
    const string Library = Out + "WinterPlazaGeometry.asset";
    const string Prefab = Out + "PF_WinterPlaza.prefab";
    const int Ice=0x80DFF9, White=0xF8FBFF, Frost=0xC0E7FF, Gold=0xFFB01B, Lemon=0xFFE070,
        Red=0xD70F38, Pink=0xFF4864, Green=0x009C82, Navy=0x112450, Steel=0x213C69,
        Wood=0x81354A, Pine=0x07515B, Ink=0x101B38, Mint=0x27F4CB;
    const float Tau = PI*2;
    static readonly int[] Candy={Pink,Lemon,Mint,0x4DB4FF};
    static readonly List<Vector3> Vertices=new(), Normals=new();
    static readonly List<Color32> Colors=new();
    static readonly List<int> Faces=new();
    static Transform root, group;
    static Material paint;
    static TMP_FontAsset font;
    static int meshId;
    static readonly List<(Vector3 p,int c,float radius,byte phase)> Lights=new();
    static void Glow(Vector3 pos,int color,float r)=>Lights.Add((group.TransformPoint(pos),color,r,255));
    static void Lanterns()
    {
        var vertices=new List<Vector3>();var uv=new List<Vector2>();
        foreach(var lamp in Lights)
        {
            int start=vertices.Count;
            for(int i=0;i<4;i++)
            {
                vertices.Add(lamp.p);
                Colors.Add(Tint(lamp.c,lamp.phase));uv.Add(new Vector2(i<2?-1:1,i%2==0?-1:1)*lamp.radius);
            }
            Tri(start,start+1,start+2);Tri(start+2,start+1,start+3);
        }
        var mesh=new Mesh{name="Fairy lights"};
        mesh.SetVertices(vertices);mesh.SetColors(Colors);mesh.SetUVs(0,uv);mesh.SetTriangles(Faces,0);
        AssetDatabase.AddObjectToAsset(mesh,Library);
        var lights=Child("Fairy lights",root,Vector3.zero).gameObject;
        lights.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=lights.AddComponent<MeshRenderer>();renderer.sharedMaterial=MaterialFor("Lanterns");
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        Colors.Clear();Faces.Clear();
    }
    static Vector3 P(float x,float y,float z=0)=>new(x,y,z);
    static Vector3 Y(float y)=>Vector3.up*y;
    static Color32 Tint(int c, byte mode=255)=>new((byte)(c>>16),(byte)(c>>8),(byte)c,mode);
    static Vector3 Circle(float a)=>P(Cos(a),0,Sin(a));
    static Vector3 Dial(float a)=>P(Sin(a),Cos(a));
    static int V(Vector3 v,Vector3 n,int c,byte mode=255)
    {
        Vertices.Add(v);Normals.Add(n);Colors.Add(Tint(c,mode));return Vertices.Count-1;
    }
    static void Tri(int a,int b,int c){Faces.Add(a);Faces.Add(b);Faces.Add(c);}
    static void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int color,byte mode=255)
    {
        Vector3 n=Vector3.Cross(b-a,c-a).normalized;
        int k=V(a,n,color,mode);V(b,n,color,mode);V(c,n,color,mode);V(d,n,color,mode);
        Tri(k,k+1,k+2);Tri(k,k+2,k+3);
    }
    static void Box(Vector3 p,Vector3 size,int c,float tilt=0,float yaw=0,byte mode=255)
    {
        var q=Quaternion.Euler(0,yaw,tilt);
        Vector3 x=q*Vector3.right*size.x*.5f,y=q*Y(size.y*.5f),z=q*Vector3.forward*size.z*.5f;
        void Side(Vector3 a,Vector3 b,Vector3 h)
        {
            Quad(p+h-a-b,p+h+a-b,p+h+a+b,p+h-a+b,c,mode);
            Quad(p-h-a-b,p-h-a+b,p-h+a+b,p-h+a-b,c,mode);
        }
        Side(x,y,z);Side(y,z,x);Side(z,x,y);
    }
    static void Join(int k,int n)
    {
        for(int j=0;j<n;j++){
            int a=k+j,b=k+(j+1)%n;
            Tri(a,a+n,b);Tri(b,a+n,b+n);
        }
    }
    static void Ball(Vector3 p,float r,int c,int n=10,byte mode=175)=>Oval(p,Vector3.one*r,c,n,mode);
    static void Oval(Vector3 p,Vector3 r,int c,int n=16,byte mode=175,float tilt=0)
    {
        int rows=n/2;
        Quaternion rot=Quaternion.Euler(0,0,tilt);
        for(int i=0;i<=rows;i++)
        {
            float a=PI*(i/(float)rows-.5f);
            int k=Vertices.Count;
            for(int j=0;j<n;j++)
            {
                var dir=Circle(Tau*j/n)*Cos(a)+Y(Sin(a));
                V(p+rot*Vector3.Scale(dir,r),rot*P(dir.x/r.x,dir.y/r.y,dir.z/r.z).normalized,c,mode);
            }
            if(i>0) Join(k-n,n);
        }
    }
    static void Drum(Vector3 p,float r,float height,int c,float top=-1,int n=32,byte mode=255)
    {
        if(top<0)top=r;
        int k=Vertices.Count;
        for(int i=0;i<2;i++) for(int j=0;j<n;j++)
        {
            var dir=Circle(Tau*j/n);
            V(p+dir*(i==0?r:top)+Y(height*i),(dir*height+Y(r-top)).normalized,c,mode);
        }
        Join(k,n);
        for(int i=0;i<2;i++)
        {
            int b=Vertices.Count;
            for(int j=0;j<n;j++)V(p+Circle(Tau*j/n)*(i==0?r:top)+Y(i*height),Y(i*2-1),c,mode);
            for(int j=1;j<n-1;j++)Tri(b,b+j+i,b+j+1-i);
        }
    }
    static void Tube(Vector3 a,Vector3 b,float r,int c,int n=8,byte mode=255)
    {
        var axis=(b-a).normalized;
        var u=Vector3.Cross(axis,Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized;
        var v=Vector3.Cross(u,axis);
        int k=Vertices.Count;
        for(int i=0;i<2;i++) for(int j=0;j<n;j++){
            var d=u*Cos(Tau*j/n)+v*Sin(Tau*j/n);
            V((i==0?a:b)+d*r,d,c,mode);
        }
        Join(k,n);
    }
    static void Ring(Vector3 p,float r,float w,int c,int n=48,byte mode=255)
    {
        for(int i=0;i<n;i++){
            var a=Circle(Tau*i/n);var b=Circle(Tau*(i+1)/n);
            Quad(p+a*r,p+a*(r-w),p+b*(r-w),p+b*r,c,mode);
        }
    }
    static Transform Child(string name,Transform parent,Vector3 pos,float yaw=0)
    {
        var t=new GameObject(name).transform;t.SetParent(parent,false);
        t.localPosition=pos;t.localRotation=Quaternion.Euler(0,yaw,0);return t;
    }
    static Transform Begin(string name,Vector3 pos,float yaw=0,Transform parent=null)
    {
        Flush();
        return group=Child(name,parent??root,pos,yaw);
    }
    static void Flush()
    {
        if(Vertices.Count==0)return;
        var mesh=new Mesh{name=group.name+" "+(++meshId)};
        if(Vertices.Count>65534)mesh.indexFormat=IndexFormat.UInt32;
        mesh.SetVertices(Vertices);mesh.SetNormals(Normals);mesh.SetColors(Colors);mesh.SetTriangles(Faces,0);
        AssetDatabase.AddObjectToAsset(mesh,Library);
        group.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=group.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=paint;
        if(group.name=="Ice court")renderer.shadowCastingMode=ShadowCastingMode.Off;
        Vertices.Clear();Normals.Clear();Colors.Clear();Faces.Clear();
    }
    static void Solid(Vector3 p,Vector3 size)
    {
        var box=group.gameObject.AddComponent<BoxCollider>();box.center=p;box.size=size;
    }
    static TextMeshPro Label(string value,Vector3 pos,float width,float h,int color,float size=5)
    {
        var text=Child("Sign",group,pos).gameObject.AddComponent<TextMeshPro>();
        text.font=font;
        text.rectTransform.sizeDelta=new Vector2(width,h);
        text.alignment=TextAlignmentOptions.Center;
        text.color=Tint(color);text.enableAutoSizing=true;text.fontSizeMin=.6f;text.fontSizeMax=size;
        text.textWrappingMode=TextWrappingModes.NoWrap;
        text.text=value;text.raycastTarget=false;
        return text;
    }
    static void Star(Vector3 p,float r,int c)
    {
        for(int i=0;i<10;i++){
            Vector3 a=Dial(i*PI/5)*r*(i%2==0?1:.46f),b=Dial((i+1)*PI/5)*r*(i%2==1?1:.46f);
            var front=p+P(0,0,-.31f*r);
            var n=Vector3.Cross(p+a-front,p+b-front).normalized;
            Tri(V(front,n,c,90),V(p+a,n,c,90),V(p+b,n,c,90));
            Quad(p+b,p+a,p+a+P(0,0,.12f*r),p+b+P(0,0,.12f*r),Gold);
        }
    }
    static void Gift(Vector3 p,float w,int c,int ribbon)
    {
        Box(p+Y(.41f*w),P(1,.82f,1)*w,c);
        Box(p+Y(.78f*w),P(1.07f,.18f,1.07f)*w,c);
        Box(p+Y(.45f*w),P(.16f,.9f,1.09f)*w,ribbon);
        Box(p+Y(.45f*w),P(1.09f,.9f,.16f)*w,ribbon);
        foreach(int sign in new[]{-1,1})
            Oval(p+P(.17f*sign,1)*w,P(.23f,.115f,.11f)*w,ribbon,10,160,sign*32);
        Ball(p+Y(.94f*w),.115f*w,ribbon);
    }
    static void Cane(Vector3 p,float h,int sign)
    {
        Vector3 prev=p;
        for(int i=1;i<=20;i++)
        {
            float a=(i-10)*PI/10;
            var next=p+(i<=10?Y(.78f*i/10):P(sign*.19f*(1-Cos(a)),.78f+.19f*Sin(a)))*h;
            Tube(prev,next,.051f*h,i%2==0?Red:White,10);
            prev=next;
        }
        Ball(prev,.052f*h,White);
    }
    static void Tree(float x,float z,float h)
    {
        Begin("Evergreen",P(x,0,z),Atan2(x,z)*Rad2Deg);
        Solid(Y(h*.21f),P(.28f,.42f,.28f)*h);
        Drum(Vector3.zero,.052f*h,.29f*h,Wood,-1,10);
        const int n=40;
        for(int tier=0;tier<5;tier++)
        {
            float y=.095f+tier*.157f;
            float r=(1-y)*.214f+.058f;
            float height=Min(1-y,.355f);
            void Bough(float offset,float width,int c,bool snow)
            {
                for(int row=0;row<5;row++)
                {
                    int k=Vertices.Count;
                    for(int j=0;j<n;j++)
                    {
                        float a=Tau*j/n;
                        float fold=Cos(a*8+tier*1.6f);
                        float t=row==0?0:row==1?.015f:row==2?.1f:row==3?.46f:1;
                        float w=row==0?.16f:row==1?.92f:row==2?1:row==3?.53f:.001f;
                        float drop=(.024f*fold+.009f*Cos(a*4))*(1-t)*(snow?1.3f:1);
                        var dir=Circle(a);
                        var point=dir*(w*width*(1+.065f*fold))+Y(y+offset+t*(height-offset)+drop);
                        V(point*h,(dir+Y(row<2?-.9f:row==2?.06f:.62f)).normalized,c);
                    }
                    if(row>0)Join(k-n,n);
                }
            }
            Bough(0,r,tier%2==0?Pine:0x05715F,false);
            Bough(.057f,r*.90f,White,true);
            for(int j=0;j<13-tier;j++)
            {
                float a=Tau*j/(13-tier)+tier;
                var q=(Circle(a)*(r*.99f)+Y(y+.017f+.018f*Cos(8*a+tier*1.6f)))*h;
                float rad=.023f*h;
                if(j%2==1)Glow(q+P(0,0,-rad),Candy[(j+tier)%4],rad*3.5f);
                Ball(q,rad,Candy[(j+tier)%4],10,j%2==0?(byte)155:(byte)0);
                Ball(q+P(-.38f,.52f,-.67f)*rad,.235f*rad,White,6,0);
            }
        }
        Star(Y(h*1.025f),.092f*h,Lemon);
        Glow(Y(1.035f*h)+P(0,0,-.29f),Lemon,.158f*h);
        Oval(Y(.09f),P(.22f,.039f,.22f)*h,White,16,255);
        Gift(P(-.14f,0,-.17f)*h,.135f*h,Red,Lemon);
        Gift(P(.05f,0,-.19f)*h,.12f*h,Green,Lemon);
        Gift(P(.17f,0,-.12f)*h,.085f*h,Gold,Red);
    }
    // Keep the light strip below the walking surface so the horizon stays clear.
    static void PlatformEdge()
    {
        Box(Y(-1.95f),P(40,3.62f,40),0x154E9A);
        Box(Y(-3.94f),P(39.84f,.36f,39.84f),0x0C295B);
        Box(Y(-.075f),P(40,.13f,40),White);
        Box(Y(-.49f),P(40.04f,.68f,40.04f),0x053E53);
        Box(Y(-.84f),P(40.06f,.045f,40.06f),Gold);
        for(int side=0;side<4;side++)
        {
            var rot=Quaternion.Euler(0,side*90,0);
            for(int j=0;j<48;j++)
            {
                var bulb=rot*P((j-23.5f)*(40f/48),-.48f,20.055f);
                int color=Candy[j%Candy.Length];
                Ball(bulb,.105f,color,8,0);
                Glow(bulb+rot*P(0,0,.09f),color,.55f);
            }
        }
    }

    static void WelcomeMat()
    {
        Begin("Welcome mat",P(0,0,-18.8f));
        Box(Y(.006f),P(15,.012f,1.36f),Gold);
        Box(Y(.015f),P(14.94f,.008f,1.21f),0xAC0F32);
        for(int i=-8;i<=8;i++)
        {
            var p=P(.84f*i,.021f);
            Quad(p+P(-.28f,0),p+P(0,0,.3f),p+P(.28f,0),p-P(0,0,.3f),i%2==0?White:Lemon);
        }
        foreach(int side in new[]{-1,1})
        {
            Cane(P(7.91f*side,0),2.62f,-side);
            Gift(P(7.25f*side,0,.19f),.75f,Red,Gold);
            Gift(P(6.7f*side,0,-.19f),.5f,Green,Lemon);
        }
    }

    static void Plaza()
    {
        Begin("Ice court",Vector3.zero);
        PlatformEdge();
        Solid(Y(-.5f),P(40,1,40));
        for(int x=-10;x<10;x++)for(int z=-10;z<10;z++)
        {
            var p=P(x*2+1,0,z*2+1);
            if(p.magnitude<4)continue;
            Quad(p+P(-1,0,-1),p+P(-1,0,1),p+P(1,0,1),p+P(1,0,-1),(x+z)%2==0?0xD4E9ED:0xE1F1F4);
        }
        Drum(Y(-.016f),6,.023f,0x51CDE7,-1,80);
        Ring(Y(.009f),6,.15f,0x188FB4,80);
        Ring(Y(.012f),5.72f,.18f,0x47FFF5,80,0);
        for(int j=0;j<8;j++)
        {
            var d=Circle(Tau*j/8);var b=Vector3.Cross(d,Vector3.up);
            void Stripe(Vector3 a,Vector3 end,float w)
            {
                var s=Vector3.Cross((end-a).normalized,Vector3.up)*w;
                Quad(a-s,a+s,end+s,end-s,White);
            }
            Vector3 At(float length,float drift=0)=>d*length+b*drift+Y(.016f);
            Stripe(At(2.48f),At(4.9f),.087f);
            foreach(int side in new[]{1,-1}){
                Stripe(At(3.1f),At(3.94f,.73f*side),.087f);
                Stripe(At(3.94f),At(4.6f,.57f*side),.078f);
            }
            Drum(At(5.13f),.115f,.006f,White,-1,8);
        }
        Oval(P(0,.017f,-.43f),P(1.08f,.008f,.83f),White,24,255);
        for(int i=0;i<4;i++)
        {
            float a=(i-1.5f)*.71f;
            Oval(P(1.31f*Sin(a),.018f,1.32f*Cos(a)),P(.32f,.009f,.375f),White,16,255);
        }
        WelcomeMat();
        SnowCat();
        Tree(-1.95f,18.31f,9.4f);
        Tree(4.17f,18.31f,9.8f);
        Tree(-16.2f,16.1f,9.55f);
        Begin("Board decorations",Vector3.zero);
        Gift(P(-11.63f,0,11.05f),.94f,Red,Lemon);
        Gift(P(-12.35f,0,10.99f),.65f,Green,Lemon);
        Gift(P(10.09f,0,13.64f),.96f,Red,Gold);
        Oval(P(10.75f,.29f,14.05f),P(.82f,.51f,.71f),White,18,255);
        foreach(int side in new[]{-1,1})
        {
            if(side>0)Tree(side*17.25f,17.25f,9.1f);
            Tree(side*17.25f,-17.25f,7.6f);
        }
    }
    static void Pad(float r,int c,bool solid=true)
    {
        Drum(Vector3.zero,r,.19f,Navy,r*.96f,48);
        Drum(Y(.17f),r*.96f,.09f,Gold,r*.96f,48);
        Drum(Y(.26f),r*.93f,.09f,c,r*.93f,48,175);
        Ring(Y(.36f),r*.86f,.06f,White,48,0);
        Ring(Y(.018f),r+.48f,.04f,c,48,0);
        if(!solid)return;
        // Rounded collision protects the display model without a snagging box corner.
        var bumper=group.gameObject.AddComponent<CapsuleCollider>();
        bumper.center=Y(1.6f);bumper.height=3.2f;bumper.radius=r*.91f;
    }
    static void Rim(Vector3 center,float radius,float width,int c,int n=64)
    {
        for(int i=0;i<n;i++){
            var a=Dial(i*Tau/n);var b=Dial((i+1)*Tau/n);
            Quad(center+a*radius,center+b*radius,center+b*(radius-width),center+a*(radius-width),c,150);
        }
    }
    // The cap and curled sweet share a tapering, curved cross section.
    static void Crown(bool cap)
    {
        const int steps=48, sides=24;
        Vector3 At(float t)
        {
            if(cap)
            {
                float u=1-t;
                return P(-1.37f,6.11f)*u*u+P(-3.88f,9.43f)*2*u*t+P(-3.76f,5.94f)*t*t;
            }
            float a=3.43f-4.49f*t;
            float r=1.38f-.56f*t;
            return P(2.594f+1.12f*r*Cos(a),6.33f+r*Sin(a),-.26f*t);
        }
        for(int i=0;i<=steps;i++)
        {
            float t=(float)i/steps;
            var forward=(At(t+.001f)-At(t-.001f)).normalized;
            var side=Vector3.Cross(forward,Vector3.forward);
            float r=cap?Lerp(1.03f,.063f,t):Lerp(.69f,.085f,t);
            bool stripe=!cap && i%6<=1;
            int k=Vertices.Count;
            for(int j=0;j<sides;j++)
            {
                float a=Tau*j/sides;
                var n=side*Cos(a)+Vector3.forward*Sin(a);
                V(At(t)+n*(r+(stripe?.023f:0)),n,cap?Red:stripe?0xFF6A0B:0x381225,stripe?(byte)0:(byte)255);
            }
            if(i>0)Join(k-sides,sides);
        }
        if(cap)
        {
            var bell=At(1)-Y(.22f);
            Ball(bell,.335f,Gold,20);
            Drum(bell-Y(.105f),.35f,.086f,Lemon);
            Ball(bell+P(0,-.177f,-.271f),.069f,Ink);
            var embroidery=P(-2.17f,6.95f,-.933f);
            for(int i=0;i<6;i++)
            {
                Vector3 d=Dial(i*PI/3),b=Dial(i*PI/3+PI*.5f);
                Tube(embroidery,embroidery+d*.293f,.018f,Lemon,6,0);
                for(int sign=-1;sign<=1;sign+=2)
                    Tube(embroidery+d*.132f,embroidery+d*.22f+b*(sign*.085f),.015f,Lemon,6,0);
            }
            for(int i=0;i<11;i++)
            {
                var p=Dial(-.133f-.077f*i)*3.079f+Y(3.55f);
                Ball(p+P(0,0,-.918f),.257f,White,16,255);
            }
        }
        else { Ball(At(1),.091f,0x381225,16);Ball(At(0),.496f,0x381225,20); }
    }

    static void Bezel(Vector3 center)
    {
        // The flat inner lip stops at the edge of the six-sector dial.
        Oval(center,P(3.364f,3.364f,.458f),0x580B2D,72);
        Rim(center+P(0,0,-.363f),3.384f,.75f,Gold,96);
        Rim(center+P(0,0,-.394f),3.326f,.624f,0x480B20,96);
        Rim(center+P(0,0,-.452f),2.759f,.112f,Lemon,96);
        const int count=32;
        for(int i=0;i<count;i++)
        {
            float a=Tau*(i+.5f)/count;
            var d=Dial(a);
            bool warm=i>=count/2;
            int enamel=warm?0xAC0A24:0x31122E;
            int lamp=warm?0xFFED49:0xFF4909;
            for(int j=0;j<4;j++)
            {
                float u=a+Tau*(j-2)/128;
                var b=Dial(u);
                var c=Dial(u+Tau/128);
                var f=center+P(0,0,-.419f);
                Quad(f+b*3.263f,f+c*3.263f,f+c*2.746f,f+b*2.746f,enamel,158);
                var edge=center+P(0,0,-.36f);
                Quad(edge+b*3.376f,edge+b*3.376f+P(0,0,.52f),
                    edge+c*3.376f+P(0,0,.52f),edge+c*3.376f,i%2==0?enamel:Gold,170);
            }
            var p=center+d*3.008f+P(0,0,-.44f);
            Oval(p,P(.185f,.185f,.08f),warm?Gold:0xBB6533,16);
            Oval(p+P(0,0,-.044f),P(.154f,.154f,.087f),Ink,16);
            Oval(p+P(0,0,-.092f),P(.123f,.123f,.089f),lamp,16,51);
            Lights.Add((group.TransformPoint(p+P(0,0,-.217f)),lamp,.491f,(byte)RoundToInt(a/Tau*254)));
            var split=Dial(Tau*i/count);
            var jewel=center+split*3.004f+P(0,0,-.47f);
            var tangent=Dial(Tau*i/count+PI*.5f);
            Quad(jewel+split*.094f,jewel+tangent*.046f,jewel-split*.094f,jewel-tangent*.046f,
                warm?Lemon:0xFF762B,158);
            if(!warm && i>=4 && i<=12 && i%2==0)
            {
                // Dark facets and an ember seam project beyond the right rim.
                var axis=Dial(a+PI*.5f);
                var foot=center+d*3.29f;
                var left=foot+axis*.321f;
                var right=foot-axis*.321f;
                var tip=foot+d*.487f;
                var ridge=foot+d*.18f+P(0,0,-.333f);
                void Facet(Vector3 v,Vector3 w,Vector3 x,int tint)
                {
                    var normal=Vector3.Cross(w-v,x-v).normalized;
                    Tri(V(v,normal,tint,155),V(w,normal,tint,155),V(x,normal,tint,155));
                }
                Facet(left,ridge,tip,0x291635);
                Facet(right,tip,ridge,0x532238);
                Facet(left,right,ridge,0x270E2D);
                Facet(left,tip,right,0x381831);
                Tube(ridge,tip,.019f,Ember,6,0);
            }
        }
    }

    // The trim is drawn in frame coordinates, then centred on its own hinge before batching.
    static void Hinge(Transform part,Vector3 anchor)
    {
        for(int i=0;i<Vertices.Count;i++)Vertices[i]-=anchor;
        part.localPosition=anchor;
        Flush();
    }

    static void Headpiece(Transform frame,bool cap)
    {
        var part=Begin(cap?"Santa cap":"Ember curl",Vector3.zero,0,frame);
        Crown(cap);
        var origin=cap?P(-1.37f,6.11f):P(1.32f,5.87f);
        Hinge(part,origin);
        part.localPosition+=Y(cap?.194f:.337f);
        Sway(part,cap?P(1.5f,1.2f,3.55f):P(1.4f,-1.5f,3.1f),cap?3.76f:4.25f,cap?.45f:2.87f);
    }

    static void CandyStaff(Transform frame)
    {
        var staff=Begin("Holly cane",P(-2.37f,.195f,-.887f),0,frame);
        staff.localRotation=Quaternion.Euler(0,0,19);
        Sway(staff,P(1,0,2.25f),3.35f,.83f);
        // Duplicate only the colour boundaries, keeping the normals continuous around the hook.
        const int sides=18;
        const float straight=3.228f, bend=.778f, radius=.219f;
        for(int stripe=0;stripe<18;stripe++)
        {
            for(int step=0;step<=5;step++)
            {
                float u=stripe+step/5f;
                float a=Max(0,u-10)*PI/8;
                var p=Y(straight*Min(1,u/10))+P(bend*(Cos(a)-1),bend*Sin(a));
                var edge=Dial(PI*.5f-a);
                int k=Vertices.Count;
                for(int j=0;j<sides;j++)
                {
                    float arc=Tau*j/sides;
                    var n=edge*Cos(arc)+Vector3.forward*Sin(arc);
                    V(p+n*radius,n,stripe%2==0?Red:White,171);
                }
                if(step>0)Join(k-sides,sides);
            }
        }
        Ball(P(-2*bend,straight),radius,White,18,171);
        var holly=P(0,1.976f,-.205f);
        for(int i=-1;i<=1;i++)
            Oval(holly+P(.28f*i,i==0?.32f:.17f),P(.156f,.373f,.097f),i==1?Pine:Green,16,171,-i*58);
        for(int i=0;i<3;i++)
            Ball(holly+Dial(i*Tau/3)*.164f+P(0,0,-.101f),.163f,Red,16);
    }

    static void MovingChain(Transform frame,Vector3 center)
    {
        // A heavy two-tone chain, with alternating links twisted out of the dial plane.
        Vector3 Chain(float t)
        {
            float a=.76f+1.703f*t;
            return center+Dial(a)*(3.32f+.81f*Sin(PI*t))+P(.23f*Sin(PI*t),0,-.55f);
        }
        var pin=Chain(0);
        var rail=Begin("Wheel chain",Vector3.zero,0,frame);
        for(int i=0;i<=12;i++)
        {
            float t=i/12f;
            var p=Chain(t);
            var tangent=(Chain(t+.01f)-Chain(t-.01f)).normalized;
            var axis=Vector3.Cross(Vector3.forward,tangent);
            if(i%2!=0)axis=.48f*axis+.877f*Vector3.forward;
            Sweep(u=>p+tangent*(.351f*Cos(Tau*u))+axis*(.187f*Sin(Tau*u)),u=>.083f,24,i%2==0?0x455280:0x839AC4);
        }
        var lockPin=Chain(.503f)+P(0,.06f,-.137f);
        Hinge(rail,pin);
        Sway(rail,(Chain(1)-pin).normalized*9f,3.61f,1.02f);
        var padlock=Begin("Brass lock",Vector3.zero,0,rail);
        Sweep(u=>lockPin+P(.276f*Cos(PI*u),.39f*Sin(PI*u)-.37f),u=>.078f,22,Gold);
        var key=lockPin-Y(.672f);
        Badge(key,.951f,.798f,.156f,Gold);
        Badge(key+P(0,0,-.074f),.839f,.681f,.127f,0x510E32);
        Ball(key+P(0,.08f,-.139f),.109f,Lemon,16,0);
        Box(key+P(0,-.092f,-.153f),P(.133f,.224f,.051f),Lemon,0,0,0);
        Hinge(padlock,lockPin);
        padlock.localPosition-=pin;
        Sway(padlock,P(3,0,7.5f),2.94f,2.1f);
    }

    static Transform Wheel()
    {
        Transform frame=Begin("Winter Wheel",P(16,0,6.25f),66);
        Solid(Y(3),P(5.6f,6,1.5f));
        Pad(2.38f,Red);
        Box(P(0,2.3f,.33f),P(.92f,4.2f,.6f),Wood);
        var center=Y(3.55f);
        Bezel(center);
        // A paired holly clasp secures the right curl to the frame.
        var clasp=P(1.78f,6.22f,-.674f);
        Oval(clasp+P(.392f,.197f),P(.543f,.207f,.16f),Green,20,170,27);
        Oval(clasp+P(.498f,-.12f),P(.53f,.192f,.17f),Pine,20,170,-14);
        Oval(clasp+P(-.086f,.288f),P(.192f,.465f,.15f),Pine,20,170,28);
        for(int j=0;j<3;j++)Ball(clasp+Dial(j*Tau/3)*.179f+P(.055f,0,-.204f),.191f,Red,18);
        // Layered trim around the bottom plinth.
        Drum(Y(.014f),2.68f,.078f,Gold,-1,56);
        Drum(Y(.087f),2.64f,.142f,0xA3072A,2.613f,56);
        Drum(Y(.226f),2.615f,.073f,Lemon,-1,56);
        Drum(Y(.295f),2.596f,.102f,White,2.56f,56);
        for(int i=-4;i<=4;i++)
        {
            float a=i*.24f;
            Star(P(2.65f*Sin(a),.16f,-2.65f*Cos(a)),.077f,Lemon);
        }
        WheelTrim();
        var prompt=Caption("Spin",P(0,.84f,-2.948f),1.79f,.8f,White,6.88f);
        Caption("Winter Wheel",P(0,9.18f,-.27f),6.35f,.91f,White,7.4f);
        Caption("Spin now",P(0,8.46f,-.27f),4.34f,.566f,Lemon,4.85f);
        // Fixed arrow sits in front of the disc, leaving room for the prize labels.
        for(int i=0;i<2;i++)
        {
            var p=center+P(0,2.98f,-.92f-.015f*i);
            float w=i==0?.42f:.316f;
            Quad(p+P(-w,w*.5f),p+P(w,w*.5f),p+P(.025f,-w*1.52f),p+P(-.025f,-w*1.52f),i==0?Gold:Red);
        }
        Star(center+P(0,3.34f,-1),.509f,Lemon);
        Glow(center+P(0,3.34f,-1.2f),Lemon,.95f);

        Headpiece(frame,true);
        Headpiece(frame,false);
        CandyStaff(frame);
        MovingChain(frame,center);

        var wheel=AssetDatabase.LoadAssetAtPath<LiveEventDefinition>(Base+"ScriptableObjects/LiveEvents/ChristmasEvent.asset").Wheels[0];
        var slots=new WinterWheelFace.Slot[wheel.Prizes.Count];
        Transform disc=Begin("Prize dial",center+P(0,0,-.49f),0,frame);
        float sector=Tau/slots.Length;
        for(int i=0;i<slots.Length;i++)
        {
            float a=i*sector;
            int color=i==0?0xB21C50:i==slots.Length-1?0x721FA3:i%2==0?0x06618D:0x152262;
            for(int j=-10;j<10;j++)
            {
                Vector3 v=Dial(a+j*sector/20),w=Dial(a+(j+1)*sector/20);
                Quad(v*.35f,v*2.657f,w*2.657f,w*.35f,color);
            }
            var edge=Dial(a-sector*.5f);
            Tube(edge*.44f,edge*2.65f,.029f,Gold);
            Star(Dial(a+.38f)*2.367f+P(0,0,-.045f),.082f,Lemon);
        }
        Oval(Vector3.zero,P(.592f,.592f,.135f),Gold,32);
        Oval(P(0,0,-.081f),P(.505f,.505f,.127f),0x96082A,32);
        Oval(P(0,-.1f,-.22f),P(.247f,.178f,.065f),Gold,16);
        for(int i=0;i<4;i++)
        {
            float angle=(i-1.5f)*.71f;
            Ball(P(.316f*Sin(angle),.276f*Cos(angle),-.207f),.09f,Lemon);
        }
        for(int i=0;i<slots.Length;i++)
        {
            var anchor=Begin("Reward "+i,Dial(sector*i)*1.647f+P(0,0,-.067f),0,disc);
            var icon=Child("Icon",anchor,P(0,.224f,-.08f)).gameObject.AddComponent<SpriteRenderer>();
            var pile=new SpriteRenderer[3];
            for(int j=0;j<pile.Length;j++)
            {
                var coin=Child("Coin "+j,anchor,Vector3.zero).gameObject.AddComponent<SpriteRenderer>();
                coin.shadowCastingMode=ShadowCastingMode.Off;
                coin.receiveShadows=false;
                coin.sortingOrder=-1-j;
                coin.color=new Color(1,.89f-j*.055f,.72f);
                pile[j]=coin;
            }
            icon.shadowCastingMode=ShadowCastingMode.Off;
            icon.receiveShadows=false;
            Box(P(0,-.562f,0),P(.55f,.334f,.047f),Ink);
            for(int s=-1;s<=1;s+=2)Oval(P(s*.275f,-.562f,0),P(.168f,.167f,.023f),Ink,16,255);
            slots[i]=new WinterWheelFace.Slot
            {
                Anchor=anchor,Icon=icon,Pile=pile,
                Title=Label("",P(0,-.262f,-.103f),1.26f,.245f,White,2.16f),
                Odds=Label("",P(0,-.563f,-.052f),.752f,.303f,White,2.59f)
            };
        }
        disc.gameObject.AddComponent<WinterWheelFace>().Configure(slots,prompt,wheel);
        return disc;
    }


    static Material gateway;

    static void Gateway(Transform parent,float radius,float y,int color)
    {
        var field=Begin("Halo",Y(y),0,parent);
        field.localScale=Vector3.one*radius;
        Quad(P(-1,0,-1),P(-1,0,1),P(1,0,1),P(1,0,-1),color);
        for(int i=0;i<64;i++)
        {
            var a=Circle(Tau*i/64)*.79f;
            var b=Circle(Tau*(i+1)/64)*.79f;
            Quad(a,a+Y(1),b+Y(1),b,color,0);
        }
        Flush();
        var renderer=field.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=gateway;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;
    }

    static void Sway(Transform piece,Vector3 angles,float period,float phase,float lift=0)
    {
        piece.gameObject.AddComponent<WinterOrnament>().Configure(angles,lift,period,phase);
    }

    static void Gate(string name,Vector3 position,float yaw,int tint,int title)
    {
        var station=Begin(name,position,yaw);
        Caption(name,Y(3.23f),4.86f,.91f,title,7.44f);
        Gateway(station,2.19f,.027f,tint);
        if(name=="Ranked") Cup(station);
        else for(int side=-1;side<=1;side+=2) Glove(station,side);
    }

    static void Cup(Transform station)
    {
        var cup=Begin("Champion cup",Y(.428f),0,station);
        Sway(cup,P(0,20,1.6f),4.4f,.15f,.074f);
        Drum(Vector3.zero,.665f,.116f,Ink,.61f,40,168);
        Drum(Y(.097f),.607f,.035f,Gold,-1,40,168);
        Drum(Y(.13f),.608f,.178f,Navy,.509f,40,168);
        Badge(P(0,.201f,-.569f),.484f,.166f,.051f,Gold);
        Drum(Y(.302f),.536f,.086f,Lemon,.481f,40,168);
        Drum(Y(.38f),.476f,.197f,Gold,.158f,40,168);
        Drum(Y(.566f),.146f,.392f,Gold,.112f,32,168);
        Oval(Y(.709f),P(.232f,.138f,.232f),Lemon,24);
        Oval(Y(1.37f),P(.728f,.537f,.728f),Gold,36);
        Drum(Y(1.245f),.705f,.875f,Gold,.906f,44,168);
        Drum(Y(2.075f),.922f,.125f,Lemon,-1,44,168);
        Drum(Y(2.194f),.822f,.009f,0xAC4908,-1,44);
        Drum(Y(2.201f),.695f,.009f,0x792B12,-1,44);
        for(int s=-1;s<=1;s+=2)
        {
            Sweep(t=>P(s*(.677f+.617f*Sin(PI*t)+.164f*t),1.082f+.879f*t+.166f*Sin(PI*t)),t=>.085f,28,Lemon);
            Ball(P(s*.72f,1.12f),.119f,Gold,12);
        }
        var seal=P(0,1.581f,-.786f);
        Oval(seal,P(.397f,.397f,.125f),Lemon,28);
        Oval(seal+P(0,0,-.051f),P(.341f,.341f,.118f),0x421580,28);
        Star(seal+P(0,0,-.176f),.296f,Lemon);
    }

    static void Glove(Transform station,int side)
    {
        var glove=Begin(side<0?"Left glove":"Right glove",P(.701f*side,1.49f,side*.078f),-side*13,station);
        glove.localRotation*=Quaternion.Euler(0,0,-side*12);
        Sway(glove,P(3,6,side*4),2.93f,side*.692f,.098f);
        Drum(Y(-1),.428f,.509f,0xAD0020,.469f,32,174);
        Drum(Y(-.954f),.446f,.335f,Ink,.478f,32,174);
        Drum(Y(-.986f),.459f,.043f,Gold,-1,32,168);
        Drum(Y(-.621f),.49f,.039f,Gold,-1,32,168);
        Badge(P(0,-.785f,-.452f),.447f,.237f,.054f,White);
        for(int i=-1;i<=1;i++)
            Box(P(.098f*i,-.784f,-.508f),P(.044f,.135f,.018f),Red,-24);
        Oval(Y(-.11f),P(.531f,.576f,.486f),0xC90022,26,170);
        Oval(Y(.362f),P(.648f,.714f,.645f),0xF31734,32,172);
        Oval(P(-side*.435f,-.111f,-.241f),P(.246f,.391f,.273f),0xEF1231,24,168,-side*31);
        Star(P(.016f,.287f,-.638f),.247f,Lemon);
    }

    // Extruded rounded rectangle with a bevel, facing local -Z.
    static void Badge(Vector3 center,float width,float height,float radius,int color,byte mode=175)
    {
        const int points=8;
        Vector3 Corner(int k,float r)
        {
            var quadrant=(k/points)%4;
            var offset=Dial((quadrant+.5f)*PI*.5f)*1.41421356f;
            return center+P(offset.x*(width*.5f-radius),offset.y*(height*.5f-radius))
                +Dial((quadrant+k%points/(points-1f))*PI*.5f)*r;
        }
        var front=P(0,0,-.045f);
        for(int i=0;i<4*points;i++)
        {
            var a=Corner(i,radius);
            var b=Corner(i+1,radius);
            var c=Corner(i,radius*.76f)+front;
            var d=Corner(i+1,radius*.76f)+front;
            Quad(a-front*2,b-front*2,b,a,color,mode);
            Quad(a,b,d,c,color,mode);
            var n=Vector3.back;
            Tri(V(center+front,n,color,mode),V(c,n,color,mode),V(d,n,color,mode));
        }
    }

    static void Garland(Vector3 origin,float length)
    {
        Vector3 At(float t)=>origin+P(.23f*Sin(PI*t),length*t,.12f*Sin(t*Tau));
        for(int i=0;i<13;i++)
        {
            float t=i/12f;
            var p=At(t);
            for(int s=-1;s<=1;s+=2)
                Oval(p+P(s*.16f,0),P(.139f,.39f,.155f),i%2==0?Pine:Green,10,255,-s*37);
            if(i%3==0)
            {
                var bead=p+P(.11f*Cos(i),0,-.21f);
                Ball(bead,.139f,i%2==0?Red:Gold,14);
            }
            else
            {
                var lamp=p+P(.21f*Sin(i*3.79f),0,-.237f);
                Ball(lamp,.067f,Lemon,8,0);
                Glow(lamp,Lemon,.46f);
            }
        }
    }

    static void WheelTrim()
    {
        Garland(P(-3.49f,1.02f,.23f),2.12f);
        for(int s=-1;s<=1;s+=2)
        {
            Gift(P(2.19f*s,.04f,-1.11f),1.06f,s>0?0x6A2EAD:Red,Lemon);
            Gift(P(3.13f*s,.022f,-.78f),.94f,s<0?Green:0x2369B4,s<0?White:Pink);
            Gift(P(3.18f*s,.85f,-.72f),.68f,s>0?Red:Gold,s>0?Gold:Red);
            Gift(P(2.786f*s,.014f,-1.62f),.665f,s<0?0x2161C1:Green,White);
            Gift(P(3.81f*s,.022f,-1.03f),.51f,s>0?Pink:0xEC6823,Gold);
            Gift(P(1.85f*s,.31f,-1.917f),.59f,s>0?Gold:Green,s>0?Red:Lemon);
            for(int i=0;i<4;i++)
                Oval(P(s*(.46f+.71f*i),.17f,-1.53f),P(.66f,.26f,.54f),White,12,255);
            for(int i=0;i<5;i++)
            {
                var p=P(s*(2.02f+i*.46f),.13f,-2.07f+.137f*i);
                Ball(p,.128f,Candy[i%4],12);
                Glow(p,Lemon,.37f);
            }
        }
        for(int i=0;i<3;i++)Oval(P(3.53f+i*.2f,.32f,.11f+i*.26f),P(.61f,.61f,.66f),White,16,255);
        for(int i=0;i<6;i++)
        {
            float t=i*.2f;
            var p=P(-3.6f+.52f*Sin(PI*t),4.36f+.93f*t,-.28f);
            Star(p,.102f+.078f*Sin(i*2),Lemon);
            Glow(p,Lemon,.391f);
        }
        var button=P(0,.76f,-2.59f);
        Badge(button,2.807f,1.485f,.268f,Ink);
        Badge(button+P(0,0,-.082f),2.751f,1.397f,.245f,Gold);
        Badge(button+P(0,0,-.161f),2.57f,1.222f,.215f,0x780E29);
        Badge(button+P(0,.055f,-.251f),2.462f,1.029f,.194f,0xEF1231,63);
        for(int s=-1;s<=1;s+=2)Star(button+P(s*.976f,.064f,-.327f),.106f,Lemon);
    }

    static void House(float w,float h)
    {
        Box(Y(h*.5f),P(w,h,.4f),Wood);
        Box(Y(h*.51f),P(w-.24f,h-.42f,.45f),Gold);
        Box(Y(h*.51f),P(w-.31f,h-.49f,.48f),Navy);
        Solid(Y(h*.5f),P(w,h,.52f));
        for(int s=-1;s<=1;s+=2)
        {
            var p=P(s*w*.253f,h+.12f);
            Box(p,P(.59f*w,.33f,1.05f),Red,-s*14);
            Box(p+Y(.185f),P(.59f*w,.17f,1.1f),White,-s*14);
            for(int j=0;j<7;j++){
                float t=(j+.5f)/7;
                Glow(P(s*w*.525f*t,h+.26f-w*.129f*t,-.65f),Candy[j%4],.39f);
                Ball(P(s*w*.525f*t,h+.26f-w*.129f*t,-.57f),.078f,Candy[j%4],8,0);
            }
            Box(P(s*(w*.5f-.06f),h*.46f,-.28f),P(.19f,h*.92f,.23f),Steel);
        }
        Star(P(0,h+.12f+w*.066f,-.585f),.34f,Lemon);
    }
    static TextMeshPro Board(int slot,string title,int tint,List<TMP_Text> rows)
    {
        bool small=slot==3;
        int side=slot-1;
        var position=small?P(-9.65f,0,12.95f):P(1.1f+side*6,0,15.5f-Abs(side)*.86f);
        var board=Begin(title,position,small?-34:side*15);
        if(small)board.localScale=Vector3.one*.69f;
        Solid(Y(3.38f),P(5.23f,6.76f,.68f));

        // Layered shoulders and recessed enamel face under the snowy eaves.
        Box(Y(.14f),P(5.51f,.28f,1.02f),Ink);
        Box(Y(.31f),P(5.33f,.08f,.86f),Gold);
        Box(Y(3.04f),P(5.25f,5.56f,.62f),0x10233E);
        Box(Y(3.08f),P(4.99f,5.45f,.654f),0xC58943);
        Box(Y(3.08f),P(4.91f,5.36f,.69f),0x172F5D);
        Oval(Y(5.51f),P(2.38f,1.72f,.32f),Ink,40,255);
        Oval(P(0,5.51f,-.055f),P(2.25f,1.61f,.32f),Gold,40,255);
        Oval(P(0,5.51f,-.15f),P(2.19f,1.54f,.32f),0x172F5D,40,255);
        for(int s=-1;s<=1;s+=2)
        {
            var p=P(s*1.43f,6.89f);
            Box(p,P(3.11f,.33f,1.12f),Pine,-s*16);
            Box(p+Y(.18f),P(3.13f,.14f,1.16f),Red,-s*16);
            Box(p+Y(.33f),P(3.14f,.19f,1.21f),White,-s*16);
            Box(P(s*2.54f,5.68f,-.04f),P(.36f,.2f,.81f),Gold);
            Box(P(s*2.54f,5.83f,-.04f),P(.43f,.12f,.87f),White);
            for(int i=0;i<6;i++)
            {
                float u=.38f+i*.45f;
                var bulb=P(s*u,7.22f-.286f*u,-.59f);
                Ball(bulb,.083f,Lemon,10,0);
                Glow(bulb+P(0,0,-.085f),Lemon,.42f);
            }
        }
        Star(P(0,7.34f,-.71f),.413f,Lemon);
        Glow(P(0,7.34f,-.85f),Lemon,1.06f);
        Label(title,P(0,6.13f,-.52f),4.04f,.65f,White,5.25f).fontStyle=FontStyles.Italic;
        Label(small?"IN THIS LOBBY":"THIS SESSION",P(0,5.6f,-.515f),3.6f,.36f,tint,2.8f);
        Box(P(0,5.3f,-.49f),P(4.31f,.042f,.04f),tint);
        for(int i=0;i<WinterStandings.Rows;i++)
        {
            float y=5f-i*.508f;
            Box(P(0,y,-.43f),P(4.54f,.469f,.112f),i%2==0?0x264574:0x203969);
            Label("#"+(i+1),P(-1.91f,y,-.52f),.61f,.4f,i<3?Lemon:Ice,3f);
            var entry=Label("",P(.35f,y,-.52f),3.58f,.425f,White,3.14f);
            entry.alignment=TextAlignmentOptions.MidlineLeft;
            rows.Add(entry);
        }
        Box(P(0,.8f,-.38f),P(4.6f,.615f,.11f),0x0A1B39);
        Box(P(-2.24f,.8f,-.45f),P(.075f,.61f,.035f),tint);
        Label(small?"LOCAL PARTY":"YOUR BEST",P(-.55f,.8f,-.47f),3.05f,.47f,tint,3.35f);
        return Label(small?"":"0",P(1.53f,.8f,-.47f),1.24f,.47f,White,3.7f);
    }

    static void SnowCat()
    {
        Begin("Snow cat",P(-16.55f,0,-10.16f),-116);
        Solid(Y(1.24f),P(1.75f,2.48f,1.75f));
        Ball(Y(1.05f),1.14f,White,28,255);
        Oval(Y(2.43f),P(1.04f,.85f,.91f),White,28,255);
        Drum(Y(1.69f),.95f,.32f,Red,.93f);
        Box(P(.32f,1.44f,-1),P(.38f,.86f,.15f),Red,14);
        Box(P(.4f,1.1f,-1.09f),P(.39f,.12f,.04f),Gold,14);
        for(int s=-1;s<=1;s+=2)
        {
            Drum(P(s*.7f,2.84f),.39f,.81f,White,0,12);
            Drum(P(s*.7f,2.91f,-.16f),.223f,.54f,0xFF8B9C,0,12);
            Ball(P(s*.394f,2.47f,-.843f),.09f,Ink);
            Oval(P(s*.59f,2.29f,-.753f),P(.147f,.074f,.051f),0xFF92A9);
            Ball(P(s*1.07f,1.19f,-.24f),.36f,White,16,255);
            Oval(P(s*.67f,.32f,-.8f),P(.43f,.34f,.52f),White,16,255);
            for(int j=-1;j<=1;j+=2)Tube(P(s*.7f,2.34f,-.69f),P(s*1.26f,2.32f+j*.14f,-.68f),.022f,Ink);
        }
        Oval(P(0,2.29f,-.933f),P(.115f,.084f,.125f),0xF66257);
        for(int i=0;i<2;i++)Ball(P(-.12f,1.2f-.45f*i,-1.11f),.1f,Ink);
        Gift(P(1.65f,0,-.1f),.78f,Green,Lemon);
    }


    static void News()
    {
        Begin("Announcement",P(15.8f,0,-10.5f),102);
        House(5.5f,5.05f);
        Label("PLAZA NEWS",P(0,4.24f,-.27f),4.73f,.66f,Lemon,5);
        Label("WINTER FESTIVAL",P(0,3.41f,-.27f),4.32f,.57f,Mint,4.2f);
        Label("Complete quests for gifts\nSpin the Winter Wheel\nMeet Snowfall in the plaza",P(0,2.24f,-.27f),4.41f,1.72f,White,2.9f);
        Box(P(0,.77f,-.28f),P(4.44f,.59f,.125f),Red);
        Label("NOEL PASS",P(0,.77f,-.36f),4,.51f,White,3.7f);
    }
    static Material MaterialFor(string shader)
    {
        var m=new Material(Shader.Find("PawArena/Winter/"+shader)){name=shader};
        AssetDatabase.AddObjectToAsset(m,Library);
        return m;
    }
    static void Weather()
    {
        var sky=Child("Polar sky",root,Vector3.zero);
        sky.localScale=Vector3.one*200;
        sky.gameObject.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        var sr=sky.gameObject.AddComponent<MeshRenderer>();sr.sharedMaterial=MaterialFor("Solstice");sr.shadowCastingMode=ShadowCastingMode.Off;
        var emitter=Child("Snowfall",root,Y(14));
        var snow=emitter.gameObject.AddComponent<ParticleSystem>();
        snow.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=snow.main;main.loop=true;main.duration=13;main.prewarm=true;
        main.startLifetime=12;main.startSpeed=0;main.maxParticles=1600;
        main.startSize=new ParticleSystem.MinMaxCurve(.025f,.092f);
        var shape=snow.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=P(43,1,43);
        var flow=snow.velocityOverLifetime;flow.enabled=true;
        flow.x=new ParticleSystem.MinMaxCurve(-.42f,.11f);flow.z=new ParticleSystem.MinMaxCurve(-.21f,.27f);
        flow.y=new ParticleSystem.MinMaxCurve(-1.94f,-1.25f);
        var emission=snow.emission;emission.rateOverTime=118;
        var renderer=emitter.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=MaterialFor("Flurries");
        renderer.maxParticleSize=.009f;
    }

    public static void Bake()
    {
        Lights.Clear();meshId=0;
        Vertices.Clear();Normals.Clear();Colors.Clear();Faces.Clear();
        root=new GameObject("PF_WinterPlaza").transform;
        try
        {
            font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Base+"Resources/Fonts/PawArena UI SDF.asset");
            paint=new Material(Shader.Find("PawArena/Winter/Confection")){name="WinterPlazaGeometry"};
            AssetDatabase.CreateAsset(paint,Library);
            var controller=root.gameObject.AddComponent<WinterLobby>();
            Plaza();
            gateway=MaterialFor("Gateway");
            Stages(controller);
            controller.dial=Wheel();
            Gate("Ranked",P(12.84f,0,12.74f),42,0xAD36EA,Lemon);
            Gate("Arenas",P(16.35f,0,-2.4f),84,0x008AF3,White);
            var rows=new List<TMP_Text>();
            controller.records=new[]{
                Board(0,"MOST KOs",0xFF9AA9,rows),Board(1,"MOST WINS",Lemon,rows),Board(2,"WIN STREAK",Mint,rows)};
            Board(3,"FRIENDS",Ice,rows);
            root.gameObject.AddComponent<WinterStandings>().Configure(rows.ToArray());
            News();Flush();
            Lanterns();Weather();
            controller.stations=new[]{root.Find("Winter Wheel"),root.Find("Ranked"),root.Find("Arenas"),root.Find("Snowfall"),root.Find("Eggs"),
                root.Find("Announcement"),root.Find("MOST KOs"),root.Find("MOST WINS"),root.Find("WIN STREAK"),root.Find("FRIENDS"),root.Find("Krampus")};
            foreach(int i in new[]{1,2,10})controller.stations[i].gameObject.AddComponent<WinterEntryRing>();
            Sprite Art(string path)
            {
                var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Base+"Sprites/UI/"+path+".png");
                if(!sprite)throw new InvalidOperationException("Missing plaza graphic "+path);
                return sprite;
            }
            Sprite Theme(string id) => AssetDatabase.LoadAssetAtPath<Sprite>(Base+"Resources/Plaza/"+id+".png");
            controller.ConfigureEggs(new WinterEggPanel.Art
            {
                Font=font,Face=signFace,Panel=Theme("Panel"),Blue=Theme("Blue"),
                Green=Theme("Green"),Gold=Theme("Gold"),
                Coins=Art("CatBattle_Lobby_UI/Currency/Remade/PawCoin_Icon"),
                Prime=Art("CatBattle_Lobby_UI/Currency/UI_PremiumCurrency_Token_Octagonal"),
                Cards=new[]{Theme("CardIce"),Theme("CardRare"),Theme("CardEpic"),
                            Theme("CardLegendary"),Theme("CardMythic")}
            });
            controller.sky=root.Find("Polar sky").gameObject;
            controller.flurries=root.GetComponentInChildren<ParticleSystem>();
            controller.catalog=AssetDatabase.LoadAssetAtPath<ArenaMapCatalog>(AssetDatabase.GUIDToAssetPath("ae5387c02e3fc9a44a15679ccb102024"));
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root.gameObject,Prefab,out bool saved);
            if(!saved)throw new InvalidOperationException("Plaza prefab failed to save.");
        }
        finally { Object.DestroyImmediate(root.gameObject); }
    }
}
