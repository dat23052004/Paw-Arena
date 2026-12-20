Shader "PawArena/Noel/Showroom"
{
    Properties { [PerRendererData] _MainTex ("Stage", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Show; // theme, cast time, impact, spotlight x
            float _Clock;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            V vert(float4 p:POSITION,float2 uv:TEXCOORD0)
            {
                V o; o.pos=UnityObjectToClipPos(p); o.uv=uv; return o;
            }
            float glow(float2 p,float2 scale)
            {
                p*=scale;
                return exp2(-dot(p,p));
            }
            float hash(float2 p) { return frac(sin(dot(p,float2(12.71,73.75)))*2345.57); }
            // Layered ice shelves, a faceted arch and two blue fire bowls.
            float3 grotto(float x,float y,float t)
            {
                float3 c = lerp(float3(.63,.22,.38),float3(.019,.014,.106),smoothstep(0,.49,y));
                float n=sin(23*x+5*y)+.4*sin(65*x-8*y)+.22*sin(111*x+32*y);
                c+=float3(.09,.042,.12)*n*exp2(-37*(y-.21)*(y-.21));
                for(int j=0;j<3;j++)
                {
                    float a=x*(8+j*4)+.36*j;
                    float peak=abs(frac(a)-.5);
                    float slope=(.51-peak)*(.29+.26*hash(float2(floor(a),j+1)));
                    float d=y-slope+.058*j;
                    if(d<0)
                    {
                        float3 cliff=lerp(float3(.042,.054,.13),float3(.12,.13,.32),step(.5,frac(a)));
                        c=lerp(cliff,float3(.58,.64,.97),smoothstep(-.042,0,d+sin(108*x)*.009));
                    }
                }
                float2 q=float2(x*1.76,y);
                float theta=atan2(q.y,abs(q.x)+.0001);
                float lengthQ=length(q);
                float ridge=.49+.026*cos(13*theta)+.019*cos(23*theta);
                float radius=lengthQ/ridge;
                float height=frac(theta*4.7);
                float facet=abs(height-.5);
                if(radius<1)
                {
                    float3 rock=float3(.022,.031,.083)+float3(.19,.21,.37)*facet;
                    rock*=.59+.47*step(.5,height);
                    float cap=smoothstep(.67,.71,radius+.13*cos(29*theta)-.41*abs(q.x));
                    c=lerp(rock,float3(.41,.68,.99)*(.63+.62*facet),cap);
                    float cave=length(q*float2(1.17,1))-.31-.016*sin(17*theta);
                    if(cave<0)
                    {
                        c=float3(.008,.01,.051)+float3(.088,.058,.17)*exp2(cave*44);
                        float s=x*41;
                        float icicle=.28-.09*hash(floor(s).xx)+abs(frac(s)-.5)*.18-x*x*4;
                        if(y>icicle)c=lerp(float3(.12,.27,.64),float3(.45,.88,1),frac(s));
                        c+=glow(float2(x,y-.015),float2(10,22))*float3(.78,.18,.056);
                    }
                }
                float dx=abs(x)-.194;
                if(abs(dx)<.008 && y<.18)c=float3(.03,.048,.096);
                if(abs(dx)<.024 && y>.16 && y<.18)c=float3(.18,.153,.28);
                float2 flame=float2(dx+.004*sin(64*y-5*t),y-.206);
                c+=float3(.1,.84,1)*(glow(flame,float2(24,14))+.9*glow(flame,float2(88,36)));
                c+=float3(.19,.3,.55)*exp2(-42*y);
                return c;
            }
            half4 frag(V i):SV_Target
            {
                float2 uv=i.uv;
                float x=uv.x-.54, y=uv.y-.415, t=_Clock;
                bool disco=_Show.x>1.5;
                bool frost=!disco && _Show.x>.5;
                float3 tint=disco?float3(1,.04,.54):frost?float3(.47,.38,1):float3(.06,.91,1);
                float h=abs(y);
                float2 sampleUV=float2(x*(1-.36*max(0,-y))+.54,.09+.394*h/.585);
                sampleUV.y+=disco?0:.5;
                sampleUV.x+=.004*sin(t*.42);
                sampleUV.x=1-abs(1-abs(sampleUV.x));
                sampleUV.y=min(sampleUV.y,disco?.493:.993);
                float3 c=tex2D(_MainTex,sampleUV).rgb;
                if(frost) c=grotto(x,h,t);
                float2 light=float2(x+.04,y);
                c*=.68-.39*saturate(x*x*3);
                if(y<0)
                {
                    float depth=-y+.065;
                    float2 tile=float2(x*1.4,1)/depth;
                    float2 cell=abs(frac(tile*float2(1,.42))-.5);
                    float gridLight=exp2(-32*min(cell.x,cell.y));
                    float pool=length(float2(x*1.78,y+.161));
                    c=c*.047+float3(.008,.021,.071)+tint*.027;
                    c+=gridLight*tint*.17*saturate(-y*9);
                    if(disco) c+=tint*.85*exp2(-240*abs(pool-.515+.021*cos(8*t)));
                    c+=tint*.21*glow(uv-float2(_Show.w,.273),float2(6,18));
                    float wave=length((uv-float2(_Show.w,.273))*float2(1,2.96));
                    float travel=_Show.y;
                    if(travel>0) c+=tint*exp2(-165*abs(wave-travel*.52))*saturate(1-travel)*2;
                }
                else
                {
                    float beam=abs(x+.26*sin(.9*t)+y*.67);
                    c+=tint*.18*exp2(-120*beam*beam);
                    c+=tint*.13*exp2(-190*pow(abs(x-.29*cos(.84*t)-y*.54),2));
                }
                c+=glow(light,float2(3,42))*tint*.2;
                for(int j=0;j<2;j++)
                {
                    float2 grid=uv*float2(36,21)*(1+j*.67);
                    grid+=float2(sin(t*1.14+j)*.42,(disco?-1:1)*t*(.7+j*.44));
                    float a=hash(floor(grid));
                    float2 s=frac(grid)-float2(.18+.6*a,.18+.61*frac(a*37));
                    c+=smoothstep(.86,1,a)*exp2(-510*dot(s,s))*(.56+.52*sin(t*3+35*a))*lerp(tint,1,.6);
                }
                c+=_Show.z*.33*tint;
                c*=.12+.88*smoothstep(.06,.41,uv.x);
                c*=1-.8*smoothstep(.46,.73,abs(uv.x-.5));
                c*=.45+.55*smoothstep(.0,.52,1-uv.y);
                c*=1-.45*glow(uv-float2(.47,.53),float2(4,4));
                return half4(c,1);
            }
            ENDCG
        }
    }
}
