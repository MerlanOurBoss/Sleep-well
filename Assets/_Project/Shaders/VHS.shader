// Кассета VHS поверх PS1: проход Full Screen Pass Renderer Feature (URP) после всего кадра.
// Работает в низком разрешении кадра (RetroLook.lines), так что один пиксель здесь — одна «строка» кассеты.
// Сигнал раскладывается на яркость и цвет (YIQ), как в композитном видео:
//  • цвет расплывается по горизонтали и отстаёт вправо (у VHS цвет в разы мутнее яркости);
//  • на краях яркости — светлые ореолы (подчёркивание резкости в видеомагнитофоне);
//  • строки дрожат, внизу кадра — полоса переключения головок, иногда ползёт срыв трекинга;
//  • зерно и редкие белые чёрточки — выпадения ленты.
// Все параметры — глобальные, их выставляет RetroLook (раздел VHS).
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

            float4 _VhsA;     // x — сила 0..1, y — размытие цвета (пикс.), z — отставание цвета (пикс.), w — насыщенность
            float4 _VhsB;     // x — зерно, y — дрожание строк (пикс.), z — срыв трекинга 0..1, w — ореолы на краях
            float4 _VhsC;     // x — где полоса трекинга (0 низ … 1 верх), y — её высота, z — время, w — полоса переключения головок
            float _VhsCamera; // 1 — камера игры, 0 — окно сцены и прочие

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float3 Fetch(float2 uv)
            {
                if (uv.x < 0.0 || uv.x > 1.0) return 0.0; // уехавшая строка открывает чёрный край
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

                float px = abs(ddx(uv.x));                     // ширина пикселя кадра в UV
                float2 cell = floor(input.positionCS.xy);      // пиксель: x, строка
                float row = cell.y;
                // Шум меняется 30 раз в секунду, как кадры на кассете. Номер кадра держим маленьким
                // (цикл ~17 с): в float32 у больших чисел нет дробной части, и через пару минут
                // хеш выродился бы — зерно и дрожь застыли бы на месте.
                float frame = fmod(floor(_VhsC.z * 30.0), 509.0);

                // Дрожание строк: мелкая дрожь плюс медленная волна.
                float shift = (Hash(float2(row, frame)) - 0.5) * _VhsB.y;
                shift += sin(row * 0.11 + _VhsC.z * 2.3) * 0.3 * _VhsB.y;

                // Переключение головок: нижние строки кадра уезжают вправо и шумят.
                float hs = saturate(1.0 - uv.y / max(_VhsC.w, 1e-4));
                shift += hs * hs * (10.0 + 14.0 * Hash(float2(row, frame + 7.0)));

                // Срыв трекинга: полоса, внутри которой строки рвёт и сыплет снегом.
                float band = _VhsB.z * saturate(1.0 - abs(uv.y - _VhsC.x) / max(_VhsC.y, 1e-4));
                shift += band * (Hash(float2(row, frame + 3.0)) - 0.25) * 24.0;

                float2 at = float2(uv.x + shift * px, uv.y);
                float3 src = Fetch(at);

                // Яркость с ореолами на краях.
                float y = Luma(src);
                float blur = 0.5 * (Luma(Fetch(at - float2(1.5 * px, 0.0))) + Luma(Fetch(at + float2(1.5 * px, 0.0))));
                y += (y - blur) * _VhsB.w;

                // Цвет: широкое размытие по горизонтали, сдвинутое вправо.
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

                // Зерно: вытянуто по строке, как на ленте. Цвет шумит слабее.
                float n = Hash(float2(floor(cell.x * 0.5), row) + frame * 1.37) - 0.5;
                y += n * _VhsB.x;
                iq += (float2(Hash(cell + frame * 0.71), Hash(cell.yx + frame * 0.53)) - 0.5) * _VhsB.x * 0.35;

                // Снег в полосе трекинга и в полосе головок.
                float snow = Hash(float2(cell.x, row + frame * 13.0));
                y = lerp(y, snow, saturate(band * 0.55 + hs * 0.25));

                // Выпадения ленты: редкие короткие белые чёрточки.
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
                o = saturate(o) * 0.97 + 0.012; // чёрный на кассете чуть приподнят, белый чуть притушен

                float3 clean = Fetch(uv);
                return float4(SRGBToLinear(lerp(clean, o, k)), 1.0);
            }
            ENDHLSL
        }
    }
}
