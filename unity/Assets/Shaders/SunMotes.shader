// 日の筋の中を漂う埃。日の当たっている粒だけが光り、影に入ると消える。
//
// 粒は一つの mesh にまとめた小さな四角で、位置は頂点の側で動かす。描く回数は 1 回で、
// スクリプトは毎フレーム何もしない。頂点の位置は箱の中の座（-0.5〜0.5）で、四隅が同じ値を持つ。
// 四角は画面へ向けて広げ、遠くても 1 画素より小さくしない（小さいと出たり消えたりする）
Shader "HalfAware/SunMotes"
{
    Properties
    {
        [HDR] _Tint ("色。日の色に掛ける", Color) = (1, 1, 1, 1)
        _Gain ("明るさ", Range(0, 2)) = 0.5
        _Dot ("粒の半径（m）", Range(0.0005, 0.02)) = 0.0025
        _Fall ("沈む速さ（m/秒）", Range(0, 0.2)) = 0.012
        _Roam ("漂う幅（m）", Range(0, 0.5)) = 0.10
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }

        Pass
        {
            Name "SunMotes"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Gain;
                float _Dot;
                float _Fall;
                float _Roam;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 corner : TEXCOORD0;
                float2 pick : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                float3 centre : TEXCOORD1;
                half shine : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 size = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                float t = _Time.y;
                float phase = v.pick.x * 6.283;
                float3 roam = float3(sin(t * 0.23 + phase), sin(t * 0.31 + phase * 1.7), sin(t * 0.19 + phase * 2.3)) * _Roam;
                roam.y -= t * _Fall * (0.5 + v.pick.y);
                float3 p = frac(v.positionOS.xyz + 0.5 + roam / size) - 0.5;
                o.centre = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.centre);
                float w = max(o.positionCS.w, 1e-3);
                // 画面の上下に対する半径。1 画素の 0.7 倍を下限にする
                float high = max(_Dot * (0.6 + 0.8 * v.pick.y) * abs(UNITY_MATRIX_P._m11) / w, 1.4 / _ScaledScreenParams.y);
                o.positionCS.xy += v.corner * float2(high * _ScaledScreenParams.y / _ScaledScreenParams.x, high) * w;
                o.corner = v.corner;
                // 箱の縁と、目のすぐ前では消す
                float3 q = saturate((0.5 - abs(p)) * 8.0);
                half edge = q.x * q.y * q.z;
                half close = saturate((w - 0.35) * 2.5);
                half twinkle = 0.55 + 0.45 * sin(t * (0.6 + v.pick.y) + phase * 3.1);
                o.shine = edge * close * twinkle;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
            #if !defined(_MAIN_LIGHT_SHADOWS) && !defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                return 0;
            #else
                float4 at = TransformWorldToShadowCoord(i.centre);
                half lit = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, at.xyz);
                lit = BEYOND_SHADOW_FAR(at) ? 0.0h : lit;
                half disc = saturate(1.3 - dot(i.corner, i.corner));
                half3 ray = normalize(i.centre - GetCameraPositionWS());
                half toward = saturate(dot(ray, _MainLightPosition.xyz) * 0.5 + 0.5);
                return half4(_MainLightColor.rgb * _Tint.rgb * (_Gain * lit * disc * i.shine * (0.35 + toward * toward)), 1.0);
            #endif
            }
            ENDHLSL
        }
    }

    Fallback Off
}
