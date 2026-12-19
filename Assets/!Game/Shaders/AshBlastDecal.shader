Shader "Custom/AshBlastDecal"
{
    Properties
    {
        _BaseColor ("Core Ash Color", Color) = (0.025, 0.025, 0.028, 0.95)
        _EdgeColor ("Ray Tip Ash Color", Color) = (0.14, 0.13, 0.12, 0.72)
        _CoreRadius ("Core Circle Radius", Range(0.1, 0.6)) = 0.34
        _RayCount ("Cone Ray Count", Float) = 12.0
        _RayLength ("Max Ray Reach", Range(0.4, 0.98)) = 0.92
        _RayBaseWidth ("Ray Cone Base Width", Range(0.05, 0.5)) = 0.28
        _NoiseStrength ("Ash Grain Strength", Range(0.0, 0.5)) = 0.18
        _Seed ("Blast Seed", Float) = 1.0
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _EdgeColor;
                float _CoreRadius;
                float _RayCount;
                float _RayLength;
                float _RayBaseWidth;
                float _NoiseStrength;
                float _Seed;
                float _Opacity;
            CBUFFER_END

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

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

            float EvaluateConeRays(float angle01, float dist, float rayCount, float seedOffset)
            {
                float sector = angle01 * rayCount + seedOffset;
                float id = floor(sector);
                float localAngle = frac(sector) - 0.5;

                float rLen = Hash11(id * 17.31 + _Seed * 3.7);
                float rWidth = Hash11(id * 29.17 + _Seed * 5.3);
                float rJitter = (Hash11(id * 43.91 + _Seed * 1.9) - 0.5) * 0.25;

                float targetReach = lerp(_CoreRadius + 0.15, _RayLength, rLen);
                float radialT = saturate((dist - _CoreRadius * 0.75) / max(0.05, targetReach - _CoreRadius * 0.75));

                // Cone tapers linearly from _RayBaseWidth at circle edge down to 0 at tip
                float halfWidth = _RayBaseWidth * lerp(0.75, 1.25, rWidth) * (1.0 - radialT);
                float angularDist = abs(localAngle - rJitter);

                float angleMask = smoothstep(halfWidth + 0.05, max(0.0, halfWidth - 0.05), angularDist);
                float lengthMask = smoothstep(targetReach, targetReach - 0.14, dist);
                return angleMask * lengthMask;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float2 centered = input.uv * 2.0 - 1.0;
                float dist = length(centered);
                if (dist > 0.99)
                {
                    discard;
                }

                float angle01 = (atan2(centered.y, centered.x) + PI) / (2.0 * PI);
                float grain = ValueNoise(centered * 7.5 + float2(_Seed * 4.1, _Seed * 8.3));

                // 1. Round dark core
                float noisyCoreRadius = _CoreRadius + (grain - 0.5) * (_NoiseStrength * 0.45);
                float coreMask = smoothstep(noisyCoreRadius + 0.06, noisyCoreRadius - 0.04, dist);

                // 2. Primary + secondary cone-shaped starburst rays
                float primaryRays = EvaluateConeRays(angle01, dist, _RayCount, _Seed * 0.73);
                float secondaryRays = EvaluateConeRays(angle01, dist, _RayCount * 1.5, _Seed * 1.91 + 0.5) * 0.75;

                float rayMask = max(primaryRays, secondaryRays);
                rayMask *= smoothstep(0.15, 0.55, grain + 0.35 - _NoiseStrength * 0.4);

                float shapeAlpha = saturate(max(coreMask, rayMask));
                shapeAlpha *= smoothstep(0.99, 0.82, dist);

                if (shapeAlpha < 0.02)
                {
                    discard;
                }

                float colorBlend = saturate((dist - _CoreRadius * 0.7) / max(0.1, _RayLength - _CoreRadius * 0.7));
                float4 finalColor = lerp(_BaseColor, _EdgeColor, colorBlend);
                finalColor.a *= shapeAlpha * _Opacity;

                return finalColor;
            }
            ENDHLSL
        }
    }
}
