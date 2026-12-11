Shader "StormFly/MobileStylizedWater"
{
    Properties
    {
        _DeepColor ("Deep River Blue", Color) = (0.05, 0.30, 0.56, 1.0)
        _MidColor ("Clear Azure", Color) = (0.12, 0.54, 0.78, 1.0)
        _SkyReflectColor ("Sky Reflection Tint", Color) = (0.58, 0.85, 0.98, 1.0)
        _SpecColor ("Sun Sparkle Color", Color) = (1.0, 0.97, 0.88, 1.0)

        _WaveSpeed ("Wave Speed", Float) = 1.4
        _WaveHeight ("Wave Height", Float) = 0.55
        _WaveFreq ("Wave Frequency", Float) = 0.14
        _FlowSpeed ("Stream Drift Speed", Float) = 2.4

        _FresnelPower ("Fresnel Power", Range(1.0, 8.0)) = 3.2
        _FresnelStrength ("Fresnel Strength", Range(0.0, 1.0)) = 0.45
        _SpecPower ("Specular Sharpness", Range(8.0, 128.0)) = 56.0
        _SpecIntensity ("Specular Intensity", Range(0.0, 2.5)) = 1.15
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 worldPos    : TEXCOORD1;
                float  waveNorm    : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _MidColor;
                half4 _SkyReflectColor;
                half4 _SpecColor;
                float _WaveSpeed;
                float _WaveHeight;
                float _WaveFreq;
                float _FlowSpeed;
                float _FresnelPower;
                float _FresnelStrength;
                float _SpecPower;
                float _SpecIntensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 worldPos = TransformObjectToWorld(IN.positionOS.xyz);

                // Seamless multi-wave displacement based strictly on world XZ
                float t = _Time.y * _WaveSpeed;
                float flowZ = worldPos.z + _Time.y * _FlowSpeed;

                float w1 = sin(flowZ * _WaveFreq + worldPos.x * (_WaveFreq * 0.65) + t);
                float w2 = cos(worldPos.z * (_WaveFreq * 1.45) - worldPos.x * (_WaveFreq * 1.15) - t * 0.85);
                float w3 = sin((worldPos.x + worldPos.z) * (_WaveFreq * 2.1) + t * 1.3);

                float combined = w1 * 0.48 + w2 * 0.34 + w3 * 0.18;
                worldPos.y += combined * _WaveHeight;

                OUT.worldPos = worldPos;
                OUT.positionHCS = TransformWorldToHClip(worldPos);
                OUT.uv = IN.uv;
                OUT.waveNorm = saturate(combined * 0.5 + 0.5);
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                // Crisp low-poly flat-shaded facet normals via screen-space derivatives
                float3 dpdx = ddx(IN.worldPos);
                float3 dpdy = ddy(IN.worldPos);
                float3 faceNormal = normalize(cross(dpdy, dpdx));
                if (faceNormal.y < 0.0)
                    faceNormal = -faceNormal;

                float3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(IN.worldPos));
                Light mainLight = GetMainLight();

                // Clean alpine cerulean -> clear sky azure facet shading (zero blotchy foam or dots)
                half ndl = saturate(dot(faceNormal, mainLight.direction));
                half wrapDiffuse = saturate(ndl * 0.65 + 0.35);

                float centerDist = abs(IN.uv.x - 0.5) * 2.0;
                float edgeShelf = smoothstep(0.28, 0.52, centerDist) * 0.20;
                half colorMix = saturate((half)IN.waveNorm * 0.60 + ndl * 0.30 + (half)edgeShelf);

                half3 facetColor = lerp(_DeepColor.rgb, _MidColor.rgb, colorMix);
                facetColor *= lerp(half3(0.68, 0.78, 0.90), mainLight.color, wrapDiffuse);

                // Subtle sky Fresnel sheen across tilted facets
                half fresnel = pow(saturate(1.0 - saturate(dot(faceNormal, viewDirWS))), (half)_FresnelPower) * (half)_FresnelStrength;
                facetColor = lerp(facetColor, _SkyReflectColor.rgb * max(half3(0.55, 0.65, 0.80), mainLight.color), fresnel);

                // Crisp sun sparkle glints on sunlit low-poly facet crests
                half3 halfVec = SafeNormalize(mainLight.direction + viewDirWS);
                half spec = pow(saturate(dot(faceNormal, halfVec)), (half)_SpecPower) * (half)_SpecIntensity;
                facetColor += _SpecColor.rgb * mainLight.color * spec;

                facetColor = MixFog(facetColor, IN.fogFactor);
                return half4(facetColor, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
