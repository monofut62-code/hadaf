// The cords of a goal's net (StreetNet.cs): each a ribbon turned to the eye, as wide as a cord is; where that is less than a pixel it stays a pixel wide and grows fainter, so a far net does not crawl.
Shader "Haiba/Net"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit" Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "HaibaCommon.hlsl"
            struct In { float3 at : POSITION; float3 other : NORMAL; half4 colour : COLOR; float side : TEXCOORD0; };
            struct Out { float4 cs : SV_POSITION; half4 colour : COLOR; float3 ws : TEXCOORD0; };
            Out Vert(In i)
            {
                Out o; float4 a = TransformWorldToHClip(i.at), b = TransformWorldToHClip(i.other); float2 size = _ScreenParams.xy * 0.5, way = (b.xy / max(b.w, 0.05) - a.xy / max(a.w, 0.05)) * size; way /= max(length(way), 1e-4);
                float wide = 0.0055 * abs(UNITY_MATRIX_P._m11) * size.y / max(a.w, 0.05), drawn = max(wide, 0.75); a.xy += float2(-way.y, way.x) * (drawn + 0.5) * i.side / size * a.w;
                o.cs = a; o.ws = i.at; o.colour = half4(i.colour.rgb, saturate(wide / drawn * 1.25)); return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                Light l = GetMainLight(TransformWorldToShadowCoord(i.ws)); half3 light = l.color * (0.45 * lerp(0.35, 1, l.shadowAttenuation)) + SampleSH(float3(0, 1, 0)) * 0.75;
                return half4(i.colour.rgb * light, i.colour.a);
            }
            ENDHLSL
        }
    }
}
