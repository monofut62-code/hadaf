#ifndef HAIBA_WALL
#define HAIBA_WALL
// How a wall looks and is lit: used by Haiba/Surface (a thing with a material of its own) and Haiba/Masonry (all the still things in a few meshes).
// `strip`: along and across a strip of the trim sheet, in metres and from 0 to 1. `baked`: light thrown back by what stands round it, and how much sky it sees.
            half4 HaibaWall(HaibaV2F i, float2 strip, half4 baked)
            {
                float3 px = ddx(i.ws), py = ddy(i.ws); float2 ux = ddx(strip), uy = ddy(strip); float det = ux.x * uy.y - ux.y * uy.x; det = abs(det) < 1e-9 ? 1e-9 : det; float3 stripT = (px * uy.y - py * ux.y) / det, stripB = (py * ux.x - px * uy.x) / det; stripT /= max(length(stripT), 1e-4); stripB /= max(length(stripB), 1e-4); float3 n = normalize(i.n), a = abs(n), T, B; float2 uv;
                if (a.y > max(a.x, a.z)) { uv = i.ws.xz; T = float3(1, 0, 0); B = float3(0, 0, 1); } else if (a.x > a.z) { uv = i.ws.zy; T = float3(0, 0, 1); B = float3(0, 1, 0); } else { uv = i.ws.xy; T = float3(1, 0, 0); B = float3(0, 1, 0); }
                float2 sx = ddx(strip) * 0.25, sy = ddy(strip) * 0.25; half4 m = Baked(TEXTURE2D_ARGS(_HaibaPlaster, sampler_trilinear_repeat_aniso4), uv / _Tile); half4 big = SAMPLE_TEXTURE2D(_HaibaClouds, sampler_trilinear_repeat_aniso4, uv * float2(0.11, 0.17));
                n = normalize(n - (T * m.x + B * m.y) * (0.50 * _Detail));
                // Old paint: patches a little darker, and streaks where the rain runs down a wall.
                half streak = a.y > 0.6 ? 0.5 : SAMPLE_TEXTURE2D(_HaibaClouds, sampler_trilinear_repeat_aniso4, uv * float2(1.3, 0.06)).g;
                SurfaceData s = (SurfaceData)0; s.albedo = _BaseColor.rgb * lerp(1, (0.90 + 0.18 * big.r) * (0.92 + 0.14 * streak) * lerp(1.04, m.w, 0.38), saturate(_Detail)); s.metallic = _Metallic; s.smoothness = saturate(_Smoothness * lerp(1, 1.55 - 1.1 * m.z, saturate(_Detail))); s.occlusion = lerp(1, m.w, saturate(_Detail)); s.alpha = 1; s.normalTS = half3(0, 0, 1);
                // The other materials: their own slope, roughness, occlusion, colour and metal.
                [branch] if (_Set > 0.5)
                {
                    float2 at = uv / (_Set > 1.5 && _Set < 2.5 ? 1.28 : 1.6), gx = ddx(at), gy = ddy(at); half4 k, p; half much = 1; float3 flat = normalize(i.n);
                    if (_Set < 1.5) { k = SAMPLE_TEXTURE2D_GRAD(_HaibaBrick, sampler_trilinear_repeat_aniso4, at, gx, gy); p = SAMPLE_TEXTURE2D_GRAD(_HaibaBrickPaint, sampler_trilinear_repeat_aniso4, at, gx, gy); half low = big.b + 0.25 * (big.g - 0.5) + 0.22 * (m.w - 0.8) + 0.12 * (SAMPLE_TEXTURE2D(_HaibaClouds, sampler_trilinear_repeat_aniso4, uv * 0.9).g - 0.5); half edge = lerp(0.88, 0.47, _Worn * (_Keep > 0 ? smoothstep(_Keep, _Keep + 2, abs(uv.x)) : 1)); much = a.y > 0.6 ? 0 : smoothstep(edge, edge + 0.012, low); s.albedo *= 1 - 0.45 * (1 - much) * smoothstep(edge - 0.03, edge, low); }
                    else if (_Set < 2.5) { k = SAMPLE_TEXTURE2D_GRAD(_HaibaTiles, sampler_trilinear_repeat_aniso4, at, gx, gy); p = SAMPLE_TEXTURE2D_GRAD(_HaibaTilesPaint, sampler_trilinear_repeat_aniso4, at, gx, gy); }
                    else { k = SAMPLE_TEXTURE2D_GRAD(_HaibaMetal, sampler_trilinear_repeat_aniso4, at, gx, gy); p = SAMPLE_TEXTURE2D_GRAD(_HaibaMetalPaint, sampler_trilinear_repeat_aniso4, at, gx, gy); p.rgb *= lerp(half3(1, 1, 1), _BaseColor.rgb, saturate(p.a * 1.4)); }
                    k.xy = k.xy * 2 - 1; n = normalize(lerp(n, normalize(flat - (T * k.x + B * k.y) * 0.8), much)); s.albedo = lerp(s.albedo, p.rgb, much); s.smoothness = lerp(s.smoothness, 1 - k.z, much); s.metallic = lerp(s.metallic, p.a, much); s.occlusion = lerp(s.occlusion, k.w, much);
                }
                // A strip of the trim sheet: edges that are worn, noses of steps, rings of a pole. Its own slope and what is under the paint.
                [branch] if (_Trim > 0.5)
                {
                    float2 at = float2(strip.x * 0.25, (_Trim - 1 + lerp(0.02, 0.98, saturate(strip.y))) * 0.25); half4 k = SAMPLE_TEXTURE2D_GRAD(_HaibaTrim, sampler_trilinear_repeat_aniso4, at, sx, sy), p = SAMPLE_TEXTURE2D_GRAD(_HaibaTrimPaint, sampler_trilinear_repeat_aniso4, at, sx, sy); k.xy = k.xy * 2 - 1;
                    n = normalize(n - (stripT * k.x + stripB * k.y) * 0.75); s.albedo = lerp(p.rgb, s.albedo, p.a); s.smoothness = lerp(1 - k.z, s.smoothness * (1.25 - 0.5 * k.z), p.a); s.occlusion *= k.w;
                }
                InputData d = HaibaInput(i, n); half3 sky = d.bakedGI; d.bakedGI = sky * baked.w + baked.rgb * (0.7 * sky + _MainLightColor.rgb * (0.22 * saturate(_MainLightPosition.y))); half4 c = UniversalFragmentPBR(d, s);
                [branch] if (_Glint > 0) { Light l = GetMainLight(d.shadowCoord); c.rgb += s.albedo * l.color * (_Glint * _HaibaWet.z * lerp(0.35, 1, l.shadowAttenuation) * max(0, Caustic(uv * 1.5 + 3 * big.rg, _Time.y * 0.9, 0.40) - 0.95) * saturate(1.1 - i.ws.y * 0.6)); }
                [branch] if (_Wash > 0) c.rgb += s.albedo * HaibaMeterAt(i.ws.x) * (_Wash * _HaibaMeter.z * s.occlusion * exp(-max(0, 1.24 - i.ws.y) * 3.2) * step(i.ws.y, 1.26));
                c.rgb = MixFog(c.rgb, d.fogCoord); return half4(c.rgb, 1);
            }
#endif
