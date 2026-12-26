using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>エンディングの段取りの秒（EndingBeats）。明けてからの秒から、黒・走行音・目・景色・クレジットが決まる</summary>
    public class EndingBeatsTests
    {
        [Test]
        public void BlackUntilTheRideThenOpensAndCloses()
        {
            var b = new EndingBeats();
            Assert.AreEqual(1f, b.Cover(-1f), 1e-5f, "明ける前は黒");
            Assert.AreEqual(1f, b.Cover(0f), 1e-5f, "頭から明け始める");
            Assert.AreEqual(0.5f, b.Cover(b.openFade * 0.5f), 1e-5f);
            Assert.AreEqual(0f, b.Cover(b.openFade), 1e-5f);
            Assert.AreEqual(0f, b.Cover(b.fadeOutFrom - 0.01f), 1e-5f);
            Assert.AreEqual(0.5f, b.Cover((b.fadeOutFrom + b.fadeOutTo) * 0.5f), 1e-5f);
            Assert.AreEqual(1f, b.Cover(b.fadeOutTo), 1e-5f);
            Assert.AreEqual(1f, b.Cover(b.EndAt + 10f), 1e-5f);
        }

        [Test]
        public void TheRoadIsHeardUntilTheBlack()
        {
            var b = new EndingBeats();
            Assert.AreEqual(0f, b.Road(-1f), "明ける前は鳴らない");
            Assert.AreEqual(1f, b.Road(0f));
            Assert.AreEqual(1f, b.Road(b.creditsFrom));
            for (var t = b.fadeOutFrom; t <= b.fadeOutTo; t += 0.1f) Assert.AreEqual(1f, b.Road(t) + b.Cover(t), 1e-5f, "終わりの黒と一緒に消える");
            Assert.AreEqual(0f, b.Road(b.fadeOutTo));
        }

        [Test]
        public void ZeroFadeOpensAtOnce()
        {
            var b = new EndingBeats { openFade = 0f };
            Assert.AreEqual(0f, b.Cover(0f), "明けに秒が無ければその場で明ける");
        }

        [Test]
        public void SceneryChangesEveryEightSecondsFromTheCredits()
        {
            var b = new EndingBeats();
            Assert.AreEqual(0f, b.BandFrom(0, 7));
            Assert.AreEqual(b.creditsFrom, b.BandFrom(1, 7), 1e-4f, "二つ目はクレジットと一緒に入る");
            for (var i = 1; i < 6; i++) Assert.AreEqual(8f, b.BandFrom(i + 1, 7) - b.BandFrom(i, 7), 1e-3f);
            Assert.AreEqual(8f, b.fadeOutFrom - b.BandFrom(6, 7), 1e-3f, "最後の景色もフェードアウトまで同じ長さ");
            Assert.AreEqual(0f, b.BandFrom(0, 1));
        }

        [Test]
        public void GlanceTurnsOnceAndComesBack()
        {
            var b = new EndingBeats();
            Assert.AreEqual(0f, b.Glance(b.glanceAt), 1e-5f);
            Assert.AreEqual(0.5f, b.Glance(b.glanceAt + b.glanceTurn * 0.5f), 1e-4f, "回るのは Face と同じなめらかさ");
            Assert.AreEqual(1f, b.Glance(b.glanceAt + b.glanceTurn + b.glanceHold * 0.5f), 1e-5f);
            Assert.AreEqual(0f, b.Glance(b.GlanceEnd), 1e-5f);
            Assert.AreEqual(0f, b.Glance(b.GlanceEnd + 30f), 1e-5f, "一度だけ");
            Assert.AreEqual(PlayerController.FaceSeconds, b.glanceTurn, 1e-5f);
            Assert.Less(b.GlanceEnd, b.creditsFrom, "目は、クレジットが入って景色が替わる前に前へ戻っている");
        }

        [Test]
        public void GlanceStartsFiveSecondsAfterOpening()
        {
            Assert.AreEqual(5f, new EndingBeats().glanceAt, 1e-5f);
        }

        [Test]
        public void CreditsRollAndSettleBeforeTheFade()
        {
            var b = new EndingBeats();
            Assert.IsFalse(b.Rolling(b.creditsFrom - 0.01f));
            Assert.IsTrue(b.Rolling(b.creditsFrom));
            Assert.AreEqual(0f, b.Roll(b.creditsFrom), 1e-5f);
            Assert.AreEqual(1f, b.Roll(b.creditsTo), 1e-5f);
            Assert.AreEqual(1f, b.Roll(b.fadeOutFrom), 1e-5f, "最後の行で止まってからフェードアウト");
            Assert.Less(b.creditsTo, b.fadeOutFrom);
            Assert.AreEqual(b.BandFrom(6, 7), b.creditsTo, 1e-3f, "最後の行は最後の景色と一緒に止まる");
            Assert.IsFalse(b.Rolling(b.fadeOutTo));
        }

        [Test]
        public void CreditsMoveAtAReadablePace()
        {
            // 列は 720 画素。一行が下の縁から上の縁まで抜ける秒で見る。中身の長さは組んだ時の実寸（最後の行の深さ 1,930 画素）
            var b = new EndingBeats();
            var pace = (CreditRoll.Offset(1f, 720f, 1930f) - CreditRoll.Offset(0f, 720f, 1930f)) / (b.creditsTo - b.creditsFrom);
            Assert.Greater(720f / pace, 9f, "速すぎて読めない");
            Assert.Less(720f / pace, 15f, "遅すぎる");
        }

        [Test]
        public void EndsAfterTheBlackAndIgnitionTailFades()
        {
            var b = new EndingBeats();
            Assert.IsFalse(b.Finished(b.fadeOutTo));
            Assert.IsTrue(b.Finished(b.fadeOutTo + b.titleAfter));
            Assert.AreEqual(1f, b.IgnitionTail(0f), 1e-5f);
            Assert.AreEqual(0f, b.IgnitionTail(b.ignitionFade), 1e-5f);
            Assert.AreEqual(b.ignitionAt + b.openAfter, b.OpenAt, 1e-5f);
            Assert.Less(b.ignitionFrom, 3.85f, "鍵を回す音の前から鳴らす");
            Assert.Greater(b.ignitionFrom + b.openAfter, 4.5f, "鍵を回す音は黒の中で鳴る");
            Assert.Greater(b.IgnitionTail(6.0f - b.ignitionFrom - b.openAfter), 0.4f, "エンジンの吹き上がり（素材の 5.3〜6.2 秒）が、明けていく間に聞こえる");
            Assert.LessOrEqual(b.OpenAt, 1.2f, "真っ黒を長く見せない");
        }
    }
}
