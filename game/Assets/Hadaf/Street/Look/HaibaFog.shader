// The evening's haze, with depth: pass 0 walks each ray at a quarter of the size through a low, drifting mist and asks the shadow map and the floodlights at every step; pass 1 lays it
// over the picture, taking only from neighbours at the same distance, so no halo forms round a player.
Shader "Hidden/Haiba/Fog"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" } Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        float4 _HaibaAir;                                // the sun's colour after the air it came through, and how much of the air itself is seen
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
            #define STEPS 6
            struct Out { float4 haze : SV_Target0; float far : SV_Target1; };
            Out Frag(V i)
            {
                float raw = SampleSceneDepth(i.uv); float3 end = ComputeWorldSpacePosition(i.uv, raw, UNITY_MATRIX_I_VP), eye = GetCameraPositionWS(), way = end - eye; float far = length(way); way /= far; far = min(far, _HaibaFog.w);
                Light l = GetMainLight(); float g = _HaibaFog.z, c = dot(way, l.direction), phase = (1 - g * g) / pow(max(1 + g * g - 2 * g * c, 1e-3), 1.5) * 0.25; float3 sky = SampleSH(float3(0, 1, 0)) * 0.30;
                float step = far / STEPS, noise = InterleavedGradientNoise(i.cs.xy, 0), at = step * (raw == UNITY_RAW_FAR_CLIP_VALUE ? lerp(0.5, noise, 0.2) : noise), through = 1; float3 sum = 0;
                [loop] for (int k = 0; k < STEPS; k++, at += step)
                {
                    float3 p = eye + way * at; float2 drift = p.xz * 0.055 + float2(_Time.y * 0.012, p.y * 0.05); float mist = 0.35 + 1.5 * smoothstep(0.35, 0.75, SAMPLE_TEXTURE2D_LOD(_HaibaClouds, sampler_trilinear_repeat_aniso4, drift, 1).r);
                    float dense = _HaibaFog.x * mist * exp(-max(p.y, 0) * _HaibaFog.y); float3 light = l.color * (phase * MainLightRealtimeShadow(TransformWorldToShadowCoord(p))) + sky;
                    [unroll] for (int b = 0; b < 3; b++) { float3 q = p - _HaibaBeamAt[b].xyz; float r2 = dot(q, q), cone = dot(q * rsqrt(r2), _HaibaBeamWay[b].xyz); light += _HaibaBeamColour[b].rgb * (smoothstep(_HaibaBeamWay[b].w, lerp(_HaibaBeamWay[b].w, 1, 0.6), cone) / (6 + r2)); }
                    float cut = exp(-dense * step); sum += light * (through * (1 - cut)); through *= cut;
                }
                // The air itself, beyond the mist: blue is scattered most (Rayleigh), forward and back more than sideways, so what is far turns bluish away from the sun and gold towards it.
                float whole = raw == UNITY_RAW_FAR_CLIP_VALUE ? 0 : min(length(end - eye), 220); float3 air = float3(5.8, 13.5, 33.1) * (_HaibaAir.w * 6.5e-5), kept = exp(-air * whole), lit = l.color * _HaibaAir.rgb * (0.75 * (1 + c * c)) * 0.42 + sky * 1.6;
                sum += through * lit * (1 - kept); through *= dot(kept, float3(0.3, 0.59, 0.11));
                Out o; o.haze = float4(sum, 1 - through); o.far = LinearEyeDepth(raw, _ZBufferParams); return o;
            }
            ENDHLSL
        }
        Pass
        {
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 5.0
            TEXTURE2D_X_FLOAT(_HaibaFogFar); SAMPLER(sampler_HaibaFogFar);
            /// Where the four neighbours are about as far as this point, one look at the haze between them; at the edge of something, the haze of the neighbour nearest to it in distance.
            float4 Frag(V i) : SV_Target
            {
                float here = LinearEyeDepth(SampleSceneDepth(i.uv), _ZBufferParams); float2 corner = floor(i.uv * _HaibaFogSize.xy - 0.5) + 1; float4 off = abs(GATHER_RED_TEXTURE2D_X(_HaibaFogFar, sampler_HaibaFogFar, corner * _HaibaFogSize.zw) - here);
                float low = min(min(off.x, off.y), min(off.z, off.w)), high = max(max(off.x, off.y), max(off.z, off.w)); float2 to = low == off.x ? float2(-0.5, 0.5) : low == off.y ? float2(0.5, 0.5) : low == off.z ? float2(0.5, -0.5) : float2(-0.5, -0.5);
                return SAMPLE_TEXTURE2D_X_LOD(_HaibaFogTex, sampler_HaibaFogTex, high < 0.6 + 0.08 * here ? i.uv : (corner + to) * _HaibaFogSize.zw, 0);
            }
            ENDHLSL
        }
    }
}
