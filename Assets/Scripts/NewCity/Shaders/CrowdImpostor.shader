Shader "Hooligan/NewCity Crowd Impostor"
{
    // Camera-facing billboard for distant city crowd people (CityCrowd). The atlas is baked by the
    // new-city dressing from the supporter pose library: rows = pose variants, columns = frame x view
    // direction. RGB = shaded albedo with white clothing; A = 0 empty, 0.5 skin/hair, 1 clothing
    // (so the kit colour tints clothing only, like "Hooligan/Supplied Instanced Supporter").
    Properties
    {
        _MainTex("Impostor atlas", 2D) = "white" {}
        _BaseColor("Kit colour", Color) = (.8,.07,.08,1)
        _Grid("Columns, rows, directions, frames", Vector) = (32,10,8,4)
        _Size("Half width, half height, pivot height", Vector) = (.5,1,.9,0)
        _Cell("Variant, frame", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; half4 _BaseColor; float4 _Grid; float4 _Size;
            CBUFFER_END
            // per-instance cell: one instanced draw per kit carries every variant/frame (batch budget)
            UNITY_INSTANCING_BUFFER_START(Props) UNITY_DEFINE_INSTANCED_PROP(float4, _Cell) UNITY_INSTANCING_BUFFER_END(Props)
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float4x4 m = GetObjectToWorldMatrix();
                float3 right = normalize(float3(m._m00, m._m10, m._m20));
                float3 forward = normalize(float3(m._m02, m._m12, m._m22));
                float scale = length(float3(m._m01, m._m11, m._m21));
                float3 centre = mul(m, float4(0, _Size.z, 0, 1)).xyz;
                float3 camRight = UNITY_MATRIX_V[0].xyz, camUp = UNITY_MATRIX_V[1].xyz, toCamera = UNITY_MATRIX_V[2].xyz;
                float3 world = centre + (camRight * input.positionOS.x * _Size.x + camUp * input.positionOS.y * _Size.y) * 2.0 * scale;
                output.positionCS = TransformWorldToHClip(world);
                float angle = atan2(dot(toCamera, right), dot(toCamera, forward));
                float dirs = _Grid.z;
                float d = fmod(round(angle / (6.2831853 / dirs)) + dirs, dirs);
                float4 c4 = UNITY_ACCESS_INSTANCED_PROP(Props, _Cell);
                float2 cell = float2(c4.y * dirs + d, c4.x);
                output.uv = (cell + input.uv) / _Grid.xy;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                clip(t.a - .25);
                half mask = saturate(t.a * 2 - 1);
                return half4(lerp(t.rgb, t.rgb * _BaseColor.rgb, mask), 1);
            }
            ENDHLSL
        }
    }
}
