using NUnit.Framework;

namespace HalfAware.Tests
{
    public sealed class PoseSwapTests
    {
        [Test]
        public void Next_NeverRepeatsAndStaysInRange()
        {
            for (var count = 2; count <= 4; count++)
                for (var now = 0; now < count; now++)
                    for (var r = 0; r < 100; r++)
                    {
                        var next = PoseSwap.Next(now, count, r / 100.0);
                        Assert.That(next, Is.InRange(0, count - 1));
                        Assert.That(next, Is.Not.EqualTo(now));
                    }
        }

        [Test]
        public void Next_WithOnePose_StaysOnIt()
        {
            Assert.That(PoseSwap.Next(0, 1, 0.7), Is.EqualTo(0));
        }
    }
}
