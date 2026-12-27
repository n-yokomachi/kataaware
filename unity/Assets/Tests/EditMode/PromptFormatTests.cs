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

        // 絵（large は 15 画素、small は 10 画素）の高さが字の 0.91 em で、下の端は漢字の下の端（ベースラインの 0.08 em 下）。
        // large のスプライトは、絵の上下に黒い下地の縁を 1 画素ずつ追加した高さになる
        [Test]
        public void BothIconsStandAsTallAsTheText()
        {
            var asset = Resources.Load<TMP_SpriteAsset>(TMP_Settings.defaultSpriteAssetPath + HudView.ClickAsset);
            Assume.That(asset, Is.Not.Null);
            var point = asset.faceInfo.pointSize;
            foreach (var (name, rows, rim) in new[] { ("large", 15, 1), ("small", 10, 0) })
            {
                var c = asset.spriteCharacterTable[asset.GetSpriteIndexFromName(name)];
                var glyph = (TMP_SpriteGlyph)c.glyph;
                var em = glyph.scale * c.scale / point;
                Assert.AreEqual(0.91f * (rows + rim * 2) / rows, glyph.metrics.height * em, 0.01f, name + " の高さ（em）");
                Assert.AreEqual(-(0.08f + 0.91f * rim / rows), (glyph.metrics.horizontalBearingY - glyph.metrics.height) * em, 0.01f, name + " の下の端（em）");
            }
        }

        // large の黒い下地の縁は絵の左右の空きに出るので、送り幅は絵の幅に左右 1 画素ずつを追加した幅のまま
        [Test]
        public void TheDarkRimDoesNotWidenTheLargeIcon()
        {
            var asset = Resources.Load<TMP_SpriteAsset>(TMP_Settings.defaultSpriteAssetPath + HudView.ClickAsset);
            Assume.That(asset, Is.Not.Null);
            var glyph = (TMP_SpriteGlyph)asset.spriteCharacterTable[asset.GetSpriteIndexFromName("large")].glyph;
            Assert.AreEqual(glyph.metrics.width, glyph.metrics.horizontalAdvance, 0.001f, "送り幅は縁を入れた絵の幅と同じ");
            Assert.AreEqual(0f, glyph.metrics.horizontalBearingX, 0.001f, "縁は送り幅の左の端から始まる");
        }

        // 案内の large には、絵のまわりと絵に囲まれた内側に透けない黒い下地がある。字幕の窓や枠の上に出る small には無い
        [Test]
        public void OnlyTheLargeIconCarriesADarkBacking()
        {
            var asset = Resources.Load<TMP_SpriteAsset>(TMP_Settings.defaultSpriteAssetPath + HudView.ClickAsset);
            Assume.That(asset, Is.Not.Null);
            var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(sheet.LoadImage(System.IO.File.ReadAllBytes("Assets/Textures/Hud/MouseLeft.png")), Is.True);
                var large = ((TMP_SpriteGlyph)asset.spriteCharacterTable[asset.GetSpriteIndexFromName("large")].glyph).glyphRect;
                var small = ((TMP_SpriteGlyph)asset.spriteCharacterTable[asset.GetSpriteIndexFromName("small")].glyph).glyphRect;
                // 左の縁の真ん中の高さと、胴の内側
                foreach (var at in new[] { new Vector2Int(large.x + 2, large.y + large.height / 2), new Vector2Int(large.x + large.width / 2, large.y + large.height / 3) })
                {
                    var c = (Color32)sheet.GetPixel(at.x, at.y);
                    Assert.That(c.a, Is.EqualTo(255), "large の " + at + " は下地");
                    Assert.That(c.r + c.g + c.b, Is.EqualTo(0), "large の " + at + " は黒");
                }
                // 縁より外の隅は透けたまま
                Assert.That(((Color32)sheet.GetPixel(large.x + 1, large.y + 1)).a, Is.EqualTo(0));
                // small の胴の内側は透けたまま
                Assert.That(((Color32)sheet.GetPixel(small.x + small.width / 2, small.y + small.height / 3)).a, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
        }
    }
}
