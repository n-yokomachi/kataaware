using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    public class GaugeNeedleTests
    {
        /// <summary>0 を指す針の向き。盤の左下</summary>
        static readonly Vector3 Low = new Vector3(-1f, -1f, 0f).normalized;

        [Test]
        public void TheNeedleSweepsClockwiseFromLowerLeftToLowerRight()
        {
            Assert.Less(Vector3.Angle(GaugeNeedle.Turn(0f) * Low, Low), 0.1f);
            Assert.Less(Vector3.Angle(GaugeNeedle.Turn(0.5f) * Low, Vector3.up), 0.1f);
            Assert.Less(Vector3.Angle(GaugeNeedle.Turn(1f) * Low, new Vector3(1f, -1f, 0f)), 0.1f);
        }

        [Test]
        public void ANeedleTurnsAboutItsOwnDial()
        {
            var go = new GameObject("needle");
            try
            {
                var needle = go.AddComponent<GaugeNeedle>();
                var lean = Quaternion.Euler(14f, 0f, 0f);
                needle.Rest(lean, 0.46f);
                Assert.AreEqual(0.46f, needle.Share, 1e-4f);
                needle.Show(2f);
                Assert.AreEqual(1f, needle.Share, 1e-4f);
                Assert.Less(Vector3.Angle(go.transform.forward, lean * Vector3.forward), 0.1f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void SpeedReadsOnTheDial()
        {
            Assert.AreEqual(0.5f, GaugeNeedle.OfSpeed(26.8f), 1e-3f);
            Assert.AreEqual(1f, GaugeNeedle.OfSpeed(90f), 1e-4f);
        }
    }
}
