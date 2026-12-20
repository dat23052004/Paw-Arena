using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using TMPro;
using PawArena.Bootstrap;
using PawArena.Gameplay.Inventory;
using PawArena.LiveEvents;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;
using Act = PawArena.Bootstrap.WinterKiosk.Act;
using Kind = PawArena.Bootstrap.WinterKiosk.Kind;
using Routine = PawArena.Bootstrap.WinterPerformer.Routine;

public static partial class WinterPlazaBaker
{
    const int Magenta=0xF244FF, Aqua=0x26F6FF, Ember=0xFF580C, Coal=0x180F25;
    static Material signFace, veil;

    static void Stages(WinterLobby controller)
    {
        veil=MaterialFor("Stage light");
        signFace=new Material(font.material){name="Floating titles"};
        signFace.SetColor("_OutlineColor",new Color32(9,16,46,255));
        signFace.SetFloat("_OutlineWidth",.332f);
        signFace.SetFloat("_FaceDilate",.164f);
        AssetDatabase.AddObjectToAsset(signFace,Library);
        controller.display=Bundle();
        controller.egg=Egg();
        Krampus();
    }

    static TextMeshPro Caption(string text,Vector3 pos,float width,float height,int color,float size)
    {
        var label=Label(text,pos,width,height,color,size);
        label.fontSharedMaterial=signFace;
        label.extraPadding=true;
        return label;
    }

    static void Icon(Sprite sprite,Vector3 p,float size)
    {
        if(!sprite)throw new InvalidOperationException("Missing winter reward art.");
        var sr=Child("Prize",group,p).gameObject.AddComponent<SpriteRenderer>();
        sr.sprite=sprite;
        sr.transform.localScale=Vector3.one*(size/Max(sprite.bounds.size.x,sprite.bounds.size.y));
        sr.shadowCastingMode=ShadowCastingMode.Off;
        sr.receiveShadows=false;
    }

    static Act Stage(Transform stand,string title,int color,float radius,float height,Kind kind)
    {
        var act=new Act{Root=Child(title,stand,Vector3.zero)};
        bool egg=kind==Kind.Eggs;
        Begin("Illuminated base",Y(.36f),0,act.Root);
        Drum(Vector3.zero,radius,.06f,egg?White:Ink,-1,64);
        Ring(Y(.068f),radius,.15f,color,64,0);
        Ring(Y(.069f),radius*.82f,.04f,White,64,0);
        if(egg)
        {
            for(int i=0;i<18;i++)
                Oval(Circle(Tau*i/18)*radius+Y(.016f),P(.32f,.12f,.32f),White,12,255);
            for(int i=0;i<18;i++)Ball(Circle(Tau*i/18)*radius*1.095f-Y(.159f),.086f,color,8,0);
        }
        Begin("Curtain",Y(.44f),0,act.Root);
        for(int i=0;i<64;i++)
        {
            var a=Circle(Tau*i/64)*radius*.88f;
            var b=Circle(Tau*(i+1)/64)*radius*.88f;
            Quad(a,a*1.18f+Y(2.9f),b*1.18f+Y(2.9f),b,color);
        }
        Flush();
        var light=group.GetComponent<MeshRenderer>();
        light.sharedMaterial=veil;
        light.shadowCastingMode=ShadowCastingMode.Off;
        act.Lights=Begin("Stardust",Y(.459f),0,act.Root);
        for(int i=0;i<23;i++)
        {
            float a=Tau*i/23;
            var p=Circle(a)*radius*(.92f+.17f*Cos(i*2.2f))+Y(.12f+Repeat(i*.783f,egg?1.9f:3.19f));
            if(i%4==0)Star(p,.102f,color);
            else Ball(p,.027f+(i%3)*.009f,i%2==0?White:color,6,0);
        }
        act.Model=Child("Display",act.Root,Y(egg?2.18f:.42f));
        act.Header=Begin("Information",Y(height),0,act.Root);
        Caption(title,Vector3.zero,7,.798f,egg && color==Lemon?Lemon:White,egg?5.4f:6.2f);
        if(!egg)
        {
            act.Clock=Caption("Ends in",Y(-.673f),6.23f,.506f,0xFF585A,4.11f);
            act.Status=Caption("",Y(-1.171f),5.5f,.51f,0xA3FF39,4.25f);
        }
        return act;
    }

