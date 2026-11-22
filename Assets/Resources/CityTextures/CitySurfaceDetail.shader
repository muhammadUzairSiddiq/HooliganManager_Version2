Shader "Hooligan/City Surface Detail"
{
    Properties
    {
        _BaseMap("Authored city palette", 2D) = "white" {}
        _BaseColor("Authored tint", Color) = (1, 1, 1, 1)
        _AsphaltMap("Asphalt grain", 2D) = "gray" {}
        _PavingMap("Stone paving", 2D) = "gray" {}
        _GrassMap("Mown grass", 2D) = "gray" {}
        _SurfaceType("Surface type", Float) = 0
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _Cutoff("Cutoff", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "CityGround"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex SurfaceVertex
            #pragma fragment SurfaceFragment
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_AsphaltMap); SAMPLER(sampler_AsphaltMap);
            TEXTURE2D(_PavingMap); SAMPLER(sampler_PavingMap);
            TEXTURE2D(_GrassMap); SAMPLER(sampler_GrassMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _SurfaceType;
                half _Cutoff;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 lightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 3);
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings SurfaceVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                OUTPUT_LIGHTMAP_UV(input.lightmapUV, unity_LightmapST, output.lightmapUV);
                OUTPUT_SH(output.normalWS, output.vertexSH);
                return output;
            }

            half3 GroundColor(float2 world, half3 palette)
            {
                // World projection keeps the grain on the same scale across differently sized city meshes.
                UNITY_BRANCH
                if (_SurfaceType < .5h)
                {
                    half3 grain = SAMPLE_TEXTURE2D(_AsphaltMap, sampler_AsphaltMap, world * .31).rgb;
                    half inputLuminance = Luminance(palette);
                    half road = 1 - smoothstep(.17h, .53h, inputLuminance);
                    return lerp(palette, palette * (.59h + grain * 6.1h), road * .83h);
                }

                // Park meshes include grass verges, terracotta trails and neutral curbs in one atlas.
                half grassWeight = _SurfaceType > 1.5h ? 1 :
                    smoothstep(.018h, .10h, palette.g - palette.r) *
                    smoothstep(.035h, .18h, palette.g - palette.b);
                half3 grass = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, world * .23).rgb *
                    half3(1.08h, 1.19h, .93h);
                if (_SurfaceType > 1.5h) return grass;
                half3 paving = SAMPLE_TEXTURE2D(_PavingMap, sampler_PavingMap, world * .36).rgb;
                half warm = smoothstep(.042h, .25h, palette.r - palette.b);
                half3 stone = lerp(paving * half3(.68h, .72h, .74h), paving * half3(.87h, .77h, .65h), warm);
                return lerp(stone, grass, grassWeight);
            }

            half4 SurfaceFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 normal = NormalizeNormalPerPixel(input.normalWS);
                half3 palette = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half3 color;
                UNITY_BRANCH
                if (_SurfaceType > 2.5h)
                {
                    // Keep windows and signs from the original atlas. Only warm wall faces
                    // get the fine courses and material grain of brick or masonry.
                    float2 wallUV = abs(normal.x) > abs(normal.z) ? input.positionWS.zy : input.positionWS.xy;
                    float2 courses = wallUV * float2(1.5, 3.1);
                    courses.x += 0.5 * fmod(abs(floor(courses.y)), 2);
                    float2 brick = frac(courses);
                    float2 seam = min(brick, 1 - brick);
                    float soften = min(0.35, max(fwidth(courses.x), fwidth(courses.y)));
                    half mortar = 1 - smoothstep(.025, .055 + soften, min(seam.x, seam.y));
                    mortar *= 1 - smoothstep(.075, .26, soften);
                    half warm = smoothstep(.022h, .13h, palette.r - palette.b) *
                        (1 - smoothstep(.09h, .65h, abs(normal.y)));
                    half grain = Luminance(SAMPLE_TEXTURE2D(_AsphaltMap, sampler_AsphaltMap, wallUV * .43).rgb);
                    color = palette * lerp(1, (.90h + grain * 1.95h) * (1 - mortar * .25h), warm);
                }
                else
                {
                    color = GroundColor(input.positionWS.xz, palette);
                }
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    float4 shadow = float4(screenUV, 0, 1);
                #else
                    float4 shadow = TransformWorldToShadowCoord(input.positionWS);
                #endif
                half4 shadowMask = SAMPLE_SHADOWMASK(input.lightmapUV);
                Light sun = GetMainLight(shadow, input.positionWS, shadowMask);
                half3 ambient = SAMPLE_GI(input.lightmapUV, input.vertexSH, normal);
                MixRealtimeAndBakedGI(sun, normal, ambient);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
                    ambient *= ao.indirectAmbientOcclusion;
                #endif
                half3 sunlight = sun.color * (saturate(dot(normal, sun.direction)) * sun.shadowAttenuation * sun.distanceAttenuation);
                half3 lit = color * (max(ambient, half3(.19h,.21h,.23h)) + sunlight * .82h);
                if (_SurfaceType > 2.5h)
                {
                    half glazing = smoothstep(.06h, .26h, palette.b - palette.r) * (1 - abs(normal.y));
                    half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    half highlight = pow(saturate(dot(normal, SafeNormalize(view + sun.direction))), 24);
                    lit += sunlight * glazing * highlight * .17h;
                }
                return half4(lit, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
