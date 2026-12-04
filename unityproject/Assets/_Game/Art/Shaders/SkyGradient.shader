Shader "Christmas/SkyGradient"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.12, 0.13, 0.36, 1)
        _HorizonColor ("Horizon", Color) = (1, 0.6, 0.5, 1)
        _BottomColor ("Bottom", Color) = (0.36, 0.34, 0.48, 1)
        _HorizonSharpness ("Horizon Sharpness", Range(0.1, 4)) = 0.55
        _SunColor ("Sun", Color) = (1, 0.72, 0.45, 1)
        _SunDirection ("Sun Direction", Vector) = (0.3, 0.35, 0.9, 0)
        _SunSize ("Sun Size", Range(0.1, 4)) = 1
        _SunGlow ("Sun Glow", Range(0, 2)) = 0.7
        _Stars ("Stars", Range(0, 2)) = 0.8
        _GlowColor ("City Glow", Color) = (0, 0, 0, 1)
        _GlowHeight ("City Glow Height", Range(0.01, 1)) = 0.18
        _CloudColor ("Clouds", Color) = (0, 0, 0, 0)
        _CloudScale ("Cloud Scale", Range(0.5, 8)) = 2.5
        _CloudSpeed ("Cloud Speed", Range(0, 0.2)) = 0.01
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TopColor;
                float4 _HorizonColor;
                float4 _BottomColor;
                float _HorizonSharpness;
                float4 _SunColor;
                float4 _SunDirection;
                float _SunSize;
                float _SunGlow;
                float _Stars;
                float4 _GlowColor;
                float _GlowHeight;
                float4 _CloudColor;
                float _CloudScale;
                float _CloudSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise2(float2 x)
            {
                float2 i = floor(x);
                float2 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(float3(i, 0.0));
                float b = Hash(float3(i + float2(1, 0), 0.0));
                float c = Hash(float3(i + float2(0, 1), 0.0));
                float d = Hash(float3(i + float2(1, 1), 0.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float up = saturate(direction.y);
                float down = saturate(-direction.y);

                half3 color = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(up, _HorizonSharpness));
                color = lerp(color, _BottomColor.rgb, saturate(down * 5.0));

                float3 sunDirection = normalize(_SunDirection.xyz);
                float sunDot = saturate(dot(direction, sunDirection));
                float disk = smoothstep(1.0 - 0.0025 * _SunSize, 1.0 - 0.0018 * _SunSize, sunDot);
                float glow = pow(sunDot, 10.0) * _SunGlow + pow(sunDot, 120.0) * 0.6;
                color += _SunColor.rgb * (disk * 3.0 + glow);

                color += _GlowColor.rgb * exp(-up / max(_GlowHeight, 0.01)) * (1.0 - saturate(down * 6.0));

                float2 cloudUv = direction.xz / max(direction.y + 0.25, 0.05) * _CloudScale + _Time.y * _CloudSpeed;
                float cloud = Noise2(cloudUv) * 0.55 + Noise2(cloudUv * 2.3 + 11.0) * 0.3 + Noise2(cloudUv * 5.1 + 3.0) * 0.15;
                cloud = smoothstep(0.42, 0.78, cloud) * smoothstep(0.0, 0.25, up) * _CloudColor.a;

                float3 cell = floor(direction * 220.0);
                float star = step(0.9965, Hash(cell)) * pow(up, 1.5) * _Stars;
                float twinkle = 0.6 + 0.4 * sin(_Time.y * 2.0 + Hash(cell + 7.0) * 30.0);
                color += star * twinkle * (1.0 - saturate(glow)) * (1.0 - cloud);
                color = lerp(color, _CloudColor.rgb + _SunColor.rgb * glow * 0.4, cloud);

                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
