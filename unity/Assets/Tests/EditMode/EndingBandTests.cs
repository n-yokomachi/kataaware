using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>エンディングの景色の帯を、明けてからの秒で選ぶ（EndingBand.At）</summary>
    public class EndingBandTests
    {
        static EndingBand[] Bands(params float[] from)
        {
            var b = new EndingBand[from.Length];
            for (var i = 0; i < from.Length; i++) b[i] = new EndingBand { name = "b" + i, from = from[i] };
            return b;
        }

        [Test]
        public void PicksTheLastBandThatHasBegun()
        {
            var b = Bands(0f, 36f, 77f);
            Assert.AreEqual(0, EndingBand.At(b, -5f), "明ける前は最初の帯");
            Assert.AreEqual(0, EndingBand.At(b, 0f));
            Assert.AreEqual(0, EndingBand.At(b, 35.99f));
            Assert.AreEqual(1, EndingBand.At(b, 36f), "入る秒ちょうどで替わる");
            Assert.AreEqual(1, EndingBand.At(b, 76.9f));
            Assert.AreEqual(2, EndingBand.At(b, 500f), "最後の帯は終わりまで");
        }

        [Test]
        public void ABandLastsUntilTheNextOneBegins()
        {
            var b = Bands(0f, 36f, 104f);
            Assert.AreEqual(1, EndingBand.At(b, 80f));
        }

        [Test]
        public void NoBandsIsMinusOne()
        {
            Assert.AreEqual(-1, EndingBand.At(new EndingBand[0], 10f));
            Assert.AreEqual(-1, EndingBand.At(null, 10f));
        }
    }
}
