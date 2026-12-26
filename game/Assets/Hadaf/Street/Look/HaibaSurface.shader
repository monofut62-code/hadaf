// Walls, roofs and everything built of them: plaster by world position, so a stretched box keeps its grain. Normal, roughness and occlusion come from one baked map.
Shader "Haiba/Surface"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 1, 1, 1) _Smoothness ("Smoothness", Range(0, 1)) = 0.1 _Metallic ("Metallic", Range(0, 1)) = 0
        _Detail ("Grain", Range(0, 2)) = 1 _Tile ("Metres a tile", Float) = 1.6 _Glint ("Light off the water", Range(0, 2)) = 0
        _Set ("0 plaster, 1 plaster with bricks behind, 2 tiles, 3 painted steel", Float) = 0 _Worn ("Bricks showing", Range(0, 1)) = 0.5 _Keep ("Metres either side of the middle without bricks", Float) = 0 _Wash ("Light of the meter", Range(0, 1)) = 0 _Trim ("Strip of the trim sheet", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "HaibaCommon.hlsl"
        CBUFFER_START(UnityPerMaterial) half4 _BaseColor; half _Smoothness, _Metallic, _Detail, _Glint, _Set, _Worn, _Keep, _Wash, _Trim; float _Tile; CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex HaibaVert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "HaibaWall.hlsl"
            half4 Frag(HaibaV2F i) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); return HaibaWall(i, 0, half4(0, 0, 0, 1)); }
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
