#ifndef HC_SEE_THROUGH_INCLUDED
#define HC_SEE_THROUGH_INCLUDED
// 25 Dec: round window in a building around a person who stands behind it (NewCityOccluderFade). Only the cells that really block a person use the keyword,
// so every other surface keeps its early depth test. _HC_See: xyz = feet, w = window radius in metres (0 = closed).
#if defined(_SEETHROUGH)
float4 _HC_See[12];
float _HC_SeeCount;
void HCSeeThrough(float4 positionCS)
{
    float3 p = ComputeWorldSpacePosition(positionCS.xy / _ScaledScreenParams.xy, positionCS.z, UNITY_MATRIX_I_VP);
    float3 eye = _WorldSpaceCameraPos;
    float keep = 1.0;
    int n = (int)_HC_SeeCount;
    for (int i = 0; i < n; i++)
    {
        float4 u = _HC_See[i];
        float3 d = u.xyz + float3(0, 1.0, 0) - eye;
        float len = length(d);
        float t = dot(p - eye, d) / (len * len);
        if (p.y < u.y + 0.35 || t <= 0.02 || t * len > len - 0.8) continue;       // the ground, and everything beside or behind him, stays
        float r = length((p - eye) / t - d);
        keep = min(keep, saturate((r - u.w * 0.8) / max(u.w * 0.2, 0.01)));     // clean middle, soft dotted rim
    }
    static const float bayer[16] = { 0.03, 0.53, 0.16, 0.66, 0.78, 0.28, 0.91, 0.41, 0.22, 0.72, 0.09, 0.59, 0.97, 0.47, 0.84, 0.34 };
    uint2 c = (uint2)positionCS.xy & 3;
    clip(keep - bayer[c.y * 4 + c.x]);
}
#else
void HCSeeThrough(float4 positionCS) { }
#endif
#endif
