Shader "RADIAL/Sky Gradient"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Opaque" }
        Pass
        {
            Name "Unlit"
            ZWrite Off
            Cull Off
            
            

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float y = saturate(input.uv.y * 1.2 - 0.1);
                const half3 low = half3(0.49, 0.63, 0.31);
                const half3 middle = half3(0.20, 0.44, 0.34);
                const half3 high = half3(0.071, 0.28, 0.265);
                half3 sky = lerp(low, middle, smoothstep(0.0, 0.64, y));
                return half4(lerp(sky, high, smoothstep(0.34, 1.0, y)), 1);
            }
            ENDHLSL
        }
    }
}

