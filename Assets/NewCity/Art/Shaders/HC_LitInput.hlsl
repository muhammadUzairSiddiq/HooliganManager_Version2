#ifndef HC_LIT_INPUT_INCLUDED
#define HC_LIT_INPUT_INCLUDED

// Harbourne city lit input. One UnityPerMaterial block shared by every pass (SRP Batcher).
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BaseColor;
half4 _EmissionColor;
half _Cutoff;
half _Smoothness;
half _Metallic;
half _BumpScale;
half _OcclusionStrength;
half _VertexTint;
half _VertexAO;
half _EmissionVertexTint;
half _WetResponse;
half4 _RimColor;   // WP9b readability: fresnel rim (black = off, so environment materials are unchanged)
half _RimPower;
half _TintSaturation;   // WP9b readability: vertex colour saturation (1 = unchanged)
half _EmissionAtlasCells;
CBUFFER_END

// Mask map: R metallic, G AO, B cavity (puddle / grime mask), A smoothness.
TEXTURE2D(_MaskMap);
SAMPLER(sampler_MaskMap);

// Global set by the lighting preset (Matchday Dusk wet roads). 0 = dry. Not per material.
half _HC_Wetness;

#endif
