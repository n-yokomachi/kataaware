using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>二択の札の並べ方と当たり（ChoiceLayout・ChoiceView）、マウスの出入り（ChoicePointer）</summary>
    public class ChoiceLayoutTests
    {
        const float Dot = ChoiceLayout.Dot;

        /// <summary>全角 n 字の札の字の幅。12 Dot の字に字間 0.15 em</summary>
        static float Label(int n)
        {
            return n * ChoiceLayout.CardFont * 1.15f;
        }

        static ChoiceLayout.Frame Lay(params int[] chars)
        {
            var widths = new float[chars.Length];
            for (var i = 0; i < chars.Length; i++) widths[i] = Label(chars[i]);
            return ChoiceLayout.Lay(Label(6), widths);
        }

        [Test]
        public void TheCardsLineUpLeftToRightWithoutOverlap()
        {
            foreach (var f in new[] { Lay(2, 3), Lay(2, 3, 4), Lay(1, 2, 3, 4, 5) })
            {
                for (var i = 1; i < f.cards.Length; i++)
                {
                    Assert.Greater(f.cards[i].xMin, f.cards[i - 1].xMax, "札 " + i + " は前の札の右に離れて並ぶ");
                    Assert.AreEqual(f.cards[0].y, f.cards[i].y, 1e-3f, "札は一列");
                }
            }
        }

        [Test]
        public void TheRowSitsInTheMiddleInsideThePanel()
        {
            foreach (var f in new[] { Lay(2, 3), Lay(2, 3, 4), Lay(3, 3, 3, 3, 3) })
            {
                var left = f.cards[0].xMin;
                var right = f.cards[f.cards.Length - 1].xMax;
                Assert.AreEqual(0f, (left + right) * 0.5f, Dot, "札の列は板の真ん中");
                Assert.GreaterOrEqual(left, -f.size.x * 0.5f + 8f * Dot, "左の縁から離れる");
                Assert.LessOrEqual(right, f.size.x * 0.5f - 8f * Dot, "右の縁から離れる");
                foreach (var c in f.cards)
                {
                    Assert.GreaterOrEqual(c.yMin, -f.size.y * 0.5f + 8f * Dot, "下の縁から離れる");
                    Assert.Greater(c.width, Label(1), "札は字より広い");
                }
            }
        }

        [Test]
        public void ThePanelWidensForMoreCards()
        {
            var two = Lay(2, 3);
            var five = Lay(3, 3, 3, 3, 3);
            Assert.Greater(five.size.x, two.size.x);
            Assert.AreEqual(two.size.y, five.size.y, 1e-3f, "高さは札の数で変わらない");
            Assert.LessOrEqual(five.size.x, 1280f * 0.75f, "多くても画面からはみ出さない");
        }

        [Test]
        public void TheQuestionSitsAboveTheLineAboveTheCards()
        {
            var f = Lay(2, 3);
            Assert.Greater(f.question.yMin, f.line.yMax, "問いの下に線");
            Assert.Greater(f.line.yMin, f.cards[0].yMax, "線の下に札");
            Assert.LessOrEqual(f.question.yMax, f.size.y * 0.5f - 8f * Dot, "問いは上の縁から離れる");
            Assert.AreEqual(0f, f.line.center.x, Dot, "線は真ん中");
            Assert.Greater(f.line.width, Label(6) * 0.9f, "線は問いの下に渡る");
        }

        [Test]
        public void TheSmallestTextKeepsTenPixels()
        {
            // 既定の粗さ（0.75）で、1 Dot が粗い画面の 1 画素
            Assert.GreaterOrEqual(ChoiceLayout.QuestionFont / Dot, 11f - 1e-3f);
            Assert.GreaterOrEqual(ChoiceLayout.CardFont / Dot, 11f - 1e-3f);
        }

        [Test]
        public void TheHitFindsTheCardUnderThePoint()
        {
            var f = Lay(2, 3, 4);
            for (var i = 0; i < f.cards.Length; i++)
            {
                Assert.AreEqual(i, ChoiceLayout.Hit(f, f.cards[i].center), "札 " + i + " の真ん中");
                Assert.AreEqual(i, ChoiceLayout.Hit(f, new Vector2(f.cards[i].xMin + 1f, f.cards[i].yMax - 1f)), "札 " + i + " の左上の角");
            }
            var gap = new Vector2((f.cards[0].xMax + f.cards[1].xMin) * 0.5f, f.cards[0].center.y);
            Assert.AreEqual(-1, ChoiceLayout.Hit(f, gap), "札のあいだ");
            Assert.AreEqual(-1, ChoiceLayout.Hit(f, f.question.center), "問いの上");
            Assert.AreEqual(-1, ChoiceLayout.Hit(f, new Vector2(0f, f.size.y)), "板の外");
        }

        // ---- 組んだ札の当たり ----------------------------------------------

        GameObject canvasObject;

        [TearDown]
        public void Clean()
        {
            if (canvasObject != null) Object.DestroyImmediate(canvasObject);
            canvasObject = null;
        }

        [Test]
        public void TheBuiltCardsAnswerAtTheirPlaceOnScreen()
        {
            canvasObject = new GameObject("ChoiceTestCanvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.hideFlags = HideFlags.HideAndDontSave;
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var view = ChoiceView.Build((RectTransform)canvasObject.transform);
            var choice = new Choice("チップを抜く", new[] { Choice.Yes, Choice.No, "あとで" });
            view.Show(choice);
            Assert.AreEqual(-1, view.At(Vector2.zero), "伏せている間は当たらない");
            view.Visible = true;
            var corners = new Vector3[4];
            for (var i = 0; i < choice.Count; i++)
            {
                var card = view.Card(i);
                Assert.IsNotNull(card);
                Assert.AreEqual(view.Frame.cards[i].size.x, card.rect.width, 1e-2f, "札の幅は並べたとおり");
                // 重ねる Canvas では、世界の座標がそのまま画面の座標
                card.GetWorldCorners(corners);
                var middle = (corners[0] + corners[2]) * 0.5f;
                Assert.AreEqual(i, view.At(middle), "札 " + i + " の真ん中");
            }
            view.Card(0).GetWorldCorners(corners);
            var right = corners[2];
            view.Card(1).GetWorldCorners(corners);
            var between = new Vector2((right.x + corners[0].x) * 0.5f, (corners[0].y + corners[2].y) * 0.5f);
            Assert.AreEqual(-1, view.At(between), "札のあいだ");
        }

        // ---- 行を縦に並べる問い -------------------------------------------------

        [Test]
        public void StackedRowsShareAWidthAndRunDownwardWithoutOverlap()
        {
            var widths = new[] { Label(21), Label(23), Label(25), Label(23), Label(22), Label(20) };
            var f = ChoiceLayout.Lay(Label(2), widths, true);
            Assert.AreEqual(6, f.cards.Length);
            for (var i = 1; i < f.cards.Length; i++)
            {
                Assert.AreEqual(f.cards[0].xMin, f.cards[i].xMin, 1e-3f, "行の左の縁が揃う");
                Assert.AreEqual(f.cards[0].width, f.cards[i].width, 1e-3f, "行の幅が揃う");
                Assert.Less(f.cards[i].yMax, f.cards[i - 1].yMin, "行 " + i + " は前の行の下に離れて並ぶ");
            }
            Assert.GreaterOrEqual(f.cards[0].width, Label(25) + ChoiceLayout.CardInset * 2f - 1e-3f, "いちばん長い行が札に収まる");
            Assert.LessOrEqual(f.cards[0].yMax, f.line.yMin, "行は線の下");
            Assert.GreaterOrEqual(f.cards[5].yMin, -f.size.y * 0.5f, "一番下の行も板の中");
            Assert.LessOrEqual(f.cards[0].xMax, f.size.x * 0.5f, "行は板の幅に収まる");
            Assert.LessOrEqual(f.size.x, 1280f * 0.75f, "板は画面の幅に収まる");
            Assert.LessOrEqual(f.size.y * 0.5f + ChoiceLayout.Lift, 360f, "板の上の縁は画面の中");
            for (var i = 0; i < f.cards.Length; i++) Assert.AreEqual(i, ChoiceLayout.Hit(f, f.cards[i].center));
        }

        [Test]
        public void TheStackedBoardIsAnOddNumberOfDotsTall()
        {
            for (var n = 1; n <= 8; n++)
                Assert.AreEqual(1, ChoiceLayout.StackedHeightDots(n) % 2, n + " 行の板の高さは Dot の奇数倍");
            Assert.AreEqual(ChoiceLayout.HeightDots, ChoiceLayout.StackedHeightDots(1), "1 行なら横の並びと同じ高さ");
        }

        [Test]
        public void TheBuiltRowsAnswerAtTheirPlaceAndReadFromTheLeft()
        {
            canvasObject = new GameObject("ChoiceTestCanvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.hideFlags = HideFlags.HideAndDontSave;
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var view = ChoiceView.Build((RectTransform)canvasObject.transform);
            var choice = Choice.Rows("潜る", new[] { "女　6　『メイ』　2156/03/02 07:14", "男　78　『アルベルト』　2156/03/02 15:47", "男　41　『リー』　2156/03/03 11:38" });
            view.Show(choice);
            view.Visible = true;
            var corners = new Vector3[4];
            for (var i = 0; i < choice.Count; i++)
            {
                var card = view.Card(i);
                Assert.IsNotNull(card);
                card.GetWorldCorners(corners);
                Assert.AreEqual(i, view.At((corners[0] + corners[2]) * 0.5f), "行 " + i + " の真ん中");
                var label = card.GetComponentInChildren<TMPro.TMP_Text>();
                Assert.AreEqual(TMPro.TextAlignmentOptions.Left, label.alignment, "行の字は左へ揃える");
            }
            // 同じ板を横の並びに使い直すと、字は真ん中へ戻る
            view.Show(new Choice("チップを抜く"));
            Assert.AreEqual(TMPro.TextAlignmentOptions.Center, view.Card(0).GetComponentInChildren<TMPro.TMP_Text>().alignment);
        }

        // 行は列の頭を揃えた表に組む。名の長さが違っても日時の頭が揃う。後ろの小さい字は表の右の同じ所から始まる
        [Test]
        public void TheBuiltRowsLineUpTheirColumnsAndTheirNotes()
        {
            canvasObject = new GameObject("ChoiceTestCanvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.hideFlags = HideFlags.HideAndDontSave;
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var view = ChoiceView.Build((RectTransform)canvasObject.transform);
            var rows = new[] { "女　6　『メイ』　2156/03/02 07:14", "男　78　『アルベルト』　2156/03/02 15:47", "男　41　『リー』　2156/03/03 11:38" };
            var choice = Choice.Rows("潜る", rows, new[] { "未照合　1人", "未照合　2人", "" });
            view.Show(choice);
            view.Visible = true;
            string date = null;
            float from = 0f, wide = 0f;
            for (var i = 0; i < choice.Count; i++)
            {
                var card = view.Card(i);
                var label = card.Find("Label").GetComponent<TMPro.TMP_Text>();
                // 日時の前の <pos> が、どの行でも同じ
                var at = label.text.LastIndexOf("<pos=", System.StringComparison.Ordinal);
                Assert.GreaterOrEqual(at, 0, "列に組んでいない: " + label.text);
                var shut = label.text.IndexOf('>', at);
                var pos = label.text.Substring(at, shut - at + 1);
                if (date == null) date = pos;
                Assert.AreEqual(date, pos, "日時の頭が揃っていない: " + rows[i]);
                StringAssert.EndsWith(rows[i].Substring(rows[i].LastIndexOf('　') + 1), label.text);
                if (i == 0) wide = card.rect.width;
                Assert.AreEqual(wide, card.rect.width, 0.01f, "札の幅は同じ");
                var note = card.Find("Note");
                if (choice.Note(i).Length == 0)
                {
                    Assert.IsTrue(note == null || !note.gameObject.activeSelf, "小さい字の無い行には出さない");
                    continue;
                }
                Assert.IsNotNull(note);
                var text = note.GetComponent<TMPro.TMP_Text>();
                Assert.AreEqual(choice.Note(i), text.text);
                Assert.Less(text.fontSize, label.fontSize, "行の字より小さい");
                var left = ((RectTransform)note).offsetMin.x;
                if (i == 0) from = left;
                Assert.AreEqual(from, left, 0.01f, "小さい字の頭が揃っていない");
                // 小さい字は行の字の右にあり、札の中に収まる
                Assert.Greater(left, label.GetPreferredValues(label.text).x);
                Assert.LessOrEqual(left + text.GetPreferredValues(text.text).x, card.rect.width + 0.01f);
            }
            // 横の並びに使い直すと小さい字は伏せる
            view.Show(new Choice("チップを抜く"));
            var kept = view.Card(0).Find("Note");
            Assert.IsTrue(kept == null || !kept.gameObject.activeSelf);
        }

        // 見出しは線と行のあいだに1行入り、行の字と頭が揃う。見出しの無い問いの並びは変わらない
        [Test]
        public void TheHeadingSitsBetweenTheLineAndTheRows()
        {
            var widths = new[] { Label(21), Label(23), Label(25) };
            var plain = ChoiceLayout.Lay(Label(2), widths, true);
            var f = ChoiceLayout.Lay(Label(2), widths, true, Label(10));
            Assert.AreEqual(0f, plain.heading.width, "見出しの無い問いには行を取らない");
            Assert.Greater(f.heading.height, 0f);
            Assert.LessOrEqual(f.heading.yMax, f.line.yMin, "見出しは線の下");
            Assert.Greater(f.heading.yMin, f.cards[0].yMax, "見出しは一行目の上に離れて置く");
            Assert.AreEqual(f.cards[0].xMin + ChoiceLayout.CardInset, f.heading.xMin, 1e-3f, "見出しの頭は行の字の頭に揃う");
            Assert.AreEqual(plain.cards[0].width, f.cards[0].width, 1e-3f, "行より短い見出しでは札の幅は変わらない");
            Assert.Greater(f.size.y, plain.size.y, "板は見出しの分だけ高い");
            Assert.GreaterOrEqual(f.cards[2].yMin, -f.size.y * 0.5f, "一番下の行も板の中");
            // 行より長い見出しは札の幅を広げて収める
            var wide = ChoiceLayout.Lay(Label(2), widths, true, Label(30));
            Assert.GreaterOrEqual(wide.heading.width, Label(30) - 1e-3f);
            Assert.AreEqual(wide.cards[0].xMin + ChoiceLayout.CardInset, wide.heading.xMin, 1e-3f);
            // 横に並べる問いは見出しを持たない
            Assert.AreEqual(0f, ChoiceLayout.Lay(Label(6), new[] { Label(2), Label(3) }, false, Label(10)).heading.width);
            // 6 行に見出しを入れても板は画面の中
            var six = ChoiceLayout.Lay(Label(2), new[] { Label(21), Label(23), Label(25), Label(23), Label(22), Label(20) }, true, Label(14));
            Assert.LessOrEqual(six.size.y * 0.5f + ChoiceLayout.Lift, 360f, "板の上の縁は画面の中");
            Assert.GreaterOrEqual(six.cards[5].yMin, -six.size.y * 0.5f, "6 行目も板の中");
            for (var i = 0; i < six.cards.Length; i++) Assert.AreEqual(i, ChoiceLayout.Hit(six, six.cards[i].center));
            Assert.AreEqual(-1, ChoiceLayout.Hit(six, six.heading.center), "見出しは選べない");
        }

        // 場面 3 のリストの見出し。空の名にカーソルが付く。見出しの無い問いに使い直すと伏せる
        [Test]
        public void TheBuiltHeadingReadsAboveTheRowsWithACursor()
        {
            canvasObject = new GameObject("ChoiceTestCanvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.hideFlags = HideFlags.HideAndDontSave;
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var view = ChoiceView.Build((RectTransform)canvasObject.transform);
            var rows = new[] { "女　6　『メイ』　2156/03/02 07:14", "男　78　『アルベルト』　2156/03/02 15:47" };
            var heading = ConnectDirector.TargetHeading();
            view.Visible = true;
            view.Show(Choice.Rows("潜る", rows, null, heading));
            var made = view.Root.Find("Heading");
            Assert.IsNotNull(made, "見出しを作っていない");
            Assert.IsTrue(made.gameObject.activeSelf);
            var text = made.GetComponent<TMPro.TMP_Text>();
            Assert.AreEqual(heading, text.text);
            Assert.AreEqual(TMPro.TextAlignmentOptions.Left, text.alignment, "見出しは行の字と同じく左へ揃える");
            Assert.Less(text.fontSize, view.Card(0).Find("Label").GetComponent<TMPro.TMP_Text>().fontSize, "行の字より小さい");
            Assert.Greater(((RectTransform)made).anchoredPosition.y, view.Card(0).anchoredPosition.y, "一行目の上");
            var cursor = made.GetComponentInChildren<TextCursor>(true);
            Assert.IsNotNull(cursor, "空の名にカーソルが無い");
            Assert.IsTrue(cursor.Shown);
            // カーソルは空の名の開きの鉤括弧のすぐ後ろ
            text.ForceMeshUpdate(true);
            var info = text.textInfo;
            int open = -1, close = -1;
            for (var i = 0; i < info.characterCount; i++)
            {
                if (info.characterInfo[i].character == RowDrain.Open) open = i;
                if (info.characterInfo[i].character == RowDrain.Close) close = i;
            }
            Assert.Greater(close, open);
            var x = cursor.transform.localPosition.x;
            Assert.Greater(x, info.characterInfo[open].xAdvance - 0.01f, "開きの鉤括弧より右");
            Assert.Less(x, info.characterInfo[close].topRight.x, "閉じの鉤括弧より左");
            // 見出しの無い問いに使い直すと伏せる
            view.Show(Choice.Rows("潜る", rows));
            Assert.IsFalse(made.gameObject.activeSelf, "見出しの無い問いに見出しが残っている");
            view.Show(new Choice("チップを抜く"));
            Assert.IsFalse(made.gameObject.activeSelf);
        }

        // ---- マウスの出入り ----------------------------------------------------

        [Test]
        public void RestingOnACardWhenItOpensDoesNotChoose()
        {
            var p = new ChoicePointer();
            p.Step(1, false, false);
            Assert.AreEqual(-1, p.Entered);
            p.Step(1, false, false);
            Assert.AreEqual(-1, p.Entered);
        }

        [Test]
        public void EnteringACardChoosesItOnce()
        {
            var p = new ChoicePointer();
            p.Step(-1, false, false);
            p.Step(0, false, false);
            Assert.AreEqual(0, p.Entered);
            p.Step(0, false, false);
            Assert.AreEqual(-1, p.Entered, "上にいるだけでは選び直さない");
            p.Step(-1, false, false);
            Assert.AreEqual(-1, p.Entered, "外へ出ても選ばない");
            p.Step(1, false, false);
            Assert.AreEqual(1, p.Entered);
        }

        [Test]
        public void PressAndReleaseOnTheSameCardPicksIt()
        {
            var p = new ChoicePointer();
            p.Step(1, false, false);
            p.Step(1, true, false);
            Assert.AreEqual(-1, p.Picked, "押しただけでは決めない");
            p.Step(1, false, true);
            Assert.AreEqual(1, p.Picked);
            p.Step(0, true, true);
            Assert.AreEqual(0, p.Picked, "一フレームのうちに押して離しても決める");
        }

        [Test]
        public void SlidingOffOrReleasingAnOldPressDoesNotPick()
        {
            var p = new ChoicePointer();
            p.Step(-1, false, false);
            p.Step(0, false, true);
            Assert.AreEqual(-1, p.Picked, "出す前から押していたボタン（字幕を送ったクリック）を離しても決めない");
            p.Step(0, true, false);
            p.Step(1, false, true);
            Assert.AreEqual(-1, p.Picked, "押した札と違う札で離しても決めない");
            p.Step(-1, true, false);
            p.Step(-1, false, true);
            Assert.AreEqual(-1, p.Picked, "札の外");
        }
    }
}
