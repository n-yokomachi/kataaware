using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace HalfAware
{
    /// <summary>
    /// 字の組の間隔の補正（カーニング）のうち、フォントに無い物を消す。
    ///
    /// ゲームのフォント（Noto Sans JP）は、字が初めて要る時に形と補正をまとめて読み込む。その読み込みは時々、
    /// 補正を持たない字に別の字の補正を当てる。ブラウザ版では「0」がその字に当たり、右上の行の「2156/03/02」で 0 と 3 が重なった。
    /// どの字に当たるかは読み込む順で変わるので、読み込みのたびに新しい補正を見て、
    /// 補正を持たないはずの字（<see cref="Plain"/>）から始まる物を 0 にする。
    /// 消さずに 0 で残すのは、同じ組が次の読み込みで加え直されないようにするため
    /// </summary>
    public static class PairSpacing
    {
        static TMP_FontAsset font;
        /// <summary>見終えた補正の数と、見終えた字の数。どちらも後ろへ加わるだけなので、続きから見ればよい</summary>
        static int seenPairs, seenLetters;
        /// <summary>補正を持たない字の、フォントの中の番号</summary>
        static readonly HashSet<uint> plain = new HashSet<uint>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            Canvas.willRenderCanvases -= Look;
            font = TMP_Settings.defaultFontAsset;
            seenPairs = seenLetters = 0;
            plain.Clear();
            if (font == null || !font.getFontFeatures) return;
            Canvas.willRenderCanvases += Look;
        }

        /// <summary>補正が増えていれば新しい分を見る。増えていないフレームは数を比べるだけ</summary>
        static void Look()
        {
            if (font == null) return;
            var pairs = font.fontFeatureTable.glyphPairAdjustmentRecords;
            if (pairs == null || pairs.Count == seenPairs) return;
            var letters = font.characterTable;
            if (letters.Count < seenLetters) { seenLetters = 0; plain.Clear(); }
            for (; seenLetters < letters.Count; seenLetters++)
                if (Plain(letters[seenLetters].unicode)) plain.Add(letters[seenLetters].glyphIndex);
            var cleared = Clear(pairs, plain, pairs.Count < seenPairs ? 0 : seenPairs);
            seenPairs = pairs.Count;
            if (cleared == 0) return;
            // 引く時に使う表は一覧から作った写しなので、作り直してから、もう並べた字を並べ直させる
            font.ReadFontAssetDefinition();
            foreach (var text in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                text.havePropertiesChanged = true;
                text.SetVerticesDirty();
            }
        }

        /// <summary>
        /// 組の間隔の補正を持たない字か。数字・漢字・全角の記号と約物・三点リーダ・ダッシュ・矢印。
        /// Noto Sans JP の kern の表で、始まりの字になれる物（ラテン・キリル・ギリシャの字、かな、欧文の約物）と突き合わせてある
        /// </summary>
        public static bool Plain(uint unicode)
        {
            return (unicode >= '0' && unicode <= '9')
                || unicode == '_'
                || unicode == 0x2015 || unicode == 0x2026 || unicode == 0x22EF
                || (unicode >= 0x2190 && unicode <= 0x21FF)
                || (unicode >= 0x25A0 && unicode <= 0x25FF)
                || (unicode >= 0x3000 && unicode <= 0x303F)
                || (unicode >= 0x4E00 && unicode <= 0x9FFF)
                || (unicode >= 0xFF01 && unicode <= 0xFF5E);
        }

        /// <summary>pairs の from 番から後ろで、始まりの字が plain に入っている物の間隔を 0 にする。0 にした数を返す</summary>
        public static int Clear(List<GlyphPairAdjustmentRecord> pairs, HashSet<uint> plain, int from)
        {
            var cleared = 0;
            for (var i = from; i < pairs.Count; i++)
            {
                var pair = pairs[i];
                var first = pair.firstAdjustmentRecord;
                var second = pair.secondAdjustmentRecord;
                if (!plain.Contains(first.glyphIndex)) continue;
                if (Still(first.glyphValueRecord) && Still(second.glyphValueRecord)) continue;
                pair.firstAdjustmentRecord = new GlyphAdjustmentRecord(first.glyphIndex, new GlyphValueRecord());
                pair.secondAdjustmentRecord = new GlyphAdjustmentRecord(second.glyphIndex, new GlyphValueRecord());
                pairs[i] = pair;
                cleared++;
            }
            return cleared;
        }

        static bool Still(GlyphValueRecord v)
        {
            return v.xPlacement == 0f && v.yPlacement == 0f && v.xAdvance == 0f && v.yAdvance == 0f;
        }
    }
}
