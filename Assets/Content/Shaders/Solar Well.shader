Shader "RADIAL/Solar Well"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _RadialHole;
            struct Out {float4 pos:SV_POSITION; float2 xy:TEXCOORD0;};
            Out vert(float3 p:POSITION)
            {
                Out o;
                o.pos=TransformObjectToHClip(p);
                o.xy=p.xy*5.0;
                return o;
            }

            // Each stream follows a continuous polar path through the rim into the core.
            float sparks(float radius,float angle,float time,float seed)
            {
                float lane=(angle+radius*1.6+time*1.32)*1.9098593;
                float id=floor(lane);
                float rand=frac(sin((id+seed)*17.71)*8031.1);
                float age=frac(time*(1.12+rand*.8)+rand);
                float r=lerp(1.99,.1,age*age);
                float2 d=float2((frac(lane)-.5)*radius*.52,radius-r);
                d.x-=1.6*radius*d.y;
                return (1-smoothstep(.012,.053,length(d)))*smoothstep(.0,.21,age)*(1-smoothstep(.75,1.,age));
            }
            half4 frag(Out i):SV_Target
            {
                float2 p=i.xy;
                float r=length(p);
                float t=_Time.y;
                float a=atan2(p.y,p.x+.00001);
                float w=max(.012,fwidth(r));
                float core=1-smoothstep(.91-w,.91+w,r);
                float wave=a*3+8*r+t*6;
                float arms=pow(.5+.5*cos(wave),4);
                float rim=abs(r-.925-.014*cos(2*a+t*5));
                float ring=1-smoothstep(.028,.055+w,rim);
                float halo=exp(-5.4*rim);
                float3 ember=float3(1,.20,.012);
                float3 color=float3(.006,.002,.019)*core;
                color+=float3(.20,.028,.10)*arms*smoothstep(.19,.82,r)*core;
                color+=ember*(halo*.88+arms*halo*.52)+float3(1,.79,.31)*ring;
                float2 drift=_RadialHole.zw;
                float v=saturate(length(drift));
                float2 dir=drift/max(.001,length(drift));
                float tail=saturate(-dot(p,dir)/2);
                float across=abs(dir.x*p.y-dir.y*p.x);
                color+=ember*v*tail*.31*exp(-across*across*3)*(1-core);
                float dust=sparks(r,a,t,1)+sparks(r,a+1.3,t*.93,9);
                color+=float3(1.5,.78,.23)*dust;
                float fade=1-smoothstep(1.8,2.48,r);
                return half4(color*fade,saturate(core+ring+.32*halo));
            }
            ENDHLSL
        }
    }
}
