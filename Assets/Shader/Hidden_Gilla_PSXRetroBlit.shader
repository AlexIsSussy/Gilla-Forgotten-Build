Shader "Hidden/Gilla/PSXRetroBlit"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Name "PSX Retro Blit"
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ UNITY_STEREO_INSTANCING_ENABLED
            #pragma multi_compile _ UNITY_STEREO_MULTIVIEW_ENABLED

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _PixelScale;
            float _ColorLevels;
            float _DitherStrength;
            float _ScanlineStrength;
            float _AffineWarpStrength;
            float _AffineWarpSpeed;

            float Bayer4(float2 p)
            {
                int x = (int)p.x & 3;
                int y = (int)p.y & 3;
                const float values[16] = {
                    0, 8, 2, 10,
                    12, 4, 14, 6,
                    3, 11, 1, 9,
                    15, 7, 13, 5
                };
                return (values[y * 4 + x] / 16.0) - 0.46875;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 dimensions = max(_ScreenParams.xy / max(_PixelScale, 1.0), 1.0);
                float2 pixel = floor(input.texcoord * dimensions);
                float2 uv = (pixel + 0.5) / dimensions;

                // A restrained PS1-style affine texture wobble. The distortion is
                // quantized to the low-resolution pixel grid so it feels like
                // unstable texture mapping rather than modern lens distortion.
                float2 centered = uv - 0.5;
                float phase = _Time.y * _AffineWarpSpeed;
                float horizontalWarp = sin((uv.y * 18.0) + phase) * 0.72
                                     + sin((uv.y * 7.0) - phase * 0.55) * 0.48
                                     + sin((uv.y * 31.0) + phase * 1.7) * 0.18;
                float verticalWarp = sin((uv.x * 11.0) - phase * 0.7) * 0.42
                                     + sin((uv.x * 23.0) + phase * 1.15) * 0.12;
                uv.x += horizontalWarp * _AffineWarpStrength * (0.35 + abs(centered.y));
                uv.y += verticalWarp * _AffineWarpStrength * 0.35;
                uv = clamp(uv, 0.001, 0.999);

                half4 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, _BlitMipLevel);

                float dither = Bayer4(pixel) * _DitherStrength / max(_ColorLevels, 1.0);
                float levels = max(_ColorLevels, 2.0);
                color.rgb = floor(saturate(color.rgb + dither) * (levels - 1.0) + 0.5) / (levels - 1.0);

                float scan = 1.0 - _ScanlineStrength * (0.5 + 0.5 * sin(pixel.y * 3.14159265));
                color.rgb *= scan;
                return color;
            }
            ENDHLSL
        }
    }
    Fallback Off
}