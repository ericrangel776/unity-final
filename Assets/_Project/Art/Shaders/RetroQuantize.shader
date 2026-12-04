// Full-screen pass for the retro look: 6 bits per channel (the DS's 18-bit colour) with an optional 4x4 ordered dither.
// Runs at the low-res render size (before the Point upscale), so each dither cell is exactly one DS pixel.
Shader "Hidden/DeckArpg/RetroQuantize"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "RetroQuantize"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _DsDither; // 0 = plain 6-bit rounding, 1 = full ordered dither

            static const float Bayer4x4[16] =
            {
                 0.0,  8.0,  2.0, 10.0,
                12.0,  4.0, 14.0,  6.0,
                 3.0, 11.0,  1.0,  9.0,
                15.0,  7.0, 13.0,  5.0
            };

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord);

                // Quantise in sRGB (what the screen shows); the buffer stores linear values.
                float3 srgb = LinearToSRGB(saturate(color.rgb));
                uint2 cell = (uint2)input.positionCS.xy & 3u;
                float threshold = (Bayer4x4[cell.y * 4u + cell.x] + 0.5) / 16.0 - 0.5;
                srgb = floor(srgb * 63.0 + 0.5 + threshold * _DsDither) / 63.0;

                return half4(SRGBToLinear(saturate(srgb)), color.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
