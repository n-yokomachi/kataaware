using TMPro;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 字のマテリアルに下敷き（TMP の underlay）を付ける。
    /// タイトルの題の光と影（<see cref="TitleScreen"/>）、エンディングのクレジットの字の縁の影（<see cref="CreditRoll"/>）、
    /// 案内の字の縁の影（<see cref="HudView"/>）が使う
    /// </summary>
    public static class TextUnderlay
    {
        /// <summary>
        /// 下敷きを付けた写し。face が偽なら字の顔を透かし、下敷きだけを出す（後ろに置く影に使う）。
        /// offsetY は下敷きを下へずらす量（負で下）
        /// </summary>
        public static Material Copy(Material from, string label, Color color, float softness, float dilate, float offsetY, bool face)
        {
            var m = new Material(from);
            m.name = label;
            m.hideFlags = HideFlags.DontSave;
            if (!m.HasProperty(ShaderUtilities.ID_UnderlayColor)) return m;
            // 書き出しでは、ビルドに入るマテリアルのどれも使っていないシェーダーのバリアント（キーワードの組み合わせ）は落とされる。
            // UNDERLAY_ON だけのバリアントは Assets/Resources/MinchoUnderlay.mat に持たせて残している。
            // あのマテリアルを消すと、書き出した物でだけ題の光と影とクレジットの字と案内の字の縁の影が消える（エディタでは消えない）
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, color);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, softness);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, dilate);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, offsetY);
            if (!face && m.HasProperty(ShaderUtilities.ID_FaceColor)) m.SetColor(ShaderUtilities.ID_FaceColor, new Color(1f, 1f, 1f, 0f));
            return m;
        }
    }
}
