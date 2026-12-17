Shader "Custom/PSX_SnowSurface"
{
    Properties
    {
        [Header(Base Surface)]
        _BaseMap ("Base Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (0.7, 0.75, 0.8, 1)

        [Header(Snow Coverage and Noise)]
        _SnowColor ("Snow Highlight Color", Color) = (0.95, 0.98, 1.0, 1)
        _SnowDeepColor ("Snow Shadow Tint", Color) = (0.65, 0.78, 0.92, 1)
        _SnowCoverage ("Snow Coverage (Top)", Range(0, 1)) = 0.75
        _SnowSlopeSharpness ("Slope Sharpness", Range(0.01, 1)) = 0.2
        _NoiseScale ("Snow Noise Scale", Float) = 1.5
        _NoiseStrength ("Snow Noise Strength", Range(0, 1)) = 0.35

        [Header(Sparkles)]
        [HDR] _SparkleColor ("Sparkle Color (HDR)", Color) = (2.5, 2.8, 3.2, 1)
        _SparkleScale ("Sparkle Grid Scale", Float) = 18.0
        _SparkleThreshold ("Sparkle Threshold", Range(0.8, 0.999)) = 0.965
        _SparkleSharpness ("Sparkle Sharpness", Range(8, 128)) = 48.0

        [Header(Surface Snowflakes)]
        _FlakeColor ("Flake Color", Color) = (1, 1, 1, 1)
        _FlakeScale ("Flake Scale", Float) = 4.0
        _FlakeDensity ("Flake Density", Range(0.1, 0.5)) = 0.28
        _FlakeSpeed ("Flake Drift Speed", Float) = 0.35
        _FlakeIntensity ("Flake Intensity", Range(0, 1)) = 0.45

        [Header(PSX Vertex Snapping)]
        [Toggle] _EnableVertexSnapping ("Enable Vertex Snapping", Float) = 1.0
        _SnappingResolution ("Snapping Grid (Resolution)", Float) = 320.0

        [Header(Stylized Lighting)]
        _AmbientColor ("Ambient Color", Color) = (0.25, 0.3, 0.4, 1)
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 3);
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _SnowColor;
                float4 _SnowDeepColor;
                float _SnowCoverage;
                float _SnowSlopeSharpness;
                float _NoiseScale;
                float _NoiseStrength;
                float4 _SparkleColor;
                float _SparkleScale;
                float _SparkleThreshold;
                float _SparkleSharpness;
                float4 _FlakeColor;
                float _FlakeScale;
                float _FlakeDensity;
                float _FlakeSpeed;
                float _FlakeIntensity;
                float _EnableVertexSnapping;
                float _SnappingResolution;
                float4 _AmbientColor;
                float _ShadowThreshold;
            CBUFFER_END

            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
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

            float FlakeLayer(float2 uv, float scale, float density, float speed)
            {
                float2 p = uv * scale + float2(_Time.y * speed, _Time.y * speed * 0.65);
                float2 cell = floor(p);
                float2 local = frac(p) - 0.5;
                float rnd = Hash13(float3(cell, 1.0));
                float2 offset = (Hash33(float3(cell, 7.0)).xy - 0.5) * 0.45;
                float dist = length(local - offset);
                float visible = step(1.0 - density, rnd);
                return smoothstep(0.22, 0.06, dist) * visible;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                OUTPUT_SH(output.normalWS, output.vertexSH);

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

                half3 normalWS = normalize((half3)input.normalWS);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));

                // 1. Base surface + procedural 2-octave snow noise
                float4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                float n1 = ValueNoise3D(input.positionWS * _NoiseScale);
                float n2 = ValueNoise3D(input.positionWS * (_NoiseScale * 2.35));
                float snowNoise = n1 * 0.65 + n2 * 0.35;

                // 2. Top-facing snow mask
                float coverageThreshold = 1.0 - _SnowCoverage;
                float slopeValue = normalWS.y + (snowNoise - 0.5) * _NoiseStrength;
                float snowMask = smoothstep(coverageThreshold - _SnowSlopeSharpness, coverageThreshold + _SnowSlopeSharpness, slopeValue);

                float3 snowAlbedo = lerp(_SnowDeepColor.rgb, _SnowColor.rgb, snowNoise);
                float3 albedo = lerp(baseSample.rgb, snowAlbedo, snowMask);

                // 3. Surface snowflakes (world XZ projection)
                float flakeA = FlakeLayer(input.positionWS.xz, _FlakeScale, _FlakeDensity, _FlakeSpeed);
                float flakeB = FlakeLayer(input.positionWS.xz + 13.7, _FlakeScale * 1.7, _FlakeDensity * 0.8, -_FlakeSpeed * 0.5);
                float flakes = saturate(flakeA + flakeB * 0.7) * snowMask * _FlakeIntensity;
                albedo = lerp(albedo, _FlakeColor.rgb, flakes);

                // 4. Stylized Cel-Shaded Lighting
                Light mainLight = GetMainLight();
                float3 lightDir = length(mainLight.direction) > 0.01 ? normalize(mainLight.direction) : normalize(float3(0.4, 0.9, -0.4));
                float3 lightColor = dot(mainLight.color, float3(1, 1, 1)) > 0.01 ? mainLight.color : float3(1, 1, 1);

                float NdotL = saturate(dot(normalWS, (half3)lightDir));
                float lightIntensity = smoothstep(_ShadowThreshold - 0.05, _ShadowThreshold + 0.05, NdotL);

                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    float shadowAtten = MainLightRealtimeShadow(shadowCoord);
                    lightIntensity *= shadowAtten;
                #endif

                half3 bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, normalWS);
                float3 litColor = albedo * lightColor * lightIntensity;
                float3 ambient = albedo * max(_AmbientColor.rgb, bakedGI) * (1.0 - lightIntensity);

                // 5. Additional Lights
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

                // 6. Micro-facet Snow Sparkles (glints)
                float3 sparkleCell = floor(input.positionWS * _SparkleScale);
                float3 sparkleRand = Hash33(sparkleCell) * 2.0 - 1.0;
                float3 sparkleNormal = normalize(normalWS + sparkleRand * 0.85);
                float3 halfVec = normalize(lightDir + viewDirWS);
                float sparkleSpec = pow(saturate(dot(sparkleNormal, halfVec)), _SparkleSharpness);
                float sparkleMask = step(_SparkleThreshold, sparkleSpec) * snowMask * saturate(lightIntensity + 0.2);
                float3 sparkles = _SparkleColor.rgb * sparkleMask;

                return float4(litColor + ambient + albedo * additionalLighting + sparkles, 1.0);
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
            };

            VaryingsShadow vertShadow(AttributesShadow input)
            {
                VaryingsShadow output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                Light mainLight = GetMainLight();
                float3 lightDir = length(mainLight.direction) > 0.01 ? normalize(mainLight.direction) : float3(0, 1, 0);

                positionWS = ApplyShadowBias(positionWS, normalWS, lightDir);
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(positionWS));
                return output;
            }

            float4 fragShadow(VaryingsShadow input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
