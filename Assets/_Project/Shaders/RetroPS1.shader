// A picture like on the first PlayStation:
// - vertices snap to a low-resolution grid — models jitter slightly as the camera moves;
// - textures without perspective correction (affine) — they swim and bend on large polygons;
// - lighting is per vertex (Gouraud), without shadows; vertex color — corner darkness (computed by RetroMesh);
//   the exception is the moonlight patch from the window (WindowLight): it's per pixel so the window cross shows;
// - unfiltered textures, 15-bit color with the signature 4×4 dithering.
// Light, fog and the grid are set by RetroLook (global _Retro* parameters), not by URP lighting.
Shader "SleepWell/Retro PS1"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        _Lit ("Lighting: 0 — unlit (black silhouette)", Range(0, 1)) = 1
        _Gloss ("Per-vertex highlight (enamel, chrome)", Range(0, 2)) = 0
        _Affine ("Affine textures: how much they swim", Range(0, 1)) = 1
        _Wave ("Water ripple, m", Range(0, 0.03)) = 0
        _Fog ("Fog", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Face culling (Off — two-sided)", Float) = 2
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha cutout (by texture alpha)", Float) = 0
        _Cutoff ("Cutout threshold: higher — less remains", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(retro_point_repeat_sampler); // always unfiltered, whatever the import settings say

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

        // Set by RetroLook.
        float4 _RetroSnap;        // xy — vertex grid in pixels, z — 1 enabled
        float4 _RetroDither;      // x — 1 enabled, y — strength
        half4 _RetroAmbient;
        half4 _RetroFogColor;
        float4 _RetroFogParams;   // x — start, y — end, z — maximum
        float _RetroLightCount;
        float4 _RetroLightPos[4];   // xyz — position, w — range
        half4 _RetroLightColor[4];  // rgb — color × intensity
        // The moon through the window (set by WindowLight): light only where the moon is visible through the glass — the window patch
        // with the mullion shadow on the bed and floor. No real shadows: walls and furniture don't block the beam.
        float4 _RetroWindowDir;       // xyz — where the light goes (normalized), w — z of the glass
        half4 _RetroWindowColor;      // rgb — color × intensity; zero — off
        float4 _RetroWindowPanes[4];  // panes: xMin, yMin, xMax, yMax
        // Headlights of a car on the street below (set by CarLights): the same trick, but from a point — the window patch
        // with the cross lands on the ceiling and crawls against the car's motion.
        float4 _RetroCarPos;          // xyz — the headlights outside, w — 1 while a car is passing
        half4 _RetroCarColor;         // rgb — color × intensity right now

        // Is the point on the glass plane inside one of the panes (and not on the frame)? soft — penumbra width in meters
        // on the glass: the moon is small (sharp edges), headlights are wide (soft edges).
        half InsidePanes(float2 hit, float soft)
        {
            half inside = 0;
            for (int i = 0; i < 4; i++)
            {
                float4 r = _RetroWindowPanes[i];
                float2 lo = hit - r.xy, hi = r.zw - hit;
                float d = min(min(lo.x, lo.y), min(hi.x, hi.y));   // distance inside the pane, negative outside
                inside = max(inside, smoothstep(-soft, soft, d));
            }
            return inside;
        }

        half3 WindowLight(float3 p, float3 n)
        {
            half3 light = 0;
            float3 toLight = -_RetroWindowDir.xyz;
            float t = (_RetroWindowDir.w - p.z) / max(toLight.z, 1e-3);   // how far to the glass plane
            if (toLight.z > 1e-3 && t > 0.0)
                light += _RetroWindowColor.rgb * InsidePanes(p.xy + toLight.xy * t, 0.004) * saturate(dot(n, toLight)) * saturate(1.0 - t / 6.0);

            float3 toCar = _RetroCarPos.xyz - p;
            float s = (_RetroWindowDir.w - p.z) / max(toCar.z, 1e-3);      // share of the way to the car where the glass is
            if (_RetroCarPos.w > 0.5 && toCar.z > 1e-3 && s > 0.0 && s < 1.0)
                light += _RetroCarColor.rgb * InsidePanes(p.xy + toCar.xy * s, 0.02) * saturate(dot(n, normalize(toCar)));
            return light;
        }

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

        // Vertices snap to the pixels of the low resolution.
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
                float3 uvw : TEXCOORD0;       // uv·w and w: after the divide — linear in screen space, as on the PS1
                float2 uv : TEXCOORD1;        // regular, perspective-correct
                half4 light : TEXCOORD2;      // rgb — light, a — fog
                half3 spec : TEXCOORD3;
                half3 tint : TEXCOORD4;       // vertex color
                float3 posWS : TEXCOORD5;     // for the window light patch — it's per pixel, otherwise the window cross can't be drawn
                half3 normalWS : TEXCOORD6;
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
                    ndl = _Cull < 0.5 ? abs(ndl) : saturate(ndl); // two-sided ones (the curtain) are lit from both sides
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
                o.posWS = posWS;
                o.normalWS = n;
                return o;
            }

            // PS1 15-bit color: 5 bits per channel, a 4×4 dither matrix before rounding.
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
                half3 light = i.light.rgb + WindowLight(i.posWS, normalize(i.normalWS));
                col = col * lerp(1.0, light, _Lit) + i.spec * _Lit + _EmissionColor.rgb;
                col = lerp(col, _RetroFogColor.rgb, i.light.a * _Lit);
                return half4(Ps1Color(col, i.positionCS.xy), 1.0);
            }
            ENDHLSL
        }

        // Depth for URP effects that need it. Vertices snap the same way as in the main pass.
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
