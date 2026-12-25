// The wash basin along the near side: one flat sheet. What lies under it (tiles, and the light the waves gather on them) is worked out along the bent ray.
Shader "Haiba/Water"
{
    Properties { _Deep ("Depth", Float) = 0.75 _Edge ("x half length, y near z, z far z", Vector) = (17, -12.4, -10, 0) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        CBUFFER_START(UnityPerMaterial) float4 _Edge; float _Deep; CBUFFER_END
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

            half3 Tiles(float2 q)
            {
                float2 cell = q / 0.14, id = floor(cell), f = abs(frac(cell) - 0.5); half r = frac(sin(dot(id, float2(12.98, 78.23))) * 43758.5); half grout = smoothstep(0.43, 0.47, max(f.x, f.y));
                half3 c = lerp(half3(0.05, 0.38, 0.52), half3(0.16, 0.66, 0.70), r); if (frac((id.x + id.y) * 0.125) < 0.12 || frac((id.x - id.y) * 0.125) < 0.12) c = half3(0.86, 0.84, 0.74); return lerp(c, half3(0.62, 0.66, 0.62), grout);
            }

            half4 Frag(HaibaV2F i) : SV_Target
            {
                float t = _Time.y; float2 slope = WaveSlope(i.ws.xz, t) * 1.3; float3 n = normalize(float3(-slope.x, 1, -slope.y)); InputData d = HaibaInput(i, n); float3 v = d.viewDirectionWS, r = refract(-v, n, 0.752); Light l = GetMainLight(d.shadowCoord);
                // To the floor, or to a side wall if that is nearer.
                float down = _Deep / max(-r.y, 0.05), side = r.z > 0 ? (_Edge.z - i.ws.z) / max(r.z, 1e-3) : (_Edge.y - i.ws.z) / min(r.z, -1e-3), go = min(down, max(side, 0)); float3 hit = i.ws + r * go; bool wall = side < down; float under = i.ws.y - hit.y;
                half3 tile = Tiles(wall ? float2(hit.x, hit.y) : hit.xz); float3 sun = refract(-l.direction, float3(0, 1, 0), 0.752); float2 entry = hit.xz - sun.xz / min(sun.y, -0.2) * -under;
                half light = Caustic(entry, t, max(under * 2.2, 0.25)); half3 lit = tile * (l.color * l.shadowAttenuation * (wall ? 0.35 : saturate(l.direction.y)) * lerp(1, light, 0.8 * _HaibaWet.z) + SampleSH(float3(0, 1, 0)) * 0.8) * exp(-(go + under) * float3(0.85, 0.16, 0.10));
                half f = Schlick(0.03, dot(n, v)); half3 up = lerp(SampleSH(float3(0, 1, 0)), Mirror(d.normalizedScreenSpaceUV, n.xz * half2(0.12, 0.2), 0.03), saturate(_HaibaWet.y)); float3 h = normalize(l.direction + v);
                half3 c = lerp(lit, up, saturate(f * 1.6)) + l.color * l.shadowAttenuation * (pow(saturate(dot(n, h)), 500) * 6); return half4(MixFog(c, d.fogCoord), 1);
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
