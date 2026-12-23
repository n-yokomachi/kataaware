// 海と湖の面。日や月の照り返しを、波の一つずつのきらめきで描く。
//
// URP の Lit の艶では、平らな面の照り返しが丸い光の溜まりが一つになり、向きの合う所にしか出ない。
// 実際の水面は小さな波の面の集まりで、日の方へ向いた面だけが光るので、光の粒が日の方へ帯になって散る。
// ここでは波の面の傾きの散らばりを正規分布とみなし、目と日の向きから「光るのに要る傾き」を出して、
// その傾きの面がある割合だけ、升目の一つずつを点けたり消したりする。
//
// 升目は遠いほど大きくする（横は距離に、奥行きは距離の二乗に比例）。粗い画面の画素とだいたい同じ大きさになり、
// 遠くが砂嵐にならない。
//
// 面は遠景の入れ物に置いた動かない一枚で、波の絵と升目のほうを道と一緒に流す（_HaRoad。DriveWorld が書く）。
// 道と一緒に動く区切りに載せると、区切りの無い後ろの窓の側で海が切れて、下に空が見える
Shader "HalfAware/Sea"
{
    Properties
    {
        _BaseMap ("細かい波の明暗", 2D) = "white" {}
        // 色はどれもリニアの値
        _Deep ("見下ろした水の色", Vector) = (0.004, 0.05, 0.12, 0)
        _Mirror ("水平に近い所に映る空の色。w は映る強さ", Vector) = (0.23, 0.45, 0.79, 0.55)
        _Rough ("波の面の傾きの散らばり。大きいほどきらめきが広がる", Range(0.005, 0.3)) = 0.1
        _Fill ("いちばん光る所で、点いている升の割合", Range(0, 1)) = 0.42
        _Glint ("きらめき一つの明るさ。日の色に掛ける", Range(0, 8)) = 1.5
        _Sheen ("きらめきの下の、均した照り返し", Range(0, 1)) = 0.06
        _Grain ("きらめき一つの大きさ", Range(0.5, 6)) = 1.6
        _Pace ("点いたり消えたりする速さ", Range(0, 3)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Sea"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _LIGHT_COOKIES

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Deep;
                float4 _Mirror;
                float _Rough;
                float _Fill;
                float _Glint;
                float _Sheen;
                float _Grain;
                float _Pace;
            CBUFFER_END

            // 走った距離。m
            float _HaRoad;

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

            float2 Chance(float2 cell)
            {
                // 升の番号が大きいと sin の精度が落ちるので、折り返してから引く
                cell = fmod(cell, 509.0);
                float2 p = float2(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 to = i.positionWS - _WorldSpaceCameraPos;
                float far = max(length(to), 0.5);
                float3 view = -to / far;
                Light sun = GetMainLight();
                float3 shine = sun.color;
            #if defined(_LIGHT_COOKIES)
                shine *= SampleMainLightCookie(i.positionWS);
            #endif

                float graze = pow(1.0 - saturate(view.y), 5.0) * _Mirror.w;
                float2 at = float2(i.positionWS.x, i.positionWS.z + _HaRoad);
                // 波の筋は近くだけ。遠くは 1 画素に筋が何本も入って砂嵐になるので、絵の平均に均す
                float3 wave = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, at * _BaseMap_ST.xy).rgb, 0.73, saturate(far * 0.03 - 0.2));
                float3 col = lerp(_Deep.rgb, _Mirror.rgb, graze) * wave;

                // 日を目へ返すのに要る、波の面の傾き
                float3 facet = view + sun.direction;
                float2 slope = facet.xz / max(facet.y, 0.05);
                float many = exp(-dot(slope, slope) / _Rough);

                // 日の方位に沿った升目
                float2 along = normalize(sun.direction.xz + float2(1e-4, 0.0));
                float2 place = float2(dot(at, along), dot(at, float2(along.y, -along.x)));
                // 画素一つが面の上で占める大きさ。縦の画角 70 度、360 行のとき 0.0039
                float grain = 0.0039 * _Grain;
                float wide = exp2(floor(log2(far * grain)));
                float deep = exp2(floor(log2(max(far * far * grain * 0.7 / max(to.y * -1.0, 0.5), 0.1))));
                float2 dice = Chance(floor(place / float2(deep, wide)) + log2(wide) * 7.0);
                float phase = frac(dice.y + _Time.y * _Pace * (0.4 + dice.x));
                float duty = max(many * _Fill, 1e-4);
                float spark = saturate((duty - phase) / (duty * 0.5));

                col += shine * (many * _Sheen + spark * _Glint);
                // 一枚が目の後ろまで続くので、霧は頂点ではなく画素ごとに出す
                float ahead = max(-TransformWorldToView(i.positionWS).z - _ProjectionParams.y, 0.0);
                return half4(MixFog(col, ComputeFogFactorZ0ToFar(ahead)), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half DepthFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
