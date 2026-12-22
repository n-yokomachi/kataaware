// 空気の中の光の筋。日の差す所に置いた箱の中を、目から画素の向きへ刻んで進み、
// 刻みごとに日の影の絵を読んで、日の当たっている長さだけ明るくする。
//
// 筋の形は影の絵がそのまま決める。窓の桟・カーテン・葉の隙間（HalfAware/Foliage の木漏れ日の抜け）が
// 影を落とした形どおりに筋が割れ、葉が揺れれば筋も動く。板を立てて描く筋と違い、横から見ても
// 中へ入っても破れない。
//
// 箱の裏の面だけを描く（Cull Front）。箱の中に入っても筋が消えない。
// 物に隠れる所は深さの絵で止める。深さの絵はふだん作っていないので、置く側（SunAir）がカメラへ頼む。
//
// 刻みの数は粗い。3D は縦 216 画素ほどで描くので、刻みの頭を画素ごとにずらす（網目の雑音）だけで
// 縞は見えず、画面の網（Ps1 のディザ）に混ざる
Shader "HalfAware/SunShaft"
{
    Properties
    {
        [HDR] _Tint ("色。日の色に掛ける", Color) = (1, 1, 1, 1)
        _Density ("空気の濃さ。1 m で返す光の割合", Range(0, 1)) = 0.12
        _Forward ("日の方を向いたときだけ光る度合い。0 でどの向きでも同じ", Range(0, 1)) = 0.6
        _Edge ("箱の縁で薄める幅。箱の半分に対する割合", Range(0.01, 1)) = 0.35
        _Drift ("空気のむら", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }

        Pass
        {
            Name "SunShaft"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Density;
                half _Forward;
                half _Edge;
                half _Drift;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            // この位置に日が当たっているか。影の絵を 1 回だけ読む
            half Lit(float3 p)
            {
                float4 at = TransformWorldToShadowCoord(p);
                half lit = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, at.xyz);
                return BEYOND_SHADOW_FAR(at) ? 1.0h : lit;
            }

            half4 Frag(Varyings i) : SV_Target
            {
            #if !defined(_MAIN_LIGHT_SHADOWS) && !defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                return 0;
            #else
                float3 eye = GetCameraPositionWS();
                float3 ray = normalize(i.positionWS - eye);

                // 箱に入る所と出る所。物の座では箱は一辺 1 の立方体。向きは伸び縮みさせたまま使うので、t は世界の m
                float3 from = TransformWorldToObject(eye);
                float3 dir = TransformWorldToObjectDir(ray, false);
                dir = abs(dir) < 1e-5 ? 1e-5 : dir;
                float3 a = (-0.5 - from) / dir;
                float3 b = (0.5 - from) / dir;
                float3 lo = min(a, b);
                float3 hi = max(a, b);
                float enter = max(max(max(lo.x, lo.y), lo.z), 0.0);
                float leave = min(min(hi.x, hi.y), hi.z);

                // 物の手前で止める
                float2 uv = i.positionCS.xy / _ScaledScreenParams.xy;
                float deep = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                leave = min(leave, deep / max(dot(ray, -UNITY_MATRIX_V[2].xyz), 1e-3));
                float span = leave - enter;
                if (span <= 0.001) return 0;

                const int count = 14;
                float stride = span / count;
                float jitter = InterleavedGradientNoise(i.positionCS.xy, 0);
                half sum = 0;
                for (int k = 0; k < count; k++)
                {
                    float t = enter + (k + jitter) * stride;
                    float3 p = eye + ray * t;
                    float3 q = saturate((1.0 - abs(from + dir * t) * 2.0) / _Edge);
                    half edge = q.x * q.y * q.z;
                    // 空気のむら。ゆっくり流れる
                    float3 w = p * 1.7 + float3(_Time.y * 0.05, -_Time.y * 0.03, _Time.y * 0.04);
                    half thick = 1.0 + _Drift * sin(w.x + 1.3 * sin(w.z)) * sin(w.y * 1.4 + sin(w.x * 0.7));
                    sum += Lit(p) * edge * thick;
                }
                half seen = 1.0 - exp(-sum * stride * _Density);

                // 日の方を向くほど明るい
                half toward = saturate(dot(ray, _MainLightPosition.xyz));
                toward *= toward;
                half facing = lerp(1.0, 0.25 + 2.2 * toward * toward, _Forward);
                return half4(_MainLightColor.rgb * _Tint.rgb * (seen * facing), 1.0);
            #endif
            }
            ENDHLSL
        }
    }

    Fallback Off
}
