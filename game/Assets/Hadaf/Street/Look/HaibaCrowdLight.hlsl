#ifndef HAIBA_CROWD_LIGHT
#define HAIBA_CROWD_LIGHT
            half4 CrowdLight(float4 positionCS, float3 ws, half fog, SurfaceData s, float3 n, float3 N, half skin, half3 glow)
            {
                HaibaV2F at = (HaibaV2F)0; at.positionCS = positionCS; at.ws = ws; at.fog = fog; InputData d = HaibaInput(at, n); half4 e = UniversalFragmentPBR(d, s); Light l = GetMainLight(d.shadowCoord); half3 v = d.viewDirectionWS;
                // Blood under the skin, and the sky along the edge of the body.
                e.rgb += skin * s.albedo * half3(0.55, 0.16, 0.08) * l.color * (l.shadowAttenuation * saturate(0.45 - abs(dot(N, l.direction) - 0.1)) * 0.8); half edge = pow(1 - saturate(dot(N, v)), 3.5), behind = saturate(0.35 - 0.65 * dot(v, l.direction)); e.rgb += edge * saturate(0.55 + 0.6 * N.y) * (SampleSH(float3(N.x, 0.8, N.z)) * 0.4 + l.color * (behind * lerp(0.15, 0.7, l.shadowAttenuation))) * lerp(half3(1, 1, 1), s.albedo * 1.6, 0.5) * 0.7;
                return half4(MixFog(e.rgb + glow, d.fogCoord), 1);
            }
#endif
