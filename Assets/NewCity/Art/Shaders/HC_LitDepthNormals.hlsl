#ifndef HC_LIT_DEPTH_NORMALS_INCLUDED
#define HC_LIT_DEPTH_NORMALS_INCLUDED

// 25 Dec: own DepthNormals pass for HC_Lit. URP 17.7's LitDepthNormalsPass.hlsl needs the full LitInput API (SampleDetailMask, detail/normal-map utilities)
// that HC_LitInput does not have, so the pass failed to compile ("undeclared identifier SampleDetailMask") and SSAO / depth-normals lost every HC_Lit object.
// Vertex normal only: kit surfaces do not need per-pixel normals in the SSAO prepass.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float2 uv         : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD1;
    float3 normalWS   : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings DepthNormalsVertex(Attributes input)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    o.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(input.normalOS));
    return o;
}

#include "HC_SeeThrough.hlsl"
void DepthNormalsFragment(
    Varyings input
    , out half4 outNormalWS : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
#if defined(_ALPHATEST_ON)
    AlphaDiscard(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a, _Cutoff);
#endif
    LODFadeCrossFade(input.positionCS);
    HCSeeThrough(input.positionCS);
    outNormalWS = half4(PackNormalWSToTexture(NormalizeNormalPerPixel(input.normalWS)), 0.0);
#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
