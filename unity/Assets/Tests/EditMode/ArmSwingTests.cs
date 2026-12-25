using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>歩く腕の振りの弱め方（<see cref="HandGuide.Soften(Transform, Transform, Transform, Vector3, float)"/>）</summary>
    public class ArmSwingTests
    {
        Transform upper, lower, hand;

        [SetUp]
        public void SetUp()
        {
            upper = new GameObject("Upper").transform;
            lower = new GameObject("Lower").transform;
            hand = new GameObject("Hand").transform;
            lower.SetParent(upper, false);
            hand.SetParent(lower, false);
            upper.position = new Vector3(0.2f, 1.4f, 0f);
            lower.localPosition = Vector3.down * 0.25f;
            hand.localPosition = Vector3.down * 0.25f;
        }

        [TearDown]
        public void TearDown() { Object.DestroyImmediate(upper.gameObject); }

        /// <summary>体の向き yaw で、上腕を前へ swing 度、肘を bend 度だけ前へ曲げる</summary>
        Vector3 Pose(float yaw, float swing, float bend)
        {
            var body = Quaternion.Euler(0f, yaw, 0f);
            upper.rotation = body * Quaternion.Euler(-swing, 0f, 0f);
            lower.localRotation = Quaternion.Euler(-bend, 0f, 0f);
            return body * Vector3.forward;
        }

        static float Rise(Transform from, Transform to, Vector3 ahead)
        {
            var d = to.position - from.position;
            return Mathf.Atan2(Vector3.Dot(d, ahead), -d.y) * Mathf.Rad2Deg;
        }

        [TestCase(0f)]
        [TestCase(114f)]
        public void HalvesTheSwingBothWays(float yaw)
        {
            foreach (var swing in new[] { 30f, -26f })
            {
                var ahead = Pose(yaw, swing, 38f);
                HandGuide.Soften(upper, lower, hand, ahead, 0.5f);
                Assert.AreEqual(swing * 0.5f, Rise(upper, lower, ahead), 0.1f, "上腕の振れ");
                // 肘は自然な曲がり（8 度）より大きい分だけが半分になる
                Assert.AreEqual(swing * 0.5f + 23f, Rise(lower, hand, ahead), 0.1f, "前腕の上がり");
            }
        }

        [Test]
        public void LeavesAnArmThatHangs()
        {
            var ahead = Pose(40f, 0f, 6f);
            var was = hand.position;
            HandGuide.Soften(upper, lower, hand, ahead, 0.5f);
            Assert.Less(Vector3.Distance(was, hand.position), 0.001f);
        }

        [Test]
        public void ZeroShareChangesNothing()
        {
            var ahead = Pose(0f, 30f, 38f);
            var was = hand.position;
            HandGuide.Soften(upper, lower, hand, ahead, 0f);
            Assert.AreEqual(was, hand.position);
        }
    }
}
