// Картинка как на первой PlayStation:
// - вершины прилипают к сетке низкого разрешения — модели мелко дрожат при движении камеры;
// - текстуры без коррекции перспективы (аффинные) — плывут и гнутся на больших полигонах;
// - свет считается по вершинам (Гуро), без теней; цвет вершин — темнота углов (её считает RetroMesh);
// - текстуры без сглаживания, цвет 15-битный с фирменным дизерингом 4×4.
// Свет, туман и сетку задаёт RetroLook (глобальные параметры _Retro*), а не освещение URP.
Shader "SleepWell/Retro PS1"
{
    Properties
    {
        [MainTexture] _BaseMap ("Текстура", 2D) = "white" {}
        [MainColor] _BaseColor ("Цвет", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Свечение", Color) = (0, 0, 0, 0)
        _Lit ("Освещение: 0 — без света (чёрный силуэт)", Range(0, 1)) = 1
        _Gloss ("Блик по вершинам (эмаль, хром)", Range(0, 2)) = 0
        _Affine ("Аффинные текстуры: насколько плывут", Range(0, 1)) = 1
        _Wave ("Рябь по воде, м", Range(0, 0.03)) = 0
        _Fog ("Туман", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Отсечение граней (Off — двусторонний)", Float) = 2
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Вырез по альфе текстуры (по альфе)", Float) = 0
        _Cutoff ("Порог выреза: выше — меньше остаётся", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(retro_point_repeat_sampler); // всегда без сглаживания, что бы ни стояло в импорте

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half _Lit;
            half _Gloss;
            half _Affine;
            half _Wave;
            half _Fog;
            half _Cull;
            half _AlphaClip;
            half _Cutoff;
        CBUFFER_END

        // Задаёт RetroLook.
        float4 _RetroSnap;        // xy — сетка вершин в пикселях, z — 1 включено
        float4 _RetroDither;      // x — 1 включено, y — сила
        half4 _RetroAmbient;
        half4 _RetroFogColor;
        float4 _RetroFogParams;   // x — начало, y — конец, z — максимум
        float _RetroLightCount;
        float4 _RetroLightPos[4];   // xyz — где, w — радиус
        half4 _RetroLightColor[4];  // rgb — цвет × яркость

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
        };

        float3 WorldPosition(float3 positionOS)
        {
            float3 p = TransformObjectToWorld(positionOS);
            p.y += _Wave * sin(p.x * 11.0 + _Time.y * 1.7) * cos(p.z * 8.0 + _Time.y * 1.1);
            return p;
        }

        // Вершины прилипают к пикселям низкого разрешения.
        float4 Snap(float4 cs)
        {
            if (_RetroSnap.z < 0.5 || cs.w <= 0.001) return cs;
            float2 grid = _RetroSnap.xy * 0.5;
            cs.xy = round(cs.xy / cs.w * grid) / grid * cs.w;
            return cs;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvw : TEXCOORD0;       // uv·w и w: после деления — линейно по экрану, как на PS1
                float2 uv : TEXCOORD1;        // обычные, с перспективой
                half4 light : TEXCOORD2;      // rgb — свет, a — туман
                half3 spec : TEXCOORD3;
                half3 tint : TEXCOORD4;       // цвет вершин
            };

            static const float Ps1Dither[16] = { -4, 0, -3, 1, 2, -2, 3, -1, -3, 1, -4, 0, 3, -1, 2, -2 };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 posWS = WorldPosition(v.positionOS.xyz);
                float3 n = normalize(TransformObjectToWorldNormal(v.normalOS));
                float3 toCam = GetCameraPositionWS() - posWS;
                float3 viewDir = normalize(toCam);

                half3 diffuse = _RetroAmbient.rgb;
                half3 spec = 0;
                for (int i = 0; i < 4; i++)
                {
                    if (i >= (int)_RetroLightCount) break;
                    float3 toLight = _RetroLightPos[i].xyz - posWS;
                    float d = length(toLight);
                    float3 l = toLight / max(d, 1e-4);
                    float atten = saturate(1.0 - d / _RetroLightPos[i].w);
                    half3 c = _RetroLightColor[i].rgb * (atten * atten);
                    float ndl = dot(n, l);
                    ndl = _Cull < 0.5 ? abs(ndl) : saturate(ndl); // двусторонние (шторка) светятся с обеих сторон
                    diffuse += c * ndl;
                    spec += c * pow(saturate(dot(n, normalize(l + viewDir))), 20.0) * _Gloss;
                }

                float fog = saturate((length(toCam) - _RetroFogParams.x) / max(0.01, _RetroFogParams.y - _RetroFogParams.x));
                float4 cs = Snap(TransformWorldToHClip(posWS));
                float2 uv = TRANSFORM_TEX(v.uv, _BaseMap);

                o.positionCS = cs;
                o.uv = uv;
                o.uvw = float3(uv * cs.w, cs.w);
                o.light = half4(diffuse, fog * _RetroFogParams.z * _Fog);
                o.spec = spec;
                o.tint = v.color.rgb;
                return o;
            }

            // 15-битный цвет PS1: 5 бит на канал, перед округлением — матрица дизеринга 4×4.
            half3 Ps1Color(half3 linearColor, float2 pixel)
            {
                if (_RetroDither.x < 0.5) return linearColor;
                float3 c = LinearToSRGB(saturate(linearColor)) * 255.0;
                uint2 p = uint2(pixel) % 4;
                c += Ps1Dither[p.y * 4 + p.x] * _RetroDither.y;
                c = floor(clamp(c, 0.0, 255.0) / 8.0) / 31.0;
                return SRGBToLinear(c);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = lerp(i.uv, i.uvw.xy / i.uvw.z, _Affine);
                half4 texc = SAMPLE_TEXTURE2D(_BaseMap, retro_point_repeat_sampler, uv);
            #ifdef _ALPHATEST_ON
                clip(texc.a * _BaseColor.a - _Cutoff);
            #endif
                half3 col = texc.rgb * _BaseColor.rgb * i.tint;
                col = col * lerp(1.0, i.light.rgb, _Lit) + i.spec * _Lit + _EmissionColor.rgb;
                col = lerp(col, _RetroFogColor.rgb, i.light.a * _Lit);
                return half4(Ps1Color(col, i.positionCS.xy), 1.0);
            }
            ENDHLSL
        }

        // Глубина для эффектов URP, которым она нужна. Вершины прилипают так же, как в основном проходе.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #pragma shader_feature_local_fragment _ALPHATEST_ON

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            DepthVaryings vertDepth(Attributes v)
            {
                DepthVaryings o;
                o.positionCS = Snap(TransformWorldToHClip(WorldPosition(v.positionOS.xyz)));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half fragDepth(DepthVaryings i) : SV_Target
            {
            #ifdef _ALPHATEST_ON
                clip(SAMPLE_TEXTURE2D(_BaseMap, retro_point_repeat_sampler, i.uv).a * _BaseColor.a - _Cutoff);
            #endif
                return 0;
            }
            ENDHLSL
        }
    }
}
