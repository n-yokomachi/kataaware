using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>場面8の仮眠の前に車が路肩へ動いて停まる所の時刻表</summary>
    public class PullOverTests
    {
        /// <summary>テストで使う値。停まるまで8秒、エンジンが止まりきるまで3秒、瞼が落ち始めるまで1.6秒。DriveDirector の既定とは別に持つ</summary>
        static PullOver Pull()
        {
            return new PullOver(8f, 3f, 1.6f);
        }

        [Test]
        public void TheCarSlowsGentlyAtBothEndsAndStops()
        {
            var pull = Pull();
            Assert.AreEqual(1f, pull.Speed(0f), 1e-6f, "始まりは帯の速さ");
            Assert.AreEqual(0.5f, pull.Speed(4f), 1e-4f, "真ん中で半分");
            Assert.AreEqual(0f, pull.Speed(pull.StopAt), 1e-6f, "停まった");
            Assert.AreEqual(0f, pull.Speed(pull.StopAt + 5f), 1e-6f, "停まったまま");
            Assert.Greater(pull.Speed(0.2f), 0.99f, "踏み始めは緩い");
            Assert.Less(pull.Speed(7.8f), 0.01f, "停まる手前も緩い");
            for (var t = 0f; t < 8f; t += 0.25f)
                Assert.GreaterOrEqual(pull.Speed(t), pull.Speed(t + 0.25f), "速さは上がらない。" + t + "秒");
        }

        [Test]
        public void TheBrakingIsTheSlopeOfTheSpeed()
        {
            var pull = Pull();
            Assert.AreEqual(0f, pull.Braking(0f), 1e-6f);
            Assert.AreEqual(1.5f / 8f, pull.Braking(4f), 1e-5f, "真ん中がいちばん強い");
            Assert.AreEqual(0f, pull.Braking(pull.StopAt), 1e-6f, "停まった後は減速しない");
            const float step = 0.01f;
            for (var t = 0.5f; t < 7.5f; t += 0.5f)
            {
                var slope = (pull.Speed(t - step) - pull.Speed(t + step)) / (2f * step);
                Assert.AreEqual(slope, pull.Braking(t), 1e-3f, t + "秒");
            }
        }

        [Test]
        public void TheCarReachesTheShoulderBeforeItStops()
        {
            var pull = Pull();
            Assert.AreEqual(8f * PullOver.ShiftShare, pull.ShiftedAt, 1e-5f);
            Assert.Less(pull.ShiftedAt, pull.StopAt);
            Assert.AreEqual(0f, pull.Side(0f), 1e-6f);
            Assert.AreEqual(1f, pull.Side(pull.ShiftedAt), 1e-6f, "路肩へ動ききった");
            Assert.AreEqual(1f, pull.Side(pull.StopAt), 1e-6f);
            Assert.Greater(pull.Speed(pull.ShiftedAt), 0.2f, "動ききった時はまだ走っている");
            Assert.AreEqual(0f, pull.Sliding(0f), 1e-6f);
            Assert.AreEqual(0f, pull.Sliding(pull.ShiftedAt), 1e-6f, "動ききった後は横へ動かない");
            Assert.AreEqual(1.5f / pull.ShiftedAt, pull.Sliding(pull.ShiftedAt * 0.5f), 1e-5f);
        }

        [Test]
        public void TheEngineRunsUntilTheStopAndThenDies()
        {
            var pull = Pull();
            Assert.AreEqual(1f, pull.Engine(0f), 1e-6f);
            Assert.AreEqual(1f, pull.Engine(pull.StopAt - 0.01f), 1e-6f, "停まるまでは掛かっている");
            Assert.AreEqual(0.5f, pull.Engine(pull.StopAt + 1.5f), 1e-4f);
            Assert.AreEqual(0f, pull.Engine(pull.StopAt + 3f), 1e-6f, "止まりきった");
            Assert.AreEqual(0f, pull.Engine(pull.StopAt + 30f), 1e-6f);
        }

        [Test]
        public void TheLidsStartAfterTheStop()
        {
            var pull = Pull();
            Assert.AreEqual(8f, pull.StopAt, 1e-6f);
            Assert.AreEqual(9.6f, pull.LidsAt, 1e-5f);
        }

        [Test]
        public void ZeroSecondsStopAtOnce()
        {
            var pull = new PullOver(0f, 0f, 0f);
            Assert.AreEqual(0f, pull.Speed(0f), 1e-6f);
            Assert.AreEqual(1f, pull.Side(0f), 1e-6f);
            Assert.AreEqual(0f, pull.Braking(0f), 1e-6f);
            Assert.AreEqual(0f, pull.Sliding(0f), 1e-6f);
            Assert.AreEqual(0f, pull.Engine(0f), 1e-6f);
            Assert.AreEqual(0f, pull.LidsAt, 1e-6f);
        }

        [Test]
        public void TheEngineDoesNotDieBeforeTheStopEvenWithNoSecondsToDie()
        {
            var pull = new PullOver(8f, 0f, 1f);
            Assert.AreEqual(1f, pull.Engine(7.9f), 1e-6f);
            Assert.AreEqual(0f, pull.Engine(8f), 1e-6f);
        }

        [Test]
        public void NegativeSecondsAreReadAsZero()
        {
            var pull = new PullOver(-1f, -2f, -3f);
            Assert.AreEqual(0f, pull.Slow);
            Assert.AreEqual(0f, pull.Kill);
            Assert.AreEqual(0f, pull.Doze);
        }
    }
}
