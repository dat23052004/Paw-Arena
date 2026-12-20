Shader "PawArena/Winter/Gateway"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-6" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            struct V { float4 p:SV_POSITION; float3 pos:TEXCOORD0; float4 tint:COLOR; };
            V Vert(float3 p:POSITION,float4 c:COLOR)
            {
                V o;
                o.p=TransformObjectToHClip(p);
                o.pos=p;
                o.tint=c;
                return o;
            }
            float band(float d,float w)
            {
                float aa=max(.001,fwidth(d)*.7);
                return 1-smoothstep(w-aa,w+aa,abs(d));
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.pos.xz;
                float t=_Time.y;
                float a=atan2(p.y,p.x);
                float r=length(p);
                float3 c=SRGBToLinear(i.tint.rgb);
                float pulse=.5+.5*sin(t*2.35);
                if(i.tint.a<.5)
                {
                    // Soft pillars and drifting motes on a single open cylinder.
                    float y=i.pos.y;
                    float stripe=pow(saturate(.5+.5*cos(17*a+t*1.4)),8);
                    float2 cell=float2(a*4.774648,y*1.9-t*.61);
                    cell.y+=sin(floor(cell.x)*3.17)*2;
                    float2 q=abs(frac(cell)-.5);
                    float flare=exp(-50*(min(q.x,q.y)+.19*max(q.x,q.y)));
                    float fade=saturate(1-y);
                    float glow=fade*fade*(.18+.47*stripe)+flare*fade*2.8;
                    return half4((c+float3(.08,.06,.08))*glow,.46*saturate(glow));
                }
                float sweep=pow(saturate(.5+.5*cos(3*a+t*2.2)),6);
                float outer=band(r-.795,.014)+band(r-.854,.006);
                float dashes=band(r-.724,.009)*smoothstep(-.45,.15,cos(12*a-t*2));
                float2 q=abs(float2(frac((a+t*.28)*1.90986)-.5,r-.637));
                float diamonds=band(q.x*.37+q.y-.044,.012);
                float wave=frac(t*.53);
                float ripple=band(r-.23-.52*wave,.009)*sin(wave*3.14159);
                float ring=outer+diamonds+dashes+.54*ripple;
                float disc=1-smoothstep(.78,.81,r);
                float halo=exp(-17*abs(r-.8))*(.62+sweep+.21*pulse);
                float3 color=c*(.37+.34*r+.17*pulse)*disc+(c+.07)*halo;
                color+=ring*(.68+c*1.6)+sweep*outer;
                return half4(color,saturate(.88*disc+halo*.66+ring));
            }
            ENDHLSL
        }
    }
}
