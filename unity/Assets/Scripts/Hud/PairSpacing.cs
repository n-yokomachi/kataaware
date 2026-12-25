using TMPro;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 本文のフォント（Noto Sans JP）で、字の組の間隔の補正（カーニング）を使わないようにする。
    ///
    /// このフォントは、字が初めて要る時に形と補正を読み込む（Dynamic）。その読み込みは時々、補正を持たない組に別の組の値を当てる。
    /// ブラウザ版では右上の行の「2156/03/02」で 0 と 3 が重なり、クレジットでは「mocap」の a と p の間が空いた。
    /// どの組に当たるかは字を読み込む順で変わるので、間違った組だけを選んで直す事ができない。
    /// 補正を外しても、台詞と画面の字の行の長さは中央値で 0.1%、いちばん長くなる行でも 2% しか伸びない。
    ///
    /// 題と見出しの明朝（Shippori Mincho）は、組んだ時の字だけを持つ（Static）ので補正は正しい。触らない
    /// </summary>
    public static class PairSpacing
    {
        /// <summary>どの字も並べる前に外す。書き出しではフォントの中の補正が空で始まるので、読み込みを切るだけになる</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            Drop(TMP_Settings.defaultFontAsset);
        }

        /// <summary>font の補正の読み込みを切り、もう読み込んだ補正を捨てる。字を読み込み足さないフォント（Static）には何もしない</summary>
        public static void Drop(TMP_FontAsset font)
        {
            if (font == null || font.atlasPopulationMode == AtlasPopulationMode.Static) return;
            font.getFontFeatures = false;
            var pairs = font.fontFeatureTable.glyphPairAdjustmentRecords;
            if (pairs == null || pairs.Count == 0) return;
            pairs.Clear();
            // 字を並べる時に引く表は一覧から作った写しなので、作り直す
            font.ReadFontAssetDefinition();
        }
    }
}
