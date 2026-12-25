// Walls, roofs and everything built of them: plaster by world position, so a stretched box keeps its grain. Normal, roughness and occlusion come from one baked map.
Shader "Haiba/Surface"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 1, 1, 1) _Smoothness ("Smoothness", Range(0, 1)) = 0.1 _Metallic ("Metallic", Range(0, 1)) = 0
        _Detail ("Grain", Range(0, 2)) = 1 _Tile ("Metres a tile", Float) = 1.6 _Glint ("Light off the water", Range(0, 2)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        CBUFFER_START(UnityPerMaterial) half4 _BaseColor; half _Smoothness, _Metallic, _Detail, _Glint; float _Tile; CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex HaibaVert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            half4 Frag(HaibaV2F i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); float3 n = normalize(i.n), a = abs(n), T, B; float2 uv;
                if (a.y > max(a.x, a.z)) { uv = i.ws.xz; T = float3(1, 0, 0); B = float3(0, 0, 1); } else if (a.x > a.z) { uv = i.ws.zy; T = float3(0, 0, 1); B = float3(0, 1, 0); } else { uv = i.ws.xy; T = float3(1, 0, 0); B = float3(0, 1, 0); }
                half4 m = Baked(TEXTURE2D_ARGS(_HaibaPlaster, sampler_trilinear_repeat_aniso4), uv / _Tile); half4 big = SAMPLE_TEXTURE2D(_HaibaClouds, sampler_trilinear_repeat_aniso4, uv * float2(0.11, 0.17));
                n = normalize(n - (T * m.x + B * m.y) * (0.50 * _Detail));
                // Old paint: patches a little darker, and streaks where the rain runs down a wall.
                half streak = a.y > 0.6 ? 0.5 : SAMPLE_TEXTURE2D(_HaibaClouds, sampler_trilinear_repeat_aniso4, uv * float2(1.3, 0.06)).g;
                SurfaceData s = (SurfaceData)0; s.albedo = _BaseColor.rgb * lerp(1, (0.90 + 0.18 * big.r) * (0.92 + 0.14 * streak) * lerp(1.04, m.w, 0.38), saturate(_Detail)); s.metallic = _Metallic; s.smoothness = saturate(_Smoothness * lerp(1, 1.55 - 1.1 * m.z, saturate(_Detail))); s.occlusion = lerp(1, m.w, saturate(_Detail)); s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = HaibaInput(i, n); half4 c = UniversalFragmentPBR(d, s);
                [branch] if (_Glint > 0) { Light l = GetMainLight(d.shadowCoord); c.rgb += s.albedo * l.color * (_Glint * _HaibaWet.z * lerp(0.35, 1, l.shadowAttenuation) * max(0, Caustic(uv * 1.5 + 3 * big.rg, _Time.y * 0.9, 0.40) - 0.95) * saturate(1.1 - i.ws.y * 0.6)); }
                c.rgb = MixFog(c.rgb, d.fogCoord); return half4(c.rgb, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex HaibaShadowVert
            #pragma fragment HaibaNothing
            #pragma multi_compile_instancing
            #include "HaibaDepth.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex HaibaDepthVert
            #pragma fragment HaibaNothing
            #pragma multi_compile_instancing
            #include "HaibaDepth.hlsl"
            ENDHLSL
        }
    }
}
