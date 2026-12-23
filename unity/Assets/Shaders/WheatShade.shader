// 道の際の麦が落とす影。影の絵だけを描き、画面には何も描かない。
//
// 低い朝の日は麦の列を横から抜けるので、道の右半分には穂の影が並ぶ。
// Wheat.shader の側に影のパスを持たせると、畑ぜんたいの株が影の絵に何度も描かれる。
// 道に届くのは際の四列だけなので、その四列だけの mesh に、このシェーダーのマテリアルを付ける。
// 揺れの式と値は麦と同じ（Wheat.hlsl。マテリアルは麦の写し）
Shader "HalfAware/WheatShade"
{
    Properties
    {
        _BaseMap ("株の絵", 2D) = "grey" {}
        _Cutoff ("α を抜く閾値", Range(0, 1)) = 0.34
        _BaseColor ("根元の色", Color) = (0.60, 0.46, 0.17, 1)
        _TipColor ("穂先の色", Color) = (0.86, 0.72, 0.34, 1)
        _DetailDeep ("絵の明暗の効き", Range(0, 2)) = 0.38
        _DetailFade ("遠くで明暗を均す割合", Range(0, 1)) = 0.86
        _FarFill ("遠くで株の隙間を埋める量", Range(0, 1)) = 0.22
        _FarFrom ("均しはじめる距離。m", Float) = 6
        _FarTo ("均し切る距離。m", Float) = 45
        _FarGroundGain ("遠くの地の持ち上げ", Range(1, 3)) = 2.15
        _FarCropGain ("遠くの株の落とし", Range(0.5, 1)) = 0.92
        _Wrap ("光の回り込み", Range(0, 1)) = 0.6
        _Glow ("穂が透かす光", Range(0, 1)) = 0.32
        _Canopy ("上を向いた面が受ける光", Range(0, 1)) = 0.35
        _Rooted ("株として塗るか", Float) = 1
        _GroundHigh ("地のときの穂先寄り", Range(0, 1)) = 0.75
        _SwayAmp ("穂先の振れ幅。m", Range(0, 0.5)) = 0.17
        _SwayFlutter ("細かい震えの割合", Range(0, 1)) = 0.32
        _SwayAcross ("x 方向の波数。rad/m", Float) = 0.44
        _SwayAlong ("z 方向の波数。rad/m", Float) = 0.62831853
        _SwayRate ("波の進む速さ。rad/s", Float) = 2.2
        _SwayFlutterRate ("細かい震えの速さ。rad/s", Float) = 5.2
        _SwayHigh ("重みが 1 に届く高さ。m", Float) = 1.5
        _SwaySide ("z 方向の振れの割合", Range(0, 1)) = 0.4
        _GustDeep ("風のむらの深さ", Range(0, 1)) = 0.45
        _GustAcross ("むらの x 方向の波数。rad/m", Float) = 0.11
        _GustAlong ("むらの z 方向の波数。rad/m", Float) = 0.31415927
        _GustRate ("むらの進む速さ。rad/s", Float) = 0.85
        _GustSlant ("斜めの波の取り分", Range(0, 1)) = 0.60
        _GustRoll ("道と平行な長い波の取り分", Range(0, 1)) = 0.40
        _RollAcross ("長い波の波数。_GustAcross に対する割合", Float) = 0.80
        _RollRate ("長い波の速さ。_GustRate に対する割合", Float) = -0.45
        _ShadeDeep ("むらが明るさを動かす深さ", Range(0, 0.5)) = 0.22
        _MistColor ("靄の色", Color) = (0.82, 0.80, 0.75, 1)
        _MistDeep ("靄の溜まりの濃さ。1/m", Float) = 0.0105
        _MistTop ("靄が消える高さ。m", Float) = 3.4
        _SunHaze ("日の方の靄の光。リニア", Vector) = (0, 0, 0, 0)
        _Through ("逆光の穂の透け", Range(0, 2)) = 0
        _SwayShift ("時刻のずらし。秒", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadeVert
            #pragma fragment ShadeFrag

            #include "Wheat.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct ShadeIn
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 root : TEXCOORD1;
            };

            struct ShadeOut
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            ShadeOut ShadeVert(ShadeIn v)
            {
                ShadeOut o;
                float3 world = TransformObjectToWorld(Sway(v.positionOS.xyz, v.root.x * _Rooted));
                // 日から遠い側へずらして書く。穂が自分の影で縞になるのを避け、影を道の側へ寄せる
                float4 cs = TransformWorldToHClip(world - _LightDirection * 0.8);
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                o.uv = v.uv;
                return o;
            }

            half4 ShadeFrag(ShadeOut i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
