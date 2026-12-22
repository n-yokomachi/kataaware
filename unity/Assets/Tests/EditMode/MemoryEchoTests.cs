using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面9で掛かる記憶の霞のパルスの形と見つめる判定とページごとの濃さと植え込みの分け方</summary>
    public class MemoryEchoTests
    {
        const float Dwell = 0.5f;
        const float Cooldown = 8f;

        // ---- パルスの形 ---------------------------------------------------------------

        [Test]
        public void ThePulseRisesHoldsAndFalls()
        {
            var p = new EchoPulse(0.4f, 0.5f, 1f, 2f);
            Assert.AreEqual(3.5f, p.Length, 1e-5f);
            Assert.AreEqual(0f, p.At(0f), 1e-5f);
            Assert.AreEqual(0.2f, p.At(0.25f), 1e-5f, "上げる途中の真ん中で半分");
            Assert.AreEqual(0.4f, p.At(0.5f), 1e-5f);
            Assert.AreEqual(0.4f, p.At(1.5f), 1e-5f, "保つ間は変わらない");
            Assert.AreEqual(0.2f, p.At(2.5f), 1e-5f, "戻す途中の真ん中で半分");
            Assert.AreEqual(0f, p.At(3.5f), 1e-5f);
        }

        [Test]
        public void ThePulseIsZeroOutsideItsLength()
        {
            var p = new EchoPulse(0.4f, 0.5f, 1f, 2f);
            Assert.AreEqual(0f, p.At(-0.1f));
            Assert.AreEqual(0f, p.At(100f));
        }

        [Test]
        public void ThePulseWithoutRiseOrFallHasNoBrokenValue()
        {
            var p = new EchoPulse(0.4f, 0f, 1f, 0f);
            Assert.AreEqual(0.4f, p.At(0f), 1e-5f);
            Assert.AreEqual(0.4f, p.At(0.9f), 1e-5f);
            Assert.AreEqual(0f, p.At(1f), 1e-5f);
        }

        // ---- 見つめる判定 -----------------------------------------------------------

        static EchoGaze Run(EchoGaze gaze, bool inside, float seconds, out int fired)
        {
            const float Dt = 0.125f;
            fired = 0;
            for (var t = 0f; t < seconds; t += Dt)
            {
                gaze = gaze.Step(inside, Dt, Dwell, Cooldown);
                if (gaze.Fired) fired++;
            }
            return gaze;
        }

        [Test]
        public void AShortLookDoesNotFire()
        {
            var gaze = Run(default, true, 0.375f, out var fired);
            Assert.AreEqual(0, fired);
            gaze = Run(gaze, false, 0.125f, out fired);
            Run(gaze, true, 0.375f, out fired);
            Assert.AreEqual(0, fired, "目を離すと見つめた時間は0に戻る");
        }

        [Test]
        public void AHeldLookFiresOnlyOnce()
        {
            Run(default, true, 30f, out var fired);
            Assert.AreEqual(1, fired, "待つ時間を過ぎても見つめ続けている間は繰り返さない");
        }

        [Test]
        public void LookingAgainFiresOnlyAfterTheCooldown()
        {
            var gaze = Run(default, true, 1f, out _);
            gaze = Run(gaze, false, 1f, out _);
            gaze = Run(gaze, true, 1f, out var fired);
            Assert.AreEqual(0, fired, "待つ時間の間は反応しない");
            gaze = Run(gaze, false, Cooldown, out _);
            Run(gaze, true, 1f, out fired);
            Assert.AreEqual(1, fired);
        }

        [Test]
        public void WithoutDwellItFiresOnEntering()
        {
            var gaze = default(EchoGaze).Step(true, 0.02f, 0f, Cooldown);
            Assert.IsTrue(gaze.Fired);
            Assert.IsFalse(gaze.Step(true, 0.02f, 0f, Cooldown).Fired);
        }

        // ---- 独白のページ ------------------------------------------------------------

        [Test]
        public void ThePagesThickenInAStraightLine()
        {
            Assert.AreEqual(0.15f, EchoPages.Level(0, 4, 0.15f, 0.45f), 1e-5f);
            Assert.AreEqual(0.25f, EchoPages.Level(1, 4, 0.15f, 0.45f), 1e-5f);
            Assert.AreEqual(0.45f, EchoPages.Level(3, 4, 0.15f, 0.45f), 1e-5f);
            Assert.AreEqual(0.45f, EchoPages.Level(0, 1, 0.15f, 0.45f), 1e-5f);
            Assert.AreEqual(0f, EchoPages.Level(-1, 4, 0.15f, 0.45f));
            Assert.AreEqual(0f, EchoPages.Level(0, 0, 0.15f, 0.45f));
        }

        [Test]
        public void TheBlendReachesTheNextLevelAndStays()
        {
            Assert.AreEqual(0.1f, EchoPages.Blend(0.1f, 0.3f, 0f, 0.6f), 1e-5f);
            Assert.AreEqual(0.2f, EchoPages.Blend(0.1f, 0.3f, 0.3f, 0.6f), 1e-5f);
            Assert.AreEqual(0.3f, EchoPages.Blend(0.1f, 0.3f, 0.6f, 0.6f), 1e-5f);
            Assert.AreEqual(0.3f, EchoPages.Blend(0.1f, 0.3f, 5f, 0.6f), 1e-5f);
            Assert.AreEqual(0.3f, EchoPages.Blend(0.1f, 0.3f, 0f, 0f), 1e-5f);
        }

        // ---- 植え込み --------------------------------------------------------------

        [Test]
        public void FarBushesInOneMeshBecomeSeparatePatches()
        {
            var points = EchoPatch.Thin(new List<Vector3>
            {
                new Vector3(0f, 0f, 0f), new Vector3(0.01f, 1f, 0.01f), new Vector3(0f, 0f, 2f), new Vector3(0f, 0f, 4f),
                new Vector3(0f, 0f, 10f),
            });
            Assert.AreEqual(4, points.Count, "上から見て同じ所の点は1つにする");
            var groups = EchoPatch.Split(points, 3.2f);
            Assert.AreEqual(2, groups.Count);
            Assert.AreEqual(4, groups[0].Count + groups[1].Count);
        }

        [Test]
        public void NearnessIgnoresTheHeight()
        {
            var points = new List<Vector2> { new Vector2(1f, 2f) };
            Assert.IsTrue(EchoPatch.Near(points, new Vector3(1f, 50f, 3.5f), 1.6f));
            Assert.IsFalse(EchoPatch.Near(points, new Vector3(1f, 2f, 3.7f), 1.6f));
        }

        [Test]
        public void TheStandAreaIsAOneMetreBoxSeenFromAbove()
        {
            Assert.IsTrue(EchoFrom.Inside(new Vector3(0.5f, 30f, -0.5f)));
            Assert.IsFalse(EchoFrom.Inside(new Vector3(0.51f, 0f, 0f)));
            Assert.IsFalse(EchoFrom.Inside(new Vector3(0f, 0f, -0.51f)));
        }
    }
}
