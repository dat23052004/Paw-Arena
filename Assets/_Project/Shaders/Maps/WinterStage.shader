Shader "PawArena/Winter/Stage light"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Back Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 p:SV_POSITION; float3 pos:TEXCOORD0; half3 c:COLOR; };
            V Vert(float3 p:POSITION,float4 c:COLOR)
            {
                V o;
                o.p=TransformObjectToHClip(p);
                o.pos=p;
                o.c=c.rgb;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float a=atan2(i.pos.z,i.pos.x);
                float h=saturate(i.pos.y/2.9);
                float t=_Time.y;
                float ribbons=pow(.5+.5*cos(a*12+t*2+h*3),6);
                float rays=pow(.5+.5*cos(a*29-t*4),12);
                float edge=exp(-h*16);
                float glints=pow(.5+.5*cos(a*18-h*9),15)*pow(.5+.5*sin(h*35-t*6),12);
                return half4(i.c,(.085+.27*ribbons+.14*rays+.91*glints)*(1-h)*(1-h)+.68*edge);
            }
            ENDHLSL
        }
    }
}
