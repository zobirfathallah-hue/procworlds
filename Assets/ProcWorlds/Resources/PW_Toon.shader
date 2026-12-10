// ProcWorlds/Toon : soft cel-shading URP pour terrain et props.
//  - Rampe douce (2 tons) sur N.L + ombres portées, ombres teintées (froides) au lieu de noires.
//  - Mode terrain : couleur "top" (herbe/neige/sable) selon la normale, falaises en strates horizontales.
//  - Ambiante tri-couleur (ciel / horizon / sol) passée en global par Atmosphere.cs.
//  - Rim light, émission via l'alpha du vertex color (0 = néon), brouillard de hauteur + brouillard URP.
Shader "ProcWorlds/Toon"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Terrain ("Terrain mode (0/1)", Float) = 0
        _TopColor ("Top Color", Color) = (0.45,0.7,0.45,1)
        _SideColor ("Side Color", Color) = (0.55,0.56,0.65,1)
        _StrataColor ("Strata Color", Color) = (0.47,0.48,0.58,1)
        _StrataScale ("Strata Frequency", Float) = 0.3
        _TopThreshold ("Top Threshold", Range(0,1)) = 0.68
        _TopBlend ("Top Blend", Range(0.001,0.5)) = 0.05
        _RampSoftness ("Ramp Softness", Range(0.001,1)) = 0.08
        _EmissionStrength ("Emission Strength", Float) = 3
        _DetailStrength ("Terrain Detail Strength", Range(0,1)) = 0.6
        _DetailScale ("Terrain Detail Scale", Float) = 0.35
        _DetailTex ("Painted Detail (R cliff, G ground, B lichen)", 2D) = "gray" {}
        _CliffScale ("Cliff Texture Scale", Float) = 0.07
        _GroundScale ("Ground Texture Scale", Float) = 0.09
        _TexStrength ("Texture Strength", Range(0,1)) = 0.85
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _TopColor;
            half4 _SideColor;
            half4 _StrataColor;
            float _Terrain;
            float _StrataScale;
            float _TopThreshold;
            float _TopBlend;
            float _RampSoftness;
            float _EmissionStrength;
            float _DetailStrength;
            float _DetailScale;
            float _CliffScale;
            float _GroundScale;
            float _TexStrength;
        CBUFFER_END
        TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);

        // Globaux définis par Atmosphere.cs
        half4 _PW_ShadowTint;
        half4 _PW_RimColor;
        float _PW_RimWidth;
        half4 _PW_AmbSky;
        half4 _PW_AmbEquator;
        half4 _PW_AmbGround;
        half4 _PW_HeightFogColor;
        float4 _PW_HeightFog; // x = base, y = falloff, z = max, w = distance de démarrage
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half3 Ambient(float3 n)
            {
                return n.y > 0 ? lerp(_PW_AmbEquator.rgb, _PW_AmbSky.rgb, n.y)
                               : lerp(_PW_AmbEquator.rgb, _PW_AmbGround.rgb, -n.y);
            }

            // Bruit de valeur 3D procédural (aucune texture) pour casser l'aplat des grandes surfaces.
            float Hash3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float VNoise(float3 x)
            {
                float3 i = floor(x); float3 f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1,0,0)), f.x), lerp(Hash3(i + float3(0,1,0)), Hash3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash3(i + float3(0,0,1)), Hash3(i + float3(1,0,1)), f.x), lerp(Hash3(i + float3(0,1,1)), Hash3(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float Fbm3(float3 p) { return VNoise(p) * 0.55 + VNoise(p * 2.03) * 0.3 + VNoise(p * 4.1) * 0.15; }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                half3 albedo = _BaseColor.rgb * i.color.rgb;

                // Textures peintes (Poly Haven, CC0) projetées en triplanaire. Échantillonnées hors du branchement
                // (dérivées valides sur tous les GPU, WebGL compris).
                float3 tw = pow(abs(n), 4.0); tw /= (tw.x + tw.y + tw.z);
                float3 P = i.positionWS;
                float cliff = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, P.zy * _CliffScale).r * tw.x
                            + SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, P.xz * _CliffScale).r * tw.y
                            + SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, P.xy * _CliffScale).r * tw.z;
                float ground = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, P.xz * _GroundScale).g;
                float lichen = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, (P.xz + P.y) * _GroundScale * 0.6).b;

                if (_Terrain > 0.5)
                {
                    // Strates horizontales ondulées sur les falaises.
                    // Strates irrégulières : épaisseur et ondulation variables, contraste modéré.
                    float warp = VNoise(i.positionWS * 0.03) * 6.0 + VNoise(i.positionWS * 0.11) * 1.5;
                    float sy = i.positionWS.y + warp;
                    float layer = frac(sy * _StrataScale);
                    float band = smoothstep(0.25, 0.6, layer) * smoothstep(1.0, 0.8, layer);
                    band *= 0.35 + 0.65 * VNoise(float3(i.positionWS.x * 0.02, floor(sy * _StrataScale), i.positionWS.z * 0.02));
                    half3 side = lerp(_SideColor.rgb, _StrataColor.rgb, band * 0.6);
                    float3 wp = i.positionWS * _DetailScale;
                    float big = Fbm3(wp * 0.12);
                    // Bord du dessus irrégulier : l'herbe/la neige « mord » la falaise de façon organique.
                    float thr = _TopThreshold + (big - 0.5) * 0.22 * _DetailStrength;
                    float topMask = smoothstep(thr - _TopBlend, thr + _TopBlend, n.y);
                    // Dessus : marbrures douces (touffes, plaques) + fine variation.
                    float mott = Fbm3(wp * 0.9);
                    half3 top = _TopColor.rgb * (1.0 + (mott - 0.5) * 0.35 * _DetailStrength) * (1.0 + (big - 0.5) * 0.25 * _DetailStrength);
                    // Falaises : coulures verticales et fissures (bruit étiré en Y).
                    float streak = VNoise(float3(wp.x * 2.2, wp.y * 0.25, wp.z * 2.2));
                    side *= 1.0 - (streak - 0.5) * 0.22 * _DetailStrength;
                    // Liseré sombre (terre) juste sous le bord du dessus.
                    float lip = smoothstep(thr - _TopBlend - 0.18, thr - _TopBlend, n.y) * (1.0 - topMask);
                    side = lerp(side, side * 0.72, lip * _DetailStrength);
                    // Falaises : couches de roche peintes, teintées par la palette du biome.
                    side *= lerp(1.0, 0.45 + cliff * 1.1, _TexStrength);
                    side = lerp(side, side * (0.8 + lichen * 0.45), _TexStrength * 0.5);
                    // Dessus : mousse/herbe tachetée.
                    top *= lerp(1.0, 0.7 + ground * 0.6, _TexStrength);
                    albedo = lerp(side, top, topMask) * i.color.rgb;
                }

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = dot(n, mainLight.direction);
                // Rampe douce : transition étroite = look cel, mais sans aliasing dur.
                // Normales lisses : un léger dégradé large s'ajoute à la rampe pour garder le volume.
                float lit = (smoothstep(0.0, _RampSoftness, ndl) * 0.85 + saturate(ndl) * 0.15) * mainLight.shadowAttenuation;

                half3 amb = Ambient(n);
                // Plancher : une ombre n'est jamais noire (style RoR2 : ombres colorées et lisibles).
                half3 shadowCol = max(amb * _PW_ShadowTint.rgb, half3(0.32, 0.32, 0.4));
                half3 litCol = amb * 0.35 + mainLight.color;
                half3 col = albedo * lerp(shadowCol, litCol, lit);

                // Rim light (contre-jour), plus fort côté éclairé.
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float rim = smoothstep(1.0 - _PW_RimWidth, 1.0, 1.0 - saturate(dot(n, V)));
                col += _PW_RimColor.rgb * _PW_RimColor.a * rim * (0.35 + 0.65 * lit);

                // Émission : vertex alpha 0 = néon.
                col += i.color.rgb * _BaseColor.rgb * _EmissionStrength * (1.0 - i.color.a);

                // Brouillard de hauteur (remplit les creux et les canyons).
                float hf = _PW_HeightFog.z * saturate(exp(-(i.positionWS.y - _PW_HeightFog.x) * _PW_HeightFog.y));
                float dist = length(_WorldSpaceCameraPos - i.positionWS);
                hf *= saturate(dist / max(_PW_HeightFog.w, 1.0));
                col = lerp(col, _PW_HeightFogColor.rgb, hf);

                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            // CommonMaterial.hlsl définit LerpWhiteTo, requis par Shadows.hlsl (sinon erreur sur WebGL / GLES3).
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float4 vertShadow(A v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - ws);
            #else
                float3 ld = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, ld));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return cs;
            }

            half4 fragShadow() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float4 vertDepth(A v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformObjectToHClip(v.positionOS.xyz);
            }

            half4 fragDepth() : SV_Target { return 0; }
            ENDHLSL
        }

        // Nécessaire pour le SSAO de URP (fortement recommandé pour le look RoR2).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull Back

            HLSLPROGRAM
            #pragma vertex vertDN
            #pragma fragment fragDN
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            V vertDN(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 fragDN(V i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(n);
                float2 r = saturate(oct * 0.5 + 0.5);
                return half4(PackFloat2To888(r), 0);
            #else
                return half4(n, 0);
            #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
