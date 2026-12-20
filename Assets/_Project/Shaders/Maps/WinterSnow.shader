Shader "PawArena/Winter/Flurries"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float fade:TEXCOORD1; };
            V Vert(float3 pos:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                o.pos=TransformObjectToHClip(pos);
                o.uv=uv*2-1;
                float3 p=TransformObjectToWorld(pos);
                o.fade=smoothstep(.04,.6,p.y)*smoothstep(.8,3.4,distance(p,_WorldSpaceCameraPos));
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                return half4(.94,.99,1,(1-smoothstep(.15,1,dot(i.uv,i.uv)))*i.fade*.92);
            }
            ENDHLSL
        }
    }
}
