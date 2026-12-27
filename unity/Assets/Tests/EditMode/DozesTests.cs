using NUnit.Framework;

namespace HalfAware.Tests
{
    public sealed class DozesTests
    {
        // 顔を上げる行では瞼を閉じたまま、次の合図で薄目、最後の合図で目を開ける
        [Test]
        public void WakesInThreeSteps()
        {
            float bow, lids;
            Dozes.Goal(9, 10, 12, 14, out bow, out lids);
            Assert.AreEqual(Dozes.Bowed, bow);
            Assert.AreEqual(1f, lids);
            Dozes.Goal(10, 10, 12, 14, out bow, out lids);
            Assert.AreEqual(Dozes.Raised, bow);
            Assert.AreEqual(1f, lids);
            Dozes.Goal(12, 10, 12, 14, out bow, out lids);
            Assert.AreEqual(Dozes.Narrow, lids);
            Dozes.Goal(14, 10, 12, 14, out bow, out lids);
            Assert.AreEqual(0f, bow);
            Assert.AreEqual(0f, lids);
        }
    }
}
