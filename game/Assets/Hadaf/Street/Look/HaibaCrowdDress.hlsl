#ifndef HAIBA_CROWD_DRESS
#define HAIBA_CROWD_DRESS
            // Who a corner of the body belongs to, and what is painted on him there: for the picture, and for the cards.
            struct Out { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float3 rest : TEXCOORD3; half2 fog : TEXCOORD4; nointerpolation uint2 who : TEXCOORD5; };
            Out CrowdVert(In i) { Out o; One a; float cheer; Place(i, o.ws, o.n, o.rest, a, cheer); o.positionCS = TransformWorldToHClip(o.ws); o.uv = i.uv; o.fog = half2(ComputeFogFactor(o.positionCS.z), cheer); o.who = uint2(_Ids[i.id], (uint)(i.part.x + 0.5)); return o; }
            void Dress(Out i, out SurfaceData s, out float3 n, out float3 N, out half skin, out half3 glow)
            {
                One o = _Ones[i.who.x]; uint part = i.who.y; uint side = (uint)(o.face.w + 0.5), pattern = (uint)(o.shirt.w + 0.5), head = (uint)(o.skin.w + 0.5); float3 r = i.rest; N = normalize(i.n); skin = 0; glow = 0; float own = o.face.z; half bright = 1; float2 grain = i.uv * float2(3, 3);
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
                half4 w = Baked(TEXTURE2D_ARGS(_HaibaCloth, sampler_trilinear_repeat_aniso4), grain); float3 T = normalize(cross(float3(0, 1, 0.01), N)), B = cross(N, T); half cloth = 1 - skin; n = normalize(N - (T * w.x + B * w.y) * 0.34 * cloth * (part < 9 || part > 10 ? 1 : 0.2));
                s = (SurfaceData)0; s.albedo = c * lerp(1, 0.72 + 0.36 * w.w, cloth); s.smoothness = lerp(1 - rough * (0.75 + 0.35 * w.z), 0.42, skin); s.alpha = 1; s.normalTS = half3(0, 0, 1); s.occlusion = part >= 7 && part <= 10 ? 0.65 : part == 0 ? lerp(0.70, 1, saturate((r.y - 0.95) * 3)) : part == 1 ? lerp(0.6, 1, saturate((r.y - 1.47) * 14)) : 1;
            }
#endif
