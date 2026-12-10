// ProcWorlds/Grass : brins d'herbe stylisés, dégradé base -> pointe, vent (houle + rafales), ombres reçues,
// même éclairage doux que le terrain (normale "vers le haut" : l'herbe se fond dans le sol).
Shader "ProcWorlds/Grass"
{
    Properties
    {
        _BaseColor ("Base", Color) = (0.22,0.45,0.3,1)
        _TipColor ("Tip", Color) = (0.75,0.9,0.55,1)
        _Wind ("Wind Strength", Float) = 1
        _RampSoftness ("Ramp Softness", Range(0.001,1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TipColor;
                float _Wind;
                float _RampSoftness;
            CBUFFER_END

            half4 _PW_ShadowTint;
            half4 _PW_AmbSky;
            half4 _PW_AmbEquator;
            half4 _PW_HeightFogColor;
            float4 _PW_HeightFog;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half4 color : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float t = _Time.y;
                float bend = v.uv.y * v.uv.y;
                // Houle lente qui traverse le champ + rafales + frémissement propre à chaque brin.
                float wave = sin(t * 1.3 + ws.x * 0.08 + ws.z * 0.05);
                float gust = sin(t * 0.37 + ws.x * 0.021 - ws.z * 0.017) * 0.5 + 0.5;
                float flutter = sin(t * 4.0 + v.uv.x * 6.2831) * 0.25;
                float amount = (wave * 0.55 + 0.45 + flutter) * (0.35 + gust) * _Wind;
                ws.xz += float2(0.8, 0.45) * amount * bend * 0.45;
                ws.y -= abs(amount) * bend * 0.08;
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.color = v.color;
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, smoothstep(0.0, 1.0, i.uv.y)) * i.color.rgb;
                Light L = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = L.direction.y;
                float lit = smoothstep(0.0, _RampSoftness, ndl) * L.shadowAttenuation;
                half3 amb = lerp(_PW_AmbEquator.rgb, _PW_AmbSky.rgb, 0.6);
                half3 shadowCol = max(amb * _PW_ShadowTint.rgb, half3(0.32, 0.32, 0.4));
                half3 col = albedo * lerp(shadowCol, amb * 0.35 + L.color, lit);
                // Translucidité : les pointes s'illuminent à contre-jour.
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float back = saturate(dot(-V, L.direction));
                col += albedo * L.color * pow(back, 4.0) * i.uv.y * 0.6 * L.shadowAttenuation;
                // Occlusion à la base.
                col *= lerp(0.65, 1.0, saturate(i.uv.y * 1.6));

                float hf = _PW_HeightFog.z * saturate(exp(-(i.positionWS.y - _PW_HeightFog.x) * _PW_HeightFog.y));
                float dist = length(_WorldSpaceCameraPos - i.positionWS);
                hf *= saturate(dist / max(_PW_HeightFog.w, 1.0));
                col = lerp(col, _PW_HeightFogColor.rgb, hf);
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
