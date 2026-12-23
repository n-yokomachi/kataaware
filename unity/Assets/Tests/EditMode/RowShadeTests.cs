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
            Assert.Greater(RowShade.Fall(0.2f, 0.7f), RowShade.Fall(0.1f, 0.7f));
            Assert.Greater(RowShade.Fall(0.6f, 0.5f), RowShade.Fall(0.6f, 0.2f));
        }

        [Test]
        public void TheLastOfThreeLinesStillSitsOnADeepShade()
        {
            // 場面4の右上の行。画面の上の縁から24離れ、1行目は45、2行目と3行目は36の高さ
            const float edge = 24f, one = 45f, line = 36f;
            Assert.AreEqual(RowShade.Reach(10f), RowShade.Reach(one), 1e-5f, "1行の高さでは伸ばす長さを変えない");
            var high = one + line * 2f;
            var whole = edge + high + RowShade.Reach(high);
            var middle = edge + high - line * 0.5f;
            Assert.Greater(RowShade.Fall(1f, 1f - middle / whole), 0.8f, "3行目の真ん中の後ろでも濃さが8割を超える");
        }
    }
}
