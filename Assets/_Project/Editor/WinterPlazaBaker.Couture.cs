using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

/// <summary>Build the three Christmas costumes in the R06 bind pose. Keep the mesh GUID on rebuild.</summary>
public static partial class WinterPlazaBaker
{
    const string Wardrobe = Base+"Resources/Plaza/";
    const int Pearl=0xEEFFFF, Cyan=0x4CFBFF, Marine=0x123678, Violet=0x510EA0, Rose=0xFF2198, CoalBlue=0x100D2F;
    static readonly List<BoneWeight> Weights=new();
    static Transform[] joints;
    static void Anchor(string name)
    {
        int index=Array.FindIndex(joints,t=>t.name==name);
        if(index<0)throw new InvalidOperationException(name);
        while(Weights.Count<Vertices.Count)Weights.Add(new BoneWeight{boneIndex0=index,weight0=1});
    }

    static void Jewel(Vector3 a,Vector3 b,float w,int c,int light,int n=6,byte mode=190)
    {
        var d=(b-a).normalized;
        var x=Vector3.Cross(d,Abs(d.z)>.88f?Vector3.up:Vector3.forward).normalized*w;
        var y=Vector3.Cross(d,x);
        var p=Vector3.Lerp(a,b,.36f);
        Vector3 Side(int j)=>p+x*Cos(Tau*j/n)+y*Sin(Tau*j/n);
        for(int i=0;i<n;i++)
        {
            var u=Side(i);var v=Side(i+1);
            Quad(u,v,b,b,i%2==0?c:light,mode);
            Quad(v,u,a,a,c,mode);
        }
    }
    static void Hoop(Vector3 center,float r,float tube,int tint,byte mode=168,int count=40)
    {
        for(int i=0;i<count;i++) Tube(center+Dial(i*Tau/count)*r,center+Dial((i+1)*Tau/count)*r,tube,tint,7,mode);
    }
    static void Coat(int theme)
    {
        bool ice=theme==0,beast=theme==1;
        int metal=ice?0xF9D887:beast?0xABEFFF:Cyan;
        int dark=ice?Marine:beast?0x8ECAE9:CoalBlue;
        int gem=ice?Mint:beast?Cyan:Rose;
        if(ice)
        {
            var n=P(0,1.99f,-.41f);
            Hoop(n,.681f,.02f,Gold);Hoop(n,.61f,.014f,Ice,0);
            for(int i=-5;i<=5;i++)
            {
                var d=Dial(i*PI/8);
                Jewel(n+d*.58f,n+d*(i%2==0?.809f:.752f),.063f,Marine,metal);
                Ball(n+d*.676f+P(0,0,.052f),.042f,Cyan,8,0);
            }
            for(int i=-3;i<=3;i++)
            {
                float h=2.55f-Abs(i)*.073f;
                Jewel(P(.096f*i,2.16f,.336f),P(i*.156f,h,.166f),.086f,0x2688EB,Pearl);
                Tube(P(.082f*i,2.18f,.422f),P(.153f*i,h,.192f),.012f,metal,6,0);
            }
            Jewel(P(0,2.04f,.47f),P(0,2.409f,.406f),.081f,Marine,Cyan,5);
            Ball(P(0,2.181f,.52f),.047f,Pearl,10,0);
        }
        if(beast)
        {
            for(int i=-3;i<=3;i++)
                Jewel(P(.105f*i,2.02f,.17f),P(i*.128f,2.36f+.12f*Cos(i*2),.34f),.112f,0x96E7FF,Pearl);
        }
        if(theme==2)
        {
            for(int i=0;i<20;i++)
            {
                var a=Dial(-PI/2+PI*i/20);var b=Dial(-PI/2+PI*(i+1)/20);
                Tube(P(0,1.88f,0)+a*.52f,P(0,1.88f,0)+b*.52f,.068f,CoalBlue);
                Tube(P(0,1.88f,0)+a*.581f,P(0,1.88f,0)+b*.581f,.014f,Rose,6,0);
            }
            Oval(P(0,1.934f,.39f),P(.47f,.128f,.106f),CoalBlue,26);
            for(int j=-9;j<=9;j++)
            {
                float u=j/9f;
                Box(P(u*.394f,1.93f,.502f-.052f*u*u),P(.032f,.048f+.111f*Abs(Sin(j*1.28f)),.014f),j<0?Cyan:Rose,0,0,32);
            }
        }
        for(int sign=-1;sign<=1;sign+=2)
        {
            int d=sign;
            if(beast)
            {
                for(int j=0;j<4;j++)
                    Jewel(P(d*.36f,1.7f+j*.085f,.09f),P(d*(.61f+.04f*j),1.58f+j*.132f,.06f),.13f,0x8DCBFF,Pearl);
                for(int j=0;j<7;j++)
                {
                    float a=j*.29f,b=a+.29f;
                    Vector3 HornPoint(float t)=>P(d*(.32f+.39f*Sin(t)),2.06f+.364f*(1-Cos(t)),.045f);
                    Tube(HornPoint(a),HornPoint(b),.134f-j*.016f,j%2==0?0x4573B0:Ice,8,166);
                }
                Jewel(P(.68f*d,2.47f,.04f),P(.51f*d,2.74f,0),.054f,Ice,Pearl);
            }
            if(ice)
            {
                for(int j=0;j<3;j++)
                    Jewel(P(d*.39f,1.78f,.07f),P(d*(.56f+.086f*j),1.81f+.124f*j,.08f),.074f,0x328DDA,Ice);
                Tube(P(d*.49f,1.85f,.18f),P(d*.504f,1.57f,.18f),.009f,metal);
                Jewel(P(d*.504f,1.685f,.18f),P(d*.504f,1.44f,.18f),.062f,0x008FD8,Mint);
            }
            if(theme==2)
            {
                Oval(P(d*.538f,1.91f,0),P(.131f,.248f,.225f),Violet);
                for(int k=0;k<3;k++)
                    Oval(P(d*(.62f+.036f*k),1.91f,0),P(.047f,.189f-.035f*k,.189f-.035f*k),k==1?CoalBlue:k==2?Rose:Cyan,16,(byte)(k==1?155:32));
            }
        }
        Anchor("Head");
        Oval(P(0,1.057f,.014f),P(.448f,.46f,.365f),beast?Pearl:dark,26);
        if(beast)
        {
            for(int i=0;i<24;i++)
            {
                var d=Circle(i*Tau/24);
                Jewel(Y(1.454f)+d*.277f,Y(.952f+.141f*Cos(i*1.57f))+d*.497f,.151f,i%2==0?0xBCE5FF:White,Pearl);
            }
            for(int i=0;i<9;i++)
            {
                float x=(i-4)*.088f;
                Box(P(x,1.107f+x*.84f,.475f-x*x*.86f),P(.159f,.164f,.055f),0x702C34,40);
                Ball(P(x,1.109f+x*.84f,.513f-x*x*.86f),.022f,Gold,8);
            }
        }
        if(ice)
        {
            for(int i=0;i<18;i++) Oval(Y(1.382f)+Circle(i*Tau/18)*.349f,P(.116f,.15f,.119f),i%2==0?Frost:Pearl,10,230);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var p=P(.416f*sign,1.349f,.203f);
                for(int j=0;j<4;j++) Jewel(p,p+P(sign*(.26f+.087f*j),.286f-j*.107f,-.09f),.104f,0x1974AF,Cyan);
                Tube(p,P(0,1.122f,.4f),.029f,metal);
                Tube(P(sign*.338f,1.3f,.32f),P(0,.93f,.393f),.017f,Mint,6,0);
                for(int i=0;i<25;i++)
                {
                    Vector3 Hem(float u)=>P(sign*(.212f+u*1.068f),1.35f-.95f*u+.131f*Sin(7*u),-.393f-.216f*Sin(5*u));
                    var a=Hem(i/25f);var b=Hem((i+1)/25f);
                    var left=Y(.159f*(1-i/26f));
                    Quad(a,b,b+left,a+left,0x147EB3,61);
                    Tube(a,b,.013f,Mint,5,61);
                    Tube(a+left,b+left,.009f,Pearl,5,61);
                }
            }
            Jewel(P(0,.849f,.409f),P(0,1.32f,.414f),.128f,Ice,metal);
            Jewel(P(0,.91f,.481f),P(0,1.234f,.481f),.085f,0x16358E,Mint);
        }
        if(theme==2)
        {
            for(int k=-5;k<=5;k++)
                for(int j=0;j<2+(k*k+1)%5;j++)
                    Box(P(.057f*k,.914f+j*.068f,.396f-.0036f*k*k),P(.043f,.049f,.022f),j<2?Cyan:j<4?Rose:Lemon,0,0,32);
            for(int d=-1;d<=1;d+=2)
            {
                for(int k=0;k<9;k++)
                {
                    float x=d*(.52f+.09f*k);
                    for(int j=0;j<5+k%4;j++)
                        Box(P(x,1.197f+k*.046f+j*.072f,-.491f),P(.076f,.055f,.097f),j<2?Cyan:j<4?Mint:j<6?Lemon:Rose,0,0,33);
                }
                Tube(P(d*.293f,1.377f,.299f),P(d*.114f,1.174f,.393f),.031f,gem,8,32);
            }
        }
        Anchor("Chest");
        if(ice)
        {
            Drum(Y(.33f),.526f,.55f,0x153373,.412f,32,168);
            for(int j=0;j<18;j++)
            {
                var d=Circle(j*Tau/18);
                Jewel(d*.406f+Y(.805f),d*.594f+Y(.211f+.089f*Cos(j*PI)),.107f,0x1267A8,0x4DCFE6);
                Ball(d*.551f+Y(.363f),.025f,Pearl,7,0);
            }
        }
        for(int i=0;i<2;i++)Drum(Y(.697f+.081f*i),.434f,.055f,i==0?dark:metal,.437f,32,165);
        Jewel(P(0,.58f,.445f),P(0,.864f,.438f),.106f,metal,gem);
        Anchor("Hips");
        for(int d=-1;d<=1;d+=2)
        {
            string side=d<0?"Left":"Right";
            var a=P(.623f*d,1.039f,0); var axis=P(.68f*d,-.735f,0);
            for(int k=0;k<4;k++)Tube(a+axis*(.076f+k*.06f),a+axis*(.133f+k*.06f),k%2==0?.204f:.191f,k==1?dark:k==2?gem:metal,18,(byte)(k==2?0:178));
            if(beast)for(int i=0;i<6;i++)Jewel(a+axis*.22f,a+axis*.019f+P(.213f*d,.025f,.092f*(i-3)),.083f,Ice,White);
            Anchor(side+"LowerArm");
            for(int k=0;k<2;k++) Drum(P(.246f*d,.111f+k*.091f,.014f),.201f,.079f,k==0?dark:gem,.194f,20,(byte)(k==0?155:0));
            Anchor(side+"LowerLeg");
            for(int k=-1;k<=1;k++)Jewel(P(.245f*d+k*.082f,.098f,.154f),P(d*.249f+k*.081f,.045f,.293f),.047f,metal,Pearl);
            Anchor(side+"Foot");
        }
        for(int i=0;i<3;i++)
        {
            var p=new[]{P(0,.561f,-.379f),P(0,.716f,-.565f),P(0,.971f,-.636f)}[i];
            Ball(p,.135f,i==1?gem:metal,12);
            if(i==2)Jewel(p-Y(.052f),p+P(0,.289f,-.022f),.144f,gem,White);
            Anchor("Tail_0"+(i+1));
        }
    }

    static Mesh Cut(string name)
    {
        string path=Wardrobe+name+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh=!mesh;
        if(fresh)mesh=new Mesh{name=name};
        mesh.Clear();
        mesh.indexFormat=Vertices.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16;
        mesh.SetVertices(Vertices);mesh.SetNormals(Normals);mesh.SetColors(Colors);mesh.SetTriangles(Faces,0);
        if(Weights.Count>0)
        {
            mesh.bindposes=joints.Select(t=>t.worldToLocalMatrix).ToArray();
            mesh.boneWeights=Weights.ToArray();
        }
        mesh.RecalculateBounds();
        Vertices.Clear();Normals.Clear();Colors.Clear();Faces.Clear();Weights.Clear();
        if(fresh)AssetDatabase.CreateAsset(mesh,path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    [MenuItem("Paw Arena/Art/Bake Noel couture")]
    public static void BakeNoel()
    {
        var cat=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Base+"Prefabs/Characters/Cat/R06/PF_Cat_R06_Visual.prefab"));
        try
        {
            joints=cat.GetComponentInChildren<SkinnedMeshRenderer>(true).bones;
            Debug.Log("Wardrobe joints "+string.Join(",",joints.Select(t=>t.name)));
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Wardrobe+"Lustre.mat");
            if(!mat)
            {
                mat=new Material(Shader.Find("PawArena/Noel/Lustre"));
                AssetDatabase.CreateAsset(mat,Wardrobe+"Lustre.mat");
            }
            string[] sets={"Empress","Yeti","Equalizer"};
            for(int i=0;i<3;i++){Coat(i);Cut(sets[i]+"Finery");}
            Props();
            AssetDatabase.SaveAssets();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(cat);
            Vertices.Clear();Normals.Clear();Colors.Clear();Faces.Clear();Weights.Clear();joints=null;
        }
    }
    static void Props()
    {
        for(int i=0;i<3;i++)
        {
            float s=i==0?.82f:i==1?.58f:.31f;
            var center=P(0,(i-1)*.613f,-.237f);
            float r=.287f*s+.08f;
            Ball(center,r,CoalBlue,24);
            Hoop(center-P(0,0,r*.512f),r*.977f,.033f,i==0?Cyan:Rose,32);
            Hoop(center-P(0,0,r*.919f),r*.508f,.021f,Lemon,32);
            Ball(center-P(0,0,r*.849f),r*.337f,Violet,16,32);
        }
        Box(Vector3.zero,P(1.08f,1.92f,.684f),CoalBlue);
        for(int j=-1;j<=1;j+=2)
        {
            Box(P(j*.514f,0,-.359f),P(.046f,1.886f,.074f),Cyan,0,0,32);
            Box(P(0,j*.942f,-.356f),P(1.071f,.054f,.074f),Rose,0,0,32);
        }
        Cut("Subwoofer");
        for(int i=-3;i<=3;i++)
        {
            float h=i==0?2.12f:1.47f+.39f*Sin(i*1.41f);
            Jewel(P(.144f*i,-.17f,0),P(.234f*i,h,.21f*Cos(i)),.324f,0x278DDD,0xA8FCFF,5);
        }
        Cut("Glacier");
        for(int i=0;i<8;i++)
        {
            Tube(P(i*.127f-.446f,0,0),P((i+1)*.127f-.446f,0,0),i==7?.211f:.175f,i%3==1?Gold:i%3==2?Marine:Steel,24,175);
        }
        for(int j=-1;j<=1;j+=2)
        {
            Ball(P(-.38f,j*.12f,0),.088f,Ice);
            Tube(P(-.356f,j*.156f,0),P(.27f,j*.156f,0),.024f,Cyan,8,0);
        }
        Oval(P(.57f,0,0),P(.13f,.176f,.176f),White);
        Box(P(-.24f,-.208f,0),P(.184f,.292f,.154f),Wood,-16);
        Cut("FrostBarrel");
    }
}
