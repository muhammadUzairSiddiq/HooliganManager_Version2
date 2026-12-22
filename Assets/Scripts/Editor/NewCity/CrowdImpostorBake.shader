Shader "Hidden/NewCity/Crowd Impostor Bake"
{
    // Editor-only: renders one supporter pose into the impostor atlas. Same shading as
    // "Hooligan/Supplied Instanced Supporter" with white clothing; alpha encodes the clothing mask.
    // _Atlas = 1 (22 Dec, WP6b libraries): uv0 samples the kit atlas _MainTex instead of vertex colour only; no clothing mask
    // (alpha 0.5 = fixed colours), so the impostor shows the same textures as the near mesh.
    Properties { _MainTex("Kit atlas",2D)="white"{} _Atlas("Use atlas",Float)=0 }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Atlas;
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 colour:COLOR0; float2 mask:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float4 colour:TEXCOORD0; float mask:TEXCOORD1; float2 uv:TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = UnityObjectToClipPos(input.positionOS.xyz);
                float fabric = dot(input.colour.rgb, float3(.2126, .7152, .0722));
                float maskOn = _Atlas > .5 ? 0 : 1;
                float3 albedo = lerp(input.colour.rgb, (.5 + .5 * fabric).xxx, saturate(input.mask.x) * maskOn);
                float shade = .72 + .28 * saturate(dot(input.normalOS, normalize(float3(.4, 1, .3))));
                output.colour = float4(albedo * shade, input.colour.a);
                output.mask = saturate(input.mask.x) * maskOn;
                output.uv = input.mask;
                return output;
            }
            float4 Frag(Varyings input) : SV_Target
            {
                clip(input.colour.a - .25);
                float3 rgb = input.colour.rgb;
                if (_Atlas > .5) rgb *= tex2D(_MainTex, input.uv).rgb;
                return float4(rgb, .5 + .5 * step(.5, input.mask));
            }
            ENDHLSL
        }
    }
}
