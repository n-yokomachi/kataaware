using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>モニターの文字の流れを止める時と戻す時の速さの倍率（場面3の「リストを送る」の間）</summary>
    public sealed class ScrollPaceTests
    {
        // ConnectDirectorの既定の値
        const float Stall = 1.6f;
        const float Resume = 0.5f;
        const float Pause = 2f;

        [Test]
        public void TheFlowStopsInsideThePause()
        {
            var pace = 1f;
            var t = 0f;
            for (; t < Pause && pace > 0f; t += 0.02f) pace = ScrollPace.Step(pace, 0f, Stall, 0.02f);
            Assert.That(pace, Is.EqualTo(0f));
            Assert.That(t, Is.LessThan(Pause));
        }

        [Test]
        public void TheFlowComesBackToItsFullSpeed()
        {
            var pace = 0f;
            for (var t = 0f; t < Resume + 0.1f; t += 0.02f) pace = ScrollPace.Step(pace, 1f, Resume, 0.02f);
            Assert.That(pace, Is.EqualTo(1f));
            Assert.That(ScrollPace.Speed(pace), Is.EqualTo(1f));
        }

        [Test]
        public void TheSpeedKeepsBothEndsAndNeverRunsBackwards()
        {
            Assert.That(ScrollPace.Speed(0f), Is.EqualTo(0f));
            Assert.That(ScrollPace.Speed(1f), Is.EqualTo(1f));
            Assert.That(ScrollPace.Speed(-0.5f), Is.EqualTo(0f));
            Assert.That(ScrollPace.Speed(1.5f), Is.EqualTo(1f));
            var last = 0f;
            for (var pace = 0f; pace <= 1f; pace += 0.05f)
            {
                var speed = ScrollPace.Speed(pace);
                Assert.That(speed, Is.GreaterThanOrEqualTo(last));
                last = speed;
            }
        }

        [Test]
        public void WithoutSecondsTheChangeIsAtOnce()
        {
            Assert.That(ScrollPace.Step(1f, 0f, 0f, 0.02f), Is.EqualTo(0f));
            Assert.That(ScrollPace.Step(0.3f, 1f, -1f, 0.02f), Is.EqualTo(1f));
        }

        [Test]
        public void ANegativeStepDoesNotMoveIt()
        {
            Assert.That(ScrollPace.Step(0.5f, 0f, Stall, -1f), Is.EqualTo(0.5f));
        }
    }
}
