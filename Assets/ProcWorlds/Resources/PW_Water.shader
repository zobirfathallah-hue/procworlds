// ProcWorlds/Water : eau stylisée. Couleur selon la profondeur (texture de profondeur URP), liseré d'écume
// animé sur les berges, ondulations procédurales, reflet du ciel (Fresnel) et scintillement du soleil.
Shader "ProcWorlds/Water"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.35,0.8,0.85,0.55)
        _Deep ("Deep", Color) = (0.08,0.25,0.45,0.92)
        _Foam ("Foam", Color) = (0.92,1,1,1)
        _SkyColor ("Sky Reflection", Color) = (0.7,0.8,0.95,1)
        _DepthRange ("Depth Range (m)", Float) = 6
        _FoamWidth ("Foam Width (m)", Float) = 0.9
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow;
                half4 _Deep;
                half4 _Foam;
                half4 _SkyColor;
                float _DepthRange;
                float _FoamWidth;
            CBUFFER_END

            float _PW_WaveAmp;

            // Même houle que WaterWaves.cs (la physique et le rendu restent synchronisés).
            float Wave(float2 p, float t)
            {
                return _PW_WaveAmp * (0.55 * sin(p.x * 0.21 + p.y * 0.07 + t * 1.1)
                                    + 0.30 * sin(-p.x * 0.09 + p.y * 0.27 + t * 1.6)
                                    + 0.15 * sin(p.x * 0.45 - p.y * 0.38 + t * 2.3));
            }
            float2 WaveGrad(float2 p, float t)
            {
                float a = _PW_WaveAmp;
                float c1 = cos(p.x * 0.21 + p.y * 0.07 + t * 1.1) * 0.55;
                float c2 = cos(-p.x * 0.09 + p.y * 0.27 + t * 1.6) * 0.30;
                float c3 = cos(p.x * 0.45 - p.y * 0.38 + t * 2.3) * 0.15;
                return a * float2(c1 * 0.21 - c2 * 0.09 + c3 * 0.45, c1 * 0.07 + c2 * 0.27 - c3 * 0.38);
            }

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float VNoise2(float2 p)
            {
                float2 i = floor(p); float2 f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + float2(1, 1)), f.x), f.y);
            }
            float Ripples(float2 p, float t)
            {
                return VNoise2(p * 0.35 + float2(t * 0.12, t * 0.05)) * 0.6 + VNoise2(p * 0.9 - float2(t * 0.08, -t * 0.15)) * 0.4;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionWS.y += Wave(o.positionWS.xz, _Time.y);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float depth = max(0.0, sceneEye - i.screenPos.w);

                // Normale ondulée (dérivées du bruit).
                float2 p = i.positionWS.xz;
                float e = 0.15;
                float h0 = Ripples(p, t), hx = Ripples(p + float2(e, 0), t), hz = Ripples(p + float2(0, e), t);
                float2 wg = WaveGrad(p, t);
                float3 n = normalize(float3((h0 - hx) * 2.2 - wg.x * 3.0, 1.0, (h0 - hz) * 2.2 - wg.y * 3.0));

                float d01 = saturate(depth / _DepthRange);
                half4 col = lerp(_Shallow, _Deep, smoothstep(0.0, 1.0, d01));

                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fres = pow(1.0 - saturate(dot(n, V)), 4.0);
                col.rgb = lerp(col.rgb, _SkyColor.rgb, fres * 0.65);
                col.a = max(col.a, fres * 0.9);

                Light L = GetMainLight();
                col.rgb *= lerp(0.75, 1.05, saturate(L.direction.y * 2.0));
                float3 H = normalize(L.direction + V);
                float spec = pow(saturate(dot(n, H)), 220.0);
                col.rgb += L.color * step(0.5, spec) * 0.9;

                // Écume des berges : bandes animées qui s'estompent avec la profondeur.
                float foamEdge = 1.0 - saturate(depth / _FoamWidth);
                float bands = step(0.55, frac(depth / _FoamWidth * 1.5 - t * 0.35 + VNoise2(p * 0.6) * 0.6));
                float foam = saturate(step(0.82, foamEdge) + bands * foamEdge * 0.85);
                col = lerp(col, _Foam, foam);

                col.rgb = MixFog(col.rgb, i.fogFactor);
                return col;
            }
            ENDHLSL
        }
    }
}
