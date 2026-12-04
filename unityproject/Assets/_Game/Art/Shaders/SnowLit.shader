Shader "Christmas/SnowLit"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _Triplanar ("Triplanar (0/1)", Float) = 0
        _TileSize ("Tile Size (m)", Float) = 2
        _SnowColor ("Snow Color", Color) = (0.95, 0.97, 1, 1)
        _SnowAmount ("Snow Amount", Range(0, 1)) = 0.45
        _SnowSharpness ("Snow Sharpness", Range(1, 30)) = 10
        _SnowNoiseScale ("Snow Noise Scale", Float) = 0.7
        _Sparkle ("Sparkle", Range(0, 6)) = 2
        _ShadeColor ("Shade Tint", Color) = (0.62, 0.68, 0.95, 1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.25
        _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        _EmissionMap ("Emission Map", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _SnowColor;
            float _SnowAmount;
            float _SnowSharpness;
            float _SnowNoiseScale;
            float _Sparkle;
            float4 _ShadeColor;
            float _Triplanar;
            float _TileSize;
            float _BumpScale;
            float _Smoothness;
            float4 _EmissionColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y),
                    f.z);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normals = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = normals.normalWS;
                output.tangentWS = float4(normals.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half3 Shade(half3 albedo, float3 normal, float3 viewDir, Light light, float wrap, float specular)
            {
                float ndl = dot(normal, light.direction);
                float diffuse = smoothstep(-wrap, 0.45, ndl) * light.distanceAttenuation * light.shadowAttenuation;
                float3 halfDir = normalize(light.direction + viewDir);
                float spec = pow(saturate(dot(normal, halfDir)), exp2(10.0 * _Smoothness + 1.0)) * specular * diffuse;
                return albedo * light.color * diffuse + light.color * spec;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 geometric = normalize(input.normalWS);
                half3 baseColor;
                float3 normal;
                if (_Triplanar > 0.5)
                {
                    float3 weights = pow(abs(geometric), 4.0);
                    weights /= max(weights.x + weights.y + weights.z, 0.0001);
                    float3 axisSign = sign(geometric);
                    float3 p = input.positionWS / max(_TileSize, 0.01);
                    float2 uvX = p.zy;
                    float2 uvY = p.xz;
                    float2 uvZ = p.xy;
                    uvX.x *= axisSign.x;
                    uvY.x *= axisSign.y;
                    uvZ.x *= -axisSign.z;
                    half3 x = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX).rgb;
                    half3 y = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY).rgb;
                    half3 z = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ).rgb;
                    baseColor = (x * weights.x + y * weights.y + z * weights.z) * _BaseColor.rgb;
                    half3 nX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvX), _BumpScale);
                    half3 nY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvY), _BumpScale);
                    half3 nZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvZ), _BumpScale);
                    nX.x *= axisSign.x;
                    nY.x *= axisSign.y;
                    nZ.x *= -axisSign.z;
                    nX = half3(nX.xy + geometric.zy, abs(nX.z) * geometric.x);
                    nY = half3(nY.xy + geometric.xz, abs(nY.z) * geometric.y);
                    nZ = half3(nZ.xy + geometric.xy, abs(nZ.z) * geometric.z);
                    normal = normalize(nX.zyx * weights.x + nY.xzy * weights.y + nZ.xyz * weights.z);
                }
                else
                {
                    baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                    normal = geometric;
                    float tangentLength = dot(input.tangentWS.xyz, input.tangentWS.xyz);
                    if (tangentLength > 0.0001)
                    {
                        half3 tangentNormal = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                        float3 tangent = input.tangentWS.xyz * rsqrt(tangentLength);
                        float3 bitangent = (input.tangentWS.w < 0.0 ? -1.0 : 1.0) * cross(geometric, tangent);
                        float3 mapped = TransformTangentToWorld(tangentNormal, half3x3(tangent, bitangent, geometric));
                        normal = dot(mapped, mapped) > 0.0001 ? normalize(mapped) : geometric;
                    }
                }

                float noise = Noise(input.positionWS * _SnowNoiseScale) * 0.65 + Noise(input.positionWS * _SnowNoiseScale * 3.1) * 0.35;
                float snowMask = saturate((geometric.y - (1.0 - _SnowAmount) + (noise - 0.5) * 0.4) * _SnowSharpness);
                half3 albedo = lerp(baseColor, _SnowColor.rgb, snowMask);
                normal = normalize(lerp(normal, geometric, snowMask * 0.85));
                float specular = lerp(_Smoothness, 0.35, snowMask);

                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 ambient = SampleSH(normal) * _ShadeColor.rgb;
                half3 color = albedo * ambient + Shade(albedo, normal, viewDir, light, 0.0, specular);
                float lit = saturate(dot(normal, light.direction)) * light.shadowAttenuation;

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normal;
                inputData.viewDirectionWS = viewDir;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                #if USE_CLUSTER_LIGHT_LOOP
                UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    Light extra = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    color += Shade(albedo, normal, viewDir, extra, 0.3, specular);
                }
                #endif
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light extra = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    color += Shade(albedo, normal, viewDir, extra, 0.3, specular);
                LIGHT_LOOP_END
                #endif

                float3 cell = floor(input.positionWS * 22.0);
                float sparkleSeed = Hash(cell + floor(viewDir * 5.0) * 0.37);
                float sparkle = step(0.986, sparkleSeed) * snowMask * (0.35 + lit);
                color += sparkle * _Sparkle * light.color;
                color += _EmissionColor.rgb * SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 ShadowVert(ShadowAttributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirection = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half DepthFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
