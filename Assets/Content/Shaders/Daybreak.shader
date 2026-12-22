Shader "RADIAL/Daybreak"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Out {float4 clip:SV_POSITION;float2 uv:TEXCOORD0;};
            Out vert(float3 p:POSITION)
            {
                Out o;
                o.clip=TransformObjectToHClip(p);
                o.uv=p.xy+.5;
                return o;
            }
            half4 frag(Out i):SV_Target
            {
                float2 uv=i.uv;
                float3 c=lerp(float3(.69,.79,.31),float3(.036,.29,.34),smoothstep(-.12,1.1,uv.y));
                c+=float3(.035,.048,.071)*(1-abs(uv.x-.5)*2);
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
