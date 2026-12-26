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
        StructuredBuffer<One> _Ones; float3 _LightDirection;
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
            o = _Ones[i.id]; int part = (int)(i.part.x + 0.5), head = (int)(o.skin.w + 0.5), item = (int)(o.hair.w + 0.5); float own = o.face.z, side = o.face.w, t = _HaibaMood.w + own * 40; rest = i.p.xyz; float3 p = i.p.xyz; n = i.n;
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
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            struct Out { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float3 rest : TEXCOORD3; half2 fog : TEXCOORD4; nointerpolation uint2 who : TEXCOORD5; };
            Out Vert(In i) { Out o; One a; float cheer; Place(i, o.ws, o.n, o.rest, a, cheer); o.positionCS = TransformWorldToHClip(o.ws); o.uv = i.uv; o.fog = half2(ComputeFogFactor(o.positionCS.z), cheer); o.who = uint2(i.id, (uint)(i.part.x + 0.5)); return o; }

            half4 Frag(Out i) : SV_Target
            {
                One o = _Ones[i.who.x]; uint part = i.who.y; uint side = (uint)(o.face.w + 0.5), pattern = (uint)(o.shirt.w + 0.5), head = (uint)(o.skin.w + 0.5); float3 N = normalize(i.n), r = i.rest; float own = o.face.z; half skin = 0; half3 glow = 0; half bright = 1; float2 grain = i.uv * float2(3, 3);
                half3 kit = side == 1 ? _HaibaRival.rgb : o.shirt.rgb, trim = side == 0 ? half3(0.012, 0.012, 0.016) : side == 1 ? half3(0.80, 0.80, 0.78) : kit * 0.4; if (side == 1 && pattern == 3) { half3 k = kit; kit = trim; trim = k; } if (side == 0 && pattern == 3) { half3 k = kit; kit = trim; trim = k; }
                half3 c = o.legs.rgb; half rough = 0.85;
                if (part == 0)
                {
                    c = kit; half2 d = r.xy; half band = side == 2 ? (pattern == 1 ? step(0.5, frac(r.y * 9)) : pattern == 2 ? step(1.22, r.y) : 0) : pattern == 0 ? step(abs(d.x + (d.y - 1.18) * 0.7), 0.045) * step(0, r.z) : pattern == 1 ? step(0.55, frac(d.x * 9 + 0.27)) : 0;
                    c = lerp(c, trim, band); if (r.y > 1.437 || r.y < 0.885 && side < 2) c = trim; if (r.y < 0.86) c = o.legs.rgb; grain = float2(i.uv.x * 6, r.y * 6);
                }
                else if (part == 1) { skin = 1; c = o.skin.rgb; }
                else if (part == 2 || part == 3) { c = o.hair.rgb; if (side == 1 && head == 1) c = _HaibaRival.rgb; rough = head == 1 ? 0.8 : 0.55; grain = r.xz * 40; if (part == 2 && head != 1) c *= 0.8 + 0.4 * SAMPLE_TEXTURE2D(_HaibaClouds, sampler_trilinear_repeat_aniso4, float2(i.uv.x * 7, r.y * 1.5)).g; }
                else if (part == 4) { clip(r.z < 0.035 || r.y < 1.525 || r.y > 1.688 ? 1 : (r.x * r.x) / 0.0044 + (r.y - 1.605) * (r.y - 1.605) / 0.0062 - 1); c = side == 1 ? _HaibaRival.rgb : o.hair.rgb; grain = float2(i.uv.x * 5, r.y * 5); }
                else if (part <= 6) { bool sleeve = r.y < 0.67; bool long_ = side == 2 && pattern != 1 || head == 2; if (r.y > 1.93 || !sleeve && !long_) { skin = 1; c = o.skin.rgb; } else { c = kit; if (r.y > 0.60 && r.y < 0.67 && side < 2) c = trim; } grain = float2(i.uv.x * 2, r.y * 1.5); }
                else if (part <= 8) { c = o.legs.rgb; grain = float2(i.uv.x * 2, r.y * 2); }
                else if (part <= 10) { c = own < 0.5 ? half3(0.65, 0.65, 0.63) : half3(0.03, 0.03, 0.035); rough = 0.5; }
                else if ((uint)(o.hair.w + 0.5) == 1) { c = 0.02; rough = 0.15; if (i.rest.z > 0) { float2 q = float2(r.x - 0.028, r.y - 0.125) * 100; glow = half3(1, 0.97, 0.9) * (_HaibaMeter.w * 5 * smoothstep(1.7, 0.6, length(q))); } }
                else { half3 k = side == 1 ? _HaibaRival.rgb : _HaibaUs.rgb; half f = 0.75 + 0.25 * sin(_Time.y * 31 + own * 50) * sin(_Time.y * 17); glow = lerp(k, half3(1, 0.35, 0.12), 0.35) * (9 * i.fog.y * f * smoothstep(0.02, 0.09, r.y)); c = 0.1; }
                if (part == 1)
                {   // a face: brows, eyes, the shade of the nose, a mouth that opens when he shouts, an unshaven chin
                    float2 f = float2(abs(r.x), r.y); half front = smoothstep(0.045, 0.065, r.z); half eye = smoothstep(1, 0.6, length((f - float2(0.031, 1.622)) / float2(0.0135, 0.0065))), iris = smoothstep(1, 0.6, length((f - float2(0.031, 1.622)) / float2(0.0060, 0.0062))), brow = smoothstep(1, 0.5, length((f - float2(0.032, 1.642 + 0.05 * (0.032 - f.x))) / float2(0.021, 0.0052)));
                    half shout = saturate(i.fog.y); half mouth = smoothstep(1, 0.65, length((f - float2(0, 1.560 - 0.005 * shout)) / float2(0.021, 0.0042 + 0.013 * shout))), nose = smoothstep(1, 0.3, length((f - float2(0.010, 1.588)) / float2(0.010, 0.006))); half beard = own > 0.55 && head != 2 ? smoothstep(1.580, 1.555, r.y + 0.10 * (0.05 - f.x) * step(f.x, 0.03)) * smoothstep(1.50, 1.53, r.y) * 0.65 : 0;
                    c = lerp(c, half3(0.05, 0.035, 0.03), beard); c = lerp(c, half3(0.55, 0.53, 0.50), eye * front); c = lerp(c, half3(0.02, 0.015, 0.012), max(iris, brow * 0.9) * front); c = lerp(c, lerp(c * half3(0.62, 0.36, 0.34), half3(0.05, 0.012, 0.012), shout), mouth * front); c *= 1 - 0.35 * nose * front; grain = r.xy * 14;
                }
                // Cloth by its weave and its folds; skin by its pores.
                half4 w = Baked(TEXTURE2D_ARGS(_HaibaCloth, sampler_trilinear_repeat_aniso4), grain); float3 T = normalize(cross(float3(0, 1, 0.01), N)), B = cross(N, T); half cloth = 1 - skin; float3 n = normalize(N - (T * w.x + B * w.y) * 0.34 * cloth * (part < 9 || part > 10 ? 1 : 0.2));
                SurfaceData s = (SurfaceData)0; s.albedo = c * lerp(1, 0.72 + 0.36 * w.w, cloth); s.smoothness = lerp(1 - rough * (0.75 + 0.35 * w.z), 0.42, skin); s.alpha = 1; s.normalTS = half3(0, 0, 1); s.occlusion = part >= 7 && part <= 10 ? 0.65 : part == 0 ? lerp(0.70, 1, saturate((r.y - 0.95) * 3)) : part == 1 ? lerp(0.6, 1, saturate((r.y - 1.47) * 14)) : 1;
                HaibaV2F at = (HaibaV2F)0; at.positionCS = i.positionCS; at.ws = i.ws; at.fog = i.fog.x; InputData d = HaibaInput(at, n); half4 e = UniversalFragmentPBR(d, s); Light l = GetMainLight(d.shadowCoord); half3 v = d.viewDirectionWS;
                // Blood under the skin, and the sky along the edge of the body.
                e.rgb += skin * s.albedo * half3(0.55, 0.16, 0.08) * l.color * (l.shadowAttenuation * saturate(0.45 - abs(dot(N, l.direction) - 0.1)) * 0.8); half edge = pow(1 - saturate(dot(N, v)), 3.5), behind = saturate(0.35 - 0.65 * dot(v, l.direction)); e.rgb += edge * saturate(0.55 + 0.6 * N.y) * (SampleSH(float3(N.x, 0.8, N.z)) * 0.4 + l.color * (behind * lerp(0.15, 0.7, l.shadowAttenuation))) * lerp(half3(1, 1, 1), s.albedo * 1.6, 0.5) * 0.7;
                return half4(MixFog(e.rgb + glow, d.fogCoord), 1);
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
    }
}
