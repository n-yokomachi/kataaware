using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>場面4の照合の進み（<see cref="DiveMatch"/>）</summary>
    public sealed class DiveMatchTests
    {
        const float Frame = 1f / 60f;

        [Test]
        public void NothingRunsBeforeItBegins()
        {
            var match = new DiveMatch();
            Assert.IsFalse(match.Running);
            Assert.IsFalse(match.Told);
            Assert.AreEqual(-1, match.At);
            Assert.IsFalse(match.Tick(10f), "始めていない照合は結果を出さない");
            match.Begin(0);
            Assert.IsFalse(match.Running, "人の居ない記憶は照合しない");
        }

        [Test]
        public void ItWaitsThenGoesThroughTheNamesInOrderAndStopsOnTheUser()
        {
            var match = new DiveMatch();
            match.Begin(3);
            Assert.IsTrue(match.Running);
            Assert.AreEqual(-1, match.At, "全員の名が入ってすぐはまだどの名も照合していない");
            // いちばん人の多い記憶は3人。歩き出すのを待たせる長さにしない
            Assert.Less(match.Total, 4f);

            var seen = new System.Collections.Generic.List<int>();
            var told = 0;
            for (var t = 0f; t < match.Total + 1f; t += Frame)
            {
                if (match.Tick(Frame)) told++;
                if (seen.Count == 0 || seen[seen.Count - 1] != match.At) seen.Add(match.At);
            }
            // 待ち、名を頭から順に3つ、利用者の行、結果
            CollectionAssert.AreEqual(new[] { -1, 0, 1, 2, 3, -1 }, seen);
            Assert.AreEqual(1, told, "結果は1回だけ出る");
            Assert.IsTrue(match.Told);
            Assert.IsFalse(match.Running);
        }

        [Test]
        public void EachBeatLastsAsLongAsItSays()
        {
            var match = new DiveMatch();
            match.Begin(2);
            match.Tick(DiveMatch.Settle - 0.01f);
            Assert.AreEqual(-1, match.At);
            match.Tick(0.02f);
            Assert.AreEqual(0, match.At);
            match.Tick(DiveMatch.PerName);
            Assert.AreEqual(1, match.At);
            match.Tick(DiveMatch.PerName);
            Assert.AreEqual(2, match.At, "全部の名を通ると利用者の行で止まる");
            Assert.IsFalse(match.Tick(DiveMatch.OnUser - 0.05f));
            Assert.AreEqual(2, match.At);
            Assert.IsTrue(match.Tick(0.1f));
            Assert.AreEqual(DiveMatch.Settle + 2f * DiveMatch.PerName + DiveMatch.OnUser, match.Total, 1e-4f);
        }

        [Test]
        public void LaterMatchesRunFasterUpToALimit()
        {
            Assert.AreEqual(1f, DiveMatch.Pace(0), 1e-5f, "初めの照合は元の速さ");
            Assert.AreEqual(1f, DiveMatch.Pace(-3), 1e-5f);
            Assert.Greater(DiveMatch.Pace(1), DiveMatch.Pace(0));
            Assert.Greater(DiveMatch.Pace(4), DiveMatch.Pace(3));
            Assert.AreEqual(2f, DiveMatch.Pace(4), 1e-5f, "5回目は半分の秒で終わる");
            Assert.AreEqual(DiveMatch.PaceMost, DiveMatch.Pace(8), 1e-5f);
            Assert.AreEqual(DiveMatch.PaceMost, DiveMatch.Pace(15), 1e-5f, "上限より速くしない");
            // 3人の照合は初めが3.35秒。いちばん速くても1秒より長く見せる
            var match = new DiveMatch();
            match.Begin(3);
            Assert.Greater(match.Total / DiveMatch.PaceMost, 1f);
        }

        [Test]
        public void AMemoryAlreadyMatchedStartsWithItsVerdict()
        {
            var match = new DiveMatch();
            match.Reset(true);
            Assert.IsTrue(match.Told);
            Assert.IsFalse(match.Running);
            Assert.AreEqual(-1, match.At);
            Assert.IsFalse(match.Tick(10f), "結果を2回は出さない");
            Assert.IsFalse(match.Hushing, "戻って来た記憶では環境音を引かない");
            Assert.AreEqual(1f, match.Gain);
        }

        [Test]
        public void LeavingTheMemoryDropsAHalfDoneMatch()
        {
            var match = new DiveMatch();
            match.Begin(3);
            match.Tick(DiveMatch.Settle + DiveMatch.PerName * 1.5f);
            Assert.AreEqual(1, match.At);
            match.Reset();
            Assert.IsFalse(match.Running);
            Assert.IsFalse(match.Told);
            Assert.AreEqual(-1, match.At);
            match.Begin(3);
            Assert.AreEqual(-1, match.At, "戻って来たら頭から照合し直す");
        }

        [Test]
        public void TheAmbienceClockStartsOnTheVerdictAndRunsOnItsOwn()
        {
            var match = new DiveMatch();
            match.Begin(1);
            match.Fade(1f);
            Assert.IsFalse(match.Hushing, "結果が出る前は引かない");
            Assert.AreEqual(1f, match.Gain);
            Assert.IsTrue(match.Tick(match.Total));
            Assert.IsTrue(match.Hushing);
            Assert.AreEqual(1f, match.Gain, 1e-4f, "引き始めは元の大きさから");
            // 照合の時計は止まっていても、環境音の時計は進む
            match.Fade(DiveMatch.HushIn);
            Assert.AreEqual(DiveMatch.HushTo, match.Gain, 1e-4f);
            match.Fade(DiveMatch.HushOut);
            Assert.IsFalse(match.Hushing);
            Assert.AreEqual(1f, match.Gain);
            Assert.IsTrue(match.Told, "環境音が戻っても結果は出たまま");
        }

        [Test]
        public void LeavingTheMemoryMidDipPutsTheAmbienceBack()
        {
            var match = new DiveMatch();
            match.Begin(1);
            match.Tick(match.Total);
            match.Fade(DiveMatch.HushIn);
            Assert.Less(match.Gain, 0.5f);
            match.Reset();
            Assert.IsFalse(match.Hushing);
            Assert.AreEqual(1f, match.Gain);
        }

        [Test]
        public void TheAmbienceDipsOnTheVerdictAndComesBack()
        {
            Assert.AreEqual(1f, DiveMatch.Hush(-1f), "結果が出る前は引かない");
            Assert.AreEqual(1f, DiveMatch.Hush(0f), 1e-4f, "引き始めは元の大きさから");
            Assert.AreEqual(DiveMatch.HushTo, DiveMatch.Hush(DiveMatch.HushIn), 1e-4f);
            var last = DiveMatch.Hush(DiveMatch.HushIn);
            for (var t = DiveMatch.HushIn; t < DiveMatch.HushIn + DiveMatch.HushOut; t += Frame)
            {
                var now = DiveMatch.Hush(t);
                Assert.GreaterOrEqual(now, last - 1e-5f, "戻る間に下がり直さない");
                Assert.LessOrEqual(now - last, 0.02f, "1フレームで跳ねない");
                last = now;
            }
            Assert.Greater(last, 0.99f);
            Assert.AreEqual(1f, DiveMatch.Hush(DiveMatch.HushIn + DiveMatch.HushOut));
            Assert.Less(DiveMatch.HushTo, 0.6f, "引いたと分かる深さ");
            Assert.Greater(DiveMatch.HushTo, 0f, "無音にはしない");
        }
    }
}
