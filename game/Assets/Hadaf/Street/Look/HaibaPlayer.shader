// A man: colour with smoothness in its alpha, his own slopes, then what skin and cloth do with light. Skin is told from cloth by its smoothness and its hue
// (street_paint.py writes 0.38 to 0.40 for skin only). Light goes a little way into it and comes out red; both catch the sky at the edge.
Shader "Haiba/Player"
{
    Properties
    {
        _BaseMap ("Colour, smoothness", 2D) = "white" {} _BaseColor ("Tint", Color) = (1, 1, 1, 1) _BumpMap ("Slopes", 2D) = "bump" {} _BumpScale ("Slope", Float) = 0.7
        _Skin ("Skin", Range(0, 1)) = 1 _Rim ("Edge light", Range(0, 2)) = 1 _Grain ("Weave and pores", Range(0, 2)) = 1 _GrainTile ("Weave tiles", Float) = 46 _Kit ("Red cloth becomes, how much", Color) = (1, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; half4 _BaseColor, _Kit; half _BumpScale, _Skin, _Rim, _Grain; float _GrainTile; CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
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

            half3 Under(half3 albedo, Light l, half3 n, half3 v, half beam)
            {
                // Past the edge of the light it goes on, red furthest, then green: what wraps round less what the surface already shows.
                half d = dot(n, l.direction), a = l.shadowAttenuation * l.distanceAttenuation, lit = saturate(d); half3 wrap = half3(0.52, 0.24, 0.15), soft = saturate((d + wrap) / (1 + wrap)); soft *= soft;
                half3 deep = max(0, soft - lit * lit) * half3(1, 0.56, 0.42) * lerp(0.25, 0.75, a);
                // Against the light the thin parts glow through.
                half through = beam * pow(saturate(dot(v, -normalize(l.direction + n * 0.55))), 3) * 0.26 * a; return (deep + through * half3(1, 0.42, 0.26)) * albedo * l.color;
            }

            half4 Frag(HaibaV2F i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv); c *= _BaseColor; half skin = _Skin * smoothstep(0.345, 0.365, c.a) * (1 - smoothstep(0.43, 0.47, c.a)) * smoothstep(1.03, 1.14, c.r / max(c.g, 0.01)) * smoothstep(0.98, 1.08, c.g / max(c.b, 0.01));
                half red = (1 - skin) * _Kit.a * smoothstep(2.4, 3.4, c.r / max(max(c.g, c.b), 0.004)) * smoothstep(0.02, 0.06, c.r); c.rgb = lerp(c.rgb, _Kit.rgb * (c.r * 1.7 + 0.1), red);
                half4 g = Baked(TEXTURE2D_ARGS(_HaibaCloth, sampler_trilinear_repeat_aniso4), i.uv * _GrainTile), p = Baked(TEXTURE2D_ARGS(_HaibaConcrete, sampler_trilinear_repeat_aniso4), i.uv * 22); half2 fine = lerp(g.xy * 0.45, p.xy * 0.30, skin) * _Grain; half cloth = 1 - skin;
                half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale); nt.xy -= fine; float3 N = normalize(i.n), B = cross(N, i.t.xyz) * i.t.w; float3 n = normalize(i.t.xyz * nt.x + B * nt.y + N * nt.z);
                SurfaceData s = (SurfaceData)0; s.albedo = c.rgb * lerp(1, g.w, 0.35 * cloth * saturate(_Grain)); s.smoothness = saturate(c.a * lerp(1.18 - 0.36 * g.z, 1.28 - 0.42 * p.z, skin)); s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = HaibaInput(i, n); half3 v = d.viewDirectionWS; half4 o = UniversalFragmentPBR(d, s); Light l = GetMainLight(d.shadowCoord);
                if (skin > 0.01)
                {
                    half3 under = Under(s.albedo, l, normalize(lerp(n, N, 0.6)), v, 1);
                    #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount(); for (uint k = 0; k < count; k++) under += 0.04 * Under(s.albedo, GetAdditionalLight(k, i.ws), N, v, 0);
                    #endif
                    o.rgb += under / (1 + 2.2 * dot(under, half3(0.4, 0.4, 0.2))) * skin;   // never a glow of its own
                }
                // The rim: at the edge of the body the sky, and the sun if it is behind him.
                half edge = pow(1 - saturate(dot(n, v)), 3.5), behind = saturate(0.35 - 0.65 * dot(v, l.direction)); half3 sky = SampleSH(float3(n.x, 0.8, n.z));
                o.rgb += edge * _Rim * saturate(0.55 + 0.6 * n.y) * (sky * 0.55 + l.color * (behind * lerp(0.25, 1, l.shadowAttenuation))) * lerp(half3(1, 1, 1), s.albedo * 1.6, 0.45);
                o.rgb = MixFog(o.rgb, d.fogCoord); return half4(o.rgb, 1);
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
