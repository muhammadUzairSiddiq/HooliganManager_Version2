// A5 Seafront shoreline (24 Dec, areas-lane). Mobile URP, one unlit transparent pass:
// - vertex: two crossing sine swells, damped towards the shore so the swash edge stays on the sand;
// - fragment: water gradient deep -> shallow, procedural foam bands that roll in to the shore, a soft swash edge.
// No textures, no realtime reflection, no depth texture. Used on subdivided strip tiles whose local +Z points to
// the shore (object-space z -5..5 on the 10 m plane mesh), so the effect does not depend on the area's world offset.
Shader "HooliganCity/SeafrontWaves"
{
    Properties
    {
        _DeepColor ("Deep", Color) = (0.07, 0.27, 0.34, 0.92)
        _ShallowColor ("Shallow", Color) = (0.2, 0.52, 0.55, 0.75)
        _FoamColor ("Foam", Color) = (0.95, 0.97, 0.96, 1)
        _WaveHeight ("Wave height (m)", Range(0, 0.5)) = 0.14
        _WaveLength ("Wave length (m)", Range(1, 30)) = 9
        _WaveSpeed ("Wave speed", Range(0, 3)) = 0.9
        _FoamBands ("Foam bands across the strip", Range(1, 8)) = 3
        _FoamSpeed ("Foam roll-in speed", Range(0, 1)) = 0.12
        _FoamWidth ("Foam band width", Range(0.02, 0.5)) = 0.16
        _ShoreFade ("Swash fade on the sand", Range(0.01, 0.5)) = 0.12
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        LOD 100

        Pass
        {
            Name "SeafrontWaves"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _FoamColor;
                float _WaveHeight;
                float _WaveLength;
                float _WaveSpeed;
                float _FoamBands;
                float _FoamSpeed;
                float _FoamWidth;
                float _ShoreFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 worldXZ : TEXCOORD0;
                float shore : TEXCOORD1;      // 0 = sea side of the strip, 1 = shore edge
                float fog : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i), b = Hash21(i + float2(1, 0)), c = Hash21(i + float2(0, 1)), d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float shore = saturate(input.positionOS.z * 0.1 + 0.5);
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                float k = 6.2831853 / max(_WaveLength, 0.1);
                float t = _Time.y * _WaveSpeed;
                float swell = sin(dot(ws.xz, float2(0.25, 0.97)) * k + t) * 0.65
                            + sin(dot(ws.xz, float2(-0.55, 0.83)) * k * 1.7 + t * 1.3) * 0.35;
                ws.y += swell * _WaveHeight * (1.0 - shore * 0.8);
                o.positionCS = TransformWorldToHClip(ws);
                o.worldXZ = ws.xz;
                o.shore = shore;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float s = i.shore;
                float wobble = ValueNoise(i.worldXZ * 0.35 + _Time.y * 0.05) * 0.35;
                half4 water = lerp(_DeepColor, _ShallowColor, smoothstep(0.0, 0.85, s));

                // foam bands roll in towards the shore and thicken there
                float phase = frac(s * _FoamBands - _Time.y * _FoamSpeed * _FoamBands + wobble);
                float width = _FoamWidth * (0.4 + s);
                float band = smoothstep(0.0, width * 0.5, phase) * (1.0 - smoothstep(width * 0.5, width, phase));
                float breakup = smoothstep(0.35, 0.7, ValueNoise(i.worldXZ * 1.3 - _Time.y * 0.2));
                float foam = saturate(band * breakup * smoothstep(0.15, 0.6, s));

                // swash: a ragged white edge that slides up and down the sand
                float edge = 0.88 + sin(_Time.y * 0.7 + wobble * 6.0) * 0.05;
                float swash = smoothstep(edge - 0.06, edge, s) * (1.0 - smoothstep(edge, edge + _ShoreFade, s));
                foam = max(foam, swash * (0.6 + 0.4 * breakup));

                half3 col = lerp(water.rgb, _FoamColor.rgb, foam);
                half alpha = lerp(water.a, _FoamColor.a, foam);
                alpha *= 1.0 - smoothstep(edge, edge + _ShoreFade, s);     // fades out on the sand
                col = MixFog(col, i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
