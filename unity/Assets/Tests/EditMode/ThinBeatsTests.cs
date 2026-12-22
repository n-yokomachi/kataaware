using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>場面10で記憶が切れた距離を越えた時の音の段取り（ThinBeats）</summary>
    public class ThinBeatsTests
    {
        [Test]
        public void TheSoundThinsThenStaysSilentThenComesBack()
        {
            var b = new ThinBeats(0.3f, 0.35f, 1f);
            Assert.AreEqual(1.65f, b.End, 1e-5f);
            Assert.AreEqual(1f, b.Level(-1f), 1e-5f, "越える前は元の大きさ");
            Assert.AreEqual(1f, b.Level(0f), 1e-5f);
            Assert.AreEqual(0.5f, b.Level(0.15f), 1e-4f);
            Assert.AreEqual(0f, b.Level(0.31f), 1e-4f);
            Assert.AreEqual(0f, b.Level(0.64f), 1e-4f, "0のままおく");
            Assert.AreEqual(0.5f, b.Level(1.15f), 1e-4f);
            Assert.AreEqual(1f, b.Level(1.65f), 1e-4f);
            Assert.AreEqual(1f, b.Level(100f), 1e-5f);
        }

        [Test]
        public void TheLevelNeverLeavesTheRange()
        {
            var b = new ThinBeats(0.3f, 0.35f, 1f);
            for (var t = -0.5f; t < 3f; t += 0.01f)
            {
                Assert.GreaterOrEqual(b.Level(t), 0f);
                Assert.LessOrEqual(b.Level(t), 1f);
            }
        }

        [Test]
        public void ZeroSecondsDoNotBreakTheLevel()
        {
            Assert.AreEqual(1f, new ThinBeats(0f, 0f, 0f).Level(0f), 1e-5f);
            Assert.AreEqual(0f, new ThinBeats(0f, 1f, 0f).Level(0f), 1e-5f, "細くする秒が無ければその場で0になる");
            Assert.AreEqual(1f, new ThinBeats(0f, 1f, 0f).Level(1f), 1e-5f, "戻す秒が無ければその場で元へ戻る");
            Assert.AreEqual(0f, new ThinBeats(-1f, 0f, 1f).Level(0f), 1e-5f);
        }
    }
}
