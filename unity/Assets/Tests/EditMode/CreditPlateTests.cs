using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HalfAware.Tests
{
    /// <summary>エンディングのクレジットの字の影。行の後ろの影の形と字を最初に出す時に付ける事</summary>
    public class CreditPlateTests
    {
        const float Reach = 20f;

        static List<CreditPlate.Line> Two()
        {
            return new List<CreditPlate.Line>
            {
                new CreditPlate.Line(100f, 120f, 200f),
                new CreditPlate.Line(124f, 144f, 50f),
            };
        }

        [Test]
        public void TheShadeIsFullOnALineAndGoneBeyondTheReach()
        {
            float half;
            Assert.AreEqual(1f, CreditPlate.Row(Two(), 110f, Reach, out half), 1e-5f, "行の上はいちばん濃い");
            Assert.AreEqual(0f, CreditPlate.Row(Two(), 100f - Reach, Reach, out half), 1e-5f, "箱から reach 離れた所で消える");
            Assert.AreEqual(0f, CreditPlate.Row(Two(), 144f + Reach + 5f, Reach, out half), 1e-5f);
            Assert.Greater(CreditPlate.Row(Two(), 95f, Reach, out half), CreditPlate.Row(Two(), 85f, Reach, out half), "箱へ近いほど濃い");
        }

        [Test]
        public void NeighbouringLinesDoNotAddUp()
        {
            float half;
            // 2行の間（どちらの箱からも2）。重ねて塗れば1を超えるが、濃い方だけを採る
            var between = CreditPlate.Row(Two(), 122f, Reach, out half);
            Assert.LessOrEqual(between, 1f);
            Assert.AreEqual(Mathf.SmoothStep(0f, 1f, 1f - 2f / Reach), between, 1e-5f);
        }

        [Test]
        public void TheWidthFollowsTheLineAndBlendsBetweenLines()
        {
            float half;
            CreditPlate.Row(Two(), 102f, Reach, out half);
            Assert.Greater(half, 150f, "広い行の上では広い行の幅に近い");
            CreditPlate.Row(Two(), 142f, Reach, out half);
            Assert.Less(half, 100f, "狭い行の上では狭い行の幅に近い");
            CreditPlate.Row(Two(), 122f, Reach, out half);
            Assert.AreEqual(125f, half, 1e-3f, "行の間の真ん中では2行の幅の真ん中");
            CreditPlate.Row(Two(), 90f, Reach, out half);
            Assert.AreEqual(200f, half, 1e-3f, "ほかの行が届かない所ではその行の幅");
            Assert.AreEqual(0f, CreditPlate.Row(Two(), 144f + Reach + 5f, Reach, out half), 1e-5f);
            Assert.AreEqual(50f, half, 1e-3f, "どの行も届かない所ではいちばん近い行の幅");
        }

        [Test]
        public void TheLinesGetTheirShadesWhenFirstShown()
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
                foreach (var root in new[] { hud, card })
                    foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                    {
                        lines++;
                        Assert.IsTrue(t.fontSharedMaterial.IsKeywordEnabled(ShaderUtilities.Keyword_Underlay), t.name + " に字の縁の影が無い");
                    }
                Assert.AreEqual(4, lines);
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
