Shader "Hooligan/Supplied Instanced Supporter"
{
    Properties { _BaseColor("Firm clothing",Color)=(.12,.85,.25,1) }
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
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 colour:COLOR0; float2 mask:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; half4 colour:TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionCS=TransformObjectToHClip(input.positionOS.xyz);
                half fabric=dot(input.colour.rgb,half3(.2126,.7152,.0722));
                half3 clothing=_BaseColor.rgb*(.5+.5*fabric);
                half3 albedo=lerp(input.colour.rgb,clothing,saturate(input.mask.x));
                half shade=.72+.28*saturate(dot(input.normalOS,normalize(float3(.4,1,.3))));
                output.colour=half4(albedo*shade,input.colour.a);
                return output;
            }
            half4 Frag(Varyings input):SV_Target { clip(input.colour.a-.25); return half4(input.colour.rgb,1); }
            ENDHLSL
        }
    }
}
