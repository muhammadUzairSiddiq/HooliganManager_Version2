Shader "Hidden/NewCity/Crowd Impostor Bake"
{
    // Editor-only: renders one supporter pose into the impostor atlas. Same shading as
    // "Hooligan/Supplied Instanced Supporter" with white clothing; alpha encodes the clothing mask.
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 colour:COLOR0; float2 mask:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float4 colour:TEXCOORD0; float mask:TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = UnityObjectToClipPos(input.positionOS.xyz);
                float fabric = dot(input.colour.rgb, float3(.2126, .7152, .0722));
                float3 albedo = lerp(input.colour.rgb, (.5 + .5 * fabric).xxx, saturate(input.mask.x));
                float shade = .72 + .28 * saturate(dot(input.normalOS, normalize(float3(.4, 1, .3))));
                output.colour = float4(albedo * shade, input.colour.a);
                output.mask = saturate(input.mask.x);
                return output;
            }
            float4 Frag(Varyings input) : SV_Target
            {
                clip(input.colour.a - .25);
                return float4(input.colour.rgb, .5 + .5 * step(.5, input.mask));
            }
            ENDHLSL
        }
    }
}
