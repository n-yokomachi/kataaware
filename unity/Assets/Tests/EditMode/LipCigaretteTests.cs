using NUnit.Framework;

namespace HalfAware.Tests
{
    public class LipCigaretteTests
    {
        [Test]
        public void TheLighterBurnsUntilTheLidCloses()
        {
            Assert.AreEqual(0f, LipCigarette.Flame(-0.1f, 1.45f), "擦る前");
            for (var t = 0.1f; t < 1.45f; t += 0.05f)
                Assert.That(LipCigarette.Flame(t, 1.45f), Is.InRange(0.7f, 1.7f), "点いている間は消えかけない " + t);
            Assert.AreEqual(0f, LipCigarette.Flame(1.6f, 1.45f), "蓋を閉じた後");
        }

        [Test]
        public void TheFlameDiesBeforeTheFirstDrag()
        {
            Assert.Less(SmokeBeats.LitAt + SmokeBeats.FlameSeconds, SmokeBeats.ZippoAt + SmokeBeats.ZippoSeconds, "蓋を閉じる音より後まで燃えない");
            Assert.Less(SmokeBeats.LitAt + SmokeBeats.FlameSeconds, SmokeBeats.DragAt(0, 1));
        }
    }
}
