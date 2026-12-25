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
    }
}
