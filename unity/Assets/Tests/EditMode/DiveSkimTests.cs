using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>場面4の行を送る時計（<see cref="DiveSkim"/>）</summary>
    public class DiveSkimTests
    {
        const float Hold = 0.3f;

        [Test]
        public void ALineReadForTheFirstTimeWaitsForThePress()
        {
            var skim = new DiveSkim();
            skim.Show(0f);
            Assert.IsFalse(skim.Tick(10f, false, Hold));
            Assert.IsTrue(skim.Tick(0.02f, true, Hold));
        }

        [Test]
        public void ALineAlreadyReadMovesOnWhenItsSecondsRunOut()
        {
            var skim = new DiveSkim();
            skim.Show(1f);
            Assert.IsFalse(skim.Tick(0.6f, false, Hold));
            Assert.AreEqual(0.4f, skim.Left, 1e-4f);
            Assert.IsTrue(skim.Tick(0.5f, false, Hold));
            Assert.AreEqual(0f, skim.Left);
        }

        [Test]
        public void APressSendsALineAlreadyReadAtOnce()
        {
            var skim = new DiveSkim();
            skim.Show(2f);
            Assert.IsTrue(skim.Tick(0.1f, true, Hold));
        }

        [Test]
        public void APressRightAfterALineMovedOnByItselfIsIgnored()
        {
            var skim = new DiveSkim();
            skim.Show(1f);
            Assert.IsTrue(skim.Tick(1.1f, false, Hold));
            // 替わった次の行は、まだ読んでいない行
            skim.Show(0f);
            Assert.IsFalse(skim.Tick(0.1f, true, Hold));
            Assert.IsFalse(skim.Tick(0.1f, true, Hold));
            Assert.IsTrue(skim.Tick(0.15f, true, Hold));
        }

        [Test]
        public void ClosingTheTalkLeavesNoWaitBehind()
        {
            var skim = new DiveSkim();
            skim.Show(1f);
            Assert.IsTrue(skim.Tick(1.1f, false, Hold));
            skim.Clear();
            skim.Show(0f);
            Assert.IsTrue(skim.Tick(0.02f, true, Hold));
        }
    }
}
