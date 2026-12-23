using NUnit.Framework;

namespace HalfAware.Tests
{
    public class StillSkinTests
    {
        [Test]
        public void BakesOnceAfterThePoseHolds()
        {
            var p = new StillSkin.Pace();
            var bakes = 0;
            for (var i = 0; i < 60; i++) if (p.Step(false)) bakes++;
            Assert.IsTrue(p.baked);
            Assert.AreEqual(1, bakes);
        }

        [Test]
        public void AStepOfTheStepwiseMotionOnlySwapsTheShape()
        {
            // 一秒に 12 こまの動きを 60 フレームで見る。五フレームに一度だけ動く
            var p = new StillSkin.Pace();
            for (var i = 0; i < 10; i++) p.Step(false);
            var bakes = 0;
            for (var i = 0; i < 60; i++)
            {
                if (p.Step(i % 5 == 0)) bakes++;
                Assert.IsTrue(p.baked);
            }
            Assert.AreEqual(12, bakes);
        }

        [Test]
        public void ContinuousMotionIsLeftToTheSkin()
        {
            var p = new StillSkin.Pace();
            for (var i = 0; i < 10; i++) p.Step(false);
            var bakes = 0;
            for (var i = 0; i < 60; i++) if (p.Step(true)) bakes++;
            Assert.IsFalse(p.baked);
            Assert.AreEqual(1, bakes);
        }
    }
}
