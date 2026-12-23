using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    public class TrackLampsTests
    {
        [Test]
        public void 灯りは後ろへ流れ_番号は一本ずつ進む()
        {
            int before;
            var z = TrackLamps.At(0f, 24f, 12.2f, out before);
            for (var i = 1; i <= 400; i++)
            {
                int lamp;
                var next = TrackLamps.At(-i * 0.01f, 24f, 12.2f, out lamp);
                Assert.LessOrEqual(Mathf.Abs(next), 12.001f);
                if (lamp == before) Assert.Less(next, z);
                else Assert.AreEqual(before + 1, lamp);
                before = lamp;
                z = next;
            }
        }

        [Test]
        public void 灯りが替わる所では光が届かない()
        {
            // 替わるのは前後 12 m。届く距離 11 m の外
            Assert.AreEqual(0f, SweepShare.Fade(12f, 11f));
            Assert.AreEqual(1f, SweepShare.Fade(0f, 11f));
        }
    }
}
