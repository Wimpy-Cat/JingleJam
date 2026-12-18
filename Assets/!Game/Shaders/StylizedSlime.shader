Shader "Custom/StylizedSlime"
{
    Properties
    {
        [Header(Realistic Fluid Body)]
        _BaseColor ("Deep Viscous Slime (Deep Body)", Color) = (0.05, 0.38, 0.08, 0.88)
        _CoreColor ("Subsurface Translucent Green", Color) = (0.35, 0.95, 0.18, 1.0)
        _RimColor ("Electric Lime Rim Transmission", Color) = (0.75, 1.0, 0.30, 1.0)
        _EmissionIntensity ("Internal Bioluminescence", Range(0.0, 5.0)) = 1.4
        _Absorption ("Fluid Thickness (Light Absorption)", Range(0.5, 6.0)) = 2.4

        [Header(Realistic Wet Surface and Specular)]
        _GlossColor ("Wet Specular Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _Roughness ("Surface Roughness (0 = Mirror Wet)", Range(0.02, 0.6)) = 0.08
        _IOR ("Fresnel F0 (Liquid Refraction)", Range(0.02, 0.15)) = 0.045
        _RimPower ("Transmission Fresnel Exponent", Range(1.0, 6.0)) = 2.8

        [Header(Viscous Organic Fluid Ripples)]
        [Toggle] _EnableWobble ("Enable Fluid Dynamics", Float) = 1.0
        _WobbleSpeed ("Fluid Ripple Speed", Float) = 3.4
        _WobbleScale ("Ripple Amplitude", Float) = 0.05
        _WobbleFreq ("Ripple Frequency", Float) = 3.6

        [Header(Internal Toxic Micro Bubbles)]
        [Toggle] _EnableBubbles ("Enable Suspended Bubbles", Float) = 1.0
        _BubbleColor ("Bubble Glow Color", Color) = (0.85, 1.0, 0.40, 1.0)
        _BubbleTiling ("Bubble Density", Float) = 7.0
        _BubbleSpeed ("Bubble Rise Speed", Float) = 0.9

        [Header(Particle System Integration)]
        [Toggle] _UseVertexColor ("Use Particle Vertex Color", Float) = 0.0
    }
    SubShader
    {
        Tags 
        { 
            "RenderType"="Transparent" 
            "Queue"="Transparent" 
            "RenderPipeline"="UniversalPipeline" 
        }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : NORMAL;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _CoreColor;
                float4 _RimColor;
                float4 _GlossColor;
                float4 _BubbleColor;
                float _EmissionIntensity;
                float _Absorption;
                float _Roughness;
                float _IOR;
                float _RimPower;
                float _EnableWobble;
                float _WobbleSpeed;
                float _WobbleScale;
                float _WobbleFreq;
                float _EnableBubbles;
                float _BubbleTiling;
                float _BubbleSpeed;
                float _UseVertexColor;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.color = input.color;

                float3 posOS = input.positionOS.xyz;

                // Viscous multi-harmonic fluid waves
                if (_EnableWobble > 0.5)
                {
                    float t = _Time.y * _WobbleSpeed;
                    float wave1 = sin(t + posOS.y * _WobbleFreq + posOS.x * (_WobbleFreq * 0.8));
                    float wave2 = cos(t * 0.73 + posOS.z * (_WobbleFreq * 1.1) + posOS.y * 1.5);
                    float wave3 = sin(t * 1.41 + (posOS.x + posOS.z) * _WobbleFreq) * 0.5;
                    float displacement = (wave1 + wave2 + wave3) * _WobbleScale;
                    posOS += input.normalOS * displacement;
                }

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                output.positionWS = posInputs.positionWS;
                output.positionCS = posInputs.positionCS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;

                return output;
            }

            // GGX Specular Distribution for wet realistic liquid surface
            float DistributionGGX(float3 N, float3 H, float roughness)
            {
                float a = roughness * roughness;
                float a2 = a * a;
                float NdotH = saturate(dot(N, H));
                float NdotH2 = NdotH * NdotH;
                float denom = (NdotH2 * (a2 - 1.0) + 1.0);
                return a2 / max(0.0001, PI * denom * denom);
            }

            // Schlick's Fresnel Approximation
            float3 FresnelSchlick(float cosTheta, float3 F0)
            {
                return F0 + (1.0 - F0) * pow(1.0 - cosTheta, 5.0);
            }

            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetCameraPositionWS() - input.positionWS);

                // Main directional light
                Light mainLight = GetMainLight();
                float3 L = length(mainLight.direction) > 0.01 ? normalize(mainLight.direction) : normalize(float3(0.35, 0.85, -0.4));
                float3 lightCol = dot(mainLight.color, float3(1, 1, 1)) > 0.01 ? mainLight.color : float3(1, 1, 1);

                float NdotV = saturate(dot(N, V));
                float NdotL = saturate(dot(N, L));
                float3 H = normalize(L + V);

                // 1. Physical Fresnel (Clearcoat liquid reflection F0 ~ 0.045)
                float3 F0 = float3(_IOR, _IOR, _IOR);
                float3 F = FresnelSchlick(NdotV, F0);

                // 2. Translucent Edge Transmission (Bioluminescent backlight)
                float transmission = pow(1.0 - NdotV, _RimPower);
                float3 rimGlow = _RimColor.rgb * transmission * (_EmissionIntensity * 1.2);

                // 3. Volumetric Beer-Lambert Absorption (Deep thick body vs glowing thin shell)
                float depthFactor = pow(NdotV, _Absorption);
                float3 fluidBody = lerp(_CoreColor.rgb, _BaseColor.rgb, depthFactor);

                // Subsurface light scattering through fluid
                float backLight = saturate(dot(-L, V) * 0.5 + 0.5);
                float3 sss = _CoreColor.rgb * pow(backLight, 2.0) * lightCol * 0.45;

                // Bioluminescence inside
                float3 internalGlow = _CoreColor.rgb * (_EmissionIntensity * 0.35);

                // 4. Realistic GGX Wet Specular Highlight (modulated by NdotL so specular doesn't bleed into shadow)
                float D = DistributionGGX(N, H, _Roughness);
                float specFactor = min(6.0, D * 0.20) * NdotL;
                float3 specular = _GlossColor.rgb * specFactor * lightCol * (F + 0.15);

                // 5. Suspended Toxic Micro-Bubbles (Seamless 3D volume projection)
                float3 bubbleGlow = float3(0, 0, 0);
                if (_EnableBubbles > 0.5)
                {
                    float3 bPos = input.positionWS * _BubbleTiling + float3(0.0, _Time.y * _BubbleSpeed, 0.0);
                    float3 cellID = floor(bPos);
                    float3 localPos = frac(bPos) - 0.5;

                    float3 p3 = frac(cellID * 0.1031);
                    p3 += dot(p3, p3.yzx + 33.33);
                    float randVal = frac((p3.x + p3.y) * p3.z);

                    float3 bubbleCenter = float3(
                        sin(_Time.y * 1.5 + randVal * 6.28) * 0.12,
                        0.0,
                        cos(_Time.y * 1.5 + randVal * 6.28) * 0.12
                    );

                    float bDist = length(localPos - bubbleCenter);
                    float bubbleMask = smoothstep(0.20, 0.10, bDist) * step(0.55, randVal);
                    bubbleGlow = _BubbleColor.rgb * bubbleMask * 1.5;
                }

                // Composite realistic fluid
                float3 diffuseColor = fluidBody * (0.35 + 0.65 * NdotL * lightCol);
                float3 finalRGB = diffuseColor + sss + internalGlow + rimGlow + specular + bubbleGlow;

                // Realistic liquid translucency (high transmission in center, dense at grazing angle)
                float finalAlpha = saturate(_BaseColor.a + transmission * 0.3 + F.x * 0.5);

                if (_UseVertexColor > 0.5)
                {
                    finalRGB *= input.color.rgb;
                    finalAlpha *= input.color.a;
                }

                return float4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }
}
