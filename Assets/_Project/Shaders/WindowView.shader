// The view outside the window, on the glass: night sky, the moon, branches, the building across (the window_view texture from RetroSetup).
// Unlit: the window glows by itself. Like Retro PS1 — vertices snap to the grid, the texture is affine, color is 15-bit.
// The texture alpha is a mask: 1 — sky, 0.5 — a lit window, 0 — silhouette. Toward dawn (_Dawn, set by DawnLight)
// the sky brightens to grey, the windows in the building go dark, the silhouettes turn grey. TV windows (bluer than red) flicker.
// A passing car (CarLights) lights up the facade across near where it is.
Shader "SleepWell/Window View"
{
    Properties
    {
        [MainTexture] _BaseMap ("Window view (alpha: 1 sky, 0.5 lit window, 0 silhouette)", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Dawn ("Dawn", Range(0, 1)) = 0
        _DawnSkyLow ("Dawn: sky at the horizon", Color) = (0.72, 0.7, 0.74, 1)
        _DawnSkyHigh ("Dawn: sky at the top", Color) = (0.5, 0.54, 0.64, 1)
        _DawnSolid ("Dawn: building and branches", Color) = (0.16, 0.16, 0.19, 1)
        _Affine ("Affine textures: how much they swim", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(retro_point_clamp_sampler);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Dawn;
            half4 _DawnSkyLow;
            half4 _DawnSkyHigh;
            half4 _DawnSolid;
            half _Affine;
        CBUFFER_END

        float4 _RetroSnap;     // as in Retro PS1 — set by RetroLook
        float4 _RetroDither;
        float4 _RetroCarGlow;  // set by CarLights: x — where the car is across the window (u), y — brightness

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

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvw : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            static const float Ps1Dither[16] = { -4, 0, -3, 1, 2, -2, 3, -1, -3, 1, -4, 0, 3, -1, 2, -2 };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float4 cs = Snap(TransformObjectToHClip(v.positionOS.xyz));
                float2 uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.positionCS = cs;
                o.uv = uv;
                o.uvw = float3(uv * cs.w, cs.w);
                return o;
            }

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
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, retro_point_clamp_sampler, uv);
                half sky = saturate(t.a * 2.0 - 1.0);
                half lit = saturate(1.0 - abs(t.a * 2.0 - 1.0) * 4.0);

                // a TV in a window across: the blue light gets brighter and dimmer
                half tv = lit * step(t.r, t.b);
                half flicker = 0.55 + 0.45 * sin(_Time.y * 7.3 + floor(uv.x * 16.0) * 1.7) * sin(_Time.y * 2.9);
                t.rgb *= lerp(1.0, flicker, tv);

                half3 dawnColor = lerp(_DawnSolid.rgb, lerp(_DawnSkyLow.rgb, _DawnSkyHigh.rgb, saturate(uv.y)), sky);
                half3 col = lerp(t.rgb, dawnColor, _Dawn) * _BaseColor.rgb;

                // a passing car: its headlights light up the facade across and the branches near it, the low sky glows a little
                half solid = 1.0 - sky;
                half nearCar = exp(-pow((uv.x - _RetroCarGlow.x) / 0.22, 2.0)) * saturate(1.0 - uv.y / 0.5);
                col += half3(1.0, 0.85, 0.6) * _RetroCarGlow.y * nearCar * lerp(0.06, 0.22, solid);
                return half4(Ps1Color(col, i.positionCS.xy), 1.0);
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
            #pragma vertex vertDepth
            #pragma fragment fragDepth

            float4 vertDepth(float4 positionOS : POSITION) : SV_POSITION { return Snap(TransformObjectToHClip(positionOS.xyz)); }
            half fragDepth() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
