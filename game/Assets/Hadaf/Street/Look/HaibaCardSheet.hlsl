#ifndef HAIBA_CARD_SHEET
#define HAIBA_CARD_SHEET
// The sheet of cards: a place of 48 by 96 points for each of the people, 42 to a row. A card is 1.3 m wide and 2.6 m high, and faces the eye.
static const float2 CardHalf = float2(0.65, 1.3), CardSheet = float2(2048, 1056); static const float CardMiddle = 1.1; float4 _HaibaCardEye;
float2 CardCorner(uint id) { return float2(id % 42, id / 42) * float2(48, 96); }
void CardAxes(float3 at, out float3 r, out float3 u, out float3 f) { f = normalize(at + float3(0, CardMiddle, 0) - _HaibaCardEye.xyz); r = normalize(cross(float3(0, 1, 0), f)); u = cross(f, r); }
float2 CardUv(uint id, float2 local) { return (CardCorner(id) + (local * 0.5 + 0.5) * float2(48, 96)) / CardSheet; }
float4 CardClip(uint id, float2 local, float far)
{
    float2 uv = CardUv(id, local); float4 c = float4(uv * 2 - 1, far, 1);
    #if UNITY_UV_STARTS_AT_TOP
    c.y = -c.y;
    #endif
    #if UNITY_REVERSED_Z
    c.z = 1 - far;
    #endif
    return c;
}
#endif
