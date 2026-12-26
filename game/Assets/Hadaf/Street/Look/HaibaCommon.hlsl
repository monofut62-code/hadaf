#ifndef HAIBA_COMMON
#define HAIBA_COMMON
// Shared by the rooftop's own shaders: the maps baked at the start (HaibaBake.shader), the mirror picture, waves and light.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Baked from noise, tiling. Plaster and concrete: slope in xy, roughness in z, shut-in-ness (occlusion) in w. Clouds: three soft noises, and hair cracks in w.
TEXTURE2D(_HaibaPlaster); TEXTURE2D(_HaibaConcrete); TEXTURE2D(_HaibaCloth); TEXTURE2D(_HaibaClouds); SAMPLER(sampler_trilinear_repeat_aniso4);
// What a camera under the court sees: the planar reflection. Its smaller copies serve for rough ground.
TEXTURE2D(_HaibaMirror); SAMPLER(sampler_HaibaMirror);
float4 _HaibaWet;      // x how wet the roof is, y strength of the mirror (0: none), z strength of the caustics

// The haiba meter as light on the walls: x where the two colours meet along the court, y how lit a side is, z strength, w how strong the neighbours' windows are.
float4 _HaibaMeter; half4 _HaibaUs, _HaibaThem;
half3 HaibaMeterAt(float x) { half beat = 1 + _HaibaMeter.y * (0.8 + 0.8 * sin(_Time.y * 9 - abs(x - _HaibaMeter.x) * 1.4)); return (x < _HaibaMeter.x ? _HaibaUs.rgb : _HaibaThem.rgb) * beat; }
// Made at the start as well, a pair each: slope, roughness, occlusion; and colour with metal in a.
TEXTURE2D(_HaibaBrick); TEXTURE2D(_HaibaBrickPaint); TEXTURE2D(_HaibaTiles); TEXTURE2D(_HaibaTilesPaint); TEXTURE2D(_HaibaMetal); TEXTURE2D(_HaibaMetalPaint);
// Four strips, one above the other: 1 a painted cap, 2 the edge of a step, 3 a pole, 4 a parapet. Colour of what is under the paint, and in a how much paint is left.
TEXTURE2D(_HaibaTrim); TEXTURE2D(_HaibaTrimPaint);

half4 Baked(TEXTURE2D_PARAM(map, s), float2 uv) { half4 m = SAMPLE_TEXTURE2D(map, s, uv); m.xy = m.xy * 2 - 1; return m; }

// ---- water: a sum of a few waves, with their slope, and how they bend light
static const float4 HaibaWaves[6] = { float4(5.1, 2.3, 1.9, 0.0110), float4(-3.7, 6.2, 2.3, 0.0085), float4(8.3, -4.9, 2.9, 0.0048), float4(-9.7, -7.1, 3.3, 0.0034), float4(2.9, -11.3, 3.2, 0.0036), float4(14.1, 6.7, 3.9, 0.0018) };

float2 WaveSlope(float2 x, float t)
{
    float2 g = 0; [unroll] for (int i = 0; i < 6; i++) { float4 w = HaibaWaves[i]; g += w.w * w.xy * cos(dot(w.xy, x) + w.z * t); } return g;
}

/// How much light the waves gather on a floor `deep` below them: the inverse of how far they spread a small patch of it.
float Caustic(float2 at, float t, float deep)
{
    float2 s = at - deep * WaveSlope(at, t); s = at - deep * WaveSlope(s, t); float a = 0, b = 0, c = 0;
    [unroll] for (int i = 0; i < 6; i++) { float4 w = HaibaWaves[i]; float h = -w.w * sin(dot(w.xy, s) + w.z * t); a += h * w.x * w.x; b += h * w.x * w.y; c += h * w.y * w.y; }
    float spread = abs((1 + deep * a) * (1 + deep * c) - deep * deep * b * b); return min(rcp(spread + 0.10), 6);
}

half3 Mirror(float2 screen, half2 push, half rough)
{
    return SAMPLE_TEXTURE2D_LOD(_HaibaMirror, sampler_HaibaMirror, float2(screen.x, 1 - screen.y) + push, rough * 6).rgb;
}

half Schlick(half f0, half c) { half k = 1 - saturate(c); half k2 = k * k; return f0 + (1 - f0) * k2 * k2 * k; }

struct HaibaIn { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct HaibaV2F { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float4 t : TEXCOORD2; float2 uv : TEXCOORD3; half fog : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };

HaibaV2F HaibaVert(HaibaIn i)
{
    HaibaV2F o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); VertexNormalInputs n = GetVertexNormalInputs(i.normalOS, i.tangentOS);
    o.ws = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.ws); o.n = n.normalWS; o.t = float4(n.tangentWS, i.tangentOS.w * GetOddNegativeScale()); o.uv = i.uv; o.fog = ComputeFogFactor(o.positionCS.z); return o;
}

InputData HaibaInput(HaibaV2F i, float3 n)
{
    InputData d = (InputData)0; d.positionWS = i.ws; d.positionCS = i.positionCS; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws); d.shadowCoord = TransformWorldToShadowCoord(i.ws);
    d.fogCoord = InitializeInputDataFog(float4(i.ws, 1), i.fog); d.bakedGI = SampleSH(n); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS); d.shadowMask = half4(1, 1, 1, 1); return d;
}
#endif
