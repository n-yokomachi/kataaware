using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HalfAware.Tests
{
    /// <summary>記憶の中の台詞の窓（HudView.SetMemory と MemoryPane）</summary>
    public class MemoryPaneTests
    {
        const float BuiltHead = 57f, BuiltNameY = -21f;
        static readonly Color BuiltName = new Color(0.9f, 0.78f, 0.63f, 1f);

        [Test]
        public void TheTabIsAsWideAsTheNameWithRoomOnBothSides()
        {
            Assert.AreEqual(0f, MemoryPane.TabWide(0f), "名が無ければ札を出さない");
            Assert.AreEqual(60f + MemoryPane.TabPad * 2f, MemoryPane.TabWide(60f), 1e-4f);
        }

        [Test]
        public void TheScanLinesRepeatOncePerPitch()
        {
            Assert.AreEqual(0f, MemoryPane.Scans(0f));
            Assert.AreEqual(20f, MemoryPane.Scans(MemoryPane.ScanPitch * 20f), 1e-4f);
        }

        [Test]
        public void TheHudTurnsItsSubtitleIntoTheWindowAndBack()
        {
            Image band;
            TMP_Text text, name, hint;
            var hud = Hud(out band, out text, out name, out hint);
            try
            {
                hud.SetSubtitle("壁の時計が鳴っている。");
                Assert.IsFalse(hud.Memory, "場面のHUDは現実の帯で始まる");
                Assert.AreEqual(1f, band.color.a, 1e-5f);
                Assert.IsNull(band.transform.Find(MemoryPane.RootName), "記憶の中の窓にするまで窓を作らない");
                var high = band.rectTransform.sizeDelta.y;

                hud.SetMemory(true);
                Assert.IsTrue(hud.Memory);
                Assert.AreEqual(0f, band.color.a, 1e-5f, "黒の帯は消す");
                Assert.AreEqual(MemoryPane.Raise, band.rectTransform.anchoredPosition.y, 1e-3f, "画面の下の縁から離す");
                Assert.AreEqual(MemoryPane.Ink, text.color);
                Assert.AreEqual(MemoryPane.Green, name.color);
                Assert.AreEqual(MemoryPane.HintInk, hint.color);
                Assert.AreEqual(MemoryPane.TabHigh, name.rectTransform.anchoredPosition.y, 1e-3f, "名は窓の上の札へ上げる");
                Assert.AreEqual(-MemoryPane.Head, text.rectTransform.anchoredPosition.y, 1e-3f);
                Assert.Less(band.rectTransform.sizeDelta.y, high, "名前の行を窓の中に取らない分だけ低い");
                var pane = band.transform.Find(MemoryPane.RootName);
                Assert.IsNotNull(pane, "字幕が出ている最中でもその場で窓に替わる");
                Assert.IsTrue(pane.gameObject.activeSelf);
                Assert.AreEqual(0, pane.GetSiblingIndex(), "字の後ろに敷く");
                Assert.IsFalse(pane.Find("Tab").gameObject.activeSelf, "独白では名の札を出さない");

                hud.SetMemory(false);
                Assert.AreEqual(1f, band.color.a, 1e-5f);
                Assert.AreEqual(0f, band.rectTransform.anchoredPosition.y, 1e-3f);
                Assert.AreEqual(Color.white, text.color);
                Assert.AreEqual(BuiltName, name.color);
                Assert.AreEqual(BuiltNameY, name.rectTransform.anchoredPosition.y, 1e-3f);
                Assert.AreEqual(-BuiltHead, text.rectTransform.anchoredPosition.y, 1e-3f);
                Assert.AreEqual(high, band.rectTransform.sizeDelta.y, 1e-3f);
                Assert.IsFalse(pane.gameObject.activeSelf, "現実の帯へ戻ると窓を伏せる");
            }
            finally
            {
                Object.DestroyImmediate(hud.gameObject);
            }
        }

        [Test]
        public void TheHudKeepsItsBuiltLookWhileNothingIsShown()
        {
            Image band;
            TMP_Text text, name, hint;
            var hud = Hud(out band, out text, out name, out hint);
            try
            {
                hud.SetSubtitle(null);
                hud.SetMemory(true);
                Assert.IsNull(band.transform.Find(MemoryPane.RootName));
                hud.SetSubtitle("庭に水を撒く音がする。");
                var pane = band.transform.Find(MemoryPane.RootName);
                Assert.IsNotNull(pane);
                Assert.AreEqual(0f, band.color.a, 1e-5f);

                hud.SetSubtitle(null);
                Assert.IsTrue(hud.Memory);
                Assert.AreEqual(1f, band.color.a, 1e-5f, "伏せている間は組み立てた形へ戻しておく");
                Assert.AreEqual(0f, band.rectTransform.anchoredPosition.y, 1e-3f);
                Assert.AreEqual(Color.white, text.color);
                Assert.AreEqual(BuiltName, name.color);
                Assert.AreEqual(BuiltNameY, name.rectTransform.anchoredPosition.y, 1e-3f);
                Assert.IsFalse(pane.gameObject.activeSelf);

                hud.SetSubtitle("庭に水を撒く音がする。");
                Assert.AreEqual(0f, band.color.a, 1e-5f, "次の行はまた窓で出る");
                Assert.IsTrue(pane.gameObject.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(hud.gameObject);
            }
        }

        [Test]
        public void ALineThatPassesSitsOnAThinnerWindowWithoutTheAdvanceMark()
        {
            Image band;
            TMP_Text text, name, hint;
            var hud = Hud(out band, out text, out name, out hint);
            try
            {
                hud.SetMemory(true);
                hud.SetSubtitle("壁の時計が鳴っている。");
                var pane = band.transform.Find(MemoryPane.RootName);
                var ground = pane.Find("Ground").GetComponent<Image>();
                var edge = pane.Find("Bottom").GetComponent<Image>();
                var deep = ground.color.a;
                Assert.AreEqual(MemoryPane.Green, edge.color);
                Assert.IsTrue(hint.gameObject.activeSelf);

                hud.SetPassing("壁の時計が鳴っている。");
                Assert.Less(ground.color.a, deep, "流れる行は地が薄い");
                Assert.Less(edge.color.a, 1f, "流れる行は枠も薄い");
                Assert.IsFalse(hint.gameObject.activeSelf, "流れる行は送りの印を出さない");
                Assert.AreEqual(MemoryPane.Ink, text.color, "字の色は変えない");
            }
            finally
            {
                Object.DestroyImmediate(hud.gameObject);
            }
        }

        /// <summary>字幕の地と台詞と名と送りの印だけを繋いだHUD。寸法は場面のHUDと同じ比。台詞の字の桁は地の左右14%の内側</summary>
        static HudView Hud(out Image band, out TMP_Text text, out TMP_Text name, out TMP_Text hint)
        {
            var root = new GameObject("Hud", typeof(RectTransform), typeof(Canvas), typeof(HudView));
            var hud = root.GetComponent<HudView>();
            var b = new GameObject("Band", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            b.transform.SetParent(root.transform, false);
            band = b.GetComponent<Image>();
            band.color = Color.black;
            band.rectTransform.sizeDelta = new Vector2(1280f, 180f);
            text = Text(b.transform, "Text", -BuiltHead, Color.white);
            name = Text(b.transform, "Name", BuiltNameY, BuiltName);
            hint = Text(b.transform, "Hint", 4f, new Color(1f, 1f, 1f, 0.6f));
            var so = new SerializedObject(hud);
            so.FindProperty("subtitleBand").objectReferenceValue = b;
            so.FindProperty("subtitleText").objectReferenceValue = text;
            so.FindProperty("subtitleName").objectReferenceValue = name;
            so.FindProperty("subtitleHint").objectReferenceValue = hint;
            so.FindProperty("subtitleHead").floatValue = BuiltHead;
            so.ApplyModifiedPropertiesWithoutUndo();
            return hud;
        }

        static TMP_Text Text(Transform parent, string name, float y, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TMP_Text>();
            t.fontSize = 23f;
            t.color = color;
            var r = t.rectTransform;
            r.anchorMin = new Vector2(0.14f, 1f);
            r.anchorMax = new Vector2(0.86f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, y);
            r.sizeDelta = new Vector2(0f, 30f);
            return t;
        }
    }
}
