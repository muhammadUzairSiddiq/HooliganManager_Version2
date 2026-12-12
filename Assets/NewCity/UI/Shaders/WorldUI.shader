// WP12 world UI: one unlit, atlas-based, vertex-coloured shader for every ring, pin, plate, arrow and 3D button.
// SRP-batcher compatible (all per-material values in UnityPerMaterial); colour comes from vertex colour, so many
// markers share one material. UV2: x = pulse phase (0..1), y = pulse weight (0 = steady, 1 = pulses).
Shader "HM/WorldUI"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity (HDR glow)", Float) = 1.25
        _PulseSpeed ("Pulse speed", Float) = 4
        _PulseAmount ("Pulse amount", Range(0, 1)) = 0.55
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 0
        _DepthOffset ("Depth offset", Float) = -1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "WorldUI"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Cull Off
            Offset [_DepthOffset], [_DepthOffset]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _Intensity;
                half _PulseSpeed;
                half _PulseAmount;
                half _ZTest;
                half _ZWrite;
                half _DepthOffset;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert (Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                half wave = 0.5h + 0.5h * sin(_Time.y * _PulseSpeed + i.uv2.x * 6.2831853h);
                o.color = i.color * _Color;
                o.color.a *= 1.0h - _PulseAmount * i.uv2.y * wave;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                c.rgb *= _Intensity;
                return c;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
