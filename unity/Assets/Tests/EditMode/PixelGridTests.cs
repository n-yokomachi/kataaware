using NUnit.Framework;

namespace HalfAware.Tests
{
    public class PixelGridTests
    {
        [TestCase(1920, 1080, 5)]
        [TestCase(3840, 2160, 10)]
        [TestCase(960, 540, 3)]
        [TestCase(1280, 720, 4)]
        [TestCase(1600, 900, 4)]
        [TestCase(1344, 756, 4)]
        public void 割り切れる大きさでは縦の画素が狙いに一番近いNになる(int width, int height, int n)
        {
            Assert.AreEqual(n, PixelGrid.Pick(width, height));
        }

        [Test]
        public void テンプレートが選ぶ大きさはどれも割り切れて縦の画素が範囲に入る()
        {
            for (var n = 1; n <= PixelGrid.Coarsest; n++)
                for (var m = 20; m <= 26; m++)
                {
                    var width = 16 * n * m;
                    var height = 9 * n * m;
                    var picked = PixelGrid.Pick(width, height);
                    Assert.AreEqual(0, height % picked, width + "x" + height);
                    Assert.AreEqual(0, width % picked, width + "x" + height);
                    Assert.That(height / picked, Is.InRange(PixelGrid.FewestRows, PixelGrid.MostRows), width + "x" + height);
                }
        }

        [Test]
        public void 割り切れない大きさでも範囲から大きく外れない()
        {
            Assert.AreEqual(3, PixelGrid.Pick(1111, 625));
            Assert.AreEqual(1, PixelGrid.Pick(200, 100));
            Assert.AreEqual(PixelGrid.Coarsest, PixelGrid.Pick(7680, 4320));
        }

        [TestCase(3, 960)]
        [TestCase(5, 1920)]
        [TestCase(7, 2464)]
        [TestCase(10, 3840)]
        public void 切り捨てても1画素も欠けない(int n, int width)
        {
            Assert.AreEqual(width / n, (int)(width * PixelGrid.ScaleOf(n)));
        }
    }
}
