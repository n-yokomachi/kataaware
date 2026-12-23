using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>煙草を口元へ運ぶ右手（場面5と場面7）の上がり具合の進み方と、手が目の向きに付いていく上限と、形のアセット</summary>
    public class SmokeArmTests
    {
        const float Frame = 1f / 60f;

        static float Run(float weight, bool raise, float seconds, out float speed)
        {
            speed = 0f;
            for (var t = 0f; t < seconds; t += Frame) weight = SmokeArm.Ease(weight, ref speed, raise, Frame);
            return weight;
        }

        [Test]
        public void TheHandArrivesWithinTheShortestDrag()
        {
            float speed;
            var weight = Run(0f, true, SmokeHold.Lift + SmokeHold.ShortestDrag, out speed);
            Assert.AreEqual(1f, weight, "最短の一口の間に口元へ着く");
            Assert.AreEqual(0f, speed, "着いた所で止まる");
        }

        [Test]
        public void TheHandGoesBackToTheArmrest()
        {
            float speed;
            Assert.AreEqual(0f, Run(1f, false, 2f, out speed));
            Assert.AreEqual(0f, speed);
        }

        [Test]
        public void TheHandMovesWithoutAJump()
        {
            var weight = 0f;
            var speed = 0f;
            for (var i = 0; i < 120; i++)
            {
                // 途中で離してもう一度押しても1フレームの動きは小さい
                var next = SmokeArm.Ease(weight, ref speed, i < 8 || i >= 20, Frame);
                Assert.Less(Mathf.Abs(next - weight), 0.15f, i + "フレーム目");
                Assert.GreaterOrEqual(next, 0f);
                Assert.LessOrEqual(next, 1f);
                weight = next;
            }
        }

        [Test]
        public void AStoppedClockKeepsTheHandWhereItIs()
        {
            var speed = 0.5f;
            Assert.AreEqual(0.4f, SmokeArm.Ease(0.4f, ref speed, true, 0f));
            Assert.AreEqual(0f, SmokeArm.Catch(0f));
        }

        [Test]
        public void TheCigaretteIsRegrippedBeforeTheHandArrives()
        {
            Assert.AreEqual(0f, SmokeArm.Grip(0f));
            Assert.AreEqual(1f, SmokeArm.Grip(SmokeArm.GripBy), 1e-5f);
            Assert.AreEqual(1f, SmokeArm.Grip(1f));
            Assert.Less(SmokeArm.Grip(SmokeArm.GripBy * 0.5f), 1f);
            Assert.Greater(SmokeArm.Grip(SmokeArm.GripBy * 0.5f), 0f);
        }

        [Test]
        public void TheMouthFollowsTheEyeInsideTheReach()
        {
            var eye = Quaternion.Euler(10f, -20f, 0f);
            Assert.Less(Quaternion.Angle(eye, SmokeArm.Mouth(eye)), 0.01f);
        }

        [Test]
        public void TheMouthStopsAtTheReach()
        {
            Assert.Less(Quaternion.Angle(Quaternion.Euler(0f, SmokeArm.YawReach, 0f), SmokeArm.Mouth(Quaternion.Euler(0f, 90f, 0f))), 0.01f, "右");
            Assert.Less(Quaternion.Angle(Quaternion.Euler(0f, -SmokeArm.YawReach, 0f), SmokeArm.Mouth(Quaternion.Euler(0f, -90f, 0f))), 0.01f, "左");
            Assert.Less(Quaternion.Angle(Quaternion.Euler(SmokeArm.DownReach, 0f, 0f), SmokeArm.Mouth(Quaternion.Euler(PlayerController.PitchDownLimit, 0f, 0f))), 0.01f, "下");
            Assert.Less(Quaternion.Angle(Quaternion.Euler(-SmokeArm.UpReach, 0f, 0f), SmokeArm.Mouth(Quaternion.Euler(-PlayerController.PitchUpLimit, 0f, 0f))), 0.01f, "上");
        }

        [Test]
        public void TheShapeAssetHoldsEveryRightFinger()
        {
            var shape = Resources.Load<SmokeArmPose>(SmokeArmPose.Path);
            Assert.IsNotNull(shape, "Resources/" + SmokeArmPose.Path + " が無い。HalfAware/Build the smoking arm で書く");
            var seen = new HashSet<HumanBodyBones>();
            foreach (var finger in shape.Fingers)
            {
                Assert.GreaterOrEqual(finger.bone, HumanBodyBones.RightThumbProximal);
                Assert.LessOrEqual(finger.bone, HumanBodyBones.RightLittleDistal);
                Assert.IsTrue(seen.Add(finger.bone), "同じボーンが2度ある: " + finger.bone);
                Assert.AreEqual(1f, Quaternion.Dot(finger.rotation, finger.rotation), 1e-3f, "向きが正規化されていない: " + finger.bone);
            }
            Assert.AreEqual(15, seen.Count);
            Assert.Less(shape.Hold.magnitude, 0.2f, "挟む所は手のボーンのすぐ先にある");
            Assert.Greater(shape.Hold.magnitude, 0.05f);
            Assert.Greater(shape.FromEnd, 0f);
        }
    }
}
