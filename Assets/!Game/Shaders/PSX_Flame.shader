Shader "Custom/PSX_Flame"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color (Hot)", Color) = (3.5, 2.8, 0.9, 1)
        [HDR] _MidColor ("Mid Color (Orange)", Color) = (2.8, 0.85, 0.1, 1)
        [HDR] _TipColor ("Tip Color (Red)", Color) = (1.4, 0.12, 0.02, 1)

        [Header(Noise and Dissolve)]
        _NoiseScale ("Noise Scale", Float) = 3.2
        _ScrollSpeed ("Scroll Speed", Float) = 4.5
        _DissolveThreshold ("Edge Cutout", Range(0, 0.9)) = 0.35
        _CorePower ("Core Gradient Power", Range(0.5, 4)) = 1.6

        [Header(Vertex Flicker and PSX)]
        _WobbleAmplitude ("Flicker Amplitude", Range(0, 0.35)) = 0.12
        _WobbleSpeed ("Flicker Speed", Float) = 14.0
        [Toggle] _EnableVertexSnapping ("Enable Vertex Snapping", Float) = 1.0
        _SnappingResolution ("Snapping Grid", Float) = 320.0
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
        Cull Off

        Pass
        {
            Name "FlameUnlit"
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                float3 positionOS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _MidColor;
                float4 _TipColor;
                float _NoiseScale;
                float _ScrollSpeed;
                float _DissolveThreshold;
                float _CorePower;
                float _WobbleAmplitude;
                float _WobbleSpeed;
                float _EnableVertexSnapping;
                float _SnappingResolution;
            CBUFFER_END

            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash13(i + float3(0, 0, 0));
                float n100 = Hash13(i + float3(1, 0, 0));
                float n010 = Hash13(i + float3(0, 1, 0));
                float n110 = Hash13(i + float3(1, 1, 0));
                float n001 = Hash13(i + float3(0, 0, 1));
                float n101 = Hash13(i + float3(1, 0, 1));
                float n011 = Hash13(i + float3(0, 1, 1));
                float n111 = Hash13(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);

                return lerp(nxy0, nxy1, f.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 posOS = input.positionOS.xyz;
                float flicker = sin(_Time.y * _WobbleSpeed + posOS.z * 6.0 + posOS.y * 4.0);
                posOS += input.normalOS * (flicker * _WobbleAmplitude * saturate(input.uv.y));

                output.positionOS = posOS;
                output.uv = input.uv;

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                float3 posVS = TransformWorldToView(posInputs.positionWS);
                if (_EnableVertexSnapping > 0.5)
                {
                    float depth = max(0.2, -posVS.z);
                    float snapGrid = max(10.0, _SnappingResolution);
                    float stepSize = depth / snapGrid;
                    posVS.xy = floor(posVS.xy / stepSize) * stepSize;
                }

                output.positionCS = TransformWViewToHClip(posVS);
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 noiseCoord = input.positionOS * _NoiseScale - float3(0.0, _Time.y * _ScrollSpeed * 0.4, _Time.y * _ScrollSpeed);
                float n1 = ValueNoise3D(noiseCoord);
                float n2 = ValueNoise3D(noiseCoord * 2.1 + 7.3);
                float noise = n1 * 0.65 + n2 * 0.35;

                float tipMask = saturate(input.uv.y);
                float cutout = noise - tipMask * 0.45;
                clip(cutout - _DissolveThreshold);

                float heat = saturate(pow(1.0 - tipMask, _CorePower) * 0.65 + noise * 0.55);
                float3 color = lerp(_TipColor.rgb, _MidColor.rgb, smoothstep(0.15, 0.55, heat));
                color = lerp(color, _CoreColor.rgb, smoothstep(0.55, 0.92, heat));

                return float4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
