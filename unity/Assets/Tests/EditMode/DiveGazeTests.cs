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

        [Test]
        public void AFlockAtTheFeetIsLookedAtNoSteeperThanTheLimit()
        {
            // 目の高さ 1.32 m。足元の群れの真ん中は目の 0.4 m 先の地面で、そのまま見ると 73 度の見下ろしになる
            var eye = new Vector3(2f, 1.32f, -3f);
            var point = new Vector3(2f, 0f, -2.6f);
            var at = DiveDirector.Shallow(eye, point, Vector3.forward, 50f);
            Assert.AreEqual(0f, at.y, 1e-4f, "高さは変えない");
            Assert.AreEqual(2f, at.x, 1e-4f, "目から見た向きは変えない");
            var toward = at - eye;
            var down = Mathf.Atan2(-toward.y, new Vector2(toward.x, toward.z).magnitude) * Mathf.Rad2Deg;
            Assert.AreEqual(50f, down, 0.01f);
        }

        [Test]
        public void AFlockStraightBelowIsLookedAtAhead()
        {
            var eye = new Vector3(0f, 1.32f, 0f);
            var at = DiveDirector.Shallow(eye, Vector3.zero, new Vector3(1f, -0.5f, 0f), 50f);
            Assert.Greater(at.x, 1f, "見ている向きの先へ動く");
            Assert.AreEqual(0f, at.z, 1e-4f);
            Assert.AreEqual(0f, at.y, 1e-4f);
        }

        [Test]
        public void AFlockInTheSkyOrFarOnTheGroundIsLeftAlone()
        {
            var eye = new Vector3(0f, 1.32f, 0f);
            var sky = new Vector3(1f, 6f, 2f);
            Assert.AreEqual(sky, DiveDirector.Shallow(eye, sky, Vector3.forward, 50f));
            var far = new Vector3(0f, 0f, 4f);
            Assert.AreEqual(far, DiveDirector.Shallow(eye, far, Vector3.forward, 50f));
        }
    }
}
