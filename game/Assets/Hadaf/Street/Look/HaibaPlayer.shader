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
        [HideInInspector] [NoScaleOffset] _Photo ("Head from pictures, wrapped", 2D) = "grey" {} [HideInInspector] _Wrapped ("", Float) = 0 [HideInInspector] [NoScaleOffset] _Hairs ("Single hairs: brows, beard, scalp; hairline", 2D) = "black" {} [HideInInspector] _Scalp ("Hair on the sides: none below, all above, how dark", Vector) = (0, 0, 1, 0)
        [HideInInspector] _Beard ("", Vector) = (0, 0, 0, 0) [HideInInspector] _Marks ("", Vector) = (0, 0, 0, 0) [HideInInspector] _Iris ("", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; half4 _BaseColor, _Kit, _Tone, _Was, _HairWas, _SkinIs, _HairIs, _Beard, _Marks, _Iris; float4 _Face, _Scalp; half _BumpScale, _Skin, _Rim, _Grain, _Wrapped; float _GrainTile; CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap); TEXTURE2D(_Photo); TEXTURE2D(_Hairs); SAMPLER(sampler_Photo);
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
            struct In { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float3 at : TEXCOORD1; half4 kind : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { HaibaV2F v; float3 at : TEXCOORD6; half4 kind : TEXCOORD7; };
            Out Vert(In i) { HaibaIn h; h.positionOS = i.positionOS; h.normalOS = i.normalOS; h.tangentOS = i.tangentOS; h.uv = i.uv; UNITY_TRANSFER_INSTANCE_ID(i, h); Out o; o.v = HaibaVert(h); o.at = i.at; o.kind = i.kind; return o; }

            /// The head made from pictures: round its axis by angle (tools/faces/bake.py has the same numbers). The turn from the last column to the first is not a leap in detail.
            void Around(float3 p, out float2 uv, out float2 dx, out float2 dy)
            {
                float r = length(p.xz - float2(0, -0.02)); uv = float2(atan2(p.x, p.z + 0.02) / 6.2831853 + 0.5, 1 - (90 - degrees(atan2(p.y - 1.690, r))) / 165); dx = ddx(uv); dy = ddy(uv); dx.x -= round(dx.x); dy.x -= round(dy.x); dx.x = clamp(dx.x, -0.01, 0.01); dy.x = clamp(dy.x, -0.01, 0.01);   // on the crown all columns meet: without this they smear into petals
            }
            half4 Wrapped(float3 p) { float2 uv, dx, dy; Around(p, uv, dx, dy); return SAMPLE_TEXTURE2D_GRAD(_Photo, sampler_Photo, uv, dx, dy); }

            void Paint(half4 to, half much, inout half4 c) { c = lerp(c, to, saturate(much)); }

            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1130)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 17.0); }
            half Line(float2 p, float2 a, float2 b, float r) { float2 d = b - a; return saturate(1.5 - length(p - a - d * saturate(dot(p - a, d) / dot(d, d))) / r); }

            /// How much of the skin hairs cover here: each hair has its own time to grow (tools/people/looks.py), `thick` is how late it is.
            half Grown(half early, half thick) { return smoothstep(0.88 - thick, 1.12 - thick, early) * step(0.01, thick); }

            /// A man drawn by numbers: his skin, what the years have left on it, his hair where it is short, brows and beard. `kind`: how open the place is, mouth, eye.
            void Person(float3 p, half4 kind, out half4 c)
            {
                float2 uv, dx, dy; Around(p, uv, dx, dy); half4 s = SAMPLE_TEXTURE2D_GRAD(_Photo, sampler_Photo, uv, dx, dy), h = SAMPLE_TEXTURE2D_GRAD(_Hairs, sampler_Photo, uv, dx, dy); float ax = abs(p.x), y = p.y; half front = step(0.03, p.z);
                c = half4(_SkinIs.rgb * s.rgb * 2, 0.39 + 0.03 * s.a); half3 ink = _HairIs.rgb;
                // The years: from the nose to the mouth, across the brow, under the eyes. Freckles over the nose. A scar through a brow.
                half years = Line(float2(ax, y), float2(0.0195, 1.6660), float2(0.0300, 1.6420), 0.0018) * 0.7; years = max(years, Line(float2(ax, y), float2(0.0200, 1.6885), float2(0.0400, 1.6870), 0.0015) * 0.5);
                float fold = y + 0.0012 * cos(ax * 95); years = max(years, saturate(1.4 - abs(fold - 1.7345) / 0.0011) * smoothstep(0.046, 0.030, ax) * 0.40); years = max(years, saturate(1.4 - abs(fold - 1.7445) / 0.0011) * smoothstep(0.042, 0.024, ax) * 0.35); years = max(years, Line(float2(ax, y), float2(0.0050, 1.7200), float2(0.0060, 1.7100), 0.0010) * 0.4);
                c.rgb *= 1 - half3(0.26, 0.34, 0.36) * _Marks.x * years * front;
                float2 cell = float2(p.x, y) * 290, id = floor(cell), at = frac(cell) - 0.5 - 0.5 * (float2(Hash(id), Hash(id + 7.3)) - 0.5); c.rgb *= 1 - half3(0.16, 0.26, 0.30) * _Marks.y * saturate((0.24 - length(at)) * 7) * step(0.45, Hash(id + 3.1)) * smoothstep(0.058, 0.040, ax) * smoothstep(1.652, 1.664, y) * smoothstep(1.694, 1.684, y) * front;
                // Short hair on the scalp, thinner down the sides if he wears them so; brows; beard. Under dense hairs the skin itself looks darker.
                half deep = smoothstep(-1.5, 5.0, (h.a - 0.5) * 40) * smoothstep(_Scalp.x, _Scalp.y, y) * _Scalp.z; Paint(half4(lerp(c.rgb, ink, 0.72), 0.30), 0.95 * smoothstep(0, 0.9, deep), c); Paint(half4(ink * (0.7 + 0.5 * h.b), 0.28), Grown(h.b, deep) * (0.9 - _Scalp.w), c);
                half scar = _Marks.z * Line(p.xy, float2(0.0375, 1.7270), float2(0.0440, 1.7040), 0.0009) * front; Paint(half4(ink * 0.9, 0.3), Grown(h.r, 0.50 + 0.45 * _Marks.w) * 0.78 * (1 - scar), c);
                float edge = lerp(1.6400, 1.6720, saturate((ax - 0.026) / 0.040)) + 0.030 * smoothstep(0.046, 0.016, p.z) * smoothstep(0.058, 0.066, ax); half clear = smoothstep(0.05, 0.0, s.a) * smoothstep(1.0, 1.35, length(float2(ax / 0.0255, (y - 1.6310) / 0.0090)));
                half low = smoothstep(1.566, 1.592, y), jaw = smoothstep(edge + 0.006, edge - 0.014, y) * low * smoothstep(0.020, 0.040, ax) * smoothstep(-0.002, 0.018, p.z), over = smoothstep(1.6345, 1.6395, y) * smoothstep(1.6570, 1.6475, y + 0.10 * ax) * smoothstep(0.0370, 0.0270, ax) * smoothstep(-0.0035, 0.0025, ax);
                half chin = smoothstep(1.6250, 1.6150, y + 0.16 * abs(ax - 0.004)) * low * smoothstep(0.040, 0.022, ax), sides = smoothstep(0.0225, 0.0265, ax) * smoothstep(0.040, 0.031, ax) * smoothstep(1.650, 1.640, y) * smoothstep(1.604, 1.618, y) * min(max(_Beard.x, _Beard.y), _Beard.z);
                half b = saturate(max(max(jaw * _Beard.x, over * _Beard.y), max(chin * _Beard.z, sides))) * clear * step(0, p.z); b = b * lerp(0.55, 1.12, _Beard.w); Paint(half4(lerp(c.rgb, ink, 0.62), 0.32), b * 0.85, c); Paint(half4(ink * (0.75 + 0.5 * h.g), 0.28), Grown(h.g, b) * lerp(0.35, 0.8, b), c);
                Paint(half4(_SkinIs.rgb * half3(1.12, 1.02, 1.00), 0.42), scar * 0.85, c);
            }

            /// The ball of an eye: white that is never white, the iris with its fibres and dark edge, the shade of the lid above, a glint.
            void Eye(float3 p, half open, inout half4 c)
            {
                float2 q = float2(abs(p.x) - 0.0318, p.y - 1.6985); float r = length(float2(q.x + 0.0002, q.y - 0.0002)), f = 0.0003 + fwidth(r), turn = atan2(q.y, q.x); half shade = lerp(0.42, 1, smoothstep(0.0080, 0.0025, q.y)) * lerp(0.62, 1, smoothstep(0.0135, 0.0070, abs(q.x))) * lerp(0.6, 1, open);
                c = half4(lerp(half3(0.74, 0.70, 0.67), half3(0.66, 0.42, 0.38), smoothstep(-0.0080, -0.0135, q.x)) * shade, 0.80); half3 iris = _Iris.rgb * lerp(0.80, 1.35, smoothstep(0.0045, 0.0022, r)) * (0.85 + 0.20 * sin(turn * 23 + 2 * sin(turn * 7)) * sin(turn * 41)) * lerp(1, 0.28, smoothstep(0.0042, 0.0056, r)) * lerp(0.60, 1.10, smoothstep(0.0035, -0.0035, q.y));
                iris = lerp(half3(0.010, 0.009, 0.010), iris, saturate((r - 0.0019) / f)); c.rgb = lerp(c.rgb, iris * lerp(0.75, 1, shade), saturate((0.0057 - r) / f)); Paint(half4(0.90, 0.92, 0.95, 0.80), 0.85 * saturate((0.0008 - length(float2(p.x - (p.x < 0 ? -0.0318 : 0.0318) + 0.0017, q.y - 0.0020))) / f), c);
            }

            /// Lids that come down over the eye, and what shows between the lips. True where there is no skin: light falls on it from the front.
            bool Features(float3 p, half4 kind, inout half4 c)
            {
                bool inside = kind.b < 0.5 && kind.g > 0.5; half3 tone = _Tone.rgb; float ax = abs(p.x);
                if (kind.b > 0.5)
                {
                    float2 q = float2(ax - 0.0318, p.y - 1.6985); float w = sqrt(saturate(1 - q.x * q.x / 0.000235)), z = q.y + 0.0002 - 0.07 * q.x, up = 0.0078 * pow(w, 0.9), lo = -0.0052 * pow(w, 1.2), soft = 0.0004 + fwidth(z), edge = lerp(up + 0.003, lo + 0.0004, _Face.x);
                    if (_Face.x > 0.01) { Paint(half4(tone * lerp(0.74, 0.92, saturate((up - z) / 0.008)), 0.39), saturate((z - edge) / soft), c); Paint(half4(tone * 0.10, 0.2), saturate((0.0008 + 0.5 * soft - abs(z - edge)) / soft) * 0.9, c); }
                }
                if (!inside) return inside;
                // Between the lips: kind.a runs from 0 on the upper lip to the jaw's share on the lower one.
                float drop = _Face.y, u = ax / 0.0235, s = sqrt(saturate(1 - u * u)), whole = max(pow(s, 0.8), 0.05), down = drop * kind.a, up_ = max(0, drop * (whole - kind.a)), e = 0.0003 + fwidth(down);
                c = half4(tone * half3(0.20, 0.11, 0.10), 0.20); half opened = saturate((drop - 0.0008) / 0.0025); half4 m = half4(half3(0.050, 0.018, 0.017) * saturate(0.3 + down / 0.012), 0.25);
                float2 g = float2(u / 0.66, up_ / max(0.42 * drop, 0.0001)); Paint(half4(half3(0.34, 0.135, 0.125) * saturate(0.45 + down / 0.030), 0.38), saturate((1 - dot(g, g)) * 2.5) * saturate(drop / 0.010), m);
                half gapT = 1 - 0.22 * smoothstep(0.86, 1, abs(cos(p.x * 400))), shade = saturate(1.10 - 0.75 * u * u); half3 white = half3(0.70, 0.66, 0.58) * gapT * shade; Paint(half4(white * lerp(0.62, 1, saturate(down / 0.0030)), 0.45), saturate((0.0078 * sqrt(s) - down) / e) * step(u, 0.92) * _Face.w, m);
                Paint(half4(white * 0.72, 0.42), saturate((0.0030 * s - up_) / e) * step(u, 0.74) * _Face.w, m); c = lerp(c, m, opened); return inside;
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
                half4 kind = o_.kind, c; if (_Wrapped > 1.5) { if (kind.b > 0.5) Eye(o_.at, kind.r, c); else Person(o_.at, kind, c); } else if (_Wrapped > 0.5) c = half4(Wrapped(o_.at).rgb, _Was.a > 2.5 ? 0.30 : 0.39); else c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                bool head = _Was.a > 1.5 && _Was.a < 2.5, teeth = head && Features(o_.at, kind, c); if (head && kind.b < 0.5) c.rgb *= pow(max(kind.r, 0.05), half3(0.55, 0.85, 0.95)); /* light that has gone through skin is left in the folds: they are red, not grey */
                half skin = _Skin * smoothstep(0.345, 0.365, c.a) * (1 - smoothstep(0.43, 0.47, c.a)) * smoothstep(1.03, 1.14, c.r / max(c.g, 0.01)) * smoothstep(0.98, 1.08, c.g / max(c.b, 0.01));
                if (_Was.a > 0.5 && _Was.a < 1.5) c.rgb *= lerp(1, _SkinIs.rgb / max(_Was.rgb, 0.01), skin);
                half red = (1 - skin) * _Kit.a * smoothstep(2.4, 3.4, c.r / max(max(c.g, c.b), 0.004)) * smoothstep(0.02, 0.06, c.r); c.rgb = lerp(c.rgb, _Kit.rgb * (c.r * 1.7 + 0.1), red);
                float2 fuv = _Wrapped > 0.5 ? float2(atan2(o_.at.x, o_.at.z + 0.02) * 0.09, o_.at.y) * 0.9 : i.uv;   // a head from pictures has pores by its place, and no weave: its hair is in the picture
                half4 g = Baked(TEXTURE2D_ARGS(_HaibaCloth, sampler_trilinear_repeat_aniso4), fuv * _GrainTile), p = Baked(TEXTURE2D_ARGS(_HaibaConcrete, sampler_trilinear_repeat_aniso4), fuv * 22); half cloth = (1 - skin) * step(_Wrapped, 0.5); half2 fine = (g.xy * 0.45 * cloth + p.xy * 0.30 * skin) * _Grain;
                half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale); nt.xy -= fine; float3 N = normalize(i.n), B = cross(N, i.t.xyz) * i.t.w; float3 n = normalize(i.t.xyz * nt.x + B * nt.y + N * nt.z);
                SurfaceData s = (SurfaceData)0; s.albedo = c.rgb * lerp(1, g.w, 0.35 * cloth * saturate(_Grain)); s.smoothness = saturate(c.a * lerp(1.18 - 0.36 * g.z, 1.28 - 0.42 * p.z, skin)); s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                if (teeth) { N = GetWorldSpaceNormalizeViewDir(i.ws); n = N; } InputData d = HaibaInput(i, n); if (_Wrapped > 0.5) d.shadowCoord = TransformWorldToShadowCoord(i.ws + N * 0.020 + _MainLightPosition.xyz * 0.030); /* the shadow map is coarser than a face: taken on the skin itself, his own shadow lies on it in steps */ half3 v = d.viewDirectionWS; half4 o = UniversalFragmentPBR(d, s); Light l = GetMainLight(d.shadowCoord);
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
                o.rgb += edge * _Rim * saturate(0.55 + 0.6 * n.y) * (sky * 0.55 + l.color * (behind * lerp(0.25, 1, l.shadowAttenuation))) * lerp(half3(1, 1, 1), s.albedo * 1.6, head ? lerp(0.9, 0.45, skin) : 0.45);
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
