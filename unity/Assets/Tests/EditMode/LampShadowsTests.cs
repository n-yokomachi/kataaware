using NUnit.Framework;

namespace HalfAware.Tests
{
    public class LampShadowsTests
    {
        [Test]
        public void NthCountsFromTheSmallest()
        {
            var d = new[] { 5f, 1f, 3f, 3f, 9f };
            Assert.AreEqual(1f, LampShadows.Nth(d, 0));
            Assert.AreEqual(3f, LampShadows.Nth(d, 1));
            Assert.AreEqual(3f, LampShadows.Nth(d, 2));
            Assert.AreEqual(5f, LampShadows.Nth(d, 3));
            Assert.AreEqual(float.MaxValue, LampShadows.Nth(d, 5));
        }

        [Test]
        public void AtMostThreeLampsHaveAShadow()
        {
            var d = new[] { 2f, 4f, 7f, 7.5f, 12f, 1f };
            var limit = LampShadows.Nth(d, 3);
            var n = 0;
            foreach (var x in d) if (LampShadows.Strength(x, limit, 3f) > 0f) n++;
            Assert.AreEqual(3, n);
        }

        [Test]
        public void TheShadowIsGoneWhenTwoLampsSwap()
        {
            // 三番目と四番目が同じ距離になる瞬間は、どちらの影も無い
            var d = new[] { 2f, 4f, 7f, 7f };
            var limit = LampShadows.Nth(d, 3);
            Assert.AreEqual(0f, LampShadows.Strength(7f, limit, 3f));
            Assert.AreEqual(1f, LampShadows.Strength(2f, limit, 3f));
        }
    }
}
