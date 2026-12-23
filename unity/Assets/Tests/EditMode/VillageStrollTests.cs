using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    public sealed class VillageStrollTests
    {
        static readonly Vector3[] Path = { Vector3.zero, new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 5f) };

        [Test]
        public void At_FollowsThePathAndStopsAtTheEnd()
        {
            Vector3 heading;
            Assert.That(Vector3.Distance(VillageStroll.At(Path, 4f, out heading), new Vector3(4f, 0f, 0f)), Is.LessThan(1e-4f));
            Assert.That(heading.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Vector3.Distance(VillageStroll.At(Path, 12f, out heading), new Vector3(10f, 0f, 2f)), Is.LessThan(1e-4f));
            Assert.That(heading.z, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Vector3.Distance(VillageStroll.At(Path, 99f, out heading), Path[2]), Is.LessThan(1e-4f));
        }

        [Test]
        public void Pace_QuickensOnlyWhenThePlayerComesClose()
        {
            Assert.That(VillageStroll.Pace(30f, 18f, 1.25f, 2.4f), Is.EqualTo(1.25f));
            Assert.That(VillageStroll.Pace(18f, 18f, 1.25f, 2.4f), Is.EqualTo(1.25f));
            Assert.That(VillageStroll.Pace(15f, 18f, 1.25f, 2.4f), Is.InRange(1.3f, 2.3f));
            Assert.That(VillageStroll.Pace(5f, 18f, 1.25f, 2.4f), Is.EqualTo(2.4f));
        }

        [Test]
        public void Swing_IsOpenWhileTheDogAndTheManPass()
        {
            Assert.That(VillageStroll.Swing(-5f), Is.EqualTo(0f));
            // 犬は 0.9 m 先を行き、鼻先はさらに 0.5 m 先
            for (var from = -1.6f; from <= 1.4f; from += 0.1f) Assert.That(VillageStroll.Swing(from), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(VillageStroll.Swing(5f), Is.EqualTo(0f));
        }
    }
}
