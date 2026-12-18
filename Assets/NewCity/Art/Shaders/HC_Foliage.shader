// Harbourne city foliage: leaf-card trees, hedges and planters (WP6c). One alpha-cutout atlas material.
// Vertex colour (raw bytes): R sway weight, G leaf flutter, B tint (0.5 neutral), A ambient occlusion.
// Mesh normals are volume normals, so back faces are NOT flipped. Wind works in world space and needs no
// object pivot: it survives static batching and NewCityCombine. SRP Batcher compatible.
Shader "HooliganCity/Foliage"
{
    Properties
    {
        [MainTexture] _BaseMap("Atlas (RGB, A = cutout)", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.4
        _TintSpread("Tint Spread (+/- from vertex B)", Color) = (0.42, 0.20, 0.10, 1)
        _AOStrength("Vertex AO Strength", Range(0, 1)) = 1
        _Wrap("Light Wrap", Range(0, 1)) = 0.25
        _Translucency("Translucency", Range(0, 1)) = 0.25
        _AmbientScale("Ambient Scale", Range(0, 2)) = 1
        _ShadowOffset("Shadow Receive Offset (m)", Range(0, 1.5)) = 0.45
        _WindStrength("Wind Sway (m at crown top)", Range(0, 0.6)) = 0.12
        _WindFlutter("Leaf Flutter (m)", Range(0, 0.1)) = 0.02
        _WindSpeed("Wind Speed", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        LOD 200
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex FoliageVertex
            #pragma fragment FoliageFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "HC_FoliagePass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex FoliageShadowVertex
            #pragma fragment FoliageDepthFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "HC_FoliagePass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex FoliageVertex
            #pragma fragment FoliageDepthFragment
            #pragma multi_compile_instancing
            #include "HC_FoliagePass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex FoliageVertex
            #pragma fragment FoliageDepthNormalsFragment
            #pragma multi_compile_instancing
            #include "HC_FoliagePass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
