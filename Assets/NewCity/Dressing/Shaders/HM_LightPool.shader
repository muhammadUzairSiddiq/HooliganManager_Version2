// Additive radial glow on a flat quad: the warm pool of light under a street lamp at Matchday Dusk.
// Replaces dozens of real point lights (no per-object light limit, cheap on mobile).
Shader "HooliganManager/NewCity/LightPool"
{
    Properties
    {
        _Color("Color", Color) = (1, 0.72, 0.42, 1)
        _Intensity("Intensity", Float) = 0.55
        _Falloff("Falloff", Float) = 2.2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "LightPool"
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _Falloff;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half d = saturate(1.0h - length(input.uv * 2.0h - 1.0h));
                half m = pow(d, _Falloff) * _Intensity;
                half3 c = _Color.rgb * m;
                c *= saturate(input.fog);   // fade the glow into fog like the scene does
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
