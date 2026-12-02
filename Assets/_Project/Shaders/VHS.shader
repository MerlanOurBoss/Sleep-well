// A VHS tape over the PS1 look: a Full Screen Pass Renderer Feature (URP) pass after the whole frame.
// Works at the frame's low resolution (RetroLook.lines), so one pixel here is one tape "line".
// The signal is split into luma and chroma (YIQ), as in composite video:
//  • color bleeds horizontally and lags to the right (VHS chroma is many times blurrier than luma);
//  • bright halos on luma edges (the VCR sharpening);
//  • lines jitter, a head-switching band at the bottom of the frame, a tracking glitch crawls up now and then;
//  • grain and rare white streaks — tape dropouts.
// All parameters are global, set by RetroLook (the VHS section).
Shader "SleepWell/VHS"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "VHS"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _VhsA;     // x — strength 0..1, y — chroma blur (px), z — chroma lag (px), w — saturation
            float4 _VhsB;     // x — grain, y — line jitter (px), z — tracking glitch 0..1, w — edge halos
            float4 _VhsC;     // x — tracking band position (0 bottom … 1 top), y — its height, z — time, w — head-switching band
            float _VhsCamera; // 1 — the game camera, 0 — the Scene view and others

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float3 Fetch(float2 uv)
            {
                if (uv.x < 0.0 || uv.x > 1.0) return 0.0; // a shifted line reveals a black edge
                return LinearToSRGB(saturate(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb));
            }

            float Luma(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float k = _VhsA.x * _VhsCamera;
                if (k <= 0.0)
                    return float4(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0).rgb, 1.0);

                float px = abs(ddx(uv.x));                     // frame pixel width in UV
                float2 cell = floor(input.positionCS.xy);      // pixel: x, line
                float row = cell.y;
                // The noise changes 30 times a second, like frames on a tape. The frame number is kept small
                // (a ~17 s cycle): in float32 large numbers have no fractional part, and after a couple of minutes
                // the hash would degenerate — grain and jitter would freeze in place.
                float frame = fmod(floor(_VhsC.z * 30.0), 509.0);

                // Line jitter: a fine tremble plus a slow wave.
                float shift = (Hash(float2(row, frame)) - 0.5) * _VhsB.y;
                shift += sin(row * 0.11 + _VhsC.z * 2.3) * 0.3 * _VhsB.y;

                // Head switching: the bottom lines of the frame slide right and get noisy.
                float hs = saturate(1.0 - uv.y / max(_VhsC.w, 1e-4));
                shift += hs * hs * (10.0 + 14.0 * Hash(float2(row, frame + 7.0)));

                // Tracking glitch: a band inside which lines tear and snow falls.
                float band = _VhsB.z * saturate(1.0 - abs(uv.y - _VhsC.x) / max(_VhsC.y, 1e-4));
                shift += band * (Hash(float2(row, frame + 3.0)) - 0.25) * 24.0;

                float2 at = float2(uv.x + shift * px, uv.y);
                float3 src = Fetch(at);

                // Luma with halos on edges.
                float y = Luma(src);
                float blur = 0.5 * (Luma(Fetch(at - float2(1.5 * px, 0.0))) + Luma(Fetch(at + float2(1.5 * px, 0.0))));
                y += (y - blur) * _VhsB.w;

                // Chroma: a wide horizontal blur shifted to the right.
                float2 iq = 0.0;
                float wsum = 0.0;
                [unroll] for (int j = -3; j <= 3; j++)
                {
                    float w = 1.0 - abs(j) * 0.22;
                    float3 c = Fetch(at + float2((j * _VhsA.y / 3.0 - _VhsA.z) * px, 0.0));
                    iq += w * float2(dot(c, float3(0.596, -0.274, -0.322)), dot(c, float3(0.211, -0.523, 0.312)));
                    wsum += w;
                }
                iq *= _VhsA.w / wsum;

                // Grain: stretched along the line, like on tape. Chroma is less noisy.
                float n = Hash(float2(floor(cell.x * 0.5), row) + frame * 1.37) - 0.5;
                y += n * _VhsB.x;
                iq += (float2(Hash(cell + frame * 0.71), Hash(cell.yx + frame * 0.53)) - 0.5) * _VhsB.x * 0.35;

                // Snow in the tracking band and in the head-switching band.
                float snow = Hash(float2(cell.x, row + frame * 13.0));
                y = lerp(y, snow, saturate(band * 0.55 + hs * 0.25));

                // Tape dropouts: rare short white streaks.
                float chance = _VhsB.x * 0.02 + band * 0.25;
                if (Hash(float2(row * 0.37, frame * 0.13)) < chance)
                {
                    float start = Hash(float2(row, frame + 11.0));
                    float len = (4.0 + 22.0 * Hash(float2(row, frame + 5.0))) * px;
                    float u = (uv.x - start) / len;
                    if (u > 0.0 && u < 1.0) y = lerp(y, 1.0, 0.85 * (1.0 - u));
                }

                float3 o;
                o.r = y + 0.956 * iq.x + 0.621 * iq.y;
                o.g = y - 0.272 * iq.x - 0.647 * iq.y;
                o.b = y - 1.106 * iq.x + 1.703 * iq.y;
                o = saturate(o) * 0.97 + 0.012; // black on tape is slightly lifted, white slightly dimmed

                float3 clean = Fetch(uv);
                return float4(SRGBToLinear(lerp(clean, o, k)), 1.0);
            }
            ENDHLSL
        }
    }
}
