#ifndef HC_LIT_META_PASS_INCLUDED
#define HC_LIT_META_PASS_INCLUDED

// Lightmap baking input. Vertex tint is not available here (URP meta attributes carry no
// colour), so bounce uses texture x _BaseColor only.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/BRDF.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UniversalMetaPass.hlsl"

half4 HCFragmentMeta(Varyings input) : SV_Target
{
    half3 albedo = SampleAlbedoAlpha(input.uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap)).rgb * _BaseColor.rgb;
    half metallic = _Metallic;
    half smoothness = _Smoothness;
#if defined(_MASKMAP)
    half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, input.uv);
    metallic *= mask.r;
    smoothness *= mask.a;
#endif
    half alpha = 1.0h;
    BRDFData brdfData;
    InitializeBRDFData(albedo, metallic, half3(0.0h, 0.0h, 0.0h), smoothness, alpha, brdfData);
    MetaInput metaInput = (MetaInput)0;
    metaInput.Albedo = brdfData.diffuse + brdfData.specular * brdfData.roughness * 0.5h;
    metaInput.Emission = SampleEmission(input.uv, _EmissionColor.rgb, TEXTURE2D_ARGS(_EmissionMap, sampler_EmissionMap));
    return UniversalFragmentMeta(input, metaInput);
}

#endif
