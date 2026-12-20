Shader "PawArena/Winter/Solstice"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+490" }
        Pass
        {
            Cull Front ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos:SV_POSITION; float3 d:TEXCOORD0; };
            V Vert(float3 p:POSITION)
            {
                V o;
                o.d=TransformObjectToWorld(p)-_WorldSpaceCameraPos;
                o.pos=TransformObjectToHClip(p);
                #if UNITY_REVERSED_Z
                    o.pos.z=o.pos.w*0.000001;
                #else
                    o.pos.z=o.pos.w*0.999999;
                #endif
                return o;
            }
            float hash(float2 p) { float3 q=frac(p.xyx*float3(.1031,.103,.0973)); q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z); }
            float noise(float2 p)
            {
                float2 f=frac(p),a=floor(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
            }
            half4 Frag(V i):SV_Target
            {
                float3 d=normalize(i.d);
                float3 c=lerp(float3(.085,.62,.97),float3(.56,.91,1),smoothstep(-.92,-.12,d.y));
                c=lerp(c,float3(.065,.70,.95),smoothstep(-.12,.22,d.y));
                c=lerp(c,float3(.032,.27,.86),smoothstep(.23,.94,d.y));
                float2 p=d.xz*2.6/max(.1,d.y+.14)+float2(.012*_Time.y,0);
                float n=noise(p)+.48*noise(p*2.2)+.19*noise(p*5);
                c=lerp(c,float3(.97,.99,1),smoothstep(.97,1.35,n)*smoothstep(.015,.24,d.y)*.54);
                float s=saturate(dot(d,normalize(float3(-.62,.36,.71))));
                c+=float3(1,.91,.52)*(.5*pow(s,48)+smoothstep(.996,.997,s));
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
