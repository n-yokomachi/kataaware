using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HalfAware.Tests
{
    /// <summary>エンディングのクレジットの字の影。字を最初に出す時に付ける事と行の後ろの影の帯が全部の行を覆う事</summary>
    public class CreditPlateTests
    {
        [Test]
        public void TheHaloAndTheBandAppearWhenFirstShown()
        {
            GameObject hud, card;
            RectTransform content;
            var roll = Roll(out hud, out card, out content);
            var look = Look();
            var font = look.body;
            try
            {
                roll.Compose(CreditsText.Parse("\n## HALF AWARE\nHALF\n\n## Created by\nyoko\n"), look);
                roll.Set(0.5f, 1f, false);
                Assert.IsNull(content.GetComponentInChildren<CreditPlate>(true), "字を伏せている間は作らない（組み立てが保存するシーンに入れない）");
                foreach (var t in hud.GetComponentsInChildren<TMP_Text>(true))
                    Assert.IsFalse(t.fontSharedMaterial.IsKeywordEnabled(ShaderUtilities.Keyword_Underlay), t.name);

                roll.Set(0.5f, 1f, true);
                var plate = content.GetComponentInChildren<CreditPlate>(true);
                Assert.IsNotNull(plate, "字を出したら行の後ろに影を敷く");
                Assert.AreEqual(0, plate.transform.GetSiblingIndex(), "字より先に描く");
                Assert.AreNotEqual(HideFlags.None, plate.gameObject.hideFlags & HideFlags.DontSave, "シーンに保存しない");
                var lines = 0;
                float top = float.MaxValue, bottom = 0f, half = 0f;
                foreach (var root in new[] { hud, card })
                    foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                    {
                        lines++;
                        Assert.IsTrue(t.fontSharedMaterial.IsKeywordEnabled(ShaderUtilities.Keyword_Underlay), t.name + " に字の縁の影が無い");
                        var rt = t.rectTransform;
                        top = Mathf.Min(top, -rt.anchoredPosition.y);
                        bottom = Mathf.Max(bottom, -rt.anchoredPosition.y + rt.sizeDelta.y);
                        half = Mathf.Max(half, t.GetPreferredValues(t.text, rt.sizeDelta.x, 0f).x * 0.5f);
                    }
                Assert.AreEqual(4, lines);
                Assert.AreEqual(top, plate.Top, 1e-2f, "帯は最初の行の頭から始まる");
                Assert.AreEqual(bottom, plate.Bottom, 1e-2f, "帯は最後の行の尻で終わる");
                Assert.AreEqual(half, plate.Half, 1e-2f, "帯の幅はいちばん広い行の幅");
                Assert.Greater(plate.Half, 0f);
                Assert.IsFalse(font.material.IsKeywordEnabled(ShaderUtilities.Keyword_Underlay), "字体の元のマテリアルは書き換えない");

                roll.Set(0.6f, 1f, true);
                Assert.AreEqual(1, content.GetComponentsInChildren<CreditPlate>(true).Length, "影は1つだけ");
            }
            finally
            {
                Object.DestroyImmediate(hud);
                Object.DestroyImmediate(card);
            }
        }

        [Test]
        public void AWrappedLineIsSplitEvenly()
        {
            GameObject hud, card;
            RectTransform content;
            var roll = Roll(out hud, out card, out content);
            try
            {
                roll.Compose(CreditsText.Parse("\n## HALF AWARE\n\n## Sound Effects\nPixabay\nThe data used in this project was obtained with care\n"), Look());
                TMP_Text shortLine = null, longLine = null;
                foreach (var t in content.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (t.text == "Pixabay") shortLine = t;
                    if (t.text.StartsWith("The data")) longLine = t;
                }
                var wide = shortLine.rectTransform.sizeDelta.x;
                var narrow = longLine.rectTransform.sizeDelta.x;
                Assert.Greater(longLine.GetPreferredValues(longLine.text).x, wide, "列に収まらない行で確認する");
                Assert.Less(narrow, wide * 0.9f, "最後の段に一語だけ残さない");
                Assert.AreEqual(longLine.GetPreferredValues(longLine.text, wide, 0f).y, longLine.rectTransform.sizeDelta.y, 0.5f, "段の数は増やさない");
            }
            finally
            {
                Object.DestroyImmediate(hud);
                Object.DestroyImmediate(card);
            }
        }

        /// <summary>二つの Canvas と、その列へ流すクレジット</summary>
        static CreditRoll Roll(out GameObject hud, out GameObject card, out RectTransform content)
        {
            hud = Sheet("Hud");
            card = Sheet("HudCard");
            var column = Panel(hud.transform, "Credits");
            content = Panel(column, "Content");
            var crispColumn = Panel(card.transform, "Credits");
            var crispContent = Panel(crispColumn, "Content");
            var roll = hud.AddComponent<CreditRoll>();
            var so = new SerializedObject(roll);
            so.FindProperty("column").objectReferenceValue = column;
            so.FindProperty("content").objectReferenceValue = content;
            so.FindProperty("crispColumn").objectReferenceValue = crispColumn;
            so.FindProperty("crispContent").objectReferenceValue = crispContent;
            so.ApplyModifiedPropertiesWithoutUndo();
            return roll;
        }

        static CreditRoll.Look Look()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/ShipporiMincho-Regular SDF.asset");
            Assert.IsNotNull(font);
            return new CreditRoll.Look
            {
                heading = font, body = font,
                titleSize = 46f, readingSize = 24f, headingSize = 23f, lineSize = 19f,
                gap = 46f, afterHeading = 10f, afterTitle = 10f, lineGap = 4f, margin = 26f,
                titleColor = Color.white, headingColor = Color.white, lineColor = Color.white,
            };
        }

        static GameObject Sheet(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            return go;
        }

        static RectTransform Panel(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            return r;
        }
    }
}
