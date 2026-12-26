// Draws the rooftop's tiling maps once, at the start, from noise: no picture of any material is shipped.
//   pass 0 plaster, 1 concrete, 2 cloth: slope in xy, roughness in z, occlusion in w          pass 3: three soft noises, and cracks in w
Shader "Hidden/Haiba/Bake"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
        struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
        V Vert(uint id : SV_VertexID) { V o; o.uv = float2((id << 1) & 2, id & 2); o.cs = float4(o.uv * 2 - 1, 0, 1); return o; }

        float Rand(float2 p, float s) { p = frac(p * float2(0.1031, 0.1030) + s * 0.0973); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 17.17 + p.y * 5.31); }
        /// Value noise that repeats every `n` cells.
        float Noise(float2 uv, float n, float s)
        {
            float2 p = uv * n, i = floor(p), f = p - i; f = f * f * f * (f * (f * 6 - 15) + 10); float2 j = i + 1; i -= n * floor(i / n); j -= n * floor(j / n);
            return lerp(lerp(Rand(i, s), Rand(float2(j.x, i.y), s), f.x), lerp(Rand(float2(i.x, j.y), s), Rand(j, s), f.x), f.y);
        }
        float Fbm(float2 uv, float n, float s, int oct) { float v = 0, a = 0.5, w = 0; for (int k = 0; k < oct; k++) { v += a * Noise(uv, n, s + k * 7.7); w += a; a *= 0.5; n *= 2; } return v / w; }
        /// Distance to the nearest edge between scattered cells: cracks.
        float Edge(float2 uv, float n, float s)
        {
            float2 p = uv * n, i = floor(p), f = p - i; float a = 9, b = 9;
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { float2 o = float2(x, y), c = i + o; c -= n * floor(c / n); float2 q = o + float2(Rand(c, s), Rand(c, s + 3.1)) - f; float d = dot(q, q); if (d < a) { b = a; a = d; } else if (d < b) b = d; }
            return sqrt(b) - sqrt(a);
        }

        /// Small round holes, one to a cell at most, of all sizes.
        float Pits(float2 uv, float n, float s)
        {
            float2 p = uv * n, i = floor(p), f = p - i; float v = 0; for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { float2 o = float2(x, y), c = i + o; c -= n * floor(c / n); float2 q = o + float2(Rand(c, s), Rand(c, s + 3.1)) - f; float r = 0.30 * pow(Rand(c, s + 5.3), 4); v = max(v, 1 - smoothstep(r * 0.5, r + 0.02, length(q))); } return v * 0.7;
        }

        // Trowelled plaster: broad strokes, a sandy grain, some pits.
        float Plaster(float2 uv) { float2 w = uv + 0.03 * float2(Fbm(uv, 5, 1, 3), Fbm(uv, 5, 9, 3)); float pit = Pits(uv, 24, 21); return 0.62 * Fbm(w * float2(1, 1), 6, 2, 4) + 0.22 * Fbm(uv, 48, 4, 3) - 0.20 * pit + 0.1; }
        // Worn concrete: fine grit, shallow hollows, hair cracks.
        float Concrete(float2 uv) { float2 w = uv + 0.05 * float2(Fbm(uv, 4, 5, 3), Fbm(uv, 4, 8, 3)); return 0.34 * Fbm(w, 5, 12, 4) + 0.46 * Fbm(uv, 64, 14, 3) + 0.10; }
        float Crack(float2 uv) { float2 w = uv + 0.06 * float2(Fbm(uv, 6, 5, 4), Fbm(uv, 6, 8, 4)); return (1 - smoothstep(0.0, 0.013, Edge(w, 5, 11))) * smoothstep(0.54, 0.66, Fbm(uv, 7, 31, 3)); }
        // Knitted cloth: rows of small loops.
        float Cloth(float2 uv) { float2 p = uv * 32; float2 f = frac(p) - 0.5; float loop = abs(frac(p.x + abs(f.y) * 0.8) - 0.5) * 2; return 0.75 * loop * (0.7 + 0.3 * cos(f.y * 6.2832)) + 0.25 * Noise(uv, 64, 41); }

        // Old bricks, eight to a row and sixteen rows: rounded, chipped, each a little in or out. xy: which one, z: height, w: 1 on the brick, 0 in the joint.
        float4 Brick(float2 uv)
        {
            float2 p = uv * float2(8, 16); float row = floor(p.y); p.x += 0.5 * fmod(row, 2); float2 id = float2(fmod(floor(p.x), 8), row), f = frac(p) - 0.5; float2 e = (0.5 - abs(f)) * float2(0.2, 0.1); e -= 0.0035 * (Fbm(uv, 24, 81, 3) - 0.3); float in_ = smoothstep(0.003, 0.010, min(e.x, e.y));
            float h = lerp(0.12 + 0.16 * Fbm(uv, 64, 82, 2), 0.55 + 0.25 * Rand(id, 83) + 0.22 * Fbm(uv, 32, 84, 4), in_); return float4(id, h, in_);
        }
        // Glazed tiles made by hand, eight by eight: an eight-pointed star on each. z: height, w: 0 joint, 1 ground, 2 star, 3 heart of the star.
        float4 Tile(float2 uv)
        {
            float2 p = uv * 8, id = floor(p), f = abs(frac(p) - 0.5); float a = max(f.x, f.y), star = min(a, (f.x + f.y) * 0.7071); float in_ = 1 - smoothstep(0.465, 0.482, a); float2 lean = float2(Rand(id, 91), Rand(id, 92)) - 0.5; float h = in_ * (0.6 + 0.35 * dot(lean, frac(p) - 0.5) + 0.05 * Fbm(uv, 16, 93, 3)); return float4(id, h, in_ < 0.5 ? 0 : star < 0.13 ? 3 : star < 0.27 ? 2 : 1);
        }
        // Painted steel: flat paint, blisters, and rust where it has come off (w).
        float4 Metal(float2 uv) { float off = smoothstep(0.56, 0.62, Fbm(uv + 0.03 * Fbm(uv, 9, 95, 3), 6, 96, 5)); return float4(0, 0, 0.6 - 0.25 * off + off * 0.30 * Fbm(uv, 48, 97, 3) + 0.05 * Fbm(uv, 20, 98, 2), off); }

        // The trim sheet: four strips a metre and more wide squeezed into a quarter each, four metres long. x: height, y: 1 where the paint is whole, z: which strip.
        float3 Trim(float2 uv)
        {
            float k = floor(uv.y * 4), v = frac(uv.y * 4), e = min(v, 1 - v), chip = Fbm(uv, 32, 121 + k, 4), fine = Fbm(uv, 64, 131, 2); float h, whole;
            if (k < 0.5) { float lip = smoothstep(0, 0.13, e); whole = smoothstep(0.02, 0.07, e - 0.22 * max(0, chip - 0.52)) * step(0.30, Fbm(uv, 16, 125, 4)); h = 0.45 * lip + 0.25 * whole + 0.08 * fine; float j = abs(frac(uv.x * 4) - 0.5); h -= 0.25 * (1 - smoothstep(0.0, 0.006, 0.5 - j)); }                 // cap: a joint a metre, the lip chipped
            else if (k < 1.5) { float nose = smoothstep(0.90, 0.94, v) , wear = smoothstep(0.75, 1, v) * chip; whole = 1 - smoothstep(0.36, 0.46, wear); h = 0.5 + 0.16 * nose - 0.35 * smoothstep(0.38, 0.6, wear) + 0.10 * fine; h -= 0.35 * (1 - smoothstep(0.0, 0.02, abs(v - 0.88))); }                                             // step: a nose along the top, broken where feet go
            else if (k < 2.5) { float ring = smoothstep(0.022, 0.012, abs(frac(uv.x * 2) - 0.5)); float off = smoothstep(0.53, 0.60, Fbm(uv, 16, 128, 5) + 0.10 * ring); whole = 1 - off; h = 0.5 + 0.28 * ring - 0.12 * off + 0.05 * fine; }                                                                          // pole: a ring every two metres, rust round it
            else { float drip = Noise(float2(uv.x, 0.5), 64, 129) * smoothstep(0.0, 0.9, v); whole = smoothstep(0.015, 0.05, (1 - v) - 0.35 * max(0, chip - 0.55)) * smoothstep(0.0, 0.03, v); h = 0.35 + 0.35 * whole + 0.15 * chip - 0.05 * drip + 0.25 * smoothstep(0.86, 0.88, v); }                                       // parapet: a coping along the top, its edge gone here and there
            return float3(h, whole, k);
        }

        float4 Pack(float h, float hx, float hy, float strength, float rough, float occ) { float2 g = clamp(float2(hx - h, hy - h) * strength, -1, 1); return float4(g * 0.5 + 0.5, rough, occ); }
        #define E (1.0 / 1024)
        ENDHLSL
        Pass { HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { float h = Plaster(i.uv); return Pack(h, Plaster(i.uv + float2(E, 0)), Plaster(i.uv + float2(0, E)), 22, saturate(0.35 + 0.8 * Fbm(i.uv, 12, 51, 3) - 0.2 * h), saturate(0.45 + 0.95 * h)); }
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { float h = Concrete(i.uv); return Pack(h, Concrete(i.uv + float2(E, 0)), Concrete(i.uv + float2(0, E)), 14, saturate(0.25 + Fbm(i.uv, 9, 61, 4)), saturate(0.40 + 1.05 * h)); }
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { float h = Cloth(i.uv); return Pack(h, Cloth(i.uv + float2(E, 0)), Cloth(i.uv + float2(0, E)), 6, saturate(0.8 - 0.4 * h), saturate(0.55 + 0.5 * h)); }
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { return float4(Fbm(i.uv, 4, 71, 5), Fbm(i.uv, 8, 72, 4), Fbm(i.uv, 5, 73, 3), Crack(i.uv)); }
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { float4 c = Brick(i.uv); return Pack(c.z, Brick(i.uv + float2(E, 0)).z, Brick(i.uv + float2(0, E)).z, 3.2, lerp(0.95, 0.72 + 0.2 * Rand(c.xy, 85), c.w), saturate(0.35 + 0.8 * c.z)); }
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { float4 c = Brick(i.uv); float r = Rand(c.xy, 86); float3 b = lerp(float3(0.36, 0.13, 0.075), float3(0.60, 0.27, 0.15), r) * (0.75 + 0.5 * Fbm(i.uv, 40, 87, 3)); if (r > 0.88) b *= 0.55; return float4(lerp(float3(0.42, 0.37, 0.31), b, c.w), 0); }
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { float4 c = Tile(i.uv); return Pack(c.z, Tile(i.uv + float2(E, 0)).z, Tile(i.uv + float2(0, E)).z, 7, c.w < 0.5 ? 0.95 : 0.10 + 0.14 * Rand(c.xy, 94), c.w < 0.5 ? 0.6 : 1); }
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { float4 c = Tile(i.uv); float v = 0.82 + 0.3 * Rand(c.xy, 99) + 0.1 * Fbm(i.uv, 30, 100, 2); return float4(c.w < 0.5 ? float3(0.45, 0.42, 0.38) : v * (c.w > 2.5 ? float3(0.80, 0.42, 0.06) : c.w > 1.5 ? float3(0.80, 0.80, 0.74) : float3(0.015, 0.10, 0.36)), 0); }
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { float4 c = Metal(i.uv); return Pack(c.z, Metal(i.uv + float2(E, 0)).z, Metal(i.uv + float2(0, E)).z, 5, lerp(0.42, 0.88, c.w), lerp(1, 0.75, c.w)); }
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { float4 c = Metal(i.uv); return float4(lerp(float3(1, 1, 1), lerp(float3(0.20, 0.07, 0.025), float3(0.45, 0.17, 0.05), Fbm(i.uv, 30, 101, 3)), c.w), 0.75 * (1 - c.w)); }
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float2 Up(float2 uv) { return float2(uv.x, (floor(uv.y * 4) + min(frac(uv.y * 4) + 4 * E, 0.999)) / 4); }
            float4 Frag(V i) : SV_Target { float3 c = Trim(i.uv); return Pack(c.x, Trim(i.uv + float2(E, 0)).x, Trim(Up(i.uv)).x, 4, lerp(0.92, 0.45 + 0.2 * Fbm(i.uv, 32, 133, 2), c.y), saturate(0.45 + 0.75 * c.x)); }
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { float3 c = Trim(i.uv); float n = Fbm(i.uv, 48, 134, 3); float3 under = c.z < 0.5 ? float3(0.62, 0.58, 0.52) : c.z < 1.5 ? float3(0.60, 0.53, 0.46) : c.z < 2.5 ? lerp(float3(0.20, 0.07, 0.025), float3(0.45, 0.17, 0.05), n) : float3(0.46, 0.40, 0.33); return float4(under * (0.75 + 0.5 * n), c.y); }
            ENDHLSL }
    }
}
