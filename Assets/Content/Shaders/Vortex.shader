Shader "RADIAL/Vortex"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-15" "RenderType" = "Transparent" }
        Pass
        {
            Name "Unlit"
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            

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
                float2 p = input.uv * 2.0 - 1.0;
                float radius = length(p);
                float aa = max(0.005, fwidth(radius));
                float angle = atan2(p.y, p.x + 0.00001);
                float phase = 3.0 * (angle + 3.1 * radius - _Time.y * 1.85);
                float arms = pow(0.5 + 0.5 * cos(phase), 3.0);
                float spiral = arms * smoothstep(0.12, 0.33, radius) * (1.0 - smoothstep(0.73, 0.87, radius));

                half3 ink = half3(0.007, 0.019, 0.024);
                half3 teal = half3(0.037, 0.14, 0.14);
                half3 color = lerp(ink, teal, spiral);
                color = lerp(color, half3(0.23, 0.054, 0.059), smoothstep(0.825, 0.865, radius));
                half3 rim = lerp(half3(0.68, 0.12, 0.10), half3(0.99, 0.32, 0.19),
                    0.5 + 0.5 * cos(angle + 0.9));
                color = lerp(color, rim, smoothstep(0.867 - aa, 0.867 + aa, radius));
                return half4(color, 1.0 - smoothstep(0.975 - aa, 0.975 + aa, radius));
            }
            ENDHLSL
        }
    }
}

