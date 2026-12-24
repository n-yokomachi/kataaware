// 黒い石の天板に映る、点いた画面の照り返し。
//
// 部屋の映り込みの絵（キューブマップ）は遠くの景色として引くので、机のすぐ上にある画面は
// 正しい所に映らない。画面の板の置き場と向きを受け取り、目からの線を天板で折り返して、
// 当たった画面の色をフレネルの強さで加算する。目を動かすと照り返しも天板の上を滑る。
// 石のわずかな粗さの分、画面から離れるほど縁がにじみ、縦へ長く伸びる
Shader "HalfAware/DeskSheen"
{
    Properties
    {
        _Gain ("照り返しの強さ", Range(0, 8)) = 3
        _Blur ("にじみの幅（画面までの1 mあたりのm）", Range(0.01, 1)) = 0.16
        _Stretch ("にじみの縦の伸び", Range(1, 6)) = 2.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "DeskSheen"
            Blend One One
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // DeskSheen.cs の Most と揃える
            #define SCREENS 5

            CBUFFER_START(UnityPerMaterial)
                float _Gain;
                float _Blur;
                float _Stretch;
            CBUFFER_END

            // 画面ごとの面の真ん中、右の向きと半分の幅、上の向きと半分の高さ、表の向き
            float4 _SheenAt[SCREENS];
            float4 _SheenRight[SCREENS];
            float4 _SheenUp[SCREENS];
            float4 _SheenFront[SCREENS];
            // 画面の色（リニア）
            float4 _SheenLight;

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

            half4 Frag(Varyings i) : SV_Target
            {
                float3 eye = normalize(i.positionWS - _WorldSpaceCameraPos);
                float3 ray = float3(eye.x, abs(eye.y), eye.z);
                float seen = 0;
                for (int k = 0; k < SCREENS; k++)
                {
                    float3 from = i.positionWS - _SheenAt[k].xyz;
                    float ahead = dot(from, _SheenFront[k].xyz);
                    float toward = -dot(ray, _SheenFront[k].xyz);
                    // 画面の裏にいるか、裏の側へ折り返すなら映らない
                    float faces = step(1e-3, ahead) * step(1e-3, toward);
                    float reach = ahead / max(toward, 1e-3);
                    float3 hit = from + ray * reach;
                    float2 inside = float2(_SheenRight[k].w - abs(dot(hit, _SheenRight[k].xyz)), _SheenUp[k].w - abs(dot(hit, _SheenUp[k].xyz)));
                    float soft = max(_Blur * reach, 0.01);
                    float2 cover = smoothstep(-0.5, 0.5, inside / float2(soft, soft * _Stretch));
                    // 隣り合う画面のにじみは重なるので足す。大きい方だけを採ると、継ぎ目に暗い筋が立つ
                    seen += cover.x * cover.y * faces;
                }
                float miss = 1 - abs(eye.y);
                float fresnel = 0.04 + 0.96 * miss * miss * miss * miss * miss;
                return half4(_SheenLight.rgb * (min(seen, 1) * fresnel * _Gain), 1);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
