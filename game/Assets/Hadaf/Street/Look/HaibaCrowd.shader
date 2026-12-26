// The neighbours. Procedural instancing: each reads who he is from a buffer by his number; the limbs are bent here, by where the hands and feet want to be.
Shader "Haiba/Crowd"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        struct One { float4 at, face, shirt, skin, hair, legs; };
        StructuredBuffer<One> _Ones; StructuredBuffer<uint> _Ids; float3 _LightDirection;   // _Ids: who is drawn at this level of detail
        float4 _HaibaMood;   // x our people cheering, y theirs, z how near a goal the ball is, w their clock
        float4 _HaibaBall; half4 _HaibaRival;
        struct In { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 part : TEXCOORD1; uint id : SV_InstanceID; };

        float Hash(float a, float b) { return frac(sin(a * 127.1 + b * 311.7) * 43758.5453); }
        float2 Spin(float2 p, float a) { float s, c; sincos(a, s, c); return float2(p.x * c + p.y * s, p.y * c - p.x * s); }

        /// A limb of two bones from a to b, its joint towards `pole`; y of p runs along it.
        void Limb(float3 a, float3 b, float l1, float l2, float3 pole, inout float3 p, inout float3 n)
        {
            float3 d = b - a; float len = max(length(d), 0.05), L = min(len, (l1 + l2) * 0.998); d /= len; b = a + d * L; float x = (l1 * l1 - l2 * l2 + L * L) / (2 * L), h = sqrt(max(l1 * l1 - x * x, 0)); float3 q = normalize(pole - dot(pole, d) * d), e = a + d * x + q * h, u = (e - a) / l1, w = (b - e) / l2;
            float t = p.y; float3 c = t < 1 ? a + (e - a) * t : e + (b - e) * (t - 1), axis = normalize(lerp(u, w, smoothstep(0.78, 1.22, t))), side = normalize(cross(axis, q)), out_ = cross(side, axis); c += 0; p = c + side * p.x + out_ * p.z; n = normalize(side * n.x + out_ * n.z + axis * n.y);
        }

        /// Where a hand is in one of the things people do with their hands; s: -1 left, 1 right.
        float3 Hand(int what, float s, float t, float own)
        {
            if (what == 0) return float3(s * 0.25, 0.86, 0.05 + 0.03 * sin(t * 1.1 + own * 6 + s));                                     // at his side
            if (what == 1) return float3(-s * 0.09, 1.13 + s * 0.02, 0.19);                                                             // folded
            if (what == 2) return float3(s * (0.025 + 0.15 * pow(abs(sin(t * (4.2 + own))), 0.7)), 1.22, 0.33);                         // clapping
            if (what == 3) return float3(s * (0.27 + 0.06 * sin(t * 3 + own * 9)), 1.90 + 0.05 * sin(t * 8.5 + own * 4), 0.08);         // both up
            if (what == 4) return float3(s * 0.085, 1.70, 0.045);                                                                       // on his head
            if (what == 5) return s > 0 ? float3(0.20, 1.72 + 0.20 * sin(t * 9 + own * 5), 0.26) : float3(-0.25, 0.95, 0.10);           // a fist in the air
            return float3(s * 0.17, 0.93, 0.13);                                                                                        // in his pockets
        }

        void Place(In i, out float3 ws, out float3 n, out float3 rest, out One o, out float cheer)
        {
            o = _Ones[_Ids[i.id]]; int part = (int)(i.part.x + 0.5), head = (int)(o.skin.w + 0.5), item = (int)(o.hair.w + 0.5); float own = o.face.z, side = o.face.w, t = _HaibaMood.w + own * 40; rest = i.p.xyz; float3 p = i.p.xyz; n = i.n;
            cheer = side < 0.5 ? _HaibaMood.x : side < 1.5 ? _HaibaMood.y : 0.7 * max(_HaibaMood.x, _HaibaMood.y); float sad = side < 0.5 ? _HaibaMood.y : side < 1.5 ? _HaibaMood.x : 0; cheer *= smoothstep(0, 0.5, cheer - 0.35 * own + 0.1);
            bool gone = (part == 2 && (head == 2 || head == 3)) || (part == 3 && head != 1) || (part == 4 && head != 2) || (part == 11 && item == 0);
            // What the hands do now, and did before: every few seconds something else.
            float turn = t / (4 + 5 * own), at = floor(turn), into = smoothstep(0, 0.16, frac(turn)); float r0 = Hash(at - 1, own), r1 = Hash(at, own), clap = 0.22 + 0.35 * _HaibaMood.z; int was = r0 < clap ? 2 : r0 < 0.62 ? 0 : r0 < 0.82 ? 1 : 6, now = r1 < clap ? 2 : r1 < 0.62 ? 0 : r1 < 0.82 ? 1 : 6; int joy = own < 0.45 ? 3 : own < 0.75 ? 5 : 2;
            float beat = abs(sin(t * (4.3 + 0.7 * own))), hop = cheer * (joy == 2 ? 0.05 : 0.24) * beat, dip = cheer * 0.07 * (1 - beat) + 0.02 * sad, sway = sin(t * 0.9) * 0.02;
            float lean = 0.05 + 0.07 * _HaibaMood.z * (0.4 + own) + 0.20 * sad - 0.08 * cheer, roll = 0.035 * sin(t * 0.7 + 2), twist = 0.10 * sin(t * 0.53); float3 hips = float3(sway, 0.86 - dip + hop, 0);
            #define TRUNK(q) { q.xz = Spin(q.xz, twist); q.y -= 0.86; q.zy = Spin(q.zy, -lean); q.xy = Spin(q.xy, roll); }
            float broad = o.legs.w; float s = (part == 5 || part == 7 || part == 9) ? -1 : 1;
            if (part == 0 || part == 4 && p.y < 1.47) { p.xz *= part == 0 ? lerp(broad, 1, saturate((p.y - 1.2) * 5)) : 1; p.xz *= 1 + 0.012 * sin(t * 1.7); TRUNK(p) TRUNK(n) n.y += 0; p += hips; n = i.n; n.xz = Spin(n.xz, twist); n.zy = Spin(n.zy, -lean); }
            else if (part >= 1 && part <= 4)
            {   // the head looks for the ball
                float3 to = _HaibaBall.xyz - o.at.xyz - float3(0, 1.6, 0); float2 f = o.face.xy; float3 l = float3(dot(to.xz, float2(f.y, -f.x)), to.y, dot(to.xz, f)); float yaw = clamp(atan2(l.x, max(l.z, 0.1)), -1.0, 1.0) * (0.75 + 0.25 * own) * (1 - 0.6 * sad), nod = clamp(atan2(l.y, length(l.xz)), -0.6, 0.4) * 0.7 - 0.35 * sad + 0.12 * cheer * sin(t * 8);
                if (part == 2 && head == 4) { p = float3(0, 1.645, -0.02) + (p - float3(0, 1.645, -0.02)) * float3(1.25, 1.20, 1.20); }
                float3 c = float3(0, 1.50, -0.005); p -= c; p.zy = Spin(p.zy, nod); p.xz = Spin(p.xz, yaw); n.zy = Spin(n.zy, nod); n.xz = Spin(n.xz, yaw); p += c; TRUNK(p) p += hips; n.xz = Spin(n.xz, twist);
            }
            else if (part == 5 || part == 6 || part == 11)
            {
                float3 a = float3(s * 0.172 , 1.375, 0), h = lerp(Hand(was, s, t, own), Hand(now, s, t, own), into); h = lerp(h, Hand(joy, s, t, own), cheer); h = lerp(h, Hand(4, s, t, own), sad * step(0.35, own));
                if (item == 1 && s > 0) h = lerp(h, float3(0.10, 1.47 + 0.02 * sin(t * 1.3), 0.36), 1 - 0.7 * cheer); if (item == 2 && s > 0) h = lerp(h, float3(0.24 + 0.10 * sin(t * 2.6), 1.93, 0.10), cheer);
                TRUNK(a) TRUNK(h) a += hips; h += hips; float3 pole = float3(s * 0.55, -0.75, -0.55);
                if (part == 11) { float3 d = h - a; h = a + d * min(1, 0.55 / max(length(d), 0.01)); p = h + float3(0, 0.03, 0.05) + p * (item == 2 ? float3(0.35, 1.5, 1.4) : 1); if (item == 2 && cheer < 0.05) gone = true; } else Limb(a, h, 0.285, 0.265, pole, p, n);
            }
            else
            {
                float3 a = float3(s * 0.085 * broad, 0, 0) + hips, h = float3(s * 0.12, 0.075 + hop * 0.92, -0.01 - 0.06 * cheer * beat); a.y += 0.02; if (part >= 9) { p += h; } else { p.xz *= broad; Limb(a, h, 0.415, 0.405, float3(s * 0.12, 0, 1), p, n); }
            }
            p *= o.at.w; float2 f = o.face.xy; ws = o.at.xyz + float3(p.x * f.y + p.z * f.x, p.y, -p.x * f.x + p.z * f.y); n = float3(n.x * f.y + n.z * f.x, n.y, -n.x * f.x + n.z * f.y); if (gone) ws = o.at.xyz - float3(0, 1, 0);
        }
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex CrowdVert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "HaibaCrowdLight.hlsl"
            #include "HaibaCrowdDress.hlsl"
            half4 Frag(Out i) : SV_Target { SurfaceData s; float3 n, N; half skin; half3 glow; Dress(i, s, n, N, skin, glow); return CrowdLight(i.positionCS, i.ws, i.fog.x, s, n, N, skin, glow); }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Nothing
            #pragma target 4.5
            float4 Vert(In i) : SV_POSITION { float3 ws, n, r; One o; float c; Place(i, ws, n, r, o, c); return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, _LightDirection))); }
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
            float4 Vert(In i) : SV_POSITION { float3 ws, n, r; One o; float c; Place(i, ws, n, r, o, c); return TransformWorldToHClip(ws); }
            half4 Nothing() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {   // 3: his picture on the sheet of cards (HaibaCard.shader): colour, and the way each point faces. Light comes later, where the card stands.
            Name "Card" Tags { "LightMode" = "HaibaCard" } Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "HaibaCrowdDress.hlsl"
            #include "HaibaCardSheet.hlsl"
            struct Pic { Out o; float2 local : TEXCOORD6; };
            Pic Vert(In i)
            {
                Pic p; p.o = CrowdVert(i); uint id = _Ids[i.id]; float3 at = _Ones[id].at.xyz, r, u, f; CardAxes(at, r, u, f); float3 d = p.o.ws - at - float3(0, CardMiddle, 0); p.local = float2(dot(d, r) / CardHalf.x, dot(d, u) / CardHalf.y); float far = saturate(0.5 + dot(d, f) / 6);
                p.o.positionCS = CardClip(id, p.local, far); return p;
            }
            struct Two { half4 a : SV_Target0; half4 b : SV_Target1; };
            Two Frag(Pic p) { clip(1 - max(abs(p.local.x), abs(p.local.y))); SurfaceData s; float3 n, N; half skin; half3 glow; Dress(p.o, s, n, N, skin, glow); half g = max(glow.r, max(glow.g, glow.b)); Two t; t.a = half4(sqrt(saturate(g > 0.05 ? glow / g : s.albedo * lerp(0.6, 1, s.occlusion))), 1); t.b = half4(n * 0.5 + 0.5, g > 0.05 ? 0.5 + 0.5 * saturate(g / 10) : 0.4 * skin); return t; }
            ENDHLSL
        }
        Pass
        {   // 4: an empty place on the sheet
            Name "Wipe" Tags { "LightMode" = "HaibaCard" } Cull Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "HaibaCardSheet.hlsl"
            float4 Vert(uint v : SV_VertexID, uint i : SV_InstanceID) : SV_POSITION { float2 c = float2(v == 1 || v == 2 || v == 4, v == 2 || v == 4 || v == 5); return CardClip(_Ids[i], c * 2 - 1, 1); }
            struct Two { half4 a : SV_Target0; half4 b : SV_Target1; }; Two Frag() { Two t; t.a = 0; t.b = half4(0.5, 0.5, 0.5, 0); return t; }
            ENDHLSL
        }
    }
}
