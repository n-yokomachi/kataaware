// 村の庭の花と葉の札。絵（VillageFlora.png のアトラス）が色と形を持ち、α で抜く。
//
// **札は裏表を描き、法線は裏返さない。** 札は交差させて株にしているので、どちらの面も
// 見える。URP の Lit を両面にすると裏の面で法線が逆を向き、日の側の株の半分が暗く沈んで
// 札の継ぎ目が見える。法線は組み立て（Bank.AtlasCard）が上へ倒して渡すので、そのまま使う。
//
// 光は日（影を受ける）と環境光だけ。回り込み（_Wrap）で日の裏も沈みきらないようにし、
// 夕方の低い日に透ける花びらの明るみを _Glow で足す。日陰の葉は空の光を透かして地面や壁ほど暗くならないので、
// 環境光を _SkyLift の分だけ足す（低い朝日と夕日の長い影の中で、花の縁が紺の塊に沈まないように）。
// 霧は URP の霧（ExponentialSquared）を掛ける。
// 影を落とす pass も持つ。低い日の長い影が芝に落ちないと、花の縁が芝の上に浮いて見える
//
// **風に揺れる**（村の設計書 7 節）。札の頂点を、根からの高さ（uv1。Bank.Rooted）に応じて横へずらす。
// 根元（uv1.y が 0）は動かさず、先ほど大きく（割合の二乗）。揺れの幅は背の高さで伸ばすが 1.4 m で頭打ちにして、
// 木の樹冠（背 3 m 余り）が大きく振れないようにする。位相は頂点の水平の位置から引く
// （同じ株の根と先は同じ位置なので揃い、隣の株とはずれる）。ゆっくりした揺れに、速く小さな揺れを重ねる。
// 計算は頂点だけで、絵の読み足しは無い。影と深さの pass も同じだけずらす。
// 時刻は _Time.y に、全体の値 _FloraShift を足す。エディタで時刻を変えて撮り比べるのに使う
//
// **木漏れ日。** 葉の札は二重三重に重ねてあるので、影の絵ではどの札の隙間も別の札が塞ぎ、
// アーチの中の道は一様な陰になっていた。本物の葉の重なりは、日の向きに抜けた細い隙間がいくつも残り、
// 地面に丸い日の斑が落ちる。影を落とす pass だけ、日の向きに沿った丸い抜けを開ける（Dapple）。
// 抜けの位置は日に垂直な面の座標で決めるので、重なった札のどれも同じ所が抜け、日がまっすぐ通る。
// 抜けは葉の揺れに合わせてゆっくり動き、開いたり閉じたりする。灯りも絵も増えない。
// 根元の低い草花まで抜けると足元の影が消えるので、地面から _DappleFrom より上の葉だけに開ける
//
// 抜けを通った日は、アーチの内側の花と葉にも当たる。頭の上の灯り（ArchDapple）は道と人だけを照らし、葉の札は
// 灯りを受けないので、同じ抜けの式から日の当たる所を求めて足す（ArchSun）。道の斑と花の上の斑は一本の光で繋がる
//
// **日に透ける葉。** 日を背にした葉は、目の側から見ると明るく透けて色が濃くなる。日の方を向いて
// 見るほど強く足す（_Through）
Shader "HalfAware/Foliage"
{
    Properties
    {
        _BaseMap ("花と葉のアトラス", 2D) = "white" {}
        _BaseColor ("色", Color) = (1, 1, 1, 1)
        _Cutoff ("α を抜く閾値", Range(0, 1)) = 0.5
        _Wrap ("光の回り込み", Range(0, 1)) = 0.5
        _Glow ("日に透ける明るみ", Range(0, 1)) = 0.25
        _Shade ("根元の陰り。uv1.y が 0 の所でこれだけ暗くする", Range(0, 1)) = 0.35
        _Sway ("揺れの幅。背 1 m の株の先が振れる距離（m）", Range(0, 0.3)) = 0.07
        _SwayRate ("ゆっくりした揺れの速さ（ラジアン/秒）", Range(0, 6)) = 1.3
        _SkyLift ("日陰の葉に透ける空の明るみ。環境光をこれだけ足す", Range(0, 1)) = 0
        _Through ("日を背にした葉が透けて明るむ量", Range(0, 3)) = 1.1
        _Dapple ("木漏れ日の抜けの広さ。0 で抜けない", Range(0, 1.6)) = 1
        _DappleFrom ("抜けを開け始める高さ（m）", Range(0, 3)) = 0.7
        _DappleScale ("抜けの大きさの倍率。高い樹冠ほど大きく", Range(0.5, 6)) = 1
        [Toggle] _DappleRide ("抜けを物と一緒に動かす。道と一緒に流れる木に使う", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half _Wrap;
            half _Glow;
            half _Shade;
            half _Sway;
            half _SwayRate;
            half _SkyLift;
            half _Through;
            half _Dapple;
            half _DappleFrom;
            half _DappleScale;
            half _DappleRide;
        CBUFFER_END

        // 全体の時刻のずらし。撮り比べの道具が Shader.SetGlobalFloat で書く
        float _FloraShift;

        // アーチの中へ落ちる日（ArchSun.cs が書く）。位置と、w はアーチがあるか。色は強さを掛けたリニアの値。
        // 箱は世界の座標をアーチの中の -1〜1 へ移す
        float4 _HaArchAt;
        float4 _HaArchHue;
        float4x4 _HaArchBox;

        // 風の向き（水平）。西南西から東北東へ
        static const float2 FloraWind = float2(0.93, 0.37);

        // 札の頂点を揺らす。root は uv1（根からの高さ m、株の背に対する割合）
        float3 FloraSway(float3 world, float2 root)
        {
            float f = saturate(root.y);
            float bend = min(max(root.x, 0.0), 1.4) * f * f;
            float t = _Time.y + _FloraShift;
            float phase = sin(world.x * 0.83) * 2.1 + sin(world.z * 0.91 + world.x * 0.37) * 2.3;
            float slow = sin(t * _SwayRate + phase);
            float fast = sin(t * _SwayRate * 3.7 + phase * 1.9);
            float along = _Sway * (slow + 0.35 * fast);
            float across = _Sway * 0.35 * sin(t * _SwayRate * 1.7 + phase * 1.3);
            float2 d = FloraWind * along + float2(-FloraWind.y, FloraWind.x) * across;
            return world + float3(d.x, 0.0, d.y) * bend;
        }

        float3 Chance(float2 cell)
        {
            float3 p = float3(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)), dot(cell, float2(419.2, 371.9)));
            return frac(sin(p) * 43758.5453);
        }

        // 升目に一つずつ置いた丸い抜けの、中なら負。many は抜けのある升の割合、radius は半径（m）の下と上
        float Gaps(float2 at, float cell, float many, float2 radius, float t)
        {
            float2 g = at / cell;
            float2 id = floor(g);
            float3 h = Chance(id);
            if (h.z > many) return 1.0;
            float r = lerp(radius.x, radius.y, h.x * h.x);
            // 隣の升へはみ出すと円が切れるので、動ける幅は升の余りまで
            float room = max(cell * 0.5 - r, 0.0);
            float phase = h.y * 6.283;
            float2 sway = float2(sin(t * 0.9 + phase), sin(t * 0.7 + phase * 1.7)) * 0.012;
            float2 centre = (id + 0.5) * cell + clamp((h.xy - 0.5) * 2.0 * room + sway, -room, room);
            float open = 0.86 + 0.14 * sin(t * 1.3 + phase * 2.3);
            return length(at - centre) - r * open;
        }

        // 頭の上の灯り from から world を通る光の線を、地面（高さ 0）まで延ばした所の座標。xy を z で割って使う
        float3 HoleUnder(float3 world, float3 from)
        {
            float fall = max(from.y - world.y, 0.01);
            return float3(from.xz * fall + (world.xz - from.xz) * from.y, fall);
        }

        // 座標 at の抜けの、中なら負。木漏れ日の抜けは小さい物と大きい物を重ねる
        float Holes(float2 at, float t)
        {
            return min(Gaps(at, 0.21, 0.62, float2(0.022, 0.075), t),
                       Gaps(at + 5.3, 0.63, 0.30, float2(0.09, 0.17), t));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 root : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogCoord : TEXCOORD3;
                float high : TEXCOORD4;
            };

            // アーチの内側の花と葉に落ちる日の斑
            half3 ArchSun(float3 world, half3 n)
            {
                if (_HaArchAt.w < 0.5) return 0.0;
                float3 at = abs(mul(_HaArchBox, float4(world, 1.0)).xyz);
                half inside = saturate((1.0 - max(at.x, max(at.y, at.z))) * 6.0);
                if (inside <= 0.0) return 0.0;
                float3 hole = HoleUnder(world, _HaArchAt.xyz);
                half open = smoothstep(0.012, -0.012, Holes(hole.xy / hole.z / _DappleScale, _Time.y + _FloraShift));
                float3 to = _HaArchAt.xyz - world;
                float far = dot(to, to);
                half facing = saturate((dot(n, to) * rsqrt(far) + _Wrap) / (1.0 + _Wrap));
                return _HaArchHue.rgb * (inside * open * facing / far);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = FloraSway(TransformObjectToWorld(v.positionOS.xyz), v.root);
                o.positionWS = world;
                o.positionCS = TransformWorldToHClip(world);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogCoord = ComputeFogFactor(o.positionCS.z);
                o.high = v.root.y;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(tex.a - _Cutoff);
                half3 n = normalize(i.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(shadowCoord);
            #if defined(_LIGHT_COOKIES)
                // 雲の影（CloudShade）
                sun.color *= SampleMainLightCookie(i.positionWS);
            #endif
                half ndl = dot(n, sun.direction);
                half wrapped = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                half lit = sun.shadowAttenuation * sun.distanceAttenuation;
                half3 albedo = tex.rgb * _BaseColor.rgb;
                // 根元ほど暗い。株の中へ光が届かない
                half deep = lerp(1.0 - _Shade, 1.0, saturate(i.high));
                half3 col = albedo * deep * (SampleSH(n) * (1.0 + _SkyLift) + sun.color * lit * (wrapped + _Glow * (1.0 - wrapped)));
                col += albedo * deep * ArchSun(i.positionWS, n);
                // 日を背にして透ける分。葉を抜けた光は色が濃くなるので、色を重ねて掛ける
                half against = saturate(dot(normalize(i.positionWS - GetCameraPositionWS()), sun.direction));
                against *= against;
                col += albedo * albedo * sun.color * (lit * _Through * deep * against * against);
                col = MixFog(col, i.fogCoord);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowIn
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 root : TEXCOORD1;
            };

            struct ShadowOut
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float high : TEXCOORD1;
                float3 hole : TEXCOORD2;
            };

            // 抜けの位置を決める座標（xy を z で割る）。同じ光の線の上ではどの高さでも同じ値になる。
            // 日は、日に垂直な面の座標。頭の上の灯り（アーチの上の ArchDapple）は、線を地面まで延ばした所の座標
            float3 HoleAt(float3 world, float3 toLight)
            {
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                return HoleUnder(world, _LightPosition);
            #else
                float3 side = normalize(cross(float3(0.0, 1.0, 0.0), toLight) + float3(1e-4, 0.0, 0.0));
                float3 up = cross(toLight, side);
                float3 from = world - UNITY_MATRIX_M._m03_m13_m23 * _DappleRide;
                return float3(dot(from, side), dot(from, up), 1.0);
            #endif
            }

            // 木漏れ日の抜け
            void Dapple(float3 hole, float world)
            {
                float2 at = hole.xy / hole.z / _DappleScale;
                float t = _Time.y + _FloraShift;
                float gap = Holes(at, t);
                float high = smoothstep(_DappleFrom, _DappleFrom + 0.5, world);
                // _Dapple を 1 より下げると円が縮み、0 で消える
                clip(gap + (1.0 - _Dapple * high) * 0.18);
            }

            ShadowOut ShadowVert(ShadowIn v)
            {
                ShadowOut o;
                float3 world = FloraSway(TransformObjectToWorld(v.positionOS.xyz), v.root);
                float3 normal = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 toLight = normalize(_LightPosition - world);
            #else
                float3 toLight = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(world, normal, toLight));
                o.high = world.y;
                o.hole = HoleAt(world, toLight);
            // 平行光だけ、影の箱の手前へ出た物を手前の面へ寄せる。
            // スポット光と点光は w で割る前の奥行きなので、寄せると影の深さが壊れて光が当たらなくなる
            #if !_CASTING_PUNCTUAL_LIGHT_SHADOW
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
            #endif
                o.positionCS = cs;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 ShadowFrag(ShadowOut i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                Dapple(i.hole, i.high);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct DepthIn
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 root : TEXCOORD1;
            };

            struct DepthOut
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            DepthOut DepthVert(DepthIn v)
            {
                DepthOut o;
                o.positionCS = TransformWorldToHClip(FloraSway(TransformObjectToWorld(v.positionOS.xyz), v.root));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half DepthFrag(DepthOut i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
