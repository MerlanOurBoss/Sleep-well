// Moonlight shafts from the window — transparent "prisms" per window pane (the mesh is built by WindowLight), added to the light.
// Between the shafts — the mullion shadow. The shafts fade toward the end.
// Dust drifts slowly in the beam; a faint branch shadow passes along it. Brightness (_Color) is set by WindowLight.
Shader "SleepWell/Light Shaft"
{
    Properties
    {
        [HDR] _Color ("Shaft color and brightness", Color) = (0.05, 0.065, 0.12, 1)
        _Dust ("Dust motes", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Dust;
            CBUFFER_END

            float4 _RetroSnap;   // as in Retro PS1 — set by RetroLook

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fade : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                float4 cs = TransformWorldToHClip(o.posWS);
                if (_RetroSnap.z > 0.5 && cs.w > 0.001)
                {
                    float2 grid = _RetroSnap.xy * 0.5;
                    cs.xy = round(cs.xy / cs.w * grid) / grid * cs.w;
                }
                o.positionCS = cs;
                o.fade = v.color.a;
                return o;
            }

            float Hash(float3 p) { return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453); }

            half4 frag(Varyings i) : SV_Target
            {
                // From the pillow we look almost along the beam — the faces are seen at a grazing angle, so no angle dependence:
                // an even body, the front and back faces together give the volume. The edge right at the glass doesn't glow.
                half body = i.fade * saturate((1.0 - i.fade) * 8.0);

                // branch shadow: slow dark bands across the beam
                half sway = 0.8 + 0.2 * sin(_Time.y * 0.6 + i.posWS.x * 4.0 + i.posWS.y * 3.0);

                // dust: rare points drifting down and sideways
                float3 cell = floor(i.posWS * 30.0 + float3(0.15, -0.1, 0.07) * _Time.y);
                half dust = step(0.997, Hash(cell)) * _Dust * i.fade;

                return half4(_Color.rgb * (body * sway + dust * 2.5), 0);
            }
            ENDHLSL
        }
    }
}
