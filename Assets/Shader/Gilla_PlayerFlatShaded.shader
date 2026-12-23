Shader "Gilla/PSX/Player Flat Shaded"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _MainTex ("Legacy Main Texture", 2D) = "white" {}
        _Color ("Legacy Color", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Flat Faceted Player"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _MainTex_ST;
                half4 _BaseColor;
                half4 _Color;
                half _Cutoff;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uvBase : TEXCOORD1;
                float2 uvLegacy : TEXCOORD2;
                half fog : TEXCOORD3;
                FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.uvBase = TRANSFORM_TEX(input.uv, _BaseMap);
                output.uvLegacy = TRANSFORM_TEX(input.uv, _MainTex);
                output.fog = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvBase) * _BaseColor;
                half4 legacySample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uvLegacy) * _Color;
                half4 albedo = baseSample * legacySample;
                clip(albedo.a - _Cutoff);

                // Derivatives create one normal per visible triangle, giving the existing mesh
                // a faceted low-poly appearance without changing its geometry or skinning.
                half3 normalWS = normalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
                normalWS *= IS_FRONT_VFACE(input.face, 1.0h, -1.0h);

                Light mainLight = GetMainLight();
                half ndotl = saturate(dot(normalWS, normalize(mainLight.direction)));
                half3 lighting = half3(0.32h, 0.32h, 0.32h) + ndotl * mainLight.color * 0.68h;
                half3 lit = albedo.rgb * lighting;
                lit = MixFog(lit, input.fog);
                return half4(lit, albedo.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
