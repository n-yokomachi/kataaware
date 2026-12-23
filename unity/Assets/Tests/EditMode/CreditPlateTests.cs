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
            var hud = Sheet("Hud");
            var card = Sheet("HudCard");
            try
            {
                var column = Panel(hud.transform, "Credits");
                var content = Panel(column, "Content");
                var crispColumn = Panel(card.transform, "Credits");
                var crispContent = Panel(crispColumn, "Content");
                var roll = hud.AddComponent<CreditRoll>();
                var so = new SerializedObject(roll);
                so.FindProperty("column").objectReferenceValue = column;
                so.FindProperty("content").objectReferenceValue = content;
                so.FindProperty("crispColumn").objectReferenceValue = crispColumn;
                so.FindProperty("crispContent").objectReferenceValue = crispContent;
                so.ApplyModifiedPropertiesWithoutUndo();
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/ShipporiMincho-Regular SDF.asset");
                Assert.IsNotNull(font);
                var look = new CreditRoll.Look
                {
                    heading = font, body = font,
                    titleSize = 46f, readingSize = 24f, headingSize = 23f, lineSize = 19f,
                    gap = 46f, afterHeading = 10f, afterTitle = 10f, lineGap = 4f, margin = 26f,
                    titleColor = Color.white, headingColor = Color.white, lineColor = Color.white,
                };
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
