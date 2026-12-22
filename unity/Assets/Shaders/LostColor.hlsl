// 現実のロンドンから、黄・緑・茶だけを薄める（LostColor.cs）。赤・桃・青・青緑は変えない。
// Ps1 のパスが、色を刻む前に掛ける。_HaLost が 0 なら何も変えない
#ifndef HALFAWARE_LOST_COLOR
#define HALFAWARE_LOST_COLOR

#include "ScreenFilter.hlsl"

// どれだけ薄めるか（0〜1）。グローバル。マテリアルには持たせない
float _HaLost;

// OKLab をリニアの RGB へ（HaOkLab の逆）
float3 HaFromOkLab(float3 lab)
{
    float3 lms = float3(
        lab.x + 0.3963377774 * lab.y + 0.2158037573 * lab.z,
        lab.x - 0.1055613458 * lab.y - 0.0638541728 * lab.z,
        lab.x - 0.0894841775 * lab.y - 1.2914855480 * lab.z);
    lms = lms * lms * lms;
    return float3(
        4.0767416621 * lms.x - 3.3077115913 * lms.y + 0.2309699292 * lms.z,
        -1.2684380046 * lms.x + 2.6097574011 * lms.y - 0.3413193965 * lms.z,
        -0.0041960863 * lms.x - 0.7034186147 * lms.y + 1.7076147010 * lms.z);
}

// 色相 112 度（黄と緑の間）を真ん中に、両側 50 度まではそのまま、77 度で 0 になる重みで、鮮やかさを薄める。
// 橙と肌は途中の重みになり、血の気が引いて見える。煉瓦の赤と青緑のネオンには届かない
float3 HaLose(float3 linearRgb)
{
    float3 lab = HaOkLab(saturate(linearRgb));
    float chroma = max(length(lab.yz), 1e-4);
    float toward = dot(lab.yz / chroma, float2(-0.3746, 0.9272));
    lab.yz *= 1.0 - saturate(_HaLost) * smoothstep(0.225, 0.643, toward);
    return saturate(HaFromOkLab(lab));
}

#endif
