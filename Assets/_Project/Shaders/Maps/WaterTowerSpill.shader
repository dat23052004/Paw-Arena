Shader "PawArena/Maps/WaterTowerSpill"
{
    Properties
    {
        _BaseColor ("Water", Color) = (0.035, 0.62, 0.78, 0.74)
        _CrestColor ("Crests", Color) = (0.65, 0.96, 1, 0.88)
        _FlowSpeed ("Flow Speed", Float) = 1.4
        _ClipOpening ("Clip Skylight", Float) = 0
        _Foam ("Foam Ring", Float) = 0
        _HoleRect ("Skylight XZ Bounds", Vector) = (-7.1, -2.1, -3.5, 4.9)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "WaterSpill"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _CrestColor;
                float _FlowSpeed;
                float _ClipOpening;
                float _Foam;
                float4 _HoleRect;
                float4x4 _WorldToMap;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 map = mul(_WorldToMap, float4(input.positionWS, 1)).xyz;
                // Keep the authored skylight opening visible and do not spread over the coping.
                if (_ClipOpening > .5)
                {
                    clip(9.72 - max(abs(map.x), abs(map.z)));
                    bool inHole = map.x > _HoleRect.x && map.x < _HoleRect.z &&
                                  map.z > _HoleRect.y && map.z < _HoleRect.w;
                    clip(inHole ? -1 : 1);
                }
                float time = _Time.y * _FlowSpeed;
                float a = sin(map.x * 3.3 + map.z * 1.8 - time * 2.1 + sin(map.z * 2.7 + time));
                float b = sin(map.z * 4.6 - map.x * 2.5 + map.y * 2.7 + time * 1.6);
                float crest = pow(saturate((a + b) * .25 + .5), 7);
                float3 normal = normalize(input.normalWS + float3(a, 0, b) * .12);
                float fresnel = pow(1 - saturate(abs(dot(normal, GetWorldSpaceNormalizeViewDir(input.positionWS)))), 3);
                half4 color = lerp(_BaseColor, _CrestColor, saturate(crest * .75 + fresnel * .4));
                color.rgb += crest * .12;
                if (_Foam > .5)
                {
                    color = _CrestColor;
                    color.a *= saturate(.3 + (a + b) * .4);
                }
                return color;
            }
            ENDHLSL
        }
    }
}
