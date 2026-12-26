// Procedural instancing: every thing reads its own place, turn, colour and size from a buffer by its number (HaibaMany.cs).
Shader "Haiba/Many"
{
    Properties { _Kind ("0 leaf 1 grass 2 petal 3 window 4 lamp of the meter", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        struct Item { float4 at, turn, colour, size; };
        StructuredBuffer<Item> _Items; float3 _LightDirection;
        CBUFFER_START(UnityPerMaterial) float _Kind; CBUFFER_END
        struct In { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; uint id : SV_InstanceID; };
        struct Out { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; nointerpolation half4 colour : TEXCOORD3; half fog : TEXCOORD4; nointerpolation half own : TEXCOORD5; };
        float3 Turn(float4 q, float3 v) { return v + 2 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }
        void Place(In i, out float3 ws, out float3 n, out Item o)
        {
            o = _Items[i.id]; ws = Turn(o.turn, i.p.xyz * o.size.xyz) * o.at.w + o.at.xyz; n = normalize(Turn(o.turn, i.n / o.size.xyz));
            if (_Kind < 1.5) { float t = _Time.y, gust = 0.6 + 0.4 * sin(t * 0.5 + o.at.x * 0.13), free = _Kind < 0.5 ? 1 : i.uv.y * i.uv.y; ws += float3(sin(t * 2.1 + o.at.x * 1.7 + o.size.w * 2), 0.4 * sin(t * 2.9 + o.size.w * 6.3), cos(t * 1.7 + o.at.y * 2)) * (o.at.w * 0.13 * gust * free); }
        }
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
            Out Vert(In i) { Out o; Item t; Place(i, o.ws, o.n, t); o.positionCS = TransformWorldToHClip(o.ws); o.uv = i.uv; o.colour = t.colour; o.own = t.size.w; o.fog = ComputeFogFactor(o.positionCS.z); return o; }
            half4 Frag(Out i, bool front : SV_IsFrontFace) : SV_Target
            {
                HaibaV2F w = (HaibaV2F)0; w.positionCS = i.positionCS; w.ws = i.ws; w.fog = i.fog; float3 n = normalize(i.n); half3 glow = 0; if (_Kind < 2.5 && dot(n, GetWorldSpaceNormalizeViewDir(i.ws)) < 0) n = -n;
                SurfaceData s = (SurfaceData)0; s.albedo = i.colour.rgb; s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1); s.smoothness = 0.35;
                if (_Kind < 0.5) { s.albedo *= 0.75 + 0.35 * i.uv.y - 0.25 * (1 - smoothstep(0, 0.10, abs(i.uv.x - 0.5))); s.occlusion = i.colour.a; }
                else if (_Kind < 1.5) { s.albedo *= 0.55 + 0.6 * i.uv.y; s.occlusion = 0.6 + 0.4 * i.uv.y; s.smoothness = 0.25; }
                else if (_Kind > 3.5) { half3 c = HaibaMeterAt(i.ws.x); glow = c * c * _HaibaMeter.z * 2.6; s.albedo = 0.2; }
                else if (_Kind > 2.5)
                {   // a pane in four, a curtain drawn part of the way, and in a few of them a television
                    bool pane = i.uv.x >= 0; float2 f = abs(frac(i.uv * float2(2, 2)) - 0.5); half bar = pane ? smoothstep(0.42, 0.45, max(f.x, f.y)) : 1; half drawn = step(i.uv.x, 0.15 + 0.5 * i.own) * 0.45, warm = 0.65 + 0.35 * i.uv.y - drawn;
                    half3 room = i.colour.rgb; if (i.own > 0.93) room = half3(0.35, 0.55, 1) * (0.7 + 0.3 * sin(_Time.y * 7 + sin(_Time.y * 3.1) * 4)); glow = room * i.colour.a * _HaibaMeter.w * warm * (1 - bar); s.albedo = lerp(half3(0.03, 0.035, 0.05), half3(0.08, 0.24, 0.45), bar); s.smoothness = lerp(0.95, 0.3, bar);
                }
                InputData d = HaibaInput(w, n); half4 c = UniversalFragmentPBR(d, s);
                if (_Kind < 2.5) { Light l = GetMainLight(d.shadowCoord); c.rgb += s.albedo * l.color * (l.shadowAttenuation * 0.7 * saturate(-dot(n, l.direction)) * s.occlusion); }   // the sun through a leaf
                return half4(MixFog(c.rgb + glow, d.fogCoord), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Nothing
            #pragma target 4.5
            float4 Vert(In i) : SV_POSITION { float3 ws, n; Item t; Place(i, ws, n, t); return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, _LightDirection))); }
            half4 Nothing() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Nothing
            #pragma target 4.5
            float4 Vert(In i) : SV_POSITION { float3 ws, n; Item t; Place(i, ws, n, t); return TransformWorldToHClip(ws); }
            half4 Nothing() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
