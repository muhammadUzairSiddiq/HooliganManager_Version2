// 25 Dec (developer: outline on every character, also seen through buildings). Drawn after the opaque city as extra materials of the body:
//   _Mode 0 "mark": the visible part of the body writes the stencil (no colour), so an outline never covers a body.
//   _Mode 1 "hull": the body grown by a few screen pixels, only where the stencil is empty: a clean rim in the open, a soft
//   team-coloured silhouette where a wall, roof or vehicle is in front.
Shader "HooliganCity/CharacterOutline"
{
    Properties
    {
        _OutlineColor("Rim", Color) = (0.02, 0.03, 0.05, 1)
        _HiddenColor("Silhouette behind walls", Color) = (0.3, 0.9, 0.4, 0.5)
        _Width("Rim width (px at 1080)", Float) = 2.4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        HLSLINCLUDE
        #pragma target 2.0
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _OutlineColor; half4 _HiddenColor; float _Width;
        CBUFFER_END
        struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
        V Hull(A i)
        {
            V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float4 p = TransformObjectToHClip(i.positionOS.xyz);
            float3 n = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(i.normalOS));
            float2 d = n.xy * _ScreenParams.xy; d /= max(length(d), 1e-4);
            p.xy += d * (_Width * _ScreenParams.y / 1080.0) * 2.0 / _ScreenParams.xy * p.w;
            o.positionCS = p; return o;
        }
        half4 Rim(V i) : SV_Target { return _OutlineColor; }
        half4 Hidden(V i) : SV_Target { return _HiddenColor; }
        ENDHLSL

        Pass
        {
            Name "Rim" Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 64 ReadMask 64 WriteMask 64 Comp NotEqual Pass Replace }
            HLSLPROGRAM
            #pragma vertex Hull
            #pragma fragment Rim
            ENDHLSL
        }
        Pass
        {
            Name "Hidden" Tags { "LightMode" = "UniversalForward" }
            Cull Front ZWrite Off ZTest Greater Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 64 ReadMask 64 WriteMask 64 Comp NotEqual Pass Replace }
            HLSLPROGRAM
            #pragma vertex Hull
            #pragma fragment Hidden
            ENDHLSL
        }
    }
}
