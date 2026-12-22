Shader "RADIAL/Sunlit"
{
    Properties
    {
        _Tint ("Enamel",Color)=(0.965,0.985,1,1)
        _Cut ("Cut",Color)=(0.27,0.5,0.72,1)
        _Released ("Released", Float)=0
        _FragmentOpacity ("Fade", Float)=1
        _Lift ("Elevation",Float)=0.48
        _Fabric ("Vertex color",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Tint, _Cut;
        float _Released, _FragmentOpacity, _Lift, _Fabric;
        CBUFFER_END
        float4 _RadialHole;
        struct Vertex { float3 p:POSITION; float3 n:NORMAL; float4 color:COLOR; };
        float3 tip(float3 v)
        {
            float spin = TransformObjectToWorldDir(float3(1,0,0)).y;
            float s,c;
            sincos(_Released * 0.39 * clamp(spin*3,-1,1),s,c);
            float3 axis = float3(0.8,0.6,0);
            return v*c + cross(axis,v)*s + axis*dot(axis,v)*(1-c);
        }
        float3 worldPos(Vertex v)
        {
            return TransformObjectToWorld(float3(0,0,0)) + tip(TransformObjectToWorldDir(v.p,false));
        }
        ENDHLSL
        Pass
        {
            Name "Projected silhouette"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Less
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(Vertex v):SV_POSITION
            {
                float3 p=worldPos(v);
                p.xy -= GetMainLight().direction.xy * _Lift * (1-0.35*_Released);
                p.z=1.3;
                return TransformWorldToHClip(p);
            }
            half4 frag():SV_Target {return half4(0.012,0.046,0.081,0.30*_FragmentOpacity);}
            ENDHLSL
        }
        Pass
        {
            Name "Glaze"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Output {float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 world:TEXCOORD1;float3 color:TEXCOORD2;};
            Output vert(Vertex v)
            {
                Output o;
                o.n=tip(TransformObjectToWorldNormal(v.n));
                o.world=worldPos(v);
                o.pos=TransformWorldToHClip(o.world);
                o.color=lerp(_Tint.rgb,v.color.rgb,_Fabric);
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float3 n=normalize(i.n);
                Light sun=GetMainLight();
                float front=saturate(-n.z);
                float side=(1-smoothstep(0.17,0.89,front))*(1-_Fabric);
                float3 albedo=lerp(i.color,_Cut.rgb,side);
                float3 ambient=lerp(float3(.26,.31,.47),float3(.59,.66,.78),n.y*.5+.5);
                float diffuse=saturate(dot(n,sun.direction));
                float3 c=albedo*(ambient+0.61*diffuse*sun.color);
                float3 h=normalize(sun.direction+float3(0,0,-1));
                c+=sun.color*0.48*pow(saturate(dot(h,n)),29);
                c+=float3(.13,.17,.21)*pow(1-front,3);
                float dist=distance(i.world.xy,_RadialHole.xy);
                float hot=(1-smoothstep(.09,.72,dist))*_Released;
                c=lerp(c,float3(1.7,.49,.045),hot*.83);
                return half4(c,_FragmentOpacity);
            }
            ENDHLSL
        }
    }
}
