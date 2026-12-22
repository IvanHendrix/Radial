Shader "RADIAL/Sandbox/Studio Sky"
{
    Properties
    {
        _Zenith ("Zenith",Color)=(0.2,0.4,0.7,1)
        _Horizon ("Horizon",Color)=(0.6,0.9,1,1)
        _Ground ("Ground",Color)=(0.1,0.3,0.5,1)
        _Aurora ("Aurora",Float)=0
        _Sun ("Sun",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Zenith, _Horizon, _Ground;
            float _Aurora, _Sun;
            CBUFFER_END
            struct Output {float4 clipPos:SV_POSITION; float2 xy:TEXCOORD0;};
            Output vert(float3 p:POSITION)
            {
                Output o;
                o.clipPos = TransformObjectToHClip(p);
                o.xy = TransformObjectToWorld(p).xy - float2(0,2);
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float2 p=i.xy;
                float glow=exp(-dot(p*float2(0.28,0.33),p*float2(0.28,0.33)));
                float3 color=lerp(_Zenith.rgb,_Horizon.rgb,glow);
                float wave = p.y-2.35-0.53*sin(p.x*1.35+0.4)-0.28*p.x;
                color += _Aurora * float3(0.015,0.27,0.18)*exp(-abs(wave)*2.9)*smoothstep(-0.05,0.35,wave);
                float sun = length(p-float2(1.34,-2.15));
                color += _Sun * float3(0.86,0.54,0.18)*(0.75*(1-smoothstep(0.56,0.58,sun))+0.46*exp(-sun*1.6));
                float2 grid = p*1.18;
                float2 cell=floor(grid);
                float2 seed=frac(sin(float2(dot(cell,float2(21.37,93.1)),dot(cell,float2(62.5,14.17))))*4354.37);
                float2 delta=frac(grid)-0.14-seed*0.72;
                float dist=length(delta);
                float star=1-smoothstep(0.004,0.014+0.011*seed.y,dist);
                color+=(star*0.34+0.026*exp(-dist*14))*smoothstep(0.55,2.0,abs(p.y));
                for(int k=0;k<3;k++)
                {
                    float y=-2.25-k*0.74+0.42*sin(p.x*1.05+k*2.4)+0.14*sin(p.x*2.5+k);
                    color=lerp(color,_Ground.rgb,(0.25+k*0.23)*(1-smoothstep(y-0.06,y+0.06,p.y)));
                }
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
