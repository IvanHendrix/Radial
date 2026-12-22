Shader "RADIAL/Sandbox/Beveled Wall"
{
    Properties
    {
        _Top ("Top",Color)=(1,0.5,0.2,1)
        _Bottom ("Bottom",Color)=(1,0.1,0.12,1)
        _Cut ("Inner faces",Color)=(0.7,0.1,0.05,1)
        _Gloss ("Gloss",Range(0,1))=0.8
        _Metal ("Metal",Range(0,1))=0
        _Ice ("Crystal",Range(0,1))=0
        _Tilt ("Visual tilt",Range(0,0.4))=0.25
        _FragmentOpacity ("Opacity",Float)=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Top, _Bottom, _Cut;
        float _Gloss, _Metal, _Ice, _Tilt, _FragmentOpacity;
        CBUFFER_END
        struct Input { float3 p:POSITION; float3 n:NORMAL; float4 size:TEXCOORD0; };
        ENDHLSL

        Pass
        {
            Name "Soft projection"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Output { float4 clipPos:SV_POSITION; float2 xy:TEXCOORD0; float3 shape:TEXCOORD1; };
            Output vert(Input v)
            {
                Output o;
                float2 halfSize = v.size.xy * 0.5;
                float blur = min(0.19, halfSize.y * 0.77);
                o.xy = sign(v.p.xy) * (halfSize + blur);
                o.shape = float3(halfSize, blur);
                float3 world = TransformObjectToWorld(float3(o.xy / v.size.xy, 0));
                world.xy -= GetMainLight().direction.xy * 0.19;
                world.z += 0.32;
                o.clipPos = TransformWorldToHClip(world);
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float r = i.shape.z * 0.56;
                float2 d = abs(i.xy) - i.shape.xy + r;
                float dist = length(max(d,0)) + min(max(d.x,d.y),0) - r;
                float shade = 1-smoothstep(-i.shape.z, i.shape.z, dist);
                return half4(0.015,0.008,0.066,shade * 0.42 * _FragmentOpacity);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Enamel"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Output { float4 clipPos:SV_POSITION; float3 normal:TEXCOORD0; float3 local:TEXCOORD1; };

            float3 tilt(float3 v, float angle)
            {
                float s,c;
                sincos(angle,s,c);
                float3 axis = float3(0.6,0.8,0);
                return v*c + cross(axis,v)*s + axis*dot(axis,v)*(1-c);
            }

            Output vert(Input v)
            {
                Output o;
                float3 center = TransformObjectToWorld(float3(0,0,0));
                float3 offset = TransformObjectToWorldDir(v.p, false);
                float3 normal = TransformObjectToWorldNormal(v.n);
                // Only spinning cells tip towards the viewer. Leave the simulation transform untouched.
                float spin = TransformObjectToWorldDir(float3(1,0,0)).y;
                float angle = _Tilt * clamp(spin*3.5,-1,1);
                o.clipPos = TransformWorldToHClip(center + tilt(offset,angle));
                o.normal = tilt(normal,angle);
                o.local = v.p;
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float3 n = normalize(i.normal);
                Light key = GetMainLight();
                float3 l = key.direction;
                float3 eye = float3(0,0,-1);
                float front = saturate(-n.z);
                float edge = 1-smoothstep(0.24,0.85,front);
                float t = saturate(0.5 + i.local.y*0.88 - i.local.x*0.21);
                float3 base = lerp(_Bottom.rgb,_Top.rgb,t);
                float3 refl = reflect(-eye,n);
                float stripe = refl.y + 0.21*i.local.x + 0.52*i.local.y + 0.21*i.local.x*i.local.x;
                float band = smoothstep(0.06,0.095,stripe) * (1-smoothstep(0.1,0.38,stripe));
                base *= lerp(1,0.40+0.98*smoothstep(-0.07,0.02,stripe),_Metal);
                float facet = abs(i.local.x - 0.16*i.local.y + 0.18);
                float glint = 1-smoothstep(0.025,0.045,facet);
                glint += 0.5*(1-smoothstep(0.005,0.012,abs(facet-0.075)));
                base = lerp(base,_Cut.rgb*(0.85+0.35*cos(i.local.z*11)),edge);
                float diffuse = saturate(dot(n,l));
                float3 color = base * (0.33 + 0.75 * diffuse * key.color);
                float spec = pow(saturate(dot(n,normalize(eye+l))),lerp(16,72,_Gloss));
                float strip = pow(saturate(dot(n,normalize(float3(-0.08,0.52,-1)))),24);
                float rim = pow(1-front,3);
                color += key.color * spec * _Gloss * 0.78;
                color += (0.42*strip + 0.14*band*front) * _Gloss;
                color += _Ice * front * (0.21*glint + 0.30*pow(abs(i.local.y)*2,5));
                color += _Metal * float3(1,0.52,0.15) * (0.65*strip + 0.35*pow(saturate(-n.y),3));
                color += (0.08+0.24*_Metal)*rim*_Top.rgb;
                return half4(color,_FragmentOpacity);
            }
            ENDHLSL
        }
    }
}
