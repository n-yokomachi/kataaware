using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>場面4で、別の記憶でもう読んだ行を見分ける（<see cref="DiveHeard"/>）</summary>
    public sealed class DiveHeardTests
    {
        const string Bread = "ルーカス「鳩にパンあげていい？」";
        const string Wait = "カルラ「待って」";

        [Test]
        public void ALineIsNewOnlyTheFirstTimeItIsRead()
        {
            var heard = new DiveHeard();
            Assert.IsFalse(heard.Has(Bread));
            Assert.IsTrue(heard.Add(Bread), "初めて読む行");
            Assert.IsTrue(heard.Has(Bread));
            Assert.IsFalse(heard.Add(Bread), "別の記憶の同じ行は、もう読んだ行");
            Assert.AreEqual(1, heard.Count);
            Assert.IsFalse(heard.Has(Wait));
        }

        [Test]
        public void AnEmptyLineIsNeverRead()
        {
            var heard = new DiveHeard();
            Assert.IsFalse(heard.Add(null));
            Assert.IsFalse(heard.Add(""));
            Assert.IsFalse(heard.Has(null));
            Assert.AreEqual(0, heard.Count);
        }

        [Test]
        public void TheLinesComeBackFromWhatWasKept()
        {
            var heard = new DiveHeard();
            heard.Add(Wait);
            heard.Add(Bread);
            var kept = heard.Lines();
            Assert.That(kept, Is.EquivalentTo(new[] { Wait, Bread }));

            var back = new DiveHeard();
            back.Add("前の回の行");
            back.Restore(kept);
            Assert.AreEqual(2, back.Count);
            Assert.IsTrue(back.Has(Wait));
            Assert.IsTrue(back.Has(Bread));
            Assert.IsFalse(back.Has("前の回の行"), "戻す前の中身は残さない");

            back.Restore(null);
            Assert.AreEqual(0, back.Count, "行を持たない古い写しからは空で始まる");
        }

        // 会話ひとつが丸ごともう読んだ行なら、相手を選ばせずに流す（DiveOverhear）。読んでいない行が1つでもあれば流さない
        [Test]
        public void AConversationIsReadOnlyWhenEveryLineOfItWasRead()
        {
            var said = new[]
            {
                new Said { line = "カルラ「ルーカス」" },
                new Said { line = Bread, partner = "Grandmother" },
                new Said { line = Wait, partner = "Grandmother" },
            };
            var heard = new DiveHeard();
            heard.Add(Bread);
            Assert.IsFalse(heard.All(said, new[] { 1, 2 }), "2行のうち1行だけ読んだ");
            heard.Add(Wait);
            Assert.IsTrue(heard.All(said, new[] { 1, 2 }));
            Assert.IsFalse(heard.All(said, new[] { 0, 1 }), "読んでいない行が混ざる");
            Assert.IsFalse(heard.All(said, new[] { 1, 9 }), "名簿に無い番号");
            Assert.IsFalse(heard.All(said, new int[0]), "行の無い会話");
            Assert.IsFalse(heard.All(said, null));
            Assert.IsFalse(heard.All(null, new[] { 1 }));
        }

        [Test]
        public void ALineAlreadyReadStaysLongEnoughToRecognise()
        {
            // 7字の行は下限、40字の行は上限に収まる（一覧の行は7〜33字）
            Assert.AreEqual(1.2f, DiveHeard.Seconds("マテオ「んー」", 0.075f, 1.2f, 3f), 1e-4f);
            Assert.AreEqual(DiveHeard.Onset + 0.075f * 16f, DiveHeard.Seconds(Bread, 0.075f, 1.2f, 3f), 1e-4f);
            Assert.AreEqual(3f, DiveHeard.Seconds(new string('あ', 40), 0.075f, 1.2f, 3f), 1e-4f);
            Assert.AreEqual(1.2f, DiveHeard.Seconds(null, 0.075f, 1.2f, 3f), 1e-4f);
            for (var n = 1; n < 40; n++)
                Assert.LessOrEqual(DiveHeard.Seconds(new string('あ', n), 0.075f, 1.2f, 3f),
                    DiveHeard.Seconds(new string('あ', n + 1), 0.075f, 1.2f, 3f), "長い行ほど短くはならない");
        }
    }
}
