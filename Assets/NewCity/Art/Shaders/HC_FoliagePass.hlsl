#ifndef HC_FOLIAGE_PASS_INCLUDED
#define HC_FOLIAGE_PASS_INCLUDED

#define _ALPHATEST_ON 1
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
float _HCFoliageDebug;   // global, set by bridge foliage-debug:N (0 off, 1 atlas albedo unlit, 2 vertex tint, 3 solid green, 4 ambient, 5 normal, 6 uv)

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half4 _TintSpread;
    half _Cutoff;
    half _AOStrength;
    half _Wrap;
    half _Translucency;
    half _AmbientScale;
    half _ShadowOffset;
    half _WindStrength;
    half _WindFlutter;
    half _WindSpeed;
CBUFFER_END

// 25 Dec: a crown never hides a person. The leaves on the line from the camera to him go away (NewCityOccluderFade fills the array for everyone who matters).
// Worked out per vertex: leaf cards are small, and a pixel loop would be too dear on a phone. xyz = feet, w = radius in metres.
float4 _HC_SeeTree[16];
float _HC_SeeTreeCount;
half HCTreeKeep(float3 p)
{
    float keep = 1.0; float3 eye = _WorldSpaceCameraPos; int n = (int)_HC_SeeTreeCount;
    for (int i = 0; i < n; i++)
    {
        float4 u = _HC_SeeTree[i]; float3 d = u.xyz + float3(0, 1.0, 0) - eye; float len2 = max(dot(d, d), 1.0); float t = dot(p - eye, d) / len2;
        if (p.y < u.y + 0.9 || t <= 0.02 || t > 1.0) continue;                  // hedges, flower beds and trees behind him stay whole
        keep = min(keep, saturate((length((p - eye) / t - d) - u.w * (0.65 + 0.27 / t)) / max(u.w * 0.35, 0.01)));   // 26 Dec: + 0.8 m at the leaf: with a low camera a leaf card is wider than the hole, its corners all stood outside and it closed the view
    }
    return (half)keep;
}
void HCTreeClip(half keep, float2 px)
{
    static const float bayer[16] = { 0.03, 0.53, 0.16, 0.66, 0.78, 0.28, 0.91, 0.41, 0.22, 0.72, 0.09, 0.59, 0.97, 0.47, 0.84, 0.34 };
    uint2 c = (uint2)px & 3; clip(keep - bayer[c.y * 4 + c.x]);
}

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 color      : COLOR;
    float2 uv         : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float2 uv         : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    float3 normalWS   : TEXCOORD2;
    float4 vcolor     : TEXCOORD3;   // raw vertex colour, decoded in the fragment
    float2 fogKeep    : TEXCOORD4;   // x fog, y 1 = leaf stays, 0 = cut away in front of a person
    float4 positionCS : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

float3 HCFoliageWind(float3 p, float4 c)
{
    float t = _Time.y * _WindSpeed;
    float phase = dot(p.xz, float2(0.11, 0.07));                 // a slow gust front across the city
    float sway = sin(t * 1.1 + phase) * 0.65 + sin(t * 2.7 + phase * 2.3) * 0.25;
    p.xz += float2(0.8, 0.6) * (sway * _WindStrength * c.r);
    p += sin(t * 4.3 + p.yzx * 2.1) * (_WindFlutter * c.g);
    return p;
}

Varyings FoliageVertex(Attributes input)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionWS = HCFoliageWind(TransformObjectToWorld(input.positionOS.xyz), input.color);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    o.vcolor = input.color;
    o.fogKeep = float2(ComputeFogFactor(o.positionCS.z), HCTreeKeep(o.positionWS));
    return o;
}

half3 HCFoliageLight(Light l, half3 n, half shadow)
{
    half ndl = dot(n, l.direction);
    half front = saturate((ndl + _Wrap) / (1.0h + _Wrap));
    half back = saturate(0.5h - ndl * 0.5h) * _Translucency;     // light through the leaves on the far side
    // 24 Dec: a lamp inside or beside a crown gives 1/d^2 attenuation up to 10000 -> half overflow -> inf/NaN pixels that bloom into white blobs. Capped.
    half atten = (half)min(l.distanceAttenuation, 4.0);
    return min(l.color, 8.0h) * (atten * (front * shadow + back * (0.5h + 0.5h * shadow)));
}

