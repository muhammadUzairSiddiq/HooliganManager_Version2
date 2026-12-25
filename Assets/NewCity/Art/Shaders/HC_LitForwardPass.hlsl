#ifndef HC_LIT_FORWARD_PASS_INCLUDED
#define HC_LIT_FORWARD_PASS_INCLUDED

// Forward pass modelled on URP 17 LitForwardPass, plus vertex colour tint (RGB, sRGB from
// Blender), vertex AO (A) and a cheap wet-surface response driven by _HC_Wetness.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#if defined(LOD_FADE_CROSSFADE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

struct Attributes
{
    float4 positionOS        : POSITION;
    float3 normalOS          : NORMAL;
    float4 tangentOS         : TANGENT;
    half4  color             : COLOR;
    float2 texcoord          : TEXCOORD0;
    float2 staticLightmapUV  : TEXCOORD1;
    float2 dynamicLightmapUV : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float2 uv                : TEXCOORD0;
    float3 positionWS        : TEXCOORD1;
    float3 normalWS          : TEXCOORD2;
#if defined(_NORMALMAP)
    half4 tangentWS          : TEXCOORD3;
#endif
    half4 color              : TEXCOORD4; // rgb: linear tint, a: vertex AO
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    half4 fogFactorAndVertexLight : TEXCOORD5;
#else
    half  fogFactor          : TEXCOORD5;
#endif
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord       : TEXCOORD6;
#endif
    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 7);
#ifdef DYNAMICLIGHTMAP_ON
    float2 dynamicLightmapUV : TEXCOORD8;
#endif
#ifdef USE_APV_PROBE_OCCLUSION
    float4 probeOcclusion    : TEXCOORD9;
#endif
    float4 positionCS        : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

void HCInitializeInputData(Varyings input, half3 normalTS, out InputData inputData)
{
    inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
#if defined(_NORMALMAP)
    float sgn = input.tangentWS.w;
    float3 bitangent = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
    half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangent.xyz, input.normalWS.xyz);
    inputData.tangentToWorld = tangentToWorld;
    inputData.normalWS = TransformTangentToWorld(normalTS, tangentToWorld);
#else
    inputData.normalWS = input.normalWS;
#endif
    inputData.normalWS = NormalizeNormalPerPixel(inputData.normalWS);
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    inputData.shadowCoord = input.shadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
#else
    inputData.shadowCoord = float4(0, 0, 0, 0);
#endif
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
    inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
#else
    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
#endif
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

#if defined(DYNAMICLIGHTMAP_ON)
    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
#elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
    inputData.bakedGI = SAMPLE_GI(input.vertexSH,
        GetAbsolutePositionWS(inputData.positionWS),
        inputData.normalWS,
        inputData.viewDirectionWS,
        input.positionCS.xy,
        input.probeOcclusion,
        inputData.shadowMask);
#else
    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
#endif
}

Varyings HCLitVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);
    half fogFactor = 0;
#if !defined(_FOG_FRAGMENT)
    fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
#endif

    output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
    output.normalWS = normalInput.normalWS;
#if defined(_NORMALMAP)
    real sign = input.tangentOS.w * GetOddNegativeScale();
    output.tangentWS = half4(normalInput.tangentWS.xyz, sign);
#endif

    // Blender exports colour attributes as sRGB bytes; Unity passes them through raw.
    half3 tint = input.color.rgb;
    tint = max(0.0h, lerp(dot(tint, half3(0.2126h, 0.7152h, 0.0722h)).xxx, tint, _TintSaturation));   // WP9b team colours
#if !defined(UNITY_COLORSPACE_GAMMA)
    tint = SRGBToLinear(tint);
#endif
    output.color.rgb = lerp(half3(1.0h, 1.0h, 1.0h), tint, _VertexTint);
    output.color.a = lerp(1.0h, input.color.a, _VertexAO);

    OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
#ifdef DYNAMICLIGHTMAP_ON
    output.dynamicLightmapUV = input.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
#endif
    OUTPUT_SH4(vertexInput.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
#else
    output.fogFactor = fogFactor;
#endif
    output.positionWS = vertexInput.positionWS;
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    output.shadowCoord = GetShadowCoord(vertexInput);
#endif
    output.positionCS = vertexInput.positionCS;
    return output;
}

#include "HC_SeeThrough.hlsl"
void HCLitFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out float4 outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif
    HCSeeThrough(input.positionCS);

    float2 uv = input.uv;
    SurfaceData s = (SurfaceData)0;
    s.albedo = SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap)).rgb * _BaseColor.rgb * input.color.rgb;
    s.alpha = 1.0h;
#if defined(_MASKMAP)
    half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv);
    s.metallic = mask.r * _Metallic;
    s.smoothness = mask.a * _Smoothness;
    s.occlusion = LerpWhiteTo(mask.g, _OcclusionStrength);
    half cavity = mask.b;
#else
    s.metallic = _Metallic;
    s.smoothness = _Smoothness;
    s.occlusion = 1.0h;
    half cavity = 0.5h;
#endif
    s.occlusion *= input.color.a;
    s.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
    float2 emissionUV = uv;
    if (_EmissionAtlasCells > 1.5h)
    {
        // Panes keep 0-1 UVs; pick one atlas cell per window (2.5 m bay x 3 m storey).
        float cells = _EmissionAtlasCells;
        float3 bay = floor(input.positionWS / float3(2.5, 3.0, 2.5));
        float h = frac(sin(dot(bay, float3(12.9898, 78.233, 37.719))) * 43758.5453);
        float index = floor(h * cells * cells);
        float2 cell = float2(fmod(index, cells), floor(index / cells));
        emissionUV = (saturate(uv) * 0.96 + 0.02 + cell) / cells;
    }
    s.emission = SampleEmission(emissionUV, _EmissionColor.rgb, TEXTURE2D_ARGS(_EmissionMap, sampler_EmissionMap));
    s.emission *= lerp(half3(1.0h, 1.0h, 1.0h), input.color.rgb, _EmissionVertexTint);
    s.specular = half3(0.0h, 0.0h, 0.0h);

    // Wet look on up-facing surfaces: darker, glossier, puddles fill the cavities.
    half wet = saturate(_HC_Wetness * _WetResponse) * saturate(input.normalWS.y * 2.5h - 1.5h);
    half puddle = saturate((cavity + wet - 1.0h) * 3.0h) * step(0.001h, wet);
    s.albedo *= lerp(1.0h, 0.6h, wet) * lerp(1.0h, 0.85h, puddle);
    s.smoothness = lerp(lerp(s.smoothness, 0.8h, wet * 0.8h), 0.97h, puddle);
    s.normalTS = normalize(lerp(s.normalTS, half3(0.0h, 0.0h, 1.0h), puddle));

    InputData inputData;
    HCInitializeInputData(input, s.normalTS, inputData);
#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, s, inputData);
#endif

    half4 color = UniversalFragmentPBR(inputData, s);
    color.rgb += _RimColor.rgb * pow(1.0h - saturate(dot(inputData.normalWS, inputData.viewDirectionWS)), _RimPower);   // WP9b rim
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    color.a = 1.0h;
    outColor = color;
#ifdef _WRITE_RENDERING_LAYERS
    uint renderingLayers = GetMeshRenderingLayer();
    outRenderingLayers = float4(EncodeMeshRenderingLayer(renderingLayers), 0, 0, 0);
#endif
}

#endif
