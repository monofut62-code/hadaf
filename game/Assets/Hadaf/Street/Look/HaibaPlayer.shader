// A man: colour with smoothness in its alpha, his own slopes, then what skin and cloth do with light. Skin is told from cloth by its smoothness and its hue
// (street_paint.py writes 0.38 to 0.40 for skin only). Light goes a little way into it and comes out red; both catch the sky at the edge.
Shader "Haiba/Player"
{
    Properties
    {
        _BaseMap ("Colour, smoothness", 2D) = "white" {} _BaseColor ("Tint", Color) = (1, 1, 1, 1) _BumpMap ("Slopes", 2D) = "bump" {} _BumpScale ("Slope", Float) = 0.7
        _Skin ("Skin", Range(0, 1)) = 1 _Rim ("Edge light", Range(0, 2)) = 1 _Grain ("Weave and pores", Range(0, 2)) = 1 _GrainTile ("Weave tiles", Float) = 46 _Kit ("Red cloth becomes, how much", Color) = (1, 0, 0, 0)
        [HideInInspector] _Face ("Lids, jaw, corners, teeth", Vector) = (0, 0, 0, 0) [HideInInspector] _Tone ("Skin", Color) = (0.7, 0.5, 0.4, 1)
        // What the picture's skin and hair were (a: 1 only the skin is changed, 2 a head or hair), what they are on this man; his beard, his marks, his eyes (StreetSquad.cs).
        [HideInInspector] _Was ("", Vector) = (1, 1, 1, 0) [HideInInspector] _HairWas ("", Vector) = (0, 0, 0, 0) [HideInInspector] _SkinIs ("", Vector) = (1, 1, 1, 0) [HideInInspector] _HairIs ("", Vector) = (0, 0, 0, 0)
        [HideInInspector] [NoScaleOffset] _Photo ("Head from pictures, wrapped", 2D) = "grey" {} [HideInInspector] _Wrapped ("", Float) = 0
        [HideInInspector] _Beard ("", Vector) = (0, 0, 0, 0) [HideInInspector] _Marks ("", Vector) = (0, 0, 0, 0) [HideInInspector] _Iris ("", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; half4 _BaseColor, _Kit, _Tone, _Was, _HairWas, _SkinIs, _HairIs, _Beard, _Marks, _Iris; float4 _Face; half _BumpScale, _Skin, _Rim, _Grain, _Wrapped; float _GrainTile; CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap); TEXTURE2D(_Photo); SAMPLER(sampler_Photo);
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

            // The head's own coordinates (StreetFace.cs), metres: x across, y up, z forward. Nothing on the body and the hair, whose second set is empty.
            struct In { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float3 at : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { HaibaV2F v; float3 at : TEXCOORD6; };
            Out Vert(In i) { HaibaIn h; h.positionOS = i.positionOS; h.normalOS = i.normalOS; h.tangentOS = i.tangentOS; h.uv = i.uv; UNITY_TRANSFER_INSTANCE_ID(i, h); Out o; o.v = HaibaVert(h); o.at = i.at; return o; }

            /// The head made from pictures: round its axis by angle (tools/faces/bake.py has the same numbers). The turn from the last column to the first is not a leap in detail.
            half4 Wrapped(float3 p)
            {
                float r = length(p.xz - float2(0, -0.02)); float2 uv = float2(atan2(p.x, p.z + 0.02) / 6.2831853 + 0.5, 1 - (90 - degrees(atan2(p.y - 1.690, r))) / 165); float2 dx = ddx(uv), dy = ddy(uv); dx.x -= round(dx.x); dy.x -= round(dy.x); dx.x = clamp(dx.x, -0.01, 0.01); dy.x = clamp(dy.x, -0.01, 0.01);   // on the crown all columns meet: without this they smear into petals
                return SAMPLE_TEXTURE2D_GRAD(_Photo, sampler_Photo, uv, dx, dy);
            }

            void Paint(half4 to, half much, inout half4 c) { c = lerp(c, to, saturate(much)); }

            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1130)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 17.0); }
            half Line(float2 p, float2 a, float2 b, float r) { float2 d = b - a; return saturate(1.5 - length(p - a - d * saturate(dot(p - a, d) / dot(d, d))) / r); }

            /// The painted man becomes this one: his skin and hair, then his eyes, brows, beard and what the years have left.
            void Person(float3 p, inout half4 c)
            {
                float ax = abs(p.x); bool face = p.y > 1.55 && p.z > 0.0; float2 q = float2(ax - 0.0318, p.y - 1.6985); float w = max(sqrt(saturate(1 - q.x * q.x / 0.000219)), 0.0001), z = q.y + 0.0002 - 0.07 * q.x, e = 0.0004 + fwidth(z);
                half gap = p.z > 0.045 && face ? saturate((0.0052 * pow(w, 0.9) - z) / e) * saturate((z + 0.0050 * pow(w, 1.2)) / e) * step(abs(q.x), 0.0148) : 0;
                half3 axis = _Was.rgb - _HairWas.rgb; half hair = smoothstep(_Was.a > 2.5 ? 0.12 : 0.35, _Was.a > 2.5 ? 0.62 : 0.92, dot(_Was.rgb - c.rgb, axis) / max(dot(axis, axis), 0.001)), white = smoothstep(0.62, 0.78, min(c.g, c.b));
                half3 to = lerp(c.rgb * _SkinIs.rgb / max(_Was.rgb, 0.01), _HairIs.rgb * min(1.35, pow(dot(c.rgb, half3(0.3, 0.59, 0.11)) / max(dot(_HairWas.rgb, half3(0.3, 0.59, 0.11)), 0.03) + 0.001, _Was.a > 2.5 ? 0.5 : 1)), hair); c.rgb = lerp(c.rgb, to, (1 - gap) * (1 - white));
                float r = length(float2(q.x + 0.0002, q.y - 0.0002)), f = 0.0003 + fwidth(r); half on = face ? step(0.5, _Iris.a) : 0;
                float grain = lerp(Hash(floor(float2(p.x + p.z * 0.6, p.y) * float2(1300, 520))), 0.5, saturate(fwidth(p.y) * 900)); half3 ink = _HairIs.rgb;
                half3 iris = _Iris.rgb * lerp(0.75, 1.5, saturate((r - 0.0018) / 0.0028)) * lerp(1, 0.35, saturate((r - 0.0042) / 0.0010)); iris = lerp(half3(0.012, 0.010, 0.010), iris, saturate((r - 0.0020) / f)); iris *= lerp(0.55, 1, saturate((0.0040 - q.y) / 0.003));
                Paint(half4(iris, 0.85), on * gap * saturate((0.0053 - r) / f), c); Paint(half4(0.95, 0.95, 0.95, 0.85), on * gap * saturate((0.0009 - length(float2(p.x - (p.x < 0 ? -0.0318 : 0.0318) + 0.0016, q.y - 0.0019))) / f), c); on *= 1 - gap;
                // Brows, thicker by as much as he has.
                float bz = ax < 0.042 ? lerp(1.7138, 1.7176, saturate((ax - 0.010) / 0.032)) : lerp(1.7176, 1.7112, (ax - 0.042) / 0.016), scar = _Marks.z * Line(p.xy, float2(0.0375, 1.7270), float2(0.0440, 1.7040), 0.0011);
                Paint(half4(ink, 0.3), on * _Marks.w * saturate(1.6 - abs(p.y - bz - 0.0005) / (0.0040 * saturate((0.061 - ax) / 0.018) + 0.00001)) * saturate((ax - 0.0075) / 0.003) * step(ax, 0.060) * (0.55 + 0.45 * grain) * step(0.045, p.z), c);
                // Beard: under a line from the ear to the corner of the mouth, over the lip, on the chin.
                float line_ = lerp(1.6385, 1.6700, saturate((ax - 0.030) / 0.040)) + 0.030 * smoothstep(0.046, 0.016, p.z) * smoothstep(0.058, 0.066, ax), y = p.y, lipGap = saturate((length(float2(ax / 0.0265, (y - 1.6305) / 0.0098)) - 1) * 5);
                half jaw = smoothstep(line_ + 0.004, line_ - 0.011, y) * smoothstep(1.574, 1.588, y) * smoothstep(0.024, 0.036, ax) * smoothstep(0.004, 0.018, p.z), over = smoothstep(1.6365, 1.6385, y) * smoothstep(1.6530, 1.6470, y + 0.10 * ax) * smoothstep(0.0335, 0.0285, ax) * smoothstep(0.0, 0.0035, ax + 0.0015);
                half chin = smoothstep(1.6235, 1.6190, y + 0.10 * abs(ax - 0.004)) * smoothstep(1.574, 1.588, y) * smoothstep(0.036, 0.025, ax), sides = smoothstep(0.022, 0.026, ax) * smoothstep(0.036, 0.031, ax) * smoothstep(1.646, 1.640, y) * smoothstep(1.610, 1.618, y) * min(_Beard.y, _Beard.z);
                half b = saturate(max(max(jaw * _Beard.x, over * _Beard.y), max(chin * _Beard.z, sides))) * lipGap * on; half thick = _Beard.w; Paint(half4(ink * (0.75 + 0.6 * grain), 0.30), b * saturate(thick * 1.35 - (1 - thick) * 1.1 * grain + 0.10), c);
                // The years: from the nose to the mouth, across the brow, under the eyes. Freckles over the nose. A scar through a brow.
                half years = Line(float2(ax, y), float2(0.0195, 1.6660), float2(0.0315, 1.6400), 0.0016) * 0.9; years = max(years, Line(float2(ax, y), float2(0.0200, 1.6885), float2(0.0400, 1.6870), 0.0015) * 0.7);
                float fold = y + 0.0012 * cos(ax * 95); years = max(years, saturate(1.4 - abs(fold - 1.7345) / 0.0011) * smoothstep(0.046, 0.030, ax) * 0.55); years = max(years, saturate(1.4 - abs(fold - 1.7445) / 0.0011) * smoothstep(0.042, 0.024, ax) * 0.5); years = max(years, Line(float2(ax, y), float2(0.0050, 1.7200), float2(0.0060, 1.7100), 0.0010) * 0.6);
                c.rgb *= 1 - 0.36 * on * _Marks.x * years * step(0.03, p.z);
                float2 cell = float2(p.x, y) * 290, id = floor(cell), at = frac(cell) - 0.5 - 0.5 * (float2(Hash(id), Hash(id + 7.3)) - 0.5); c.rgb *= 1 - half3(0.16, 0.26, 0.30) * on * _Marks.y * saturate((0.24 - length(at)) * 7) * step(0.45, Hash(id + 3.1)) * smoothstep(0.058, 0.040, ax) * smoothstep(1.652, 1.664, y) * smoothstep(1.694, 1.684, y) * step(0.04, p.z);
                Paint(half4(_SkinIs.rgb * half3(1.12, 1.02, 1.00), 0.42), on * scar * 0.9 * step(0.04, p.z), c);
            }

            /// Lids that come down, and what shows between the lips. The eye's opening is lid_gap() of street_sdf.py.
            void Features(float3 p, inout half4 c)
            {
                if (p.y < 1.55 || p.z < 0.045) return; float ax = abs(p.x); half4 tone = half4(_Tone.rgb, 0.39);
                float2 q = float2(ax - 0.0318, p.y - 1.6985); float w = sqrt(saturate(1 - q.x * q.x / 0.000219)), z = q.y + 0.0002 - 0.07 * q.x, up = 0.0052 * pow(w, 0.9), lo = -0.0050 * pow(w, 1.2), soft = 0.0004 + fwidth(z);
                if (_Face.x > 0.01 && abs(q.x) < 0.0148)
                {
                    float edge = lerp(up, lo + 0.0006, _Face.x); half within = saturate((up + 0.0012 - z) / soft) * saturate((z - lo) / soft); Paint(half4(tone.rgb * lerp(0.80, 0.94, saturate((up - z) / 0.008)), 0.39), within * saturate((z - edge) / soft), c);
                    Paint(half4(tone.rgb * 0.10, 0.2), saturate((0.0009 + 0.5 * soft - abs(z - edge)) / soft) * step(0.12, w) * 0.9, c);
                }
                float drop = _Face.y; if (drop < 0.0012 || ax > 0.034) return;
                // Where the point is now: the jaw's share of the drop, then the corners.
                float y = p.y - 1.6322 - drop * smoothstep(0, 1, (0.002 - (p.y - 1.6322)) / 0.012), wide = 0.0235 * (1 + 0.14 * _Face.z - 0.10 * saturate(drop / 0.027)), u = ax / wide; if (u > 1.25) return;
                float s = sqrt(saturate(1 - u * u)), bend = 0.0030 * _Face.z * u * u, top = 0.0008 * s + bend - 0.0005, bottom = bend - 0.0005 - (drop + 0.0022) * pow(s, 0.85), e = 0.0004 + fwidth(y);
                Paint(half4(tone.rgb * half3(0.90, 0.50, 0.60), 0.52), saturate((bottom - y + e) / e) * saturate((y - bottom + 0.0088 * s) / (0.0016 + e)) * step(u, 1) * 0.85, c);
                half inside = saturate((top - y) / e) * saturate((y - bottom) / e) * step(u, 1); half4 m = half4(0.030, 0.012, 0.012, 0.3);
                float2 g = float2(u / 0.62, (y - bottom) / (0.0085 * saturate(drop / 0.012) + 0.0001)); Paint(half4(0.21, 0.098, 0.092, 0.5), (1 - dot(g, g)) * 3 * saturate(drop / 0.010), m);
                half tooth = 0.92 + 0.08 * cos(p.x * 1030), shade = saturate(1.25 - u * u); half4 white = half4(half3(0.62, 0.58, 0.50) * tooth * shade, 0.6); Paint(white, saturate((y - (top - 0.0058 * sqrt(s))) / e) * step(u, 0.90) * _Face.w, m); Paint(white * 0.8, saturate((bottom + 0.0026 * s - y) / e) * step(u, 0.72) * _Face.w * 0.8, m);
                Paint(m, inside, c);
            }

            half3 Under(half3 albedo, Light l, half3 n, half3 v, half beam)
            {
                // Past the edge of the light it goes on, red furthest, then green: what wraps round less what the surface already shows.
                half d = dot(n, l.direction), a = l.shadowAttenuation * l.distanceAttenuation, lit = saturate(d); half3 wrap = half3(0.52, 0.24, 0.15), soft = saturate((d + wrap) / (1 + wrap)); soft *= soft;
                half3 deep = max(0, soft - lit * lit) * half3(1, 0.56, 0.42) * lerp(0.25, 0.75, a);
                // Against the light the thin parts glow through.
                half through = beam * pow(saturate(dot(v, -normalize(l.direction + n * 0.55))), 3) * 0.26 * a; return (deep + through * half3(1, 0.42, 0.26)) * albedo * l.color;
            }

            half4 Frag(Out o_) : SV_Target
            {
                HaibaV2F i = o_.v;
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv); c *= _BaseColor; if (_Wrapped > 1.5) c = Wrapped(o_.at); else if (_Wrapped > 0.5) c = half4(Wrapped(o_.at).rgb, _Was.a > 2.5 ? 0.30 : 0.39); if (_Was.a > 1.5 && abs(_Wrapped - 1) > 0.5) Person(o_.at, c); /* 1: from pictures, 2: painted */ Features(o_.at, c); half skin = _Skin * smoothstep(0.345, 0.365, c.a) * (1 - smoothstep(0.43, 0.47, c.a)) * smoothstep(1.03, 1.14, c.r / max(c.g, 0.01)) * smoothstep(0.98, 1.08, c.g / max(c.b, 0.01));
                if (_Was.a > 0.5 && _Was.a < 1.5) c.rgb *= lerp(1, _SkinIs.rgb / max(_Was.rgb, 0.01), skin);
                half red = (1 - skin) * _Kit.a * smoothstep(2.4, 3.4, c.r / max(max(c.g, c.b), 0.004)) * smoothstep(0.02, 0.06, c.r); c.rgb = lerp(c.rgb, _Kit.rgb * (c.r * 1.7 + 0.1), red);
                float2 fuv = _Wrapped > 0.5 ? float2(atan2(o_.at.x, o_.at.z + 0.02) * 0.09, o_.at.y) * 0.9 : i.uv;   // a head from pictures has pores by its place, and no weave: its hair is in the picture
                half4 g = Baked(TEXTURE2D_ARGS(_HaibaCloth, sampler_trilinear_repeat_aniso4), fuv * _GrainTile), p = Baked(TEXTURE2D_ARGS(_HaibaConcrete, sampler_trilinear_repeat_aniso4), fuv * 22); half cloth = (1 - skin) * step(_Wrapped, 0.5); half2 fine = (g.xy * 0.45 * cloth + p.xy * 0.30 * skin) * _Grain;
                half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale); nt.xy -= fine; float3 N = normalize(i.n), B = cross(N, i.t.xyz) * i.t.w; float3 n = normalize(i.t.xyz * nt.x + B * nt.y + N * nt.z);
                SurfaceData s = (SurfaceData)0; s.albedo = c.rgb * lerp(1, g.w, 0.35 * cloth * saturate(_Grain)); s.smoothness = saturate(c.a * lerp(1.18 - 0.36 * g.z, 1.28 - 0.42 * p.z, skin)); s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = HaibaInput(i, n); if (_Wrapped > 0.5) d.shadowCoord = TransformWorldToShadowCoord(i.ws + N * 0.020 + _MainLightPosition.xyz * 0.030); /* the shadow map is coarser than a face: taken on the skin itself, his own shadow lies on it in steps */ half3 v = d.viewDirectionWS; half4 o = UniversalFragmentPBR(d, s); Light l = GetMainLight(d.shadowCoord);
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
