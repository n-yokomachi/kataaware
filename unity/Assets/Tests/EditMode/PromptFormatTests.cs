using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>
    /// 調べられる物の案内と送りの印の書式（HudView.Prompt・HudView.Advance）。
    /// 案内は「E/」＋左クリックのアイコン＋全角の空白＋対象の名、送りの印は「E/」＋アイコンだけ
    /// </summary>
    public class PromptFormatTests
    {
        [Test]
        public void ThePromptIsKeysIconSpaceAndName()
        {
            Assert.AreEqual("E/" + HudView.ClickLarge + "　机", HudView.Prompt("机"));
        }

        [Test]
        public void TheAdvanceMarkIsJustKeysAndIcon()
        {
            Assert.AreEqual("E/" + HudView.ClickSmall, HudView.Advance);
            StringAssert.DoesNotContain("送る", HudView.Advance);
            StringAssert.DoesNotContain("▼", HudView.Advance);
        }

        [Test]
        public void TheIconsNameTheSpriteAssetAndTakeTheTextColour()
        {
            foreach (var icon in new[] { HudView.ClickLarge, HudView.ClickSmall })
            {
                StringAssert.StartsWith("<sprite=\"" + HudView.ClickAsset + "\"", icon);
                StringAssert.Contains("tint=1", icon, "字の色で塗る");
            }
            StringAssert.Contains("name=\"large\"", HudView.ClickLarge);
            StringAssert.Contains("name=\"small\"", HudView.ClickSmall);
        }

        [Test]
        public void TheSpriteAssetIsWhereTmpLooksForIt()
        {
            var asset = Resources.Load<TMP_SpriteAsset>(TMP_Settings.defaultSpriteAssetPath + HudView.ClickAsset);
            Assert.That(asset, Is.Not.Null, "Resources/Sprite Assets/MouseLeft が無い。HalfAware/Make the click icon を走らせる");
            Assert.That(asset.GetSpriteIndexFromName("large"), Is.GreaterThanOrEqualTo(0));
            Assert.That(asset.GetSpriteIndexFromName("small"), Is.GreaterThanOrEqualTo(0));
            Assert.That(asset.spriteSheet, Is.Not.Null);
            Assert.AreEqual(FilterMode.Point, asset.spriteSheet.filterMode, "画素絵はぼかさない");
        }

        // 絵（large は 15 画素、small は 10 画素）の高さが字の 0.91 em。スプライトは、絵の上下に黒い下地の縁を 1 画素ずつ足した高さになる
        [Test]
        public void BothIconsStandAsTallAsTheText()
        {
            var asset = Resources.Load<TMP_SpriteAsset>(TMP_Settings.defaultSpriteAssetPath + HudView.ClickAsset);
            Assume.That(asset, Is.Not.Null);
            var point = asset.faceInfo.pointSize;
            foreach (var name in new[] { "large", "small" })
            {
                var rows = name == "large" ? 15 : 10;
                var c = asset.spriteCharacterTable[asset.GetSpriteIndexFromName(name)];
                var glyph = (TMP_SpriteGlyph)c.glyph;
                var em = glyph.metrics.height * glyph.scale * c.scale / point;
                Assert.AreEqual(0.91f * (rows + 2) / rows, em, 0.01f, name + " の高さ（em）");
            }
        }

        // 黒い下地の縁は絵の左右の空きに出るので、送り幅は絵の幅に左右 1 画素ずつを足した幅のまま
        [Test]
        public void TheDarkRimDoesNotWidenTheIcons()
        {
            var asset = Resources.Load<TMP_SpriteAsset>(TMP_Settings.defaultSpriteAssetPath + HudView.ClickAsset);
            Assume.That(asset, Is.Not.Null);
            foreach (var name in new[] { "large", "small" })
            {
                var glyph = (TMP_SpriteGlyph)asset.spriteCharacterTable[asset.GetSpriteIndexFromName(name)].glyph;
                Assert.AreEqual(glyph.metrics.width, glyph.metrics.horizontalAdvance, 0.001f, name + " の送り幅は縁を入れた絵の幅と同じ");
                Assert.AreEqual(0f, glyph.metrics.horizontalBearingX, 0.001f, name + " の縁は送り幅の左の端から始まる");
            }
        }
    }
}
