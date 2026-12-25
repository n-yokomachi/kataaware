using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace HalfAware.Tests
{
    /// <summary>本文のフォントで字の組の間隔の補正を使わない（「2156/03/02」の 0 と 3 が重なった件）</summary>
    public class PairSpacingTests
    {
        /// <summary>ゲームのフォントのアセットには触らず、同じフォントから作った写しで調べる</summary>
        static TMP_FontAsset Copy()
        {
            var source = TMP_Settings.defaultFontAsset.sourceFontFile;
            Assert.IsNotNull(source, "本文のフォントの元のファイルが無い");
            return TMP_FontAsset.CreateFontAsset(source, 32, 4, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, true);
        }

        [Test]
        public void DropsThePairsAndStopsLoadingThem()
        {
            var font = Copy();
            try
            {
                font.fontFeatureTable.glyphPairAdjustmentRecords.Add(new GlyphPairAdjustmentRecord(
                    new GlyphAdjustmentRecord(17, new GlyphValueRecord(0f, 0f, -15.6f, 0f)),
                    new GlyphAdjustmentRecord(20, new GlyphValueRecord())));
                PairSpacing.Drop(font);
                Assert.IsFalse(font.getFontFeatures);
                Assert.AreEqual(0, font.fontFeatureTable.glyphPairAdjustmentRecords.Count);
                string missing;
                Assert.IsTrue(font.TryAddCharacters("2156/03/02 mocap", out missing), "補正を外しても字は読み込める");
                Assert.AreEqual(0, font.fontFeatureTable.glyphPairAdjustmentRecords.Count);
            }
            finally { Object.DestroyImmediate(font); }
        }

        [Test]
        public void NothingToDropIsFine()
        {
            Assert.DoesNotThrow(() => PairSpacing.Drop(null));
        }
    }
}
