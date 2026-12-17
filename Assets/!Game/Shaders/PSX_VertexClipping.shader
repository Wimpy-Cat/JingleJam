Shader "Custom/PSX_VertexClipping"
{
    Properties
    {
        [Header(Base Appearance)]
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 0)

        [Header(PSX Vertex Snapping)]
        [Toggle] _EnableVertexSnapping ("Enable Vertex Snapping", Float) = 1.0
        _SnappingResolution ("Snapping Grid (Resolution)", Float) = 320.0
        _JitterSpeed ("Retro Jitter Speed", Float) = 0.0
        _JitterAmount ("Retro Jitter Amount", Range(0, 0.05)) = 0.0

        [Header(Height Plane Clipping)]
        [Toggle] _EnableHeightClip ("Enable Height Clipping", Float) = 0.0
        _ClipHeight ("Clip World Y Level", Float) = 100.0
        [Toggle] _InvertClip ("Invert Clip (Keep Below)", Float) = 0.0

        [Header(Stylized Lighting)]
        _AmbientColor ("Ambient Color", Color) = (0.2, 0.2, 0.25, 1)
        _ShadowThreshold ("Shadow Sharpness (Cel-Shade)", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 100

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                uint vertexID : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : NORMAL;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 2);
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _EmissionColor;
                float4 _AmbientColor;
                float _EnableVertexSnapping;
                float _SnappingResolution;
                float _JitterSpeed;
                float _JitterAmount;
                float _EnableHeightClip;
                float _ClipHeight;
                float _InvertClip;
                float _ShadowThreshold;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                // 1. World space position & normal
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                OUTPUT_SH(output.normalWS, output.vertexSH);

                // 2. Safe View-Space PSX Snapping (immune to near-plane division bugs)
                float3 posVS = TransformWorldToView(posInputs.positionWS);

                if (_EnableVertexSnapping > 0.5)
                {
                    // Positive distance in front of camera
                    float depth = max(0.2, -posVS.z);
                    float snapGrid = max(10.0, _SnappingResolution);
                    float stepSize = depth / snapGrid;

                    posVS.xy = floor(posVS.xy / stepSize) * stepSize;

                    if (_JitterAmount > 0.0001)
                    {
                        float jitter = sin(_Time.y * _JitterSpeed + (float)input.vertexID * 12.34) * _JitterAmount;
                        posVS.xy += float2(jitter, jitter * 0.75) * stepSize;
                    }
                }

                output.positionCS = TransformWViewToHClip(posVS);
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                // 1. Height Plane Clipping
                if (_EnableHeightClip > 0.5)
                {
                    float diff = input.positionWS.y - _ClipHeight;
                    if (_InvertClip > 0.5) diff = -diff;
                    clip(diff);
                }

                // 2. Texture & Color
                float4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;

                // 3. Stylized Cel-Shaded Lighting
                half3 normalWS = normalize((half3)input.normalWS);

                Light mainLight = GetMainLight();
                float3 lightDir = length(mainLight.direction) > 0.01 ? normalize(mainLight.direction) : normalize(float3(0.4, 0.9, -0.4));
                float3 lightColor = dot(mainLight.color, float3(1, 1, 1)) > 0.01 ? mainLight.color : float3(1, 1, 1);

                float NdotL = saturate(dot(normalWS, (half3)lightDir));

                // Cel-shade step
                float lightIntensity = smoothstep(_ShadowThreshold - 0.05, _ShadowThreshold + 0.05, NdotL);

                // Shadows from URP
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    float shadowAtten = MainLightRealtimeShadow(shadowCoord);
                    lightIntensity *= shadowAtten;
                #endif

                half3 bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, normalWS);
                float3 litColor = texColor.rgb * lightColor * lightIntensity;
                float3 ambient = texColor.rgb * max(_AmbientColor.rgb, bakedGI) * (1.0 - lightIntensity);

                // 4. Realtime Additional Lights (Forward / Forward+)
                half3 additionalLighting = half3(0.0, 0.0, 0.0);
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light addLight = GetAdditionalLight(lightIndex, input.positionWS);
                        half addNdotL = saturate(dot(normalWS, (half3)addLight.direction));
                        half addStep = smoothstep((half)(_ShadowThreshold - 0.05), (half)(_ShadowThreshold + 0.05), addNdotL);
                        additionalLighting += (half3)addLight.color * ((half)addLight.distanceAttenuation * addStep);
                    LIGHT_LOOP_END
                #endif

                return float4(litColor + ambient + texColor.rgb * additionalLighting + _EmissionColor.rgb, texColor.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct AttributesShadow
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct VaryingsShadow
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _EmissionColor;
                float4 _AmbientColor;
                float _EnableVertexSnapping;
                float _SnappingResolution;
                float _JitterSpeed;
                float _JitterAmount;
                float _EnableHeightClip;
                float _ClipHeight;
                float _InvertClip;
                float _ShadowThreshold;
            CBUFFER_END

            VaryingsShadow vertShadow(AttributesShadow input)
            {
                VaryingsShadow output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                output.positionWS = positionWS;

                Light mainLight = GetMainLight();
                float3 lightDir = length(mainLight.direction) > 0.01 ? normalize(mainLight.direction) : float3(0, 1, 0);

                positionWS = ApplyShadowBias(positionWS, normalWS, lightDir);
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(positionWS));

                return output;
            }

            float4 fragShadow(VaryingsShadow input) : SV_Target
            {
                if (_EnableHeightClip > 0.5)
                {
                    float diff = input.positionWS.y - _ClipHeight;
                    if (_InvertClip > 0.5) diff = -diff;
                    clip(diff);
                }
                return 0;
            }
            ENDHLSL
        }
    }
}
