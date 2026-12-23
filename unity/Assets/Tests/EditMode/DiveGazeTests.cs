using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    public class DiveGazeTests
    {
        [Test]
        public void AFaceBelowTheLowestGazeCountsAsTheLowestGaze()
        {
            // 目の高さ 1.83 m の大人のそば 0.57 m に、顔の高さ 1.07 m の子どもがいる。見下ろせるのは 40 度まで
            var toward = new Vector3(0f, 1.07f - 1.83f, 0.57f);
            var eye = Quaternion.Euler(40f, 0f, 0f) * Vector3.forward;
            Assert.Greater(Vector3.Angle(eye, toward), 12f, "そのまま測ると目を留める角の外");
            Assert.Less(Vector3.Angle(eye, DiveDirector.Within(toward, 40f)), 0.1f);
        }

        [Test]
        public void AFaceTheGazeCanReachIsLeftAlone()
        {
            var toward = new Vector3(0.3f, -0.4f, 1.5f);
            Assert.AreEqual(toward, DiveDirector.Within(toward, 40f));
            var above = new Vector3(0f, 1f, 0.2f);
            Assert.AreEqual(above, DiveDirector.Within(above, 40f));
        }
    }
}
