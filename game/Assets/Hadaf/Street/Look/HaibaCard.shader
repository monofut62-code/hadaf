// Billboard impostors of the neighbours: one quad each, with the picture of him that was last put on the sheet (HaibaCrowd.shader, pass Card), lit where he stands.
Shader "Haiba/Card"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        #include "HaibaCardSheet.hlsl"
        struct One { float4 at, face, shirt, skin, hair, legs; }; StructuredBuffer<One> _Ones; StructuredBuffer<uint> _Ids; TEXTURE2D(_HaibaCardColour); TEXTURE2D(_HaibaCardWay); SAMPLER(sampler_linear_clamp);
        struct Out { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 uv : TEXCOORD1; };
        Out Vert(float3 p : POSITION, uint i : SV_InstanceID) { Out o; uint id = _Ids[i]; float3 at = _Ones[id].at.xyz, r, u, f; CardAxes(at, r, u, f); float2 l = p.xy * 2; o.ws = at + float3(0, CardMiddle, 0) + r * (l.x * CardHalf.x) + u * (l.y * CardHalf.y); o.positionCS = TransformWorldToHClip(o.ws); o.uv = float3(CardUv(id, l), ComputeFogFactor(o.positionCS.z)); return o; }
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "HaibaCrowdLight.hlsl"
            half4 Frag(Out i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_HaibaCardColour, sampler_linear_clamp, i.uv.xy); clip(c.a - 0.5); half4 w = SAMPLE_TEXTURE2D(_HaibaCardWay, sampler_linear_clamp, i.uv.xy); c.rgb /= c.a; c.rgb *= c.rgb; float3 n = normalize(w.xyz * 2 - 1); half g = w.a > 0.5 ? (w.a - 0.5) * 20 : 0, skin = w.a > 0.5 ? 0 : saturate(w.a * 2.5);
                SurfaceData s = (SurfaceData)0; s.albedo = g > 0 ? 0.05 : c.rgb; s.smoothness = lerp(0.2, 0.42, skin); s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1); return CrowdLight(i.positionCS, i.ws, i.uv.z, s, n, n, skin, c.rgb * g);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            half4 Frag(Out i) : SV_Target { clip(SAMPLE_TEXTURE2D(_HaibaCardColour, sampler_linear_clamp, i.uv.xy).a - 0.5); return 0; }
            ENDHLSL
        }
    }
}
