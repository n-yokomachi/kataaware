// 近くで見る人物（主人公、片割れ、記憶の人、買い手）の肌と服と髪。
//
// プロパティの名前は URP の Lit に揃える（場面の道具と再生中のコードが _BaseColor や _EmissionColor を書くため）。
//
// - 光は明るい側から暗い側へ広く回り込ませる（_Wrap）。階調は段にしない
// - 照り返しは持たない。目の玉だけ、_SpecGlossMap の α（滑らかさ）が高い所に小さく光らせる（_EyeGloss）
// - 光の当たらない側は黒へ落とさず、当たっている光の色に陰の色を掛けて残す。
//   陰の色は、テクスチャの色が肌に近い所で _SkinShadeColor、ほかで _ShadeColor。
//   体のテクスチャは一枚に肌と服を持つので、マテリアルではなく画素で分ける（首や手首の継ぎ目で陰の色が変わらない）
// - 点光源とスポットライトから受ける影は _ShadowStrength まで弱める。主な光の影は弱めない（強い夕日の色が影の中の肌に残るため）
//
// - 閉じた瞼は、開いた目の折り目の影だった細い帯が瞼の全体へ引き伸ばされて、赤茶の面に縦の筋が入る。
//   その帯だけを、瞼の下がり方（_LidShut、PersonMotion が書く）に合わせて _LidColor へ替える（PersonLid）。
//   折り目から縁までの位置は _LidMap が持つ。開いた目では _LidShut が 0 なので何も替わらない
//
// - 顔のテクスチャの上唇には、閉じた口の合わせ目の暗い影が描いてある。口を開いてもその影が上唇の下半分に残り、
//   歯を見せて笑うと口ひげに見える。唇の範囲（_LipAt）の暗い所を、口の開き（_LipPart、PersonMotion が書く）に合わせて _LipColor まで明るくする（PersonLip）。
//   閉じた口では _LipPart が 0 なので、合わせ目の影が残る
//
// - 泣いている顔（_Cry、PersonMotion が書く）では、瞼のまわりと鼻を赤くし、下瞼の縁と目の玉の下に涙をためて、頬へ流す（PersonCry）。
//   涙はテクスチャに描かずに計算で引く。テクスチャの 1 画素は涙の幅より広い
//
// 髪の房のマテリアルは ShadowCaster のパスを切って使う（PersonMaterial）。房の影が顔に硬い帯で落ちるため。
// DepthNormals のパスは持たない。PC_Renderer の SSAO は深度だけから求めるので要らない
Shader "HalfAware/Person"
{
    Properties
    {
        [MainTexture] _BaseMap ("テクスチャ", 2D) = "white" {}
        [MainColor] _BaseColor ("色", Color) = (1, 1, 1, 1)
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("α で切り抜く", Float) = 0
        _Cutoff ("α を抜く閾値", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("描かない面", Float) = 2
        [Toggle] _AlphaToMask ("α を MSAA へ渡す", Float) = 0
        [HDR] _EmissionColor ("放射の色", Color) = (0, 0, 0, 1)
        _EmissionMap ("放射のテクスチャ", 2D) = "white" {}
        _SpecGlossMap ("照り返しの色と滑らかさ（α）", 2D) = "black" {}

        _Wrap ("光の回り込み", Range(0, 1)) = 0.35
        _ShadeColor ("服と髪の陰の色", Color) = (0.20, 0.22, 0.27, 1)
        _SkinShadeColor ("肌の陰の色", Color) = (0.23, 0.18, 0.165, 1)
        _ShadowStrength ("受ける影の強さ", Range(0, 1)) = 0.92
        _EyeGloss ("目の艶", Range(0, 2)) = 0.6
        [HDR] _RimColor ("縁の光の色", Color) = (1, 1, 1, 1)
        _RimStrength ("縁の光の強さ", Range(0, 1)) = 0
        _LidColor ("閉じた瞼の色（α が 0 なら替えない）", Color) = (0, 0, 0, 0)
        [NoScaleOffset] _LidMap ("瞼の位置（列ごとの R が折り目、B が縁、G が縁の下も替えるか。左半分が左の瞼）", 2D) = "black" {}
        _LidL ("左の瞼の範囲（UV の真ん中と半径）", Vector) = (0, 0, 0, 0)
        _LidR ("右の瞼の範囲（UV の真ん中と半径）", Vector) = (0, 0, 0, 0)
        [HideInInspector] _LidShut ("瞼の下がり方（x が左、y が右。0 で開いた目、1 で閉じた目）", Vector) = (0, 0, 0, 0)
        _LipColor ("開いた口の唇の色（α が 0 なら替えない）", Color) = (0, 0, 0, 0)
        _LipAt ("唇の範囲（UV の真ん中と半径）", Vector) = (0, 0, 0, 0)
        [HideInInspector] _LipPart ("口の開き（0 で閉じた口、1 で開いた口）", Float) = 0
        _CryAt ("涙の通り道（UV で、顔の真ん中・そこから下瞼の真ん中まで・下瞼の縁の高さ・流れる長さ。長さが 0 なら泣かない）", Vector) = (0, 0, 0, 0)
        _CryPool ("目の玉の下の、涙がたまる所（UV の真ん中と半径）", Vector) = (0, 0, 1, 1)
        [HideInInspector] _Cry ("泣き具合（x が目の潤み、y と z が左と右の目から流れた涙。0〜1）", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "PersonSkin.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        TEXTURE2D(_SpecGlossMap); SAMPLER(sampler_SpecGlossMap);
        TEXTURE2D(_LidMap); SAMPLER(sampler_LidMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _EmissionMap_ST;
            float4 _SpecGlossMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _ShadeColor;
            half4 _SkinShadeColor;
            half4 _RimColor;
            half4 _LidColor;
            float4 _LidL;
            float4 _LidR;
            float4 _LidShut;
            half4 _LipColor;
            float4 _LipAt;
            float4 _CryAt;
            float4 _CryPool;
            float4 _Cry;
            half _AlphaClip;
            half _Cutoff;
            half _Cull;
            half _AlphaToMask;
            half _Wrap;
            half _ShadowStrength;
            half _EyeGloss;
            half _RimStrength;
            half _LipPart;
        CBUFFER_END

        half4 PersonBase(float2 uv)
        {
            half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
        #if defined(_ALPHATEST_ON)
            clip(c.a - _Cutoff);
        #endif
            return c;
        }

        // 折り目から縁までの位置。折り目と目頭と目尻で 0 に近づき、瞼の範囲の外は 0。side は _LidMap の左半分が 0、右半分が 0.5
        half LidAt(float2 uv, float4 lid, float side)
        {
            float2 at = (uv - lid.xy) / max(lid.zw, 1e-5) * 0.5 + 0.5;
            float inside = step(max(abs(at.x - 0.5), abs(at.y - 0.5)), 0.49);
            float3 map = SAMPLE_TEXTURE2D_LOD(_LidMap, sampler_LidMap, float2(at.x * 0.5 + side, at.y), 0).rgb;
            float across = saturate((map.r - at.y) / max(map.r - map.b, 1e-3)) * smoothstep(0.0, 0.22, min(at.x, 1.0 - at.x));
            // 縁より下はまつ毛の影なので替えない。帯の高さの 1 割で消す。G が 1 の人は、縁の下の黒い線も替える
            across *= max(smoothstep(map.b, lerp(map.b, map.r, 0.1), at.y), map.g);
            return inside * smoothstep(0.0, 0.45, across);
        }

        // 閉じた瞼を肌の色へ替える割合。瞼の範囲の中だけで、下がり方に合わせて増える
        half PersonLid(float2 uv)
        {
            half2 shut = smoothstep(0.0h, 0.4h, (half2)_LidShut.xy);
            return _LidColor.a * max(LidAt(uv, _LidL, 0.0) * shut.x, LidAt(uv, _LidR, 0.5) * shut.y);
        }

        // 開いた口の上唇に残る、閉じた口の合わせ目の影を消す。_LipColor より暗い所だけを明るくするので、唇より明るい肌は替わらない
        half3 PersonLip(float2 uv, half3 base)
        {
            float2 at = (uv - _LipAt.xy) / max(_LipAt.zw, 1e-5);
            half share = _LipColor.a * _LipPart * (half)saturate((1.0 - dot(at, at)) * 3.0);
            return lerp(base, max(base, _LipColor.rgb * _BaseColor.rgb), share);
        }

        // 泣いている顔。長さはどれも、涙の流れる長さ（_CryAt.w）を 1 とした比で書く。at.y は下瞼の縁で 0、流れ切った所で -1
        half3 PersonCry(float2 uv, half3 base)
        {
            if (_CryAt.w <= 0.0 || _Cry.x + _Cry.y + _Cry.z <= 0.0) return base;
            float2 at = (uv - _CryAt.xz) / _CryAt.w;
            float side = abs(at.x) - _CryAt.y / _CryAt.w;
            // 瞼のまわりと、鼻の頭の赤み
            float2 eye = float2(side / 0.30, (at.y + 0.036) / 0.23);
            float2 nose = float2(at.x / 0.143, (at.y + 0.366) / 0.179);
            float red = max(saturate((1.0 - dot(eye, eye)) * 1.6), saturate((1.0 - dot(nose, nose)) * 1.5) * 0.7);
            base *= (half3)lerp(1.0, float3(1.0, 0.66, 0.62), red * _Cry.x);
            // 下瞼の縁と、目の玉の下にたまった涙
            float lid = side / 0.16;
            float rim = saturate(1.0 - abs(at.y - lid * lid * 0.045) / 0.02) * step(abs(side), 0.17);
            float2 pool = (uv - _CryPool.xy) / _CryPool.zw;
            float wet = max(rim * 0.8, saturate((1.0 - dot(pool, pool)) * 2.0)) * _Cry.x;
            // 頬を流れる涙。先に丸い粒、後ろに薄い筋
            float run = at.x > 0.0 ? _Cry.y : _Cry.z;
            float off = (side + 0.036 - 0.036 * sin(at.y * 4.5)) / 0.021;
            float trail = saturate((1.0 - off * off) * 1.5) * step(at.y, -0.005) * step(-run, at.y) * lerp(0.9, 0.4, smoothstep(0.0, 0.5, at.y + run));
            float2 drop = float2((side + 0.036 + 0.036 * sin(run * 4.5)) / 0.028, (at.y + run) / 0.036);
            wet = max(wet, step(0.001, run) * max(trail, saturate((1.0 - dot(drop, drop)) * 2.0)));
            return base + (half3(0.62h, 0.66h, 0.70h) - base * 0.35h) * (half)(wet * 0.55);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                PersonVertex p = ReadPersonVertex(v.positionOS.xyz, v.normalOS);
                o.positionWS = p.positionWS;
                o.normalWS = p.normalWS;
                o.positionCS = TransformWorldToHClip(p.positionWS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            #if !defined(_FOG_FRAGMENT)
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
            #endif
                return o;
            }

            struct Person
            {
                half3 normal;
                half3 view;
                half3 shade;
                half gloss;
            };

            // 一つの光の受け方。diffuse はテクスチャの色に掛け、gloss はそのまま足す
            void AddLight(Light light, half shadowStrength, Person p, inout half3 diffuse, inout half3 gloss, inout half3 around)
            {
                half3 color = light.color * light.distanceAttenuation;
                half shadow = lerp(1.0h, light.shadowAttenuation, shadowStrength);
                half ndl = dot(p.normal, light.direction);
                // 回り込ませた分だけ傾きをゆるめ、正面の明るさは変えない
                half lit = pow(saturate((ndl + _Wrap) / (1.0h + _Wrap)), 1.0h + _Wrap);
                // 陰に残す光は色を半分抜く。夕日や看板の強い色のままだと、陰の肌が赤や緑に染まる
                half3 bounce = lerp(color, Luminance(color).xxx, 0.5h) * p.shade;
                diffuse += shadow * (color * lit + bounce * (1.0h - lit));
                around += color * shadow;
            #if defined(_METALLICSPECGLOSSMAP)
                half ndh = saturate(dot(p.normal, SafeNormalize(light.direction + p.view)));
                gloss += color * (p.gloss * pow(ndh, 160.0h) * step(0.0h, ndl) * light.shadowAttenuation);
            #endif
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 base = PersonBase(i.uv);
                base.rgb = lerp(base.rgb, _LidColor.rgb * _BaseColor.rgb, PersonLid(i.uv));
                base.rgb = PersonLip(i.uv, base.rgb);
                base.rgb = PersonCry(i.uv, base.rgb);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = NormalizeNormalPerPixel(i.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1.0), i.fogFactor);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                inputData.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
            #else
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
            #endif

                Person p;
                p.normal = inputData.normalWS;
                p.view = inputData.viewDirectionWS;
                // 肌らしさ。赤が青よりどれだけ強いかで見分ける。黒や灰や青の布は 0 になる
                half skin = smoothstep(0.15h, 0.45h, (base.r - base.b) / max(base.r, 0.02h));
                p.shade = lerp(_ShadeColor.rgb, _SkinShadeColor.rgb, skin);
                p.gloss = 0.0h;
            #if defined(_METALLICSPECGLOSSMAP)
                // 滑らかさは肌が 0.22、目の玉が 0.55（RocketboxPaint.Look）。目の玉だけを残す
                p.gloss = smoothstep(0.35h, 0.5h, SAMPLE_TEXTURE2D(_SpecGlossMap, sampler_SpecGlossMap, i.uv).a) * _EyeGloss;
            #endif

                half3 diffuse = SampleSH(p.normal);
                half3 around = diffuse;
                half3 gloss = 0.0h;
                half4 shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);
                uint layers = GetMeshRenderingLayer();

                Light sun = GetMainLight(inputData.shadowCoord, inputData.positionWS, shadowMask);
            #if defined(_LIGHT_LAYERS)
                if (IsMatchingLightLayer(sun.layerMask, layers))
            #endif
                    AddLight(sun, 1.0h, p, diffuse, gloss, around);

            #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light light = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
                    #if defined(_LIGHT_LAYERS)
                    if (IsMatchingLightLayer(light.layerMask, layers))
                    #endif
                        AddLight(light, _ShadowStrength, p, diffuse, gloss, around);
                }
                #endif

                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
                    #if defined(_LIGHT_LAYERS)
                    if (IsMatchingLightLayer(light.layerMask, layers))
                    #endif
                        AddLight(light, _ShadowStrength, p, diffuse, gloss, around);
                LIGHT_LOOP_END
            #endif

                half3 color = base.rgb * diffuse + gloss;
                half edge = 1.0h - saturate(dot(p.normal, p.view));
                color += around * _RimColor.rgb * (_RimStrength * edge * edge * edge);
            #if defined(_EMISSION)
                color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
            #endif
                color = MixFog(color, inputData.fogCoord);
                return half4(color, 1.0h);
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowIn
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowOut
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowOut ShadowVert(ShadowIn v)
            {
                ShadowOut o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                PersonVertex p = ReadPersonVertex(v.positionOS.xyz, v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 toLight = normalize(_LightPosition - p.positionWS);
            #else
                float3 toLight = _LightDirection;
            #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p.positionWS, p.normalWS, toLight)));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 ShadowFrag(ShadowOut i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                PersonBase(i.uv);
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct DepthIn
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthOut
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthOut DepthVert(DepthIn v)
            {
                DepthOut o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionCS = TransformWorldToHClip(ReadPersonVertex(v.positionOS.xyz, v.normalOS).positionWS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half DepthFrag(DepthOut i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                PersonBase(i.uv);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
