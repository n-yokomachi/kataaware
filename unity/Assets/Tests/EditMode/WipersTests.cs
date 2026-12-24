using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    public class WipersTests
    {
        [Test]
        public void ThePoweredBladesKeepSweeping()
        {
            Assert.AreEqual(Wipers.Parked + 0.2f, Wipers.Step(Wipers.Parked, 0.2f, true), 1e-4f);
        }

        [Test]
        public void TheBladesFinishTheSweepAndPark()
        {
            // 起こした側へ向かっている途中で切れても、折り返して伏せた所まで払う
            var at = 0.3f;
            var swept = 0f;
            for (var i = 0; i < 200 && !Mathf.Approximately(at, Wipers.Parked); i++)
            {
                at = Wipers.Step(at, 0.11f, false);
                swept += 0.11f;
            }
            Assert.AreEqual(Wipers.Parked, at, 1e-4f);
            Assert.AreEqual(Wipers.Parked - 0.3f, swept, 0.12f);
        }

        [Test]
        public void TheParkedBladesStay()
        {
            Assert.AreEqual(Wipers.Parked, Wipers.Step(Wipers.Parked, 0.11f, false), 1e-4f);
            Assert.AreEqual(Wipers.Parked, Wipers.Step(Wipers.Parked + 0.0002f, 0.11f, false), 1e-4f);
        }

        [Test]
        public void ParkedIsTheLowSideOfTheSweep()
        {
            Assert.AreEqual(Wipers.Centre - Wipers.Sweep, Wipers.Aim(Wipers.Centre, Wipers.Sweep, Wipers.Parked), 1e-3f);
        }

        [Test]
        public void TheWaterKeepsRunningWhileTheBladesRest()
        {
            var go = new GameObject("rain");
            try
            {
                var wipers = go.AddComponent<Wipers>();
                wipers.Set(0f, 0f);
                wipers.Powered = false;
                wipers.Wind = 0f;
                for (var i = 0; i < 60; i++) wipers.Tick(1f / 30f);
                Assert.IsTrue(wipers.AtRest);
                Assert.AreEqual(2f, wipers.Wash, 1e-3f);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
