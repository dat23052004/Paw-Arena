using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Collections.Generic;


// Object-space fur authoring. Coordinates are those of the neutral Blender R06 export.
class CoatBake {
 const int N=2048;
 struct Point3 { public float x,y,z; }
 static Point3[] points=new Point3[N*N];
 static int[] nearest=new int[N*N];
 static void ReadSurface(){
  using(var f=new BinaryReader(File.OpenRead("mesh.bin"))){
   double[,] v=new double[3,5];
   while(f.BaseStream.Position<f.BaseStream.Length){
    for(int k=0;k<3;k++)for(int j=0;j<5;j++)v[k,j]=f.ReadSingle();
    for(int k=0;k<3;k++){v[k,0]=v[k,0]*N-.5;v[k,1]=(1-v[k,1])*N-.5;}
    double x=v[0,0],y=v[0,1],ax=v[1,0]-x,ay=v[1,1]-y,bx=v[2,0]-x,by=v[2,1]-y,det=ax*by-ay*bx;
    if(Math.Abs(det)<1e-9)continue;
    for(int j=Math.Max(0,(int)Math.Min(y,Math.Min(v[1,1],v[2,1])));j<=Math.Min(N-1,Math.Max(y,Math.Max(v[1,1],v[2,1])));j++)
    for(int i=Math.Max(0,(int)Math.Min(x,Math.Min(v[1,0],v[2,0])));i<=Math.Min(N-1,Math.Max(x,Math.Max(v[1,0],v[2,0])));i++){
     double a=((i-x)*by-(j-y)*bx)/det,b=((j-y)*ax-(i-x)*ay)/det,c=1-a-b;
     if(a<0||b<0||c<0)continue;
     int index=j*N+i;nearest[index]=index+1;
     points[index]=new Point3{x=(float)(v[0,2]*c+v[1,2]*a+v[2,2]*b),y=(float)(v[0,3]*c+v[1,3]*a+v[2,3]*b),z=(float)(v[0,4]*c+v[1,4]*a+v[2,4]*b)};
    }
   }
  }
  var copy=new int[N*N];
  for(int step=0;step<18;step++){
   Array.Copy(nearest,copy,copy.Length);
   Parallel.For(0,N,j=>{for(int i=0;i<N;i++){
    int ii=j*N+i;if(copy[ii]>0)continue;
    for(int y=Math.Max(0,j-1);y<=Math.Min(j+1,N-1)&&nearest[ii]==0;y++)
    for(int x=Math.Max(i-1,0);x<=Math.Min(i+1,N-1);x++)if(copy[y*N+x]>0){nearest[ii]=copy[y*N+x];break;}
   }});
  }
 }
 static int Mix(int a,int b,double t){
  if(t<=0)return a;if(t>=1)return b;
  int u=(int)(256*t),v=256-u;
  return ((((a&0xff00ff)*v+(b&0xff00ff)*u)>>8)&0xff00ff)|((((a&0xff00)*v+(b&0xff00)*u)>>8)&0xff00);
 }
 static double Smooth(double u){u=Math.Max(0,Math.Min(1,u));return u*u*(3-2*u);}
 static double Sq(double u){return u*u;}
 static bool Oval(double x,double z,double w,double h){return Sq(x/w)+Sq(z/h)<1;}
 static double Rep(double n){return n-Math.Round(n);}
 static bool Star(double x,double z,double r){return Math.Sqrt(Math.Abs(x))+Math.Sqrt(Math.Abs(z))<Math.Sqrt(r);}
 static bool Heart(double x,double z){return Sq(x)+Sq(z-.45*Math.Sqrt(Math.Abs(x)))<.78;}
 static double Hash(double u,double v){double s=Math.Sin(u*151+v*473)*4730;return s-Math.Floor(s);}
 // Matching markings on individual paws and the dorsal side of the tail.
 static int Markings(int id,double x,double y,double z,int k,int A,int B,int C,int D,ref int light){
  double u=Math.Abs(x),a=(u-z+2.6)*.707107;
  bool tail=y>.66,arm=u>.79&&a>.78&&z<2.82,leg=z<.86&&!tail;
  if(!arm&&!leg&&!tail)return k;
  double q=arm?(u+z-3.37)*2.29:tail?x/.17:(u-.52)/.36;
  double v=Math.Abs(q),t=arm?(a-1.33)/1.09:tail?(z-1)/1.35:(.84-z)/.84;
  double f=t-.092*v+.046*Math.Cos(q*5),d=Math.Abs(Rep(3.15*t+.21*q));
  double spot=Sq(q*.92)+Sq((t-.44)*3.9);
  bool toe=t>.74&&v<.6&&Math.Abs(v-.348)<.042;
  if(id<16){
   switch(id){
    case 0:case 1:case 13:case 14:
     if(tail||t>.013){
      double taper=Rep((t+.049*Math.Cos(5*q))*(tail?3.4:3.02));
      k=Mix(A,B,.12*Smooth(v));
      if(Math.Abs(taper)<.23-.128*(1-v))k=B;
      if(f>(tail?.75:.622))k=id==13?D:C;
     }break;
    case 2:if(f>.34)k=Mix(B,C,.57*Smooth((f-.34)*1.62));if(tail&&f>.82)k=D;break;
    case 3:if(t>.02)k=Mix(C,0xaccaea,.58*Smooth(.89-t));if(tail&&f>.716)k=C;break;
    case 4:if(f>.54+.069*(x>0?1:-1))k=C;if(tail)k=t>.82?C:B;break;
    case 5:if(tail)k=t>.792?A:f>.32?B:C;else if(t>.01)k=t>.682?A:(x>0==arm?B:C);break;
    case 6:k=Mix(B,C,Smooth((f-.18)*1.28));break;
    case 7:if(t>.11)k=f>.69?C:f>.345?D:A;break;
    case 8:if(f>.28)k=Mix(B,D,Smooth((f-.28)*1.47));if(spot<.219)k=D;break;
    case 9:if(t>.029)k=Mix(0xff93bb,0xffefb8,Smooth((t-.07)*3));if(t>.38)k=Mix(k,0x69d8de,Smooth((t-.38)*3));if(f>.75)k=A;break;
    case 10:if(t>.1){k=f>.55?B:A;if(Math.Abs(f-.52)<.019||Math.Abs(f-.52)<.074&&Math.Abs(Rep(2*q))<.13)k=C;}break;
    case 11:if(t>.01){k=Math.Abs(Rep(q*.85))+Math.Abs(Rep(t*2.5))<.46?(x>0?C:B):A;if(f>.716)k=D;}break;
    case 12:if(t>.01){k=(x>0&&!tail)?B:A;if(Heart(q*1.69,(.43-t)*5.49))k=C;if(f>.715)k=x>0?A:B;}break;
    case 15:if(tail)k=Mix(A,B,Smooth((t+.24)*1.5));else if(t>.04)k=Mix(k,B,Smooth(t));break;
   }
   if(!tail&&toe)k=Mix(k,B,.35);
   return k;
  }
  if(t<.012&&!tail)return k;
  switch(id){
   case 16:k=Mix(A,B,.41*Sq(Math.Cos(q*5)));if(f>.69||tail&&t<.23)k=B;if(spot<.27)k=C;break;
   case 17:if(tail)k=Mix(B,C,Smooth((.46-d)*4));if(spot<.32)k=spot<.15?D:B;break;
   case 18:k=f>.19?B:A;if(t>.18&&t<.49&&Math.Abs(Rep(q*1.22+t*2))<.237)k=A;if(f>.73)k=D;break;
   case 19:k=Mix(B,A,Smooth(1.2-t));if(f>.641||Star(q*.318,t-.354,.219))k=D;if(Math.Abs(f-.136)<.029)k=C;break;
   case 20:k=f>.31?B:A;if(f>.612+.109*Math.Cos(q*6))k=D;if(Math.Abs(f-.307)<.034)k=C;break;
   case 21:k=B;if(f>.62||Math.Abs(q-.68*Rep(t*3.14))<.206)k=C;if(Math.Abs(f-.28)<.023)k=D;break;
   case 22:k=A;if(t>.211&&t<.654){double r=Math.Sqrt(spot);if(Math.Abs(r-.519-.17*Math.Cos(5*Math.Atan2(t-.44,q*.24)))<.089||r<.171)k=B;}
    if(f>.71)k=B;if(Math.Abs(f-.702)<.035||Math.Abs(t-.133)<.033)k=D;break;
   case 23:if(Math.Abs(Rep(t*8.56))<.086)k=C;if(f>.69)k=q>0?D:B;break;
   case 24:k=Mix(B,C,Smooth(f+.19*Math.Sin(q*6)));if(f>.82)k=D;break;
   case 25:k=B;light=0;if(Math.Abs(Rep(2.78*t-.32*v))<.064||Math.Abs(v-.551)<.046)k=0x8f5783;if(v<.09+.87*Math.Abs(t-.41)&&t>.218&&t<.618||f>.73){k=C;light=C;}break;
   case 26:if(Math.Abs(f-.361)<.056||Math.Abs(f-.656)<.029||spot<.093)k=D;light=k;break;
   case 27:k=t>.457?B:A;if(Math.Abs(t-.46)<.022||Math.Abs(t-.46)<.089&&d<.116)k=C;if(spot<.072||Math.Abs(f-.769)<.023){k=D;light=D;}break;
   case 28:k=A;if(v<.176||spot<.44||t>.632&&Math.Abs(Rep(q*1.87))<.294)k=C;if(Math.Abs(f-.596)<.032){k=D;light=D;}break;
   case 29:if(Math.Abs(f-.28)<.035||Star(q*.27,t-.508,.211)||f>.712)k=D;else if(f>.27)k=Mix(B,A,Smooth(t));break;
   case 30:if(f>.652){k=Mix(B,D,Smooth((t-.642)*3));light=0;}if(Math.Abs(f-.641)<.032||v+Math.Abs(t-.62)*3.2<.326){k=C;light=C;}break;
   case 31:if(Math.Abs(spot-.437)<.128||Math.Abs(f-.82)<.043){k=D;light=D;}break;
   case 32:double h=t+.17*Math.Cos(q*5)+.084*Math.Sin(q*9);k=h>.61?D:h>.368?C:B;light=h>.368?k:0;break;
  }
  return k;
 }
 // R06 bind space. Use the same longitudinal landmarks for the sculpt and its painted borders.
 static int Regalia(int id,double x,double y,double z,int baseColor,int A,int B,int C,int D,ref int light){
  const int gold=0xffbb44,cream=0xffefc6,night=0x18132e;
  double u=Math.Abs(x),a=(u-z+2.6)*.707107;
  bool tail=y>.66,face=z>2.86,front=y<0;
  bool arm=u>.79&&!face&&a>.78;
  bool leg=z<.95&&!tail;
  bool end=arm||leg||tail;
  double across=arm?(u+z-3.37)*.707107:tail?x:u-.52;
  double q=across/(arm?.31:tail?.17:.36),v=Math.Abs(q);
  double t=arm?(a-1.33)/1.09:tail?(z-1)/1.35:(.84-z)/.84;
  double edge=t-.13*v;
  double rad=Math.Sqrt(Sq(x)+Sq(z-1.895));
  double angle=Math.Atan2(z-1.895,x);
  bool chin=front&&Oval(x,z-3.26,.354,.218);
  bool ear=z>3.946+.42*(.57-u);
  int k=baseColor;
  if(id!=34 && id!=38)light=0;
  switch(id){
   case 33:{ // Snow leopard: broken rosettes, glacier points and a swept white bib.
    k=Mix(0x85b8ef,A,Smooth(1.19-u*.64-.31*Math.Sin(z*3)));
    double xx=x*3.4+.39*Math.Sin(z*4)+y*.51,zz=z*3.32+.18*Math.Cos(7*x);
    double h=Hash(Math.Round(xx),Math.Round(zz));
    double ring=Sq(Rep(xx)*1.04)+Sq(Rep(zz)*.92);
    if(ring<.072+.081*h&&(!front||u>.369||!face)&&h>.12)
     k=ring<.041&&h>.44?0x9eccef:Mix(0x183560,0x496795,h);
    if(front&&Oval(u,z-1.91,.484+.033*Math.Cos(z*16),1.036))k=C;
    if(face&&front&&Oval(x,z-3.411,.55,.333))k=Mix(C,0x86c7f4,Smooth((z-3.37)*3));
    if(face&&Math.Abs(u-.35+.32*(z-3.36))<.034&&z>3.25&&z<3.52)k=B;
    if(face&&u+.64*Math.Abs(z-3.91)<.106)k=0x27c9f6;
    if(end){
     if(tail)k=t>.77?C:Math.Abs(Rep(t*3.2+.15*q))<.24?B:0x9ecff1;
     else{
      if(edge>.20)k=0x23569a;
      if(edge>.31)k=Mix(0x4abdeb,0xd6faff,Smooth((edge-.31)*3));
      if(edge>.55)k=C;
      if(Math.Abs(edge-.46)<.025||v+Math.Abs(t-.498)*5<.3)k=0xffffff;
     }
    }
    if(ear)k=0x3a70bc;if(chin)k=C;break;}
   case 34:{ // Amethyst facets fade into an obsidian frame.
    double panel=Math.Abs(z-1.94)+u*1.62;
    if(!end&&!face){
     if(panel<.89){k=panel>.82?0xffca78:panel>.67?0x33154e:panel>.586?D:panel>.45?0xc073ff:0x442876;light=panel>.58&&panel<.672?D:0;}
     if(u+.49*Math.Abs(z-1.9)<.144){k=D;light=D;}
    }
    if(end){
     double g=t+.109*Math.Cos(q*5);
     if(g>.43){k=Mix(0x311552,0x7841bc,Smooth((g-.49)*3));light=0;}
     if(g>.68){k=Mix(0x945ce8,0x92fcff,Smooth((g-.68)*3.6));}
     if(Math.Abs(g-.685)<.034||v+3.1*Math.Abs(t-.58)<.31){k=D;light=D;}
    }
    if(front&&face&&Oval(x,z-3.403,.563,.407)){k=Mix(B,0x72399d,Smooth((3.68-z)*2));light=0;}
    if(face&&u+Math.Abs(z-3.879)*.73<.118){k=D;light=D;}
    if(chin)k=0xc4abff;break;}
   case 35:{ // Repeat the actual ocellus on the fins, chest and mask.
    k=Mix(0x281127,0x913720,Smooth(.62+.35*Math.Cos(5*z+4*x)));
    if(!end&&!face){
     double wing=u+.23*(1.1-Math.Cos((z-1.81)*4));
     if(wing<.54)k=wing<.37?0xffac34:wing<.407?cream:0xae3917;
     if(wing<.25&&Math.Abs(z-1.882)<.46)k=wing<.16?cream:night;
     if(Math.Abs(wing-.62)<.026)k=gold;
    }
    if(end){
     double vein=t-.14*v+.04*Math.Cos(5*q);
     k=vein<.04?0x44172a:vein<.11?cream:vein<.17?night:vein<.63?0xdc581a:vein<.70?gold:night;
     double spot=Sq(q/.633)+Sq((t-.427)/.193);
     if(spot<1)k=spot<.114?cream:spot<.42?night:spot<.785?gold:night;
     if(Math.Abs(t-.826)<.049&&Math.Abs(Rep(q*1.63))<.186)k=cream;
     if(tail&&t>.765)k=gold;
    }
    if(face){
     if(z>3.952-.66*u||u<.123)k=0xe46c24;
     if(Math.Abs(z-3.944+.68*u)<.037||chin||ear)k=cream;
     if(Math.Abs(z-3.70+.68*u)<.042)k=gold;
    }break;}
   case 36:{ // Black lacquer peeks out between courses of vermilion armour.
    double plank=end?t-.109*v:z-.36*u;
    double f=Rep(plank*(end?3.85:3.15));
    k=Mix(0x861631,0xe03629,Smooth((f+.45)*1.45));
    if(f<-.285)k=night;
    if(f>.364)k=gold;
    if(!end&&front&&z>1.57&&z<2.79)k=Mix(0x351732,0x8f1429,Smooth((z-1.56)*.86));
    if(!end&&Math.Abs(u-.43)<.026&&z<2.67&&!front)k=0xff9a39;
    if(!end&&z>1.07&&z<1.38)k=Math.Abs(z-1.22)>.11?gold:night;
    if(end){
     if(t>.719)k=night;
     if(v+Math.Abs(t-.711)*3.8<.384)k=gold;
     if(edge>.85)k=0xb42726;
    }
    if(face){
     k=Mix(0xa41023,0xfa4524,Smooth((z-3.14)*1.6));
     if(z>3.846+.22*u||Math.Abs(z-3.55-.181*u)<.143)k=night;
     if(Math.Abs(z-3.832-.17*u)<.034||ear)k=gold;
     if(front&&z<3.45&&z>3.037&&u>.17&&u<.246+.78*(3.46-z))k=cream;
     if(chin)k=0xf68c5b;
    }break;}
   case 37:{ // A fox mantle with a split ivory chest and braided sash.
    k=Mix(0x251638,0x121127,Smooth(.58+.36*Math.Cos(5*u-3*z)));
    double lapel=z-1.51-1.55*u;
    if(!end&&!face){
     if(lapel>.056)k=lapel>.29?0x741830:0xc12237;
     if(Math.Abs(lapel-.18)<.034||Math.Abs(lapel+.046)<.021)k=gold;
     if(front&&lapel>.454+.13*Math.Cos(18*x))k=cream;
     if(z>1.07&&z<1.49)k=Math.Abs(z-1.28)>.171?gold:Math.Abs(z-1.28)<.059?0xff5142:0x9e1937;
     if(u<.12&&Math.Abs(z-1.28)+u<.157)k=gold;
    }
    if(end){
     double flame=edge+.064*Math.Cos(q*6);
     if(flame>.21)k=0xbd1a33;
     if(flame>.41)k=0xff5732;
     if(flame>.57)k=cream;
     if(Math.Abs(flame-.215)<.021||Math.Abs(flame-.524)<.018)k=gold;
     if(tail&&t<.32)k=night;
    }
    if(face){
     if(ear||z>3.755+.57*u)k=0xc42039;
     if(front&&u<.11+.38*(3.997-z)||chin||z<3.3-.45*u+.04*Math.Cos(x*17))k=cream;
     if(front&&Math.Abs(z-3.262-.28*u)<.042&&u>.267||front&&u+.69*Math.Abs(z-3.839)<.068)k=D;
    }break;}
   case 38:{ // A midnight coronation robe with a radiating sunburst.
    if(!face&&!end){
     double mantle=z-2.39+.69*u;
     if(mantle>.03){k=mantle<.102?gold:mantle<.207?0x42257f:0x20154d;light=0;}
     if(front&&rad<.498+.056*Math.Cos(8*angle)){
      k=rad<.447?0x332272:gold;light=0;
      if(Star(x,z-1.895,.491)||rad<.168){k=0xffdb68;light=0xff9933;}
      if(rad<.098){k=0xebffff;light=0x7effff;}
     }
     if(Math.Abs(z-1.217-.28*u)<.034)k=gold;
    }
    if(end){
     double arc=t-.147*v;
     if(arc>.11){k=Mix(0x251044,0x7959dd,Smooth((arc-.27)*2));light=0;}
     if(Math.Abs(arc-.197)<.026||Math.Abs(arc-.63)<.034||arc>.84)k=gold;
     if(v<.69&&Star(q*.27,t-.489,.212)){k=cream;light=D;}
     if(tail&&t>.69){k=gold;light=D;}
    }
    if(face&&front&&Oval(x,z-3.441,.544,.394)){k=Mix(0x331c65,0x8959ba,Smooth((3.71-z)*2));light=0;}
    if(face&&(ear||Math.Abs(z-3.94+.235*Math.Cos(4*x))<.027))k=gold;
    if(chin)k=0xc1abf8;break;}
   case 39:{ // Deep sea countershading, bioluminescent rows and gill slits.
    light=0;
    k=Mix(0x10203d,0x128882,Smooth(.43+.38*Math.Sin(3.7*z+y*2)));
    if(front&&!end&&Oval(u,z-1.97,.44+.031*Math.Cos(z*6),1.016)){
     double rib=Rep(4.6*(z-.75*x*x));
     k=Mix(0x15b99b,0x84e7be,Smooth(rib+.49));
     if(rib<-.35)k=0x075c61;
    }
    if(end&&t>-.16){
     double wave=t+.1*Math.Cos(q*4);
     k=Mix(0x09243f,0x19cd9f,Smooth((wave-.18)*1.48));
     if(Math.Abs(wave-.22)<.031||Math.Abs(wave-.56)<.031)k=0x193659;
     if(Sq((v-.56)/.154)+Sq(Rep(3*t)/.119)<1||wave>.921){k=0xbaff68;light=0x6be444;}
     if(v<.05+.18*Smooth(t)&&t<.74)k=C;
    }
    if(face){
     if(z<3.48&&front)k=Mix(0x13586a,0x52dab1,Smooth((3.48-z)*3.6));
     if((u>.368&&Math.Abs(Rep(6*(z-.55*u)))<.18&&z<3.86)||ear){k=C;light=C;}
     if(u+.83*Math.Abs(z-3.904)<.087)k=D;
    }break;}
  }
  return k;
 }
 static int Shade(int id,Point3 p,int A,int B,int C,int D,out int light){
  double x=p.x,y=p.y,z=p.z,u=Math.Abs(x),w=z+.035*Math.Sin(6*x+2*y),r=Math.Sqrt(x*x+Sq(z-1.86)),ang=Math.Atan2(z-1.86,x);
  bool front=y<0,tail=y>.66,arm=u>.85&&z>1,head=z>2.86,ear=z>3.94+.46*(.57-u);
  double a=(u-z+2.6)*.707, limb=arm?a:(tail?z+y*.18:1-z);
  bool paw=arm?a>2.06:tail?z>1.99:z<.28+.04*Math.Cos(7*x);
  bool chest=front&&Oval(x,z-1.68,.47,.84),muzzle=front&&Oval(x,z-3.27,.345,.224);
  bool brow=head&&z>3.76,side=head&&u>.43&&z<3.66;
  bool tabby=(brow&&u<.33&&Math.Abs(Rep(x/.2))<.46*(z-3.72)*3.8)||(side&&Math.Abs(z-3.4)<.17&&Math.Abs(Rep((z+.12*u)/.17))<(.73-Math.Abs(y))*.62&&u>.47);
  double band=arm?a:tail?z+y*.35:z;
  int k=Mix(A,B,.115*(1+Math.Cos(z*2.4+y)));
  light=0;
  switch(id){
   case 0: case 1: case 13:
    if(tabby||((tail||arm||z<.93||u>.43||!front)&&!head&&Math.Abs(Rep((band+.09*Math.Sin(6*u+2*y))/.42))<.19-.13*Math.Max(0,-y)))k=B;
    if(paw||chest||muzzle)k=C;
    if(id==13&&((!front&&Math.Abs(u-.25)<.14&&Math.Abs(z-2.1)<.35-u*.45)||paw))k=D;
    break;
   case 2: k=Mix(B,A,.55+.32*Math.Cos(z*3));if(!front&&Oval(x,(z-2.58),.10,.2)||muzzle)k=C;break;
   case 3: k=Mix(B,A,.6+.4*Math.Sin(z*1.85));if(chest||muzzle)k=C;break;
   case 4: if(paw||muzzle||front&&(u<.58-Math.Abs(z-2.47)*.56||head&&u<(3.94-z)*.30)||!front&&Math.Abs(z-2.67)<.045+.24*u&&u<.42)k=C;break;
   case 5:
    k=A;
    if(Oval(x-.53,w-3.94,.58,.58)||Oval(x+.68,w-1.07,.52,.66)||Oval(x+1.49,z-1.9,.32,.52)||!front&&Oval(x+.34,w-2.29,.42,.5))k=B;
    if(Oval(x+.58,w-3.83,.56,.64)||Oval(x-.56,w-.78,.48,.57)||Oval(x-1.28,z-1.95,.33,.58)||!front&&Oval(x-.42,w-1.96,.45,.61))k=C;
    if(tail)k=z>1.91?A:z>1.45?B:C;
    break;
   case 6: k=Mix(A,B,.14+.19*Math.Cos(z*3));if(!front&&u<.37-.9*Sq(z-2.17))k=B;if(chest||muzzle)k=C;if(paw)k=Mix(k,C,.52);break;
   case 7:k=band>3.8?B:z>2.95?C:w>1.53?A:w>.69?B:C;if(tail)k=z>2?C:z>1.48?B:A;break;
   case 8:if(front&&Oval(u-.25,z-3.56,.20,.21))k=B;if(muzzle||chest)k=C;if(tail&&paw||!front&&(Oval(x,z-2.59,.089,.089)||Oval(u-.16,z-2.38,.086,.086)))k=D;break;
   case 9:{
    double q=z-.91+1.28*x*x;
    if(tail||arm||z<.42)q=limb*2;
    if((q>1.02&&q<1.63&&!head)||brow||paw)k=Mix(B,D,.5+.5*Math.Sin(7*q));
    if(front&&Oval(u-.416,z-3.38,.115,.069))k=0xf79498;break;}
   case 10:
    if((Math.Abs(x+.385)<.134&&Math.Abs(z-3.43)<.133&&front)||(!front&&u+Math.Abs(z-2.05)<.53)||paw)k=B;
    if(Math.Abs(Math.Abs(x+.385)-.134)<.04&&Math.Abs(Rep(z*14))<.17&&z>3.26&&z<3.59||chest)k=C;break;
   case 11:k=(head?x>z-3.58:((int)Math.Floor(2*x+2*z)+(int)Math.Floor(2*x-2*z))%2==0)?A:B;if(muzzle||paw||!arm&&!head&&u+Math.Abs(Rep(z*1.75))*.64<.24)k=C;break;
   case 12: if(chest||muzzle)k=C;
    if(Heart((x+.34)*5,(z-3.66)*5)&&front||paw||arm&&x>0)k=B;
    if(!front&&Oval(x,z-2.03,.54,.60))k=C;
    if(!front&&(Heart(x/.392,(2.18-z)/.378)||u<.08&&Math.Abs(z-1.9)<.28))k=A;break;
   case 14:
    if(tabby||!head&&(tail||arm||u>.24||!front)&&Math.Abs(Rep((band+.14*Math.Cos(5*u)+.055*Math.Sin(9*y))/.385))<.24-.31*Math.Max(0,-y))k=B;
    if(chest||muzzle||paw||front&&side&&z<3.51)k=C;break;
   case 15:k=Mix(A,B,Smooth((z-3.86)*5)+Smooth((limb-(arm?1.5:.38))*2.6)+((head&&front)?Smooth(2.1-Sq(x/.41)-Sq((z-3.48)/.36)):0));break;
   case 16:
    k=Mix(A,B,.32*Sq(Math.Cos(x*14+z*.23)));
    if(r<.52&&z>1.49&&z<2.32)k=C;
    if(z>1.95&&z<2.13&&Math.Abs(u-.21)<(z-1.9)*.68||z<1.88&&z>1.69+.65*x*x&&u<.37&&Math.Abs(Rep(6*x))>.135)k=B;
    if(ear||paw)k=B;break;
   case 17:{
    double q=Math.Abs(Rep((band+.36*(z>2?x:-x)+.024*Math.Sin(x*6))*4.35));
    k=Mix(B,C,Smooth((.48-q)*3.6));if(z>3.404+.09*x&&z<3.73+.09*x&&front)k=0x383441;break;}
   case 18:
    if(head&&front&&Oval(x,z-3.56,.555,.34))k=B;
    if(paw||arm&&a>1.36&&Math.Abs(Rep(a*5))<.23||Math.Abs(z-.44)<.085)k=B;
    if(r<.49&&r>.43||r<.36&&(r<.069||r>.124&&Math.Sin(3*ang)>.08))k=B;break;
   case 19:
    if(chest||muzzle)k=C;if(Math.Abs(z-2.65)<.094||brow&&u>.26||paw)k=B;
    if(Math.Abs(z-2.55)<.028||u<.108&&Math.Abs(z-2.25)<.21||Oval(x,z-1.89,.29,.32))k=D;
    if(!front&&Math.Abs(u-.31-.12*Math.Sin(4*z))<.039&&z>1.6&&z<2.32)k=D;break;
   case 20:
    if(brow&&z>3.699+.64*u||arm||paw)k=B;
    if(chest||muzzle)k=C;
    if(z>2.15-.6*u&&z<2.45+.48*u&&u<.83&&(!front||u>2.68-z)||tail&&paw)k=D;break;
   case 21:
    if(arm||tail||z<.65)k=B;
    if((z>1.90&&z<2.74&&x>.68*(z-2.33)-.182&&x<.68*(z-2.33)+.15)||
      (z>1.12&&z<2.04&&x>.69*(z-1.65)-.121&&x<.80*(z-1.65)+.067)||paw||tabby)k=C;
    if(tail)k=z>2.01?C:B;break;
   case 22:
    if(Math.Abs(r-.29-.099*Math.Cos(5*ang))<.033||r<.12||Math.Abs(Rep(limb*4))<.14&&paw||u<.14&&brow&&z<3.976||ear)k=B;
    if(r<.055||Math.Abs(z-2.71)<.036)k=D;break;
   case 23:{
    double h=Hash(Math.Floor(z*11),Math.Floor(y*4));
    if(h>.62&&u<.3+h*.4||arm&&h>.46||paw)k=x>0?B:D;
    if(Math.Abs(Rep(z*6))<.121&&h>.33)k=C;break;}
   case 24:k=Mix(B,C,Smooth((limb-(arm?1.52:.41)+.17*Math.Sin(15*x+3*y))*1.66));
    if(head)k=Mix(B,A,Smooth((3.88-z)*2));
    if(!front&&Math.Abs(u-.26-.135*Math.Sin(5*z))<.073&&z>1.34&&z<2.68)k=D;break;
   case 25:
    if(!head&&r<.76&&(Math.Abs(Rep(r*4))<.057||Math.Abs(Math.Sin(ang*6))<.1))k=0x9e7393;
    if(Math.Abs(z-1.95)<.43&&u<.06+Math.Abs(z-1.95)*.68||paw||tabby){k=C;light=C;}break;
   case 26:k=Mix(B,A,.53+.46*Math.Sin(4*z+3*x));if(Math.Abs(Rep(z*12))<.09)k=C;if(paw||ear||Math.Abs(z-2.6)<.047)k=D;light=k;break;
   case 27:
    if(z>3.82+.07*Math.Sin(9*x)||paw||arm&&x>0)k=B;
    if(Math.Abs(x-.28*z+.59)<.023||Math.Abs(x-.28*z+.59)<.112&&Math.Abs(Rep(z*6))<.113)k=B;
    if(Math.Abs(z-2.59)<.045){k=D;light=D;}break;
   case 28:
    if(!head&&(arm||z<.87?Math.Abs(arm?u+z-3.32:u-.46)<.108||paw:Math.Abs(x)<.078||u<.47&&Math.Abs(Rep(5*(z+.53*x*x)))<.227&&z>1.12&&z<2.55)||muzzle||ear||tail&&Math.Abs(Rep(band*5))<.34)k=C;
    if(!front&&Math.Abs(x)<.065&&Math.Abs(Rep(z*5))<.26){k=D;light=D;}break;
   case 29:k=Mix(B,C,.5+.47*Math.Sin(4*z+2*y));if(r<.34||r<.59&&Math.Cos(ang*12)>.5||ear||paw)k=D;break;
   case 30:case 34:{
    double f=9,g=9,s=0;
    double q=x*3.32+y*.78,v=z*3.32+y*.48;
    for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++){
     double e=Math.Floor(q)+i,l=Math.Floor(v)+j,n=Hash(e,l),dist=Sq(q-e-.15-.7*n)+Sq(v-l-.15-.7*Hash(l+8,e));
     if(dist<f){g=f;f=dist;s=n;}else if(dist<g)g=dist;
    }
    k=Mix(B,A,s);if(id==30&&s>.8)k=Mix(C,D,s*.8);
    if(g-f<(id==34?.035:.048)&&!(head&&front&&u<.40&&z<3.79)){k=id==30?C:D;light=k;}break;}
   case 31:
    k=Mix(B,A,.55+.45*Math.Sin(4*x+4*z));
    if(Math.Abs(r-.4)<.054||Math.Abs(Math.Sin(u*10+z*6+Math.Sin(z*13)+3*y))<.18){k=r<.56?D:C;light=k;}break;
   case 32:{
    double h=limb+.19*Math.Sin(x*14+y*6)+.08*Math.Cos(z*25);
    if(!head&&h>(arm?1.35:.29)&&(arm||tail||z<.84)){k=h>(arm?1.9:.78)?D:C;light=k;}
    if(head)k=B;if(ear||tabby||!front&&r<.6&&Math.Abs(x-.09*Math.Sin(z*12))<.053){k=C;light=k;}break;}
   case 38:{
    double q=x*6+z+y,v=z*6+y;
    k=Mix(B,A,.5+.5*Math.Sin(z*5+3*x+Math.Sin(8*y)));
    k=Mix(k,C,.55*Math.Pow(.5+.5*Math.Cos(x*6+y*4-z*4),5));
    if(Star(Rep(q),Rep(v),.23)&&Hash(Math.Round(q),Math.Round(v))>.56||Math.Abs(z-1.75)<.037||ear||paw&&tail){k=D;light=D;}break;}
  }
  k=id>=33?Regalia(id,x,y,z,k,A,B,C,D,ref light):Markings(id,x,y,z,k,A,B,C,D,ref light);
  if(ear&&front&&u>.38&&z<4.24&&u<.545&&id!=34)k=Mix(k,id<15?0xffaba1:D,.76);
  if(front&&head&&u<.487&&z>3.17&&z<3.81){
   // Maintain contrast under the separate ink geometry on dark coats.
   double mask=Math.Max(1-Sq((u-.25)/.235)-Sq((z-3.543)/.26),1-Sq(x/.53)-Sq((z-3.32)/.168));
   if(mask>0&&((k>>8)&255)<114)k=Mix(k,0xffecd4,.32*Smooth(mask*2));
  }
  // Bridge the shoulder, the breast ornament and the body silhouette.
  if(id>=25&&id<=32&&!head&&!tail&&z>.84){
   double mantle=z-2.31+.49*u-.038*Math.Cos(11*u);
   if(id==25){
    double arc=Rep((z-.38*Math.Cos(u*4))*3.07);
    if(mantle>.04&&Math.Abs(arc)<.043&&u<1.08)k=0x985078;
    if(Math.Abs(mantle-.047)<.038&&u<1.14)k=C;
   }
   if(id==26){
    if(mantle>.092&&z<2.88)k=Mix(B,A,.63);
    if(Math.Abs(mantle-.147)<.029){k=D;light=D;}
    if(front&&r<.37){k=r>.335?D:r>.273?C:B;light=Mix(k,0, .58);}
    if(front&&Math.Abs(x)<.236&&Math.Abs(Rep(x*11))<.31&&Math.Abs(z-1.86)<.081+.104*Sq(Math.Cos(x*21))){k=A;light=A;}
   }
   if(id==27&&front&&Oval(x-.269,z-2.046,.219,.251)){
    double spark=Sq(x-.269)+Sq(z-2.046);
    k=spark>.027?B:D;light=k==D?D:0;
   }
   if(id==28&&front){
    if(z<2.66&&z>1.169&&u<.503){
     double hc=(z+.68*x*x)*4.06;
     k=Math.Abs(x)<.059||Math.Abs(Rep(hc))<.204&&u<.485-.076*Math.Cos(z*8)?C:A;
    }
    if(Heart(x/.195,(z-2.15)/.182)){k=D;light=D;}
   }
   if(id==29){
    if(Math.Abs(mantle-.23)<.047||Math.Abs(u-.632+Sq(z-1.88)*.36)<.027&&z<2.249)k=D;
    if(r<.291){k=r>.231?B:Star(x,z-1.86,.34)?D:A;}
   }
   if(id==30&&front&&Math.Abs(z-1.65)+u*1.58<.69){
    double cut=u+Math.Abs(z-1.65)*.63;
    k=cut>.41?C:cut>.271?B:cut>.171?D:C;
    light=cut>.41||cut<.171?C:0;
   }
   if(id==31&&front){
    if(r<.402){k=Mix(B,A,Smooth(.94-r*2.1));light=0;}
    if(Star(x,z-1.86,.319)){k=D;light=D;}
   }
   if(id==32){
    double tongue=.175*Math.Sin(13*u+2*y)+.07*Math.Sin(22*u+z*4);
    double flame=z-2.08+u*.43+tongue;
    if(u<.85&&z>1.45){k=flame>.353?B:flame>.174?C:flame>.128?D:A;light=k==C?C:k==D?D:0;}
    if(z<1.36&&u<.76){k=B;light=0;}
    if(front&&r<.48&&Math.Abs(x-.091*Math.Sin(11*z))<.04+.16*(2.28-z)){k=C;light=C;}
   }
  }
  // Keep paw markings and blush, with no repeating fibre noise on the coat.
  bool fur=id<16||id==20||id==24||id==33||id==35||id==37;

