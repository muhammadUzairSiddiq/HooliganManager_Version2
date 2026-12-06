Shader "Hooligan/Faction Character"
{
    Properties
    {
        [MainTexture] _BaseMap("Character texture", 2D) = "white" {}
        [MainColor] _BaseColor("Firm colour", Color) = (1,1,1,1)
        _FactionMask("Clothing mask (R upper kit, G lower kit)", 2D) = "black" {}
        _LowerColor("Lower kit colour", Color) = (0.12,0.14,0.22,1)
        _LowerKit("Lower kit amount", Range(0,1)) = 0
        _Cutoff("Cutout", Range(0,1)) = 0.4
        _AlphaClip("Alpha clip", Float) = 0
        _Cull("Cull", Float) = 2
        _OutlineWidth("Outline width (pixels at 1080p)", Range(0,4)) = 1.6
        _OutlineColor("Outline colour", Color) = (0.05,0.06,0.08,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "FactionForward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_FactionMask); SAMPLER(sampler_FactionMask);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Cutoff;
                half _AlphaClip;
                half4 _LowerColor;
                half _LowerKit;
                half _OutlineWidth;
                half4 _OutlineColor;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; half fog:TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input); UNITY_TRANSFER_INSTANCE_ID(input, output); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS; output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 source = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                #if defined(_ALPHATEST_ON)
                    clip(source.a - _Cutoff);
                #endif
                half2 kit = SAMPLE_TEXTURE2D(_FactionMask, sampler_FactionMask, input.uv).rg;
                half mask = kit.r;
                // Shorts/trousers (G) get a dark kit so legs read against pale grass and pavement at RTS zoom.
                half lower = saturate(kit.g - kit.r) * _LowerKit;
                // White leaves a civilian's authored clothing untouched. A firm colour
                // replaces clothing hue while keeping its folds and texture detail.
                half tint = saturate(dot(abs(_BaseColor.rgb - half3(1,1,1)), half3(1,1,1)) * 2);
                half fabric = dot(source.rgb, half3(.2126,.7152,.0722));
                half3 albedo = lerp(source.rgb, _BaseColor.rgb * (.46 + .54 * fabric), mask * tint);
                albedo = lerp(albedo, _LowerColor.rgb * (.55 + .45 * fabric), lower);
                half3 normal = normalize(input.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 illumination = max(SampleSH(normal), .18) + light.color * saturate(dot(normal, light.direction)) * light.shadowAttenuation;
                return half4(MixFog(albedo * illumination, input.fog), source.a);
            }
            ENDHLSL
        }
        // Silhouette outline (owner report 05 Dec 2026: legs read as missing/see-through at RTS zoom).
        // Pale shins vanish on pale pavement and dark trousers on asphalt; a constant-pixel-width
        // dark edge keeps every limb readable on any ground. Back faces extruded in clip space.
        Pass
        {
            Name "FactionOutline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Cutoff;
                half _AlphaClip;
                half4 _LowerColor;
                half _LowerKit;
                half _OutlineWidth;
                half4 _OutlineColor;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; half fog:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings OutlineVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float4 positionCS = TransformWorldToHClip(positionWS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float2 normalCS = mul((float3x3)UNITY_MATRIX_VP, normalWS).xy;
                float len = length(normalCS);
                if (len > 1e-4)
                {
                    // Width in pixels, scaled from a 1080p reference so phones and editors match.
                    float2 pixel = normalCS / len * (_OutlineWidth * _ScreenParams.y / 1080.0) * 2.0 / _ScreenParams.xy;
                    positionCS.xy += pixel * positionCS.w;
                }
                output.positionCS = positionCS;
                output.fog = ComputeFogFactor(positionCS.z);
                return output;
            }
            half4 OutlineFrag(Varyings input):SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, input.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Simple Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Simple Lit/DepthOnly"
    }
}
