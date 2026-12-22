using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>記憶から戻った自室で右上の行から字が1つずつ見えなくなる進み方と行の持ち越し（場面5と場面7）</summary>
    public sealed class RowDrainTests
    {
        const string Row = "女　6　『メイ』　2156/03/02 07:14";
        // 女と6で2字、メイで2字、日付で10字、時刻で5字
        const int Letters = 19;

        static RowDrain Make(string row = Row)
        {
            return new RowDrain(row, 2f, 1.8f, 1.5f, 1f);
        }

        /// <summary>タグに従って読んだ時に見えている字だけの並び。空白は除く</summary>
        static string Seen(string text)
        {
            var seen = string.Empty;
            var hidden = false;
            for (var i = 0; i < text.Length; i++)
            {
                if (string.CompareOrdinal(text, i, RowDrain.Hide, 0, RowDrain.Hide.Length) == 0)
                {
                    Assert.IsFalse(hidden, "透明にするタグが続いている: " + text);
                    hidden = true;
                    i += RowDrain.Hide.Length - 1;
                }
                else if (string.CompareOrdinal(text, i, RowDrain.Show, 0, RowDrain.Show.Length) == 0)
                {
                    Assert.IsTrue(hidden, "見えるようにするタグが続いている: " + text);
                    hidden = false;
                    i += RowDrain.Show.Length - 1;
                }
                else if (!hidden && !char.IsWhiteSpace(text[i])) seen += text[i];
            }
            return seen;
        }

        static string Bare(string text)
        {
            return text.Replace(RowDrain.Hide, string.Empty).Replace(RowDrain.Show, string.Empty);
        }

        [Test]
        public void TheRowIsWholeUntilTheHoldEnds()
        {
            var drain = Make();
            Assert.AreEqual(Letters, drain.Count);
            Assert.AreEqual(0, drain.Gone(0f));
            Assert.AreEqual(0, drain.Gone(1.99f));
            Assert.AreEqual(Row, drain.Text(0), "字がそろっている間はタグを入れない");
        }

        [Test]
        public void OneLetterGoesAtATime()
        {
            var drain = Make();
            for (var gone = 0; gone <= drain.Count; gone++)
            {
                var text = drain.Text(gone);
                Assert.AreEqual(Row, Bare(text), "字は消さずに残す");
                Assert.AreEqual(Letters + 2 - gone, Seen(text).Length);
            }
            var last = 0;
            for (var t = 0f; t <= drain.Total; t += 0.01f)
            {
                var gone = drain.Gone(t);
                Assert.That(gone - last, Is.InRange(0, 1), t + "秒");
                last = gone;
            }
        }

        [Test]
        public void OnlyTheBracketsAreLeft()
        {
            var drain = Make();
            Assert.AreEqual(Letters, drain.Gone(3.8f));
            Assert.AreEqual("『』", Seen(drain.Text(drain.Gone(3.8f))));
            Assert.AreEqual(1f, drain.Alpha(3.8f));
            Assert.AreEqual(1f, drain.Alpha(5.2f));
        }

        [Test]
        public void TheOrderIsMixedAndTheSameEveryTime()
        {
            var order = string.Empty;
            for (var gone = 0; gone <= Letters; gone++)
            {
                Assert.AreEqual(Make().Text(gone), Make().Text(gone));
                order += Seen(Make().Text(gone)) + "\n";
            }
            // 左から順に抜けるなら途中の形は行の後ろの部分と鉤括弧だけになる
            var left = string.Empty;
            var letters = "女6『メイ』2156/03/0207:14";
            for (var gone = 0; gone <= Letters; gone++)
            {
                var skip = gone;
                foreach (var c in letters)
                {
                    if (c != RowDrain.Open && c != RowDrain.Close && skip > 0) { skip--; continue; }
                    left += c;
                }
                left += "\n";
            }
            Assert.AreNotEqual(left, order);
        }

        [Test]
        public void TheWholeFadesAtTheEnd()
        {
            var drain = Make();
            Assert.That(drain.Total, Is.EqualTo(6.3f).Within(1e-4f));
            Assert.That(drain.Alpha(5.8f), Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(drain.Alpha(6.3f), Is.EqualTo(0f).Within(1e-3f));
            Assert.AreEqual(0f, drain.Alpha(10f));
        }

        [Test]
        public void EmptyRowsAndZeroSecondsDoNotBreak()
        {
            Assert.AreEqual(string.Empty, Make(null).Text(0));
            Assert.AreEqual(0, Make("『』").Count);
            var drain = new RowDrain(Row, 0f, 0f, 0f, 0f);
            Assert.AreEqual(Letters, drain.Gone(0f));
            Assert.AreEqual(0f, drain.Alpha(0f));
        }

        [Test]
        public void TheRowIsHandedOverOnlyOnce()
        {
            DiveHandoff.Clear();
            Assert.IsNull(DiveHandoff.TakeRow());
            DiveHandoff.KeepRow(Row, 22f);
            Assert.AreEqual(22f, DiveHandoff.RowFont);
            Assert.AreEqual(Row, DiveHandoff.TakeRow());
            Assert.IsNull(DiveHandoff.TakeRow());
            Assert.AreEqual(0f, DiveHandoff.RowFont);
            DiveHandoff.KeepRow(Row, 22f);
            DiveHandoff.Clear();
            Assert.IsNull(DiveHandoff.TakeRow());
        }

        [Test]
        public void ResumingASaveDropsTheRow()
        {
            DiveHandoff.KeepRow(Row, 22f);
            SaveStore.Restore(new SaveData { stage = 5, scene = "Rest" });
            Assert.IsNull(DiveHandoff.TakeRow());
            DiveHandoff.Clear();
        }
    }
}
