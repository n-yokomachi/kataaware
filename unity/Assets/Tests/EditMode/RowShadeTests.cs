using NUnit.Framework;

namespace HalfAware.Tests
{
    public class RowShadeTests
    {
        [Test]
        public void TheShadeIsDeepestAtTheCornerAndGoneAtTheEdges()
        {
            Assert.AreEqual(1f, RowShade.Fall(1f, 1f), 1e-5f, "右上の角がいちばん濃い");
            Assert.AreEqual(0f, RowShade.Fall(0f, 1f), 1e-5f, "左の縁で消える");
            Assert.AreEqual(0f, RowShade.Fall(1f, 0f), 1e-5f, "下の縁で消える");
            Assert.Greater(RowShade.Fall(0.6f, 0.7f), RowShade.Fall(0.3f, 0.7f));
            Assert.Greater(RowShade.Fall(0.6f, 0.5f), RowShade.Fall(0.6f, 0.2f));
        }
    }
}
