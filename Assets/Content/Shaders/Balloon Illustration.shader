Shader "RADIAL/Balloon"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+15" "RenderType" = "Transparent" }
        Pass
        {
            Name "Unlit"
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Always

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

            float Coverage(float distance)
            {
                float aa = max(0.004, fwidth(distance));
                return 1.0 - smoothstep(-aa, aa, distance);
            }

            float Box(float2 position, float2 center, float2 size, float radius)
            {
                float2 d = abs(position - center) - size + radius;
                return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - radius;
            }

            float Segment(float2 p, float2 start, float2 end)
            {
                float2 ray = end - start;
                return length(p - start - ray * saturate(dot(p - start, ray) / dot(ray, ray)));
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float2 sail = float2(p.x * lerp(1.38, 1.04, smoothstep(-0.43, 0.32, p.y)),
                    (p.y - 0.25) / 0.70);
                float canopy = length(sail) - 1.0;
                float envelope = min(Coverage(canopy), Coverage(-p.y - 0.40));
                float rib = Coverage(abs(abs(sail.x) - 0.46 * sqrt(saturate(1.0 - sail.y * sail.y))) - 0.12);
                float stitch = Coverage(abs(length(sail) - 0.938) - 0.012) * smoothstep(-0.25, 0.48, p.y);
                half3 coral = lerp(half3(0.69, 0.081, 0.067), half3(0.97, 0.31, 0.17), smoothstep(-0.4, 1.0, p.y));
                half3 fabric = lerp(coral, half3(1.0, 0.89, 0.65), saturate(rib + stitch * 0.28));
                fabric = lerp(half3(0.37, 0.067, 0.052), fabric, Coverage(canopy + 0.055));

                float rope = Coverage(Segment(float2(abs(p.x), p.y), float2(0.34, -0.37), float2(0.19, -0.72)) - 0.035);
                float basket = Coverage(Box(p, float2(0.0, -0.78), float2(0.25, 0.15), 0.068));
                float basketRim = Coverage(Box(p, float2(0.0, -0.68), float2(0.27, 0.044), 0.032));
                float seam = Coverage(abs(p.y + 0.79) - 0.011) * basket;
                half3 basketColor = lerp(half3(0.27, 0.104, 0.055), half3(0.52, 0.25, 0.08), seam);

                float rigging = max(basket, max(rope, basketRim));
                half3 color = lerp(half3(0.12, 0.063, 0.05), basketColor, basket);
                color = lerp(color, half3(0.65, 0.32, 0.12), basketRim);
                color = lerp(color, fabric, envelope / max(0.0001, max(envelope, rigging)));
                return half4(color, max(envelope, rigging));
            }
            ENDHLSL
        }
    }
}


