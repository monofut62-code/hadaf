// All that stands still on the roofs, in a few meshes with this one material: what each thing is made of is in its corners (StreetMasonry.cs), and so is the light
// that the sky and its neighbours give it, worked out once.
Shader "Haiba/Masonry"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        float3 _LightDirection;
        struct In { float4 p : POSITION; float3 n : NORMAL; half4 colour : COLOR; float2 strip : TEXCOORD0; half4 made : TEXCOORD1; half4 more : TEXCOORD2; half4 light : TEXCOORD3; };
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            static half4 _BaseColor; static half _Smoothness, _Metallic, _Detail, _Glint, _Set, _Worn, _Keep, _Wash, _Trim; static const float _Tile = 1.6;
            float4 _HaibaCap, _HaibaOwnWall, _HaibaFrame;     // whose court it is (Rooftop.Quarter)
            #include "HaibaWall.hlsl"
            struct Out { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float3 strip : TEXCOORD2; nointerpolation half4 colour : TEXCOORD3; nointerpolation half4 made : TEXCOORD4; nointerpolation half4 more : TEXCOORD5; half4 light : TEXCOORD6; };
            Out Vert(In i) { Out o; o.ws = TransformObjectToWorld(i.p.xyz); o.positionCS = TransformWorldToHClip(o.ws); o.n = i.n; o.strip = float3(i.strip.x * 64, i.strip.y, ComputeFogFactor(o.positionCS.z)); o.colour = i.colour; o.made = i.made; o.more = i.more; o.light = i.light; return o; }
            half4 Frag(Out o) : SV_Target
            {
                _BaseColor = half4(o.colour.rgb, 1); _Smoothness = o.colour.a; _Set = round(o.made.x * 4); _Worn = o.made.y; _Detail = o.made.z * 2; _Trim = round(o.made.w * 255.0 / 32); _Glint = o.more.x * 2; _Wash = o.more.y; _Keep = o.more.z * 16; _Metallic = o.more.w;
                if (_Wash > 0.95) { _BaseColor.rgb = _HaibaFrame.rgb; _Wash = 0; } else if (_Trim > 0.5 && _Trim < 1.5) _BaseColor.rgb = _HaibaCap.rgb; else if (_Wash > 0.45) _BaseColor.rgb *= _HaibaOwnWall.rgb;
                HaibaV2F i = (HaibaV2F)0; i.positionCS = o.positionCS; i.ws = o.ws; i.n = o.n; i.fog = o.strip.z; return HaibaWall(i, o.strip.xy, o.light);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Nothing
            float4 Vert(In i) : SV_POSITION { return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(i.p.xyz), i.n, _LightDirection))); }
            half4 Nothing() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Nothing
            float4 Vert(In i) : SV_POSITION { return TransformObjectToHClip(i.p.xyz); }
            half4 Nothing() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