    static Transform Cat(Transform stage,string name,float size,Routine routine,Transform parcel=null)
    {
        var pose=Child(name+" mannequin",stage,Vector3.zero,180);
        pose.localScale=Vector3.one*size;
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath("3e9d255a24286da42933822f87090c5f"));
        var cat=Object.Instantiate(model,pose,false);
        cat.name=name+" R06";
        var body=cat.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var skin=AssetDatabase.LoadAssetAtPath<CatSkinDefinition>(Base+"ScriptableObjects/Inventory/CatSkins/Skin_"+name+".asset");
        var mats=body.sharedMaterials;
        mats[0]=skin.Coat;
        body.sharedMaterials=mats;
        if(routine!=Routine.Krampus && skin.DetailMesh)
        {
            var trim=Child("Trim",body.transform,Vector3.zero).gameObject.AddComponent<SkinnedMeshRenderer>();
            trim.bones=body.bones;trim.rootBone=body.rootBone;trim.sharedMesh=skin.DetailMesh;trim.sharedMaterial=skin.DetailMaterial;
            trim.localBounds=body.localBounds;
        }
        cat.SetActive(true);
        pose.gameObject.AddComponent<WinterPerformer>().Configure(routine,parcel);
        return pose;
    }

    static Transform Bundle()
    {
        var stand=Begin("Snowfall",P(-13.22f,0,-13.71f),-138);
        stand.localScale=Vector3.one*.9f;
        Pad(2.1f,Ink);
        Cane(P(-3.81f,0,.55f),3.39f,-1);
        Gift(P(-3.59f,0,-.15f),.76f,Red,Lemon);
        Gift(P(-3.13f,0,-.52f),.47f,Green,Lemon);
        Drum(P(-3.545f,0,-1.93f),.47f,.13f,Ink);
        Drum(P(-3.545f,.09f,-1.93f),.076f,.91f,Ink);
        Badge(P(-3.545f,1,-1.93f),1.63f,.996f,.145f,0x082147);
        Badge(P(-3.545f,1,-2.019f),1.508f,.875f,.134f,0x01D8E7);
        Badge(P(-3.545f,1,-2.104f),1.424f,.79f,.126f,0x5DF223);
        Caption("View",P(-3.545f,1,-2.185f),1.21f,.54f,White,4.21f);
        var key=Begin("View key",P(-3.545f,1.872f,-2.189f),0,stand);
        Oval(Vector3.zero,P(.293f,.293f,.042f),Ink,32);
        Oval(P(0,0,-.04f),P(.267f,.267f,.039f),White,32,0);
        var letter=Label("E",P(0,0,-.091f),.47f,.5f,Ink,4.65f);
        letter.fontStyle=FontStyles.Bold;
        key.gameObject.SetActive(false);
        var offers=AssetDatabase.LoadAssetAtPath<LiveEventDefinition>(Base+"ScriptableObjects/LiveEvents/ChristmasEvent.asset").Bundles;
        var acts=new Act[offers.Count];
        for(int i=0;i<offers.Count;i++)
        {
            var offer=offers[i];
            bool beats=offer.BundleId=="noel-equalizer";
            bool frost=offer.BundleId=="noel-yeti";
            int color=beats?Magenta:frost?0x8D80FF:Aqua;
            var act=Stage(stand,offer.Title,color,1.96f,6.36f,Kind.Bundles);
            act.BundleId=offer.BundleId;
            for(int j=0;j<3;j++)
            {
                var grant=offer.Grants[j];
                var p=P(j==1?-2.73f:2.73f,j==2?-3.83f:-2.27f,-.1f);
                var ability=j==1 ? AssetDatabase.LoadAssetAtPath<AbilityDefinition>(
                    Base+"ScriptableObjects/Inventory/VideoPreview/Ability/"+grant.ItemId+".asset") : null;
                var sprite=j==0?offer.Banner:j==1?ability.Icon:AssetDatabase.LoadAssetAtPath<Sprite>(
                    Base+"Sprites/UI/CatBattle_Lobby_UI/Currency/Remade/PawCoin_Icon.png");
                Icon(sprite,p,1.32f);
                var plate=p-Y(.75f)+P(0,0,.06f);
                float half=.975f;
                Box(plate,P(half*2,.411f,.036f),Ink);
                for(int side=-1;side<=1;side+=2)
                    Oval(plate+P(half*side,0,0),P(.205f,.205f,.018f),Ink,16,255);
                string label=j==2?grant.Amount.ToString("N0")+" Coins":j==1?ability.DisplayName:offer.Title.Replace(" Bundle","");
                Caption(label,p-Y(.75f),2.25f,.36f,j==2?Lemon:White,2.98f);
            }
            Cat(act.Model,beats?"Equalizer":frost?"Yeti":"Empress",1.74f,beats?Routine.Beats:Routine.Snowfall);
            if(beats)
            {
                var bars=new List<Transform>();
                for(int s=-1;s<=1;s+=2)for(int j=0;j<5;j++)
                {
                    bars.Add(Begin("Beat",P(s*(1.14f+.189f*j),.04f,.64f),0,act.Model));
                    for(int k=0;k<8;k++)Box(Y(.115f+.228f*k),P(.142f,.183f,.21f),k<3?Aqua:k<6?Magenta:Lemon,0,0,0);
                }
                act.Bars=bars.ToArray();
            }
            else
            {
                Begin("Ice crown",Vector3.zero,0,act.Model);
                for(int j=-5;j<=5;j++)
                {
                    var p=P(1.81f*Sin(j*.293f),0,1.81f*Cos(j*.293f));
                    float h=1.15f+.86f*Abs(Sin(j*1.27f));
                    Drum(p,.216f,h,Ice,.137f,6);
                    Drum(p+Y(h),.137f,.55f,White,0,6);
                }
            }
            acts[i]=act;
        }
        stand.gameObject.AddComponent<WinterKiosk>().Configure(Kind.Bundles,10,acts);
        return acts[0].Model;
    }
    // Swept rings share vertices across the bend so the silhouette stays smooth.
    static void Sweep(Func<float,Vector3> path,Func<float,float> width,int steps,int color,bool striped=false)
    {
        const int sides=16;
        Vector3 axis=Vector3.forward;
        for(int i=0;i<=steps;i++)
        {
            float t=(float)i/steps;
            var tangent=(path(t+.001f)-path(t-.001f)).normalized;
            if(Abs(Vector3.Dot(axis,tangent))>.999f)axis=Vector3.up;
            var radial=Vector3.Cross(axis,tangent).normalized;
            axis=Vector3.Cross(tangent,radial);
            float r=width(t);
            int k=Vertices.Count;
            bool hot=striped && i%6==2;
            for(int j=0;j<sides;j++)
            {
                float a=Tau*j/sides;
                var n=radial*Cos(a)-axis*Sin(a);
                V(path(t)+n*r*(hot?.964f:1),n,hot?Ember:color,hot?(byte)0:(byte)172);
            }
            if(i>0)Join(k-sides,sides);
        }
    }
    static void Horn(Vector3 p,int sign,float size)
    {
        Vector3 Curve(float t)
        {
            float a=PI*.956f-t*PI*1.43f;
            float r=1-.6f*t;
            return p+P(sign*(1+r*Cos(a)),1.53f*r*Sin(a),-.23f*t)*size;
        }
        Ball(Curve(0),.49f*size,Coal,18);
        Sweep(Curve,t=>size*(.038f+.466f*(1-t)),54,Coal,true);
        Ball(Curve(1),size*.04f,Gold,8);
    }
    static void Flake(Vector3 p,float r,int color)
    {
        for(int i=0;i<6;i++)
        {
            var d=Dial(i*PI/3)*r;var b=Dial(i*PI/3+PI*.5f)*r;
            Tube(p,p+d,.061f*r,color,6);
            for(int s=-1;s<=1;s+=2)Tube(p+d*.47f,p+d*.76f+b*(s*.26f),.051f*r,color,6);
        }
        Ball(p,.165f*r,Lemon,8);
    }

    static void Krampus()
    {
        var stand=Begin("Krampus",P(-15.16f,0,9.48f),-56);
        Pad(1.97f,0x9A002B,false);
        Drum(Y(.01f),3.24f,.021f,0xE12D51,-1,64);
        Ring(Y(.034f),3.245f,.053f,0xFF829A,64,0);
        for(int s=-1;s<=1;s+=2)
        {
            Cane(P(s*3.01f,0,.7f),2.73f,-s);
            Oval(P(s*2.72f,.016f,.29f),P(1.36f,.157f,1.47f),White,20,255);
            Gift(P(s*2.67f,.12f,.47f),1.31f,s>0?Red:Green,Lemon);
            Gift(P(s*2.27f,.11f,-.55f),.866f,s<0?Red:Green,White);
            Gift(P(s*3.36f,.078f,-.45f),.74f,Pink,Gold);
            Gift(P(s*2.72f,1.37f,.5f),.775f,White,Red);
        }
        var act=Stage(stand,"Krampus's Revenge",0x38FF65,1.89f,8.06f,Kind.Krampus);
        Gateway(stand,2.165f,.452f,0x18F742);
        var parcel=Begin("Enchanted gift",P(0,2,-1.8f),0,act.Model);
        Gift(Y(-.53f),1.21f,Red,Lemon);
        for(int i=0;i<8;i++)Star(Dial(Tau*i/8)*.904f,.089f,Lemon);
        var pose=Cat(act.Model,"Black",2.11f,Routine.Krampus,parcel);
        Transform Bone(string name)=>pose.GetComponentsInChildren<Transform>(true).First(t=>t.name==name);
        void Wear(string name,string bone)
        {
            var part=Begin(name,Vector3.zero,0,Bone(bone));
            part.rotation=act.Model.rotation;
            part.localScale=Vector3.one*(2.11f/part.lossyScale.x);
        }
        Wear("Ember horns","Head");
        for(int s=-1;s<=1;s+=2)
        {
            Horn(P(s*.188f,.317f,.034f),s,.415f);
            for(int i=0;i<3;i++)
                Oval(P(s*(.477f-.023f*i),.282f-.092f*i,-.024f),P(.178f,.093f,.115f),Coal,16,255,-s*(20+i*9));
        }
        Wear("Midnight mantle","Chest");
        for(int i=0;i<14;i++)
        {
            var p=Circle(i*Tau/14);
            Oval(Vector3.Scale(p,P(.405f,0,.322f))+Y(.267f),P(.142f,.157f,.137f),i%2==0?0x3C172E:0x661431,14,255);
        }
        for(int s=-1;s<=1;s+=2)
        {
            Oval(P(s*.36f,.174f,0),P(.275f,.135f,.297f),0xB21432,20,175,-s*21);
            Oval(P(s*.21f,-.036f,.266f),P(.345f,.562f,.177f),0x710C28,20,255,s*17);
            for(int j=0;j<6;j++)Ball(P(s*(.056f+.056f*j),.059f+.022f*j,-.379f+.013f*j),.035f,Gold);
        }
        Ball(P(0,.077f,-.409f),.117f,Gold,16);
        Oval(P(0,.077f,-.513f),P(.077f,.077f,.033f),Ember,16,0);
        for(int s=-1;s<=1;s+=2)
        {
            Wear("Gilded cuff",s<0?"RightLowerArm":"LeftLowerArm");
            group.localRotation=Quaternion.identity;
            Drum(Y(.164f),.198f,.186f,0x32182C,-1,20,172);
            for(int j=0;j<2;j++)Drum(Y(.16f+j*.161f),.206f,.04f,Gold,-1,20,175);
            for(int j=0;j<8;j++)Ball(Y(.254f)+Circle(Tau*j/8)*.196f,.042f,Ember,8,0);
        }
        Wear("Winter regalia","Chest");
        for(int s=-1;s<=1;s+=2)
        {
            for(int j=0;j<3;j++)
            {
                var p=P(s*(.333f+.048f*j),.285f-.072f*j,-.097f);
                Oval(p,P(.22f,.076f,.246f),j==1?Gold:0x45142D,18,168,-s*21);
            }
            for(int j=0;j<4;j++)
            {
                var p=P(s*(.09f+.083f*j),-.053f-.07f*j,-.342f+.019f*j);
                Oval(p,P(.069f,.224f,.072f),0x2C112C,12,172,s*32);
                Ball(p-Y(.189f),.039f,Gold,8);
            }
        }
        var links=new Transform[12];
        for(int j=0;j<links.Length;j++)
        {
            var link=links[j]=Begin("Candy chain "+j,Vector3.zero,0,act.Model);
            Sweep(u=>P(.716f*Cos(Tau*u),.73f*Sin(Tau*u)),u=>.206f,18,j%2==0?0xFC1134:White);
            Tube(P(-.57f,0),P(.57f,0),.108f,Red,6,0);
            link.localScale=Vector3.zero;
        }
        var burst=Begin("Ribbon flash",Vector3.zero,0,act.Model);
        for(int i=0;i<25;i++)
        {
            float a=i*Tau/25;
            var d=Dial(a);
            var k=Dial(a+PI*.5f);
            var p=d*(1.01f+.572f*Sin(5*i));
            Quad(d*.176f,p-k*.074f,p+d*.627f,p+k*.074f,i%3==0?Ink:i%3==1?Red:White,0);
        }
        burst.localScale=Vector3.zero;
        var shock=Begin("Wish stars",Vector3.zero,0,act.Model);
        for(int i=0;i<15;i++)
        {
            float a=i*Tau/15;
            var p=Dial(a)*(1.26f+.321f*Cos(i*1.29f));
            if(i%3==0)Star(p,.168f,Lemon);
            else Box(p,P(.102f,.172f,.027f),i%2==0?Red:Mint,i*57,22,0);
        }
        for(int j=0;j<3;j++)
            Sweep(u=>Dial(Tau*(j+u*.78f)/3)*1.12f,u=>.039f*Sin(u*PI),18,j==0?White:Red);
        shock.localScale=Vector3.zero;
        pose.GetComponent<WinterPerformer>().BindChain(links,burst,shock);
        stand.gameObject.AddComponent<WinterKiosk>().Configure(Kind.Krampus,6,act);
    }

    static void EggShell(bool split)
    {
        const int n=64, rows=36;
        Vector3 Point(float u,float a)
        {
            float y=Sin(u*PI*.5f);
            return Circle(a)*(1.034f*Cos(u*PI*.5f)*(1-.17f*y))+Y(1.27f*y);
        }
        for(int i=0;i<rows;i++)
        {
            float u=2f*i/rows-1,v=2f*(i+1)/rows-1;
            for(int j=0;j<n;j++)
            {
                float a=j*Tau/n,b=(j+1)*Tau/n;
                int color=split && Cos((a+b)*.5f)>0?Coal:Red;
                int k=Vertices.Count;
                void Corner(float q,float angle)
                {
                    var p=Point(q,angle);
                    V(p,P(p.x,p.y*.693f+.121f,p.z).normalized,color,176);
                }
                Corner(u,a);Corner(v,a);Corner(v,b);Corner(u,b);
                Tri(k,k+1,k+2);Tri(k,k+2,k+3);
            }
        }
        if(split)
        {
            for(int j=0;j<6;j++)
            {
                Vector3 last=Vector3.zero;
                for(int i=0;i<=40;i++)
                {
                    float u=i/20f-1;
                    float a=-PI*.5f+j*PI/5+.109f*Sin(i*.711f+j*6)+.027f*Cos(i*2);
                    var p=Point(u,a)*1.009f;
                    if(i>0)Tube(last,p,.015f,Ember,6,0);
                    last=p;
                }
            }
            for(int j=0;j<2;j++)for(int i=0;i<13;i++)
            {
                float a=-1.51f+i*.232f;
                var c=Circle(a)*1.062f+Y(.229f-.374f*j+.182f*Sin(a*2+j));
                Vector3 d=P(-Sin(a),.29f*Cos(a*2+j),Cos(a)).normalized;
                Vector3 up=i%2==0?Vector3.up:(Circle(a)*.853f+Y(.52f));
                Sweep(t=>c+d*(.158f*Cos(t*Tau))+up*(.082f*Sin(t*Tau)),t=>.025f,16,Steel);
            }
            Sweep(t=>P(-.416f-.88f*t,1.018f+.77f*Sin(PI*t)-.123f*t,0),t=>.594f*(1-t)+.04f,28,Red);
            for(int i=0;i<14;i++)Ball(P(-.421f,1.002f,0)+Circle(i*Tau/14)*.564f,.134f,White,10,255);
            Ball(P(-1.3f,.892f),.177f,Gold);
            Horn(P(.45f,1.011f),1,.618f);
            Flake(P(-.507f,.13f,-.955f),.293f,Gold);
        }
        else
        {
            for(int i=0;i<4;i++)
            {
                float a=i*PI*.5f;
                for(int j=0;j<32;j++)
                {
                    float u=j/16f-1,v=u+.0625f;
                    Quad(Point(u,a-.113f)*1.02f,Point(v,a-.113f)*1.02f,Point(v,a+.113f)*1.02f,Point(u,a+.113f)*1.02f,Gold,155);
                }
            }
            Drum(Y(-.226f),1.097f,.33f,Gold,1.053f,56,155);
            for(int s=-1;s<=1;s+=2)
            {
                Sweep(t=>P(s*.766f*Sin(PI*t),1.27f+.253f*Sin(PI*t)+.166f*Sin(Tau*t),-.108f*Sin(PI*t)),t=>.096f,32,Gold);
                Flake(P(s*.563f,.478f,-.842f),.215f,Lemon);
                Flake(P(s*.526f,-.608f,-.859f),.192f,Gold);
            }
            Ball(Y(1.298f),.179f,Lemon);
            Oval(P(0,-.047f,-1.083f),P(.312f,.295f,.099f),0x87112D,22);
            Ball(P(0,-.119f,-1.175f),.107f,Lemon);
            for(int i=0;i<4;i++)Ball(P(0,0,-1.174f)+Dial((i-1.5f)*.723f)*.155f,.047f,Lemon);
        }
    }

    static Transform Egg()
    {
        var stand=Begin("Eggs",P(-16.65f,0,1.35f),-85);
        Pad(1.65f,Ink);
        Gift(P(-2.27f,0,.46f),.92f,Red,Lemon);
        Gift(P(-2.79f,0,-.12f),.59f,Green,Red);
        var present=Stage(stand,"Present Egg",Lemon,1.46f,4.81f,Kind.Eggs);
        Begin("Wrapped egg",Vector3.zero,0,present.Model);
        present.EggId="present-egg";
        EggShell(false);
        var dark=Stage(stand,"Naughty or Nice Egg",0xFF2407,1.46f,4.81f,Kind.Eggs);
        Begin("Ember egg",Vector3.zero,0,dark.Model);
        dark.EggId="naughty-or-nice-egg";
        EggShell(true);
        stand.gameObject.AddComponent<WinterKiosk>().Configure(Kind.Eggs,8,present,dark);
        return present.Model;
    }
}
