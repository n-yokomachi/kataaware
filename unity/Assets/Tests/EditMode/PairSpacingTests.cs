using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.TextCore.LowLevel;

namespace HalfAware.Tests
{
    /// <summary>フォントに無い字の間隔の補正を消す所（右上の行の「2156/03/02」で 0 と 3 が重なった件）</summary>
    public class PairSpacingTests
    {
        static GlyphPairAdjustmentRecord Pair(uint a, uint b, float advance)
        {
            var move = new GlyphValueRecord();
            move.xAdvance = advance;
            return new GlyphPairAdjustmentRecord(new GlyphAdjustmentRecord(a, move), new GlyphAdjustmentRecord(b, new GlyphValueRecord()));
        }

        [Test]
        public void DigitsAndKanjiHaveNoPairs()
        {
            foreach (var c in "0123456789年月日男女『』「」（）、。…―／▶") Assert.IsTrue(PairSpacing.Plain(c), c.ToString());
        }

        [Test]
        public void KanaAndLatinKeepTheirs()
        {
            foreach (var c in "アルベルトかたあはれAVTo/,.:—") Assert.IsFalse(PairSpacing.Plain(c), c.ToString());
        }

        [Test]
        public void OnlyTheWrongPairsAreCleared()
        {
            var plain = new HashSet<uint> { 17 };
            var pairs = new List<GlyphPairAdjustmentRecord> { Pair(17, 20, -15.6f), Pair(40, 17, -3f), Pair(17, 21, 0f) };
            Assert.AreEqual(1, PairSpacing.Clear(pairs, plain, 0));
            Assert.AreEqual(0f, pairs[0].firstAdjustmentRecord.glyphValueRecord.xAdvance);
            Assert.AreEqual(17u, pairs[0].firstAdjustmentRecord.glyphIndex, "字の番号は残す。消すと次の読み込みで加え直される");
            Assert.AreEqual(20u, pairs[0].secondAdjustmentRecord.glyphIndex);
            Assert.AreEqual(-3f, pairs[1].firstAdjustmentRecord.glyphValueRecord.xAdvance, "数字が後ろに来る組は正しい補正なので触らない");
        }

        [Test]
        public void PairsAlreadySeenAreLeftAlone()
        {
            var pairs = new List<GlyphPairAdjustmentRecord> { Pair(17, 20, -15.6f), Pair(17, 21, -4f) };
            Assert.AreEqual(1, PairSpacing.Clear(pairs, new HashSet<uint> { 17 }, 1));
            Assert.AreEqual(-15.6f, pairs[0].firstAdjustmentRecord.glyphValueRecord.xAdvance);
        }
    }
}
