Shader "StormFly/LowPolyVertexColor"
{
    Properties
    {
        [MainTexture] _BaseMap ("Optional Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint Color", Color) = (1.0, 1.0, 1.0, 1.0)
        _RimColor ("Rim Highlight Color", Color) = (0.75, 0.90, 1.0, 1.0)
        _RimPower ("Rim Power", Range(1.0, 8.0)) = 3.5
        _RimStrength ("Rim Strength", Range(0.0, 1.0)) = 0.22
        _ShadowSoftness ("Shadow Lift", Range(0.2, 0.9)) = 0.52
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
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                half4  color       : COLOR;
                float3 normalWS    : TEXCOORD1;
                float3 worldPos    : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half4  _RimColor;
                float  _RimPower;
                float  _RimStrength;
                float  _ShadowSoftness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = posInputs.positionCS;
                OUT.worldPos = posInputs.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = tex.rgb * IN.color.rgb * _BaseColor.rgb;

                float3 normalWS = normalize(IN.normalWS);
                float3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(IN.worldPos));

                Light mainLight = GetMainLight();
                half ndl = saturate(dot(normalWS, mainLight.direction));
                half wrap = saturate(ndl * (1.0 - (half)_ShadowSoftness) + (half)_ShadowSoftness);

                half3 ambientSky = SampleSH(normalWS) * 0.35;
                half3 litColor = albedo * (mainLight.color * wrap + ambientSky + half3(0.18, 0.20, 0.24));

                half fresnel = pow(saturate(1.0 - saturate(dot(normalWS, viewDirWS))), (half)_RimPower);
                litColor += _RimColor.rgb * (fresnel * (half)_RimStrength);

                litColor = MixFog(litColor, IN.fogFactor);
                return half4(litColor, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
