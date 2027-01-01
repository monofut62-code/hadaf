// Hair made of locks (tools/people/looks.py): cards with a picture of single hairs over a dark mass. Light runs along a hair, not across it: two bright bands, the first the lamp's own colour,
// the second the hair's. The points know the shape of the whole head of hair, so that it is lit as one.
Shader "Haiba/Hair"
{
    Properties { [NoScaleOffset] _Strands ("Brightness, which hair, along it, cover", 2D) = "white" {} _HairIs ("Hair", Color) = (0.1, 0.08, 0.07, 1) }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" } Cull Off
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        CBUFFER_START(UnityPerMaterial) half4 _HairIs; CBUFFER_END
        TEXTURE2D(_Strands); SAMPLER(sampler_Strands);
        half4 Lock(float2 uv) { if (uv.x < -0.5) return half4(0.55 + 0.25 * sin(uv.x * 1900) * sin(uv.x * 733), 0.5 + 0.4 * sin(uv.x * 2600 + 1), 0.5, 1); half4 s = SAMPLE_TEXTURE2D(_Strands, sampler_Strands, uv); clip(s.a - 0.42); return s; }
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
            #pragma multi_compile_instancing
            struct In { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { HaibaV2F v; half shade : TEXCOORD6; };
            Out Vert(In i) { HaibaIn h; h.positionOS = i.positionOS; h.normalOS = i.normalOS; h.tangentOS = i.tangentOS; h.uv = i.uv; UNITY_TRANSFER_INSTANCE_ID(i, h); Out o; o.v = HaibaVert(h); float light = floor(i.uv.y * 0.5 + 0.25); o.shade = light / 15; o.v.uv.y -= 2 * light; return o; }

            half Band(half3 T, half3 H, half3 N, half shift, half tight) { half d = dot(normalize(T + N * shift), H); return pow(sqrt(saturate(1 - d * d)), tight) * smoothstep(-1, 0, d); }

            half4 Frag(Out o_) : SV_Target
            {
                HaibaV2F i = o_.v; half4 k = Lock(i.uv); half3 N = normalize(i.n), T = normalize(cross(i.n, i.t.xyz) * i.t.w); half deep = o_.shade * lerp(0.62, 1, smoothstep(0.0, 0.40, k.b));
                SurfaceData s = (SurfaceData)0; s.albedo = _HairIs.rgb * lerp(0.55, 1.30, k.r) * lerp(0.82, 1.18, k.g) * lerp(0.35, 1, deep); s.smoothness = 0.22; s.occlusion = lerp(0.35, 1, deep); s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = HaibaInput(i, N); d.shadowCoord = TransformWorldToShadowCoord(i.ws + N * 0.015 + _MainLightPosition.xyz * 0.030); half3 v = d.viewDirectionWS; half4 o = UniversalFragmentPBR(d, s); Light l = GetMainLight(d.shadowCoord);
                half3 H = normalize(l.direction + v); half jitter = (k.g - 0.5) * 0.30, lit = saturate(0.25 + 0.75 * dot(N, l.direction)) * lerp(0.15, 1, l.shadowAttenuation) * deep;
                o.rgb += l.color * lit * (Band(T, H, N, -0.10 + jitter, 90) * 0.17 * k.r + Band(T, H, N, 0.16 + jitter, 18) * (0.55 * _HairIs.rgb + 0.02));
                half edge = pow(1 - saturate(dot(N, v)), 3), behind = saturate(0.35 - 0.65 * dot(v, l.direction)); o.rgb += edge * deep * (SampleSH(float3(N.x, 0.8, N.z)) * 0.35 + l.color * behind * 0.6) * (_HairIs.rgb * 1.5 + 0.04);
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
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            struct Dv { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Dv V(HaibaIn i) { Dv o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.uv = float2(i.uv.x, i.uv.y - 2 * floor(i.uv.y * 0.5 + 0.25)); return o; }
            half4 F(Dv i) : SV_Target { Lock(i.uv); return 0; }
            ENDHLSL
        }
    }
}