half4 FoliageFragment(Varyings input) : SV_Target0
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    HCTreeClip((half)input.fogKeep.y, input.positionCS.xy);
    half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
    half alpha = AlphaDiscard(tex.a, _Cutoff);
    float4 vc = saturate(input.vcolor);   // raw 0..1 vertex data: R sway, G flutter, B tint, A AO
    half3 tintRGB = (half3)(1.0 + (vc.b * 2.0 - 1.0) * _TintSpread.rgb);
    half3 albedo = tex.rgb * _BaseColor.rgb * tintRGB;
    half3 n = input.normalWS * rsqrt(max(dot(input.normalWS, input.normalWS), 1e-6h));   // zero-length interpolated normal must not give NaN
    if (_HCFoliageDebug > 0.5)
    {
        half3 dbg = _HCFoliageDebug < 1.5 ? tex.rgb : _HCFoliageDebug < 2.5 ? tintRGB : _HCFoliageDebug < 3.5 ? half3(0, 1, 0) : _HCFoliageDebug < 4.5 ? (half3)(SampleSH(n) * _AmbientScale) : _HCFoliageDebug < 5.5 ? n * 0.5h + 0.5h : half3(frac(input.uv), 0);
        return half4(dbg, alpha);
    }
    half ao = (half)lerp(1.0, lerp(0.55, 1.0, vc.a), _AOStrength);   // 25 Dec: vertex AO softened (crowns were near black on the shaded side)
    half3 ambientSH = (half3)(SampleSH(n) * _AmbientScale);

    // Shadows are read slightly outside the crown: the canopy shades its inside, not every leaf its neighbour.
    // 25 Dec: the realtime shadow lookup returns per-pixel garbage on these crowns (magenta/white noise; green with shadows off, 16:25 capture): trees do not receive realtime shadows, they still cast them.
    Light mainLight = GetMainLight();
    // 25 Dec: trees came out dark purple with speckle (only the sun-shadow path did it; diag_noshadows was green): the crown self-shadows with cut-out acne and the lilac dusk ambient is all that is left.
    // Shadows now only darken to 45 %, and the ambient keeps only half its hue.
    half shadow = 1.0h;
    half3 light = HCFoliageLight(mainLight, n, shadow) * lerp(1.0h, ao, 0.75h);
    half3 amb = ambientSH; amb = max(amb, half3(0.34h, 0.38h, 0.30h));   // 25 Dec: floor so the lilac dusk ambient cannot turn the crowns brown-black amb = lerp(amb, dot(amb, half3(0.3h, 0.59h, 0.11h)).xxx, 0.5h);
    light += amb * ao;

#if defined(_ADDITIONAL_LIGHTS) || defined(_FORWARD_PLUS)
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    uint count = GetAdditionalLightsCount();
#if USE_FORWARD_PLUS
    for (uint d = 0; d < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); d++)
        light += HCFoliageLight(GetAdditionalLight(d, input.positionWS), n, 1.0h) * ao;
#endif
    LIGHT_LOOP_BEGIN(count)
        light += HCFoliageLight(GetAdditionalLight(lightIndex, input.positionWS), n, 1.0h) * ao;
    LIGHT_LOOP_END
#endif

    half3 color = MixFog(albedo * light, InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogKeep.x));
    color = isnan(color.r + color.g + color.b) ? half3(0, 0, 0) : min(color, 4.0h);   // never feed NaN/Inf to bloom
    return half4(color, alpha);
}

half4 FoliageDepthFragment(Varyings input) : SV_Target0
{
    HCTreeClip((half)input.fogKeep.y, input.positionCS.xy);
    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
    return input.positionCS.z;
}

half4 FoliageDepthNormalsFragment(Varyings input) : SV_Target0
{
    HCTreeClip((half)input.fogKeep.y, input.positionCS.xy);
    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
    return half4(NormalizeNormalPerPixel(input.normalWS), 0.0h);
}

float3 _LightDirection;
float3 _LightPosition;

Varyings FoliageShadowVertex(Attributes input)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, o);
    o.positionWS = HCFoliageWind(TransformObjectToWorld(input.positionOS.xyz), input.color);
    float3 n = TransformObjectToWorldNormal(input.normalOS);
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 dir = normalize(_LightPosition - o.positionWS);
#else
    float3 dir = _LightDirection;
#endif
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS, n, dir)));
    o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    o.fogKeep = float2(0, 1);   // the shadow on the street stays whole
    return o;
}

#endif
