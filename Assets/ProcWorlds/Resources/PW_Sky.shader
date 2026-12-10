// ProcWorlds/Sky : skybox en dégradé (zénith / horizon / sol) + disque solaire et halo.
// L'horizon doit avoir la couleur du brouillard pour que le lointain se fonde dans le ciel.
Shader "ProcWorlds/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.24,0.43,0.69,1)
        _Horizon ("Horizon", Color) = (0.95,0.79,0.63,1)
        _Bottom ("Bottom", Color) = (0.55,0.5,0.66,1)
        _SunColor ("Sun Color", Color) = (1,0.94,0.82,1)
        _SunDir ("Sun Direction", Vector) = (0,0.5,1,0)
        _SunSize ("Sun Size", Range(0.0005,0.05)) = 0.01
        _Glow ("Glow", Float) = 0.4
        _Exponent ("Gradient Exponent", Float) = 0.55
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top;
                half4 _Horizon;
                half4 _Bottom;
                half4 _SunColor;
                float4 _SunDir;
                float _SunSize;
                float _Glow;
                float _Exponent;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            V vert(A v)
            {
                V o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;
                half3 c = y > 0 ? lerp(_Horizon.rgb, _Top.rgb, pow(saturate(y), _Exponent))
                                : lerp(_Horizon.rgb, _Bottom.rgb, pow(saturate(-y * 3.0), 0.5));
                float3 s = normalize(_SunDir.xyz);
                float sd = dot(d, s);
                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.5, sd);
                float halo = pow(saturate(sd), 12.0) * _Glow + pow(saturate(sd), 120.0) * 0.6;
                c += _SunColor.rgb * (disc * 4.0 + halo);
                c += _Horizon.rgb * _Glow * 0.25 * exp(-abs(y) * 10.0);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
