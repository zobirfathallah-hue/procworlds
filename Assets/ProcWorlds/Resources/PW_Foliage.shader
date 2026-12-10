// ProcWorlds/Foliage : modèles de végétation (arbres, buissons, fleurs, rochers) issus de packs CC0.
// Texture * teinte, découpe alpha (feuilles), double face, vent par hauteur au-dessus de l'origine de l'objet,
// éclairage toon doux identique au terrain (plancher d'ombre, translucidité), brouillards de distance et de hauteur.
Shader "ProcWorlds/Foliage"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.45
        _Wind ("Wind", Float) = 0
        _WindHeight ("Wind Reference Height", Float) = 8
        _Flutter ("Leaf Flutter", Float) = 0
        _Translucency ("Translucency", Float) = 0.4
        _UpNormal ("Normal toward up", Range(0,1)) = 0.3
        _RampSoftness ("Ramp Softness", Range(0.001,1)) = 0.25
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Tint;
            half _Cutoff;
            float _Wind;
            float _WindHeight;
            float _Flutter;
            half _Translucency;
            half _UpNormal;
            half _RampSoftness;
            float _Cull;
        CBUFFER_END

        float3 PW_ApplyWind(float3 ws)
        {
            float4x4 om = GetObjectToWorldMatrix();
            float3 origin = float3(om._m03, om._m13, om._m23);
            float h = max(0.0, ws.y - origin.y) / max(_WindHeight, 0.01);
            float t = _Time.y;
            float phase = origin.x * 0.11 + origin.z * 0.07;
            float sway = sin(t * 1.1 + phase) * 0.6 + sin(t * 0.43 + phase * 1.7) * 0.4;
            float gust = sin(t * 0.37 + origin.x * 0.021 - origin.z * 0.017) * 0.5 + 0.5;
            float bend = h * h * _Wind * (0.4 + gust);
            ws.xz += float2(0.8, 0.45) * sway * bend;
            // Frémissement des feuilles (petit, haute fréquence, dépend de la position du sommet).
            float fl = sin(t * 5.3 + ws.x * 1.7 + ws.y * 2.3 + ws.z * 1.3) * _Flutter * saturate(h);
            ws += float3(fl, fl * 0.5, fl * 0.7);
            return ws;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 _PW_ShadowTint;
            half4 _PW_AmbSky;
            half4 _PW_AmbEquator;
            half4 _PW_AmbGround;
            half4 _PW_HeightFogColor;
            float4 _PW_HeightFog;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 ws = PW_ApplyWind(TransformObjectToWorld(v.positionOS.xyz));
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                clip(tex.a - _Cutoff);
                half3 albedo = tex.rgb * _Tint.rgb;

                float3 n = normalize(i.normalWS);
                n = IS_FRONT_VFACE(face, n, -n);
                n = normalize(lerp(n, float3(0, 1, 0), _UpNormal));

                Light L = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = dot(n, L.direction);
                float lit = (smoothstep(0.0, _RampSoftness, ndl) * 0.85 + saturate(ndl) * 0.15) * L.shadowAttenuation;
                half3 amb = n.y > 0 ? lerp(_PW_AmbEquator.rgb, _PW_AmbSky.rgb, n.y) : lerp(_PW_AmbEquator.rgb, _PW_AmbGround.rgb, -n.y);
                half3 shadowCol = max(amb * _PW_ShadowTint.rgb, half3(0.32, 0.32, 0.4));
                half3 col = albedo * lerp(shadowCol, amb * 0.35 + L.color, lit);

                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float back = saturate(dot(-V, L.direction));
                col += albedo * L.color * pow(back, 4.0) * _Translucency * L.shadowAttenuation;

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
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]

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

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V vertShadow(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = PW_ApplyWind(TransformObjectToWorld(v.positionOS.xyz));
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
                o.positionCS = cs;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 fragShadow(V i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V vertDepth(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(PW_ApplyWind(TransformObjectToWorld(v.positionOS.xyz)));
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 fragDepth(V i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
