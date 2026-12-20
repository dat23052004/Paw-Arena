Shader "PawArena/Noel/Lustre"
{
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass
  {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Out { float4 vertex:SV_POSITION; float3 normal:TEXCOORD0; float3 world:TEXCOORD1; float4 tint:COLOR; };
   Out vert(float3 p:POSITION,float3 n:NORMAL,float4 c:COLOR)
   {
       Out o;
       float m=round(c.a*255);
       if(m==61) p.yz+=float2(.065,.097)*sin(3*_Time.y+p.x*4)*abs(p.x);
       o.world=TransformObjectToWorld(p);
       o.vertex=TransformWorldToHClip(o.world);
       o.normal=TransformObjectToWorldNormal(n);
       float energy=.5+.5*sin(p.x*18+p.y*3-_Time.y*5);
       o.tint=float4(c.rgb*c.rgb,c.a);
       if(m==32 || m==33) o.tint.rgb*=.39+1.45*energy;
       if(m==61) o.tint.rgb=lerp(o.tint.rgb,float3(.14,1,.87),energy*.62);
       return o;
   }
   half4 frag(Out i):SV_Target
   {
       float3 n=normalize(i.normal);
       float3 v=GetWorldSpaceNormalizeViewDir(i.world);
       float3 l=normalize(float3(.42,.79,.11)+.71*v);
       float f=saturate(dot(n,l)*.68+.44);
       float edge=pow(1-saturate(abs(dot(n,v))),3);
       float g=pow(saturate(dot(n,normalize(l+v))),34);
       float3 c=i.tint.rgb*(.41+.76*f)+float3(.08,.29,.52)*edge+g*.38;
       if(i.tint.a<.26)c=i.tint.rgb*1.35+.043;
       return half4(c,1);
   }
   ENDHLSL
  }
 }
}
