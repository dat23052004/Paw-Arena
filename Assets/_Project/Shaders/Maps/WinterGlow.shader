Shader "PawArena/Winter/Lanterns"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            struct V { float4 p:SV_POSITION;float2 uv:TEXCOORD0;half3 color:COLOR; };
            V Vert(float3 pos:POSITION,float2 uv:TEXCOORD0,float4 color:COLOR)
            {
                V o;
                float3 p=TransformWorldToView(TransformObjectToWorld(pos));
                o.p=mul(UNITY_MATRIX_P,float4(p+float3(uv,length(uv)*0.21),1));
                o.uv=uv/(1.414214*length(uv));
                o.color=color.rgb*(.92+.08*sin(_Time.y*3.0+pos.x*4.0));
                // A phase of 255 is reserved for the stationary lobby lights.
                if(color.a<.999)
                {
                    float angle=color.a*(255.0/254.0)*6.2831853;
                    float pulse=pow(saturate(.5+.5*cos(2*angle-3.5*_Time.y)),8);
                    o.color=SRGBToLinear(color.rgb)*(.14+1.03*pulse);
                }
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float d=dot(i.uv,i.uv)*4;
                return half4(i.color*(.59*exp(-d*5)+.37*exp(-d*26)),0);
            }
            ENDHLSL
        }
    }
}

