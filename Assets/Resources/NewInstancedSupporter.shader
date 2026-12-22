Shader "Hooligan/Supplied Instanced Supporter"
{
    // Crowd people drawn with GPU instancing (CityCrowd).
    // _Atlas = 0 (old libraries): vertex colour is the look, uv0.x is the clothing mask tinted by _BaseColor.
    // _Atlas = 1 (WP6b libraries, 22 Dec): uv0 samples the per-kit texture atlas _MainTex (Remy/Brian/Josh/Megan cells);
    //   vertex colour is only baked AO x tint, so up close the people carry the same textures as the animated units.
    //   Same mesh, same material, same instanced draw call: no extra draw calls.
    Properties
    {
        _BaseColor("Firm clothing",Color)=(.12,.85,.25,1)
        _MainTex("Kit atlas",2D)="white"{}
        _Atlas("Use atlas (0/1)",Float)=0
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
                float4 _MainTex_ST;
                half4 _BaseColor;
                half _Atlas;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 colour:COLOR0; float2 mask:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; half4 colour:TEXCOORD0; float2 uv:TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionCS=TransformObjectToHClip(input.positionOS.xyz);
                half fabric=dot(input.colour.rgb,half3(.2126,.7152,.0722));
                half3 clothing=_BaseColor.rgb*(.5+.5*fabric);
                half maskOn=_Atlas>.5?0:1;   // atlas libraries have no clothing mask in uv0
                half3 albedo=lerp(input.colour.rgb,clothing,saturate(input.mask.x)*maskOn);
                half shade=.72+.28*saturate(dot(input.normalOS,normalize(float3(.4,1,.3))));
                output.colour=half4(albedo*shade,input.colour.a);
                output.uv=input.mask;
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                clip(input.colour.a-.25);
                half3 rgb=input.colour.rgb;
                if(_Atlas>.5) rgb*=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,input.uv).rgb;
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
