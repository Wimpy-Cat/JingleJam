Shader "Custom/PSX_PostProcess"
{
    Properties
    {
        _ResolutionScale ("Resolution Scale", Float) = 3.2
        _ColorDepth ("Color Depth", Float) = 16.0
        _DitherStrength ("Dither Strength", Range(0, 1)) = 0.08

        [Header(Running Noise)]
        _RunningNoiseStrength ("Running Noise Strength", Range(0, 1)) = 0.12
        _RunningNoiseSpeed ("Running Noise FPS", Float) = 24.0
        _RunningNoiseScale ("Running Noise Scale", Float) = 1.0

        [Header(Scanlines)]
        _ScanlineStrength ("Scanline Strength", Range(0, 1)) = 0.05

        [Header(Pixel Lighting)]
        [Toggle] _EnablePixelLighting ("Enable Pixel Lighting", Float) = 1.0
        _LightGridDensity ("World Light Grid (Blocks per Meter, 0 = Screen Only)", Float) = 8.0
        _LightSteps ("Light Quantization Steps (0 = Smooth)", Float) = 12.0
        _AdditionalLightIntensity ("Additional Lights Intensity", Range(0, 4)) = 1.0
        _AdditionalLightMinAlbedo ("Dark Surface Lift", Range(0, 0.5)) = 0.08
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off
        Cull Off
        ZTest Always

        Pass
        {
            Name "PSXPostProcess"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D_X(_BlitTexture);
            SAMPLER(sampler_BlitTexture);

            CBUFFER_START(UnityPerMaterial)
                float _ResolutionScale;
                float _ColorDepth;
                float _DitherStrength;
                float _RunningNoiseStrength;
                float _RunningNoiseSpeed;
                float _RunningNoiseScale;
                float _ScanlineStrength;
                float _EnablePixelLighting;
                float _LightGridDensity;
                float _LightSteps;
                float _AdditionalLightIntensity;
                float _AdditionalLightMinAlbedo;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // 4x4 Bayer Dithering Matrix
            float getDither(float2 pos)
            {
                static const float ditherTable[16] = {
                    0.0, 0.5, 0.125, 0.625,
                    0.75, 0.25, 0.875, 0.375,
                    0.1875, 0.6875, 0.0625, 0.5625,
                    0.9375, 0.4375, 0.8125, 0.3125
                };
                uint x = uint(pos.x) & 3;
                uint y = uint(pos.y) & 3;
                return ditherTable[y * 4 + x];
            }

            // WebGL-safe fast hash
            float hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            half3 EvaluatePixelAdditionalLights(float2 pixelUV)
            {
                float rawDepth = SampleSceneDepth(pixelUV);

                #if UNITY_REVERSED_Z
                    if (rawDepth <= 0.00001)
                    {
                        return half3(0.0, 0.0, 0.0);
                    }
                #else
                    if (rawDepth >= 0.99999)
                    {
                        return half3(0.0, 0.0, 0.0);
                    }
                #endif

                float3 positionWS = ComputeWorldSpacePosition(pixelUV, rawDepth, UNITY_MATRIX_I_VP);

                // Optional 3D world-space voxel snap (Minecraft-like block lighting)
                if (_LightGridDensity > 0.01)
                {
                    positionWS = floor(positionWS * _LightGridDensity) / _LightGridDensity;
                }

                half3 normalWS = normalize((half3)SampleSceneNormals(pixelUV));

                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalizedScreenSpaceUV = pixelUV;

                half3 addLight = half3(0.0, 0.0, 0.0);
                uint pixelLightCount = GetAdditionalLightsCount();

                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, positionWS);
                    half NdotL = saturate(dot(normalWS, (half3)light.direction));
                    addLight += (half3)light.color * ((half)light.distanceAttenuation * NdotL);
                LIGHT_LOOP_END

                if (_LightSteps > 1.0)
                {
                    addLight = floor(addLight * (half)_LightSteps) / (half)_LightSteps;
                }

                return addLight * (half)_AdditionalLightIntensity;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float scale = max(1.0, _ResolutionScale);
                float2 res = _ScreenParams.xy / scale;
                float2 uv = floor(input.uv * res) / res;

                // Sample scene render texture (already contains Albedo + Main/Baked lighting)
                float4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_BlitTexture, uv);

                // 0. Pixelated Additional Lights Pass (WebGL-friendly Forward / Forward+)
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                    if (_EnablePixelLighting > 0.5 && _AdditionalLightIntensity > 0.001)
                    {
                        half3 addLight = EvaluatePixelAdditionalLights(uv);
                        half3 baseLift = max((half3)col.rgb, (half3)_AdditionalLightMinAlbedo);
                        col.rgb += baseLift * addLight;
                    }
                #endif

                float2 screenPos = input.uv * _ScreenParams.xy / scale;

                // 1. Static Bayer Dithering
                if (_DitherStrength > 0.001)
                {
                    float dither = getDither(screenPos);
                    col.rgb += (dither - 0.5) * _DitherStrength;
                }

                // 2. Animated Running Noise (Live CRT film grain)
                if (_RunningNoiseStrength > 0.001)
                {
                    float timeStep = floor(_Time.y * max(1.0, _RunningNoiseSpeed));
                    float2 noiseCoord = floor(screenPos / max(0.5, _RunningNoiseScale)) + float2(timeStep * 17.13, timeStep * 31.41);
                    float rNoise = hash21(noiseCoord);
                    col.rgb += (rNoise - 0.5) * _RunningNoiseStrength;
                }

                // 3. Scanlines (CRT display lines)
                if (_ScanlineStrength > 0.001)
                {
                    float scanline = sin(screenPos.y * 3.14159) * 0.5 + 0.5;
                    col.rgb *= 1.0 - (_ScanlineStrength * (1.0 - scanline));
                }

                // 4. Color posterization
                if (_ColorDepth > 1.0)
                {
                    col.rgb = floor(col.rgb * _ColorDepth) / _ColorDepth;
                }

                return float4(saturate(col.rgb), 1.0);
            }
            ENDHLSL
        }
    }
}