  if(head&&front&&z<3.81&&z>3.2&&u<.52){
    double d=Sq((u-.256)/.201)+Sq((z-3.556)/.254);
    if(d<1.15)k=Mix(k,0x210f26,Smooth(1.18-d)*.38);
    if(z<3.46&&u>.25&&fur)k=Mix(k,0xfa8b73,.29*Smooth(1-Sq((u-.39)/.15)-Sq((z-3.36)/.088)));
  }
  if(id==0||id==1||id==13||id==14){
   if(head&&z>3.69&&z<3.995&&u<.254&&Math.Abs(u-.135)<.25*(z-3.68))k=B;
   if(!front&&!tail&&u<.045+.07*Math.Cos(z*9)&&z>1.32&&z<2.76)k=B;
  }
  if(id==16&&head&&front&&z<3.78)k=Mix(A,0xffcc48,.42);
  if(id==21&&Math.Abs(z-1.97)<.093&&u<.27&&!tail)k=C;
  if(id==22&&!tail&&!head&&!arm&&z>.86){
   double scroll=Math.Sin(15*z+4*x);
   if(Math.Abs(Math.Abs(x)-.5-.094*scroll)<.018||Math.Abs(z-.37)<.023||Math.Abs(z-.48)<.026)k=B;
   if(Math.Abs(r-.56)<.035||Math.Abs(z-.42)<.018)k=D;
  }
  if((id==31||id==30)&&front&&head&&Oval(x,z-3.45,.51,.39)){k=Mix(B,A,.45);light=0;}
  // Broad, subtle contact tint. Let scene lighting shape the shoulders and back.
  double shade=.064*Math.Exp(-Sq((z-2.83)/.20))+.048*Math.Exp(-Sq(z/.16))
               +.035*Math.Exp(-Sq((z-1.01)/.28)-Sq(x/.24));
  shade+=.038*Smooth((u-.72)/.35)*Smooth((y+.18)*1.45)*Smooth(1.5-a);
  if(id>=33)shade+=.032*Smooth(y*3)*Smooth((.69-y)*9)*Smooth((z-1.48)*2.8)*Smooth(3.8-z);
  k=Mix(k,0x25182f,shade);
  if(front&&u<.58&&head&&z<3.83)light=0;
  return k;
 }
 // A small separable tent filter on the padded UV islands softens stair steps
 // without smearing adjacent islands or reducing the 2K output resolution.
 static int Tent(int a,int b,int c){
  int rb=((a&0xff00ff)+2*(b&0xff00ff)+(c&0xff00ff)+0x020002)>>2;
  int g=((a&0xff00)+2*(b&0xff00)+(c&0xff00)+0x0200)>>2;
  return (rb&0xff00ff)|(g&0xff00);
 }
 static void Feather(int[] pixels,int[] scratch){
  Parallel.For(0,N,y=>{
   int first=y*N,last=first+N-1;
   for(int i=first;i<=last;i++)
    scratch[i]=Tent(pixels[Math.Max(i-1,first)],pixels[i],pixels[Math.Min(i+1,last)]);
  });
  Parallel.For(0,N,y=>{
   int up=y>0?N:0,down=y<N-1?N:0;
   for(int i=y*N;i<(y+1)*N;i++)
    pixels[i]=Tent(scratch[i-up],scratch[i],scratch[i+down]);
  });
 }
 static void Save(string path,int[] pixels){
  using(var img=new Bitmap(N,N,PixelFormat.Format32bppRgb)){
   var data=img.LockBits(new Rectangle(0,0,N,N),ImageLockMode.WriteOnly,img.PixelFormat);
   Marshal.Copy(pixels,0,data.Scan0,pixels.Length);img.UnlockBits(data);
   img.Save(path,ImageFormat.Png);
  }
 }
 static void Main(string[] args){
  ReadSurface();
  int index=0;
  var scratch=new int[N*N];
  foreach(string line in File.ReadAllLines("Skins.txt")){
   if(line.Trim().Length==0)continue;
   var row=line.Split(' ');int id=index++;
   if(args.Length>0&&Array.IndexOf(args,row[0])<0)continue;
   var palette=Array.ConvertAll(new[]{row[2],row[3],row[4],row[5]},s=>Convert.ToInt32(s,16));
   int[] tex=new int[N*N],em=new int[N*N];
   Parallel.For(0,N,j=>{
    for(int i=j*N;i<(j+1)*N;i++)if(nearest[i]==i+1)
     tex[i]=Shade(id,points[i],palette[0],palette[1],palette[2],palette[3],out em[i]);
   });
   for(int i=0;i<tex.Length;i++){
    int v=nearest[i]-1;
    if(v<0)tex[i]=palette[0];
    else if(v!=i){tex[i]=tex[v];em[i]=em[v];}
   }
   Feather(tex,scratch);
   Feather(tex,scratch);
   Save("Bake/"+row[0]+".png",tex);
   if(Array.Exists(em,c=>c!=0)){
    Feather(em,scratch);
    Save("Bake/"+row[0]+"_light.png",em);
   }
   Console.WriteLine(row[0]);
  }
 }
}
