Shader "PawArena/Winter/Confection"
{
    Properties { _BaseMap("Base",2D)="white"{} _BaseColor("Tint",Color)=(1,1,1,1) _Cull("Cull",Float)=2 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct V { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 n:TEXCOORD1; float4 tint:COLOR; };
            V Vert(float3 pos:POSITION,float3 n:NORMAL,float4 c:COLOR)
            {
                V o;
                o.world=TransformObjectToWorld(pos);
                o.pos=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(n);
                o.tint=float4(SRGBToLinear(c.rgb),c.a);
                // Reuse vertex tint for the animated bulbs. Each socket lights up as the wave passes.
                if(abs(c.a-51.0/255.0)<.001)
                {
                    float a=atan2(pos.x,pos.y-3.55);
                    float pulse=pow(saturate(.5+.5*cos(2*a-3.5*_Time.y)),8);
                    o.tint.rgb=o.tint.rgb*(.34+.85*pulse)+float3(.042,.01,.002);
                    o.tint.a=0;
                }
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 n=normalize(i.n);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                float3 l=normalize(float3(-0.45,0.8,-0.32));
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                float3 h=normalize(l+v);
                float sh=sun.shadowAttenuation;
                float diffuse=saturate(dot(n,l)*.62+.47);
                float3 ambient=lerp(float3(.24,.25,.38),float3(.45,.54,.64),saturate(.5+.5*n.y));
                float3 col=i.tint.rgb*(ambient+float3(.59,.52,.45)*diffuse*sh);
                float gloss=step(.45,i.tint.a)*(1-step(.85,i.tint.a));
                col+=(.027+.64*gloss)*pow(saturate(dot(n,h)),38)*sh;
                col+=float3(.24,.5,.8)*pow(1-saturate(dot(v,n)),4)*(.09+.29*gloss);
                col=lerp(col,i.tint.rgb*1.52+.045,1-step(.18,i.tint.a));
                // A glint sweeps across the enamel on the Spin sign.
                if (abs(i.tint.a-63.0/255.0)<.001)
                {
                    float3 p=TransformWorldToObject(i.world);
                    float x=p.x+.4*p.y+2.8-8*frac(_Time.y*.32);
                    col+=float3(.31,.15,.08)*exp(-18*x*x)+float3(.12,.016,.027)*saturate(p.y);
                }
                return half4(col,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}

