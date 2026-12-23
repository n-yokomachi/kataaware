using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>場面8の夜の高速から朝の道へ替わる所の瞼。黒の濃さと走行音の大きさの時刻表</summary>
    public class NapBlinkTests
    {
        /// <summary>落ちかける1秒（0.7まで）、持ち直す0.5秒（0.3まで）、閉じきる1.3秒、黒2秒、開く2.8秒</summary>
        static NapBlink Blink()
        {
            return new NapBlink(1.0f, 0.7f, 0.5f, 0.3f, 1.3f, 2.0f, 2.8f);
        }

        [Test]
        public void TheLidsDroopLiftAndThenShut()
        {
            var blink = Blink();
            Assert.AreEqual(0f, blink.Level(0f), 1e-6f, "始まりは開いている");
            Assert.AreEqual(0.7f, blink.Level(1.0f), 1e-4f, "落ちかけた所");
            Assert.AreEqual(0.3f, blink.Level(1.5f), 1e-4f, "持ち直した所");
            Assert.Greater(blink.Level(0.5f), blink.Level(0.25f), "落ちかける間は濃くなる");
            Assert.Less(blink.Level(1.4f), blink.Level(1.1f), "持ち直す間は薄くなる");
            Assert.AreEqual(1f, blink.Level(blink.DarkAt), 1e-6f, "閉じきった");
        }

        [Test]
        public void TheSceneryIsSwappedInTheMiddleOfTheDark()
        {
            var blink = Blink();
            Assert.AreEqual(2.8f, blink.DarkAt, 1e-5f);
            Assert.AreEqual(3.8f, blink.SwapAt, 1e-5f, "黒の真ん中");
            Assert.AreEqual(4.8f, blink.OpenAt, 1e-5f);
            Assert.AreEqual(7.6f, blink.Total, 1e-5f);
            Assert.AreEqual(1f, blink.Level(blink.SwapAt), 1e-6f, "入れ替える時は真っ黒");
            Assert.AreEqual(1f, blink.Level(blink.OpenAt - 0.01f), 1e-6f, "開き始めるまで真っ黒");
        }

        [Test]
        public void TheLidsOpenSlowlyAndStayOpen()
        {
            var blink = Blink();
            Assert.Less(blink.Level(blink.OpenAt + 1.4f), 1f);
            Assert.Greater(blink.Level(blink.OpenAt + 1.4f), 0f);
            Assert.AreEqual(0.5f, blink.Level(blink.OpenAt + 1.4f), 1e-4f, "開く間の真ん中で半分");
            Assert.AreEqual(0f, blink.Level(blink.Total), 1e-6f);
            Assert.AreEqual(0f, blink.Level(blink.Total + 10f), 1e-6f, "開ききった後は開いたまま");
        }

        [Test]
        public void TheRoadFallsSilentBeforeTheSwapAndReturnsAfter()
        {
            var blink = Blink();
            Assert.AreEqual(1f, blink.Hear(0f), 1e-6f);
            Assert.Less(blink.Hear(1.4f), 1f, "瞼と一緒に下がる");
            Assert.AreEqual(0f, blink.Hear(blink.DarkAt), 1e-6f, "閉じきった時には消えている");
            Assert.AreEqual(0f, blink.Hear(blink.SwapAt - 0.01f), 1e-6f, "入れ替えるまで無い");
            Assert.Greater(blink.Hear(blink.OpenAt), 0f, "入れ替えた後は黒のうちから戻り始める");
            Assert.AreEqual(1f, blink.Hear(blink.Total), 1e-6f, "開ききった時には元の大きさ");
        }

        [Test]
        public void ZeroSecondsDoNotStall()
        {
            var blink = new NapBlink(0f, 0.7f, 0f, 0.3f, 0f, 0f, 0f);
            Assert.AreEqual(0f, blink.Total, 1e-6f);
            Assert.AreEqual(0f, blink.SwapAt, 1e-6f);
            Assert.AreEqual(0f, blink.Level(0f), 1e-6f, "秒が全部0なら瞼を出さない");
            Assert.AreEqual(1f, blink.Hear(0f), 1e-6f);
        }

        [Test]
        public void OddValuesAreClamped()
        {
            var blink = new NapBlink(-1f, 2f, -1f, 5f, -1f, -1f, -1f);
            Assert.AreEqual(0f, blink.Droop);
            Assert.AreEqual(1f, blink.Heavy);
            Assert.AreEqual(1f, blink.Light, "持ち直した濃さは落ちかけた濃さを超えない");
            Assert.AreEqual(0f, blink.Total);
        }
    }
}
