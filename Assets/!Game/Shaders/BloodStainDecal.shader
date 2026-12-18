Shader "Custom/BloodStainDecal"
{
    Properties
    {
        _BaseColor ("Fresh Blood Color", Color) = (0.48, 0.02, 0.03, 0.96)
        _EdgeColor ("Dried Edge Color", Color) = (0.18, 0.008, 0.012, 1.0)
        _GlossColor ("Wet Specular Tint", Color) = (1.0, 0.95, 0.95, 1.0)
        _Roughness ("Surface Roughness", Range(0.03, 0.6)) = 0.09
        _Seed ("Splat Seed", Float) = 1.0
        _Opacity ("Opacity", Range(0.0, 1.0)) = 1.0
    }
    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _EdgeColor;
                float4 _GlossColor;
                float _Roughness;
                float _Seed;
                float _Opacity;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float DistributionGGX(float3 N, float3 H, float roughness)
            {
                float a = roughness * roughness;
                float a2 = a * a;
                float NdotH = saturate(dot(N, H));
                float denom = NdotH * NdotH * (a2 - 1.0) + 1.0;
                return a2 / max(0.0001, PI * denom * denom);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionWS = posInputs.positionWS;
                output.positionCS = posInputs.positionCS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float2 centered = input.uv * 2.0 - 1.0;
                float dist = length(centered);
                float angle = atan2(centered.y, centered.x);

                float lobe = sin(angle * 3.0 + _Seed * 1.7) * 0.14
                           + cos(angle * 5.0 - _Seed * 2.3) * 0.09;
                float n = ValueNoise(centered * 3.2 + float2(_Seed * 7.1, _Seed * 3.9));
                float threshold = 0.62 + lobe + (n - 0.5) * 0.38;

                float mask = smoothstep(threshold, threshold - 0.07, dist);
                if (mask <= 0.005)
                {
                    discard;
                }

                float edgeFactor = smoothstep(threshold - 0.22, threshold - 0.02, dist);
                float3 color = lerp(_BaseColor.rgb, _EdgeColor.rgb, edgeFactor);

                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetCameraPositionWS() - input.positionWS);
                Light mainLight = GetMainLight();
                float3 L = length(mainLight.direction) > 0.01
                    ? normalize(mainLight.direction)
                    : normalize(float3(0.35, 0.85, -0.4));
                float3 H = normalize(L + V);
                float NdotL = saturate(dot(N, L));

                float D = DistributionGGX(N, H, _Roughness);
                float spec = min(4.0, D * 0.14) * NdotL * (1.0 - edgeFactor * 0.6);

                float3 finalRgb = color * (0.45 + 0.55 * NdotL) + _GlossColor.rgb * spec;
                float finalAlpha = mask * _BaseColor.a * _Opacity;
                return float4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
