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

        [Test]
        public void AChildAtTheFeetKeepsThePromptThoughSheIsBelowTheScreen()
        {
            var eye = new GameObject("eye");
            var child = new GameObject("child");
            try
            {
                var lens = eye.AddComponent<Camera>();
                lens.enabled = false;
                lens.fieldOfView = 70f;
                lens.aspect = 16f / 9f;
                // 目の高さ 1.83 m の大人が、目の 0.12 m 先に立つ子どもをいちばん下（40 度）まで見下ろす。
                // 骨もレンダラーも無い人は足元の 1.2 m 上が顔、0.9 m 上が胸と腰なので、顔が 1.07 m に来るように足元を下げる
                eye.transform.position = new Vector3(0f, 1.83f, 0f);
                eye.transform.rotation = Quaternion.Euler(40f, 0f, 0f);
                child.transform.position = new Vector3(0f, 1.07f - 1.2f, 0.12f);
                Vector3 face, chest, hips;
                DiveDirector.Aims(child.transform, out face, out chest, out hips);
                Assert.Less(lens.WorldToViewportPoint(face).y, -0.08f, "顔は画面の下の縁より外");
                Assert.Less(lens.WorldToViewportPoint(chest).y, -0.08f, "胸も外");
                Assert.Less(lens.WorldToViewportPoint(hips).y, -0.08f, "腰も外");
                Assert.IsTrue(DiveDirector.Held(lens, eye.transform, child.transform, 0.08f, 40f, 12f),
                    "拾う側と同じ角の内側にいる間は残す");

                // 横を向けば、目を留める角からも画面からも外れるので消す
                eye.transform.rotation = Quaternion.Euler(40f, 90f, 0f);
                Assert.IsFalse(DiveDirector.Held(lens, eye.transform, child.transform, 0.08f, 40f, 12f));

                // 画面に映っている人は、中央から 12 度より外れていても残す
                eye.transform.rotation = Quaternion.identity;
                child.transform.position = new Vector3(1.2f, 0f, 2f);
                Assert.IsTrue(DiveDirector.Held(lens, eye.transform, child.transform, 0.08f, 40f, 12f));
            }
            finally
            {
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(child);
            }
        }
    }
}
