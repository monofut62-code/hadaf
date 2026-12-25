// The evening's haze, with depth: pass 0 walks each ray at a third of the size through a low, drifting mist and asks the shadow map and the floodlights at every step; pass 1 lays it
// over the picture, taking only from neighbours at the same distance, so no halo forms round a player.
Shader "Hidden/Haiba/Fog"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" } Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        float4 _HaibaFog, _HaibaFogSize;               // x density at the floor, y how fast it thins with height, z forward scattering, w reach; the small picture's size
        float4 _HaibaBeamAt[3], _HaibaBeamWay[3], _HaibaBeamColour[3];      // where, way it points and cosine of its half angle, colour
        TEXTURE2D_X(_HaibaFogTex); SAMPLER(sampler_HaibaFogTex);
        struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
        V Vert(uint id : SV_VertexID) { V o; o.cs = GetFullScreenTriangleVertexPosition(id); o.uv = GetFullScreenTriangleTexCoord(id); return o; }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #define STEPS 10
            float4 Frag(V i) : SV_Target
            {
                float raw = SampleSceneDepth(i.uv); float3 end = ComputeWorldSpacePosition(i.uv, raw, UNITY_MATRIX_I_VP), eye = GetCameraPositionWS(), way = end - eye; float far = length(way); way /= far; far = min(far, _HaibaFog.w);
                Light l = GetMainLight(); float g = _HaibaFog.z, c = dot(way, l.direction), phase = (1 - g * g) / pow(max(1 + g * g - 2 * g * c, 1e-3), 1.5) * 0.25; float3 sky = SampleSH(float3(0, 1, 0)) * 0.30;
                float step = far / STEPS, at = step * InterleavedGradientNoise(i.cs.xy, 0), through = 1; float3 sum = 0;
                [loop] for (int k = 0; k < STEPS; k++, at += step)
                {
                    float3 p = eye + way * at; float2 drift = p.xz * 0.055 + float2(_Time.y * 0.012, p.y * 0.05); float mist = 0.35 + 1.5 * smoothstep(0.35, 0.75, SAMPLE_TEXTURE2D_LOD(_HaibaClouds, sampler_trilinear_repeat_aniso4, drift, 1).r);
                    float dense = _HaibaFog.x * mist * exp(-max(p.y, 0) * _HaibaFog.y); float3 light = l.color * (phase * MainLightRealtimeShadow(TransformWorldToShadowCoord(p))) + sky;
                    [unroll] for (int b = 0; b < 3; b++) { float3 q = p - _HaibaBeamAt[b].xyz; float r2 = dot(q, q), cone = dot(q * rsqrt(r2), _HaibaBeamWay[b].xyz); light += _HaibaBeamColour[b].rgb * (smoothstep(_HaibaBeamWay[b].w, lerp(_HaibaBeamWay[b].w, 1, 0.6), cone) / (6 + r2)); }
                    float cut = exp(-dense * step); sum += light * (through * (1 - cut)); through *= cut;
                }
                return float4(sum, 1 - through);
            }
            ENDHLSL
        }
        Pass
        {
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target
            {
                float here = LinearEyeDepth(SampleSceneDepth(i.uv), _ZBufferParams), w = 1e-4; float2 px = _HaibaFogSize.zw; float4 sum = w * SAMPLE_TEXTURE2D_X_LOD(_HaibaFogTex, sampler_HaibaFogTex, i.uv, 0);
                float2 corner = floor(i.uv * _HaibaFogSize.xy - 0.5) + 0.5, part = i.uv * _HaibaFogSize.xy - corner;
                [unroll] for (int y = 0; y <= 1; y++) [unroll] for (int x = 0; x <= 1; x++)
                {
                    float2 uv = (corner + float2(x, y)) * px; float d = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams), k = (x ? part.x : 1 - part.x) * (y ? part.y : 1 - part.y) * exp(-abs(d - here) * 2.5 / (1 + 0.08 * here)); sum += k * SAMPLE_TEXTURE2D_X_LOD(_HaibaFogTex, sampler_HaibaFogTex, uv, 0); w += k;
                }
                return sum / w;
            }
            ENDHLSL
        }
    }
}
