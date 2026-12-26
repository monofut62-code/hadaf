// The painted slab after it has been washed down: concrete under paint, damp round the puddles, and in them the match upside down.
Shader "Haiba/Court"
{
    Properties { _BaseMap ("Paint", 2D) = "white" {} [NoScaleOffset] _Baked ("Light of the sky, baked", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; CBUFFER_END
        TEXTURE2D(_BaseMap); TEXTURE2D(_Baked); SAMPLER(sampler_Baked); SAMPLER(sampler_BaseMap);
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
                float2 p = i.ws.xz; half4 m = Baked(TEXTURE2D_ARGS(_HaibaConcrete, sampler_trilinear_repeat_aniso4), p / 1.9), f = Baked(TEXTURE2D_ARGS(_HaibaConcrete, sampler_trilinear_repeat_aniso4), p.yx / 0.63 + 0.37); half2 slope = m.xy + 0.5 * f.xy;
                // Water lies where the slab is low: a slow noise, its edge broken by the grain.
                float2 bend = p + 3.4 * (SAMPLE_TEXTURE2D(_HaibaClouds, sampler_trilinear_repeat_aniso4, p * 0.037).rg - 0.5); half low = SAMPLE_TEXTURE2D(_HaibaClouds, sampler_trilinear_repeat_aniso4, bend * 0.047 + 0.21).b + 0.10 * (SAMPLE_TEXTURE2D(_HaibaClouds, sampler_trilinear_repeat_aniso4, p * 0.31).g - 0.5) + 0.05 * (m.w - 0.8), level = lerp(0.74, 0.622, _HaibaWet.x) + 0.16 * smoothstep(5.8, 8.0, p.y), crack = SAMPLE_TEXTURE2D(_HaibaClouds, sampler_trilinear_repeat_aniso4, bend * 0.071 + 0.4).a;
                half pool = smoothstep(level, level + 0.035, low), damp = smoothstep(level - 0.16, level + 0.01, low) * saturate(_HaibaWet.x * 2);
                float t = _Time.y; half2 ripple = 0; [branch] if (pool > 0.01) ripple = WaveSlope(p * 1.7, t * 0.7) * 0.06; float3 n = normalize(float3(lerp(-slope * 0.55 * (1 - 0.5 * damp), -ripple, pool), 1).xzy);
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb; SurfaceData s = (SurfaceData)0;
                s.albedo = paint * (1 - 0.32 * crack) * lerp(1.08, m.w, 0.35) * lerp(1, 0.62, max(damp * 0.8, pool)); s.smoothness = lerp(saturate(0.42 - 0.30 * m.z + 0.30 * damp), 0.93, pool); s.occlusion = lerp(m.w, 1, pool); s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = HaibaInput(i, n); half4 baked = SAMPLE_TEXTURE2D(_Baked, sampler_Baked, i.uv); d.bakedGI = d.bakedGI * baked.w + baked.rgb * (0.7 * d.bakedGI + _MainLightColor.rgb * (0.22 * saturate(_MainLightPosition.y))); half4 c = UniversalFragmentPBR(d, s); Light l = GetMainLight(d.shadowCoord);
                [branch] if (pool > 0.01) c.rgb += s.albedo * l.color * l.shadowAttenuation * (pool * _HaibaWet.z * 0.65 * max(0, Caustic(p * 1.2 + 0.5 * slope + low * 5, t, 0.42) - 0.8));
                // The mirror: clear in a puddle, a smear on damp paint. Stronger than water is, as an eye at the edge of the court would see it.
                half fresnel = Schlick(0.04, dot(n, d.viewDirectionWS)); half much = _HaibaWet.y * (pool * saturate(0.34 + 2.6 * fresnel) + (1 - pool) * (0.05 + 0.16 * damp) * saturate(0.35 + 3 * fresnel));
                half3 seen = Mirror(d.normalizedScreenSpaceUV, n.xz * half2(0.10, 0.16), lerp(0.62 - 0.20 * damp, 0.02, pool)); c.rgb = lerp(c.rgb, seen, much);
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
