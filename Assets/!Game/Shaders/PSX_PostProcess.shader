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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"            
            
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

            float4 frag(Varyings input) : SV_Target 
            {
                float scale = max(1.0, _ResolutionScale);
                float2 res = _ScreenParams.xy / scale;
                float2 uv = floor(input.uv * res) / res;

                // Sample scene render texture
                float4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_BlitTexture, uv);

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
