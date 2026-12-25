using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>股関節から折る前かがみ（<see cref="HipHinge"/>）</summary>
    public class HipHingeTests
    {
        GameObject root;
        ActRig rig;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Person");
            rig = ActRig.On(root);
        }

        [TearDown]
        public void TearDown()
        {
            rig.motion.Close();
            Object.DestroyImmediate(root);
        }

        Transform Bone(HumanBodyBones b) { return rig.animator.GetBoneTransform(b); }

        [Test]
        public void TheHipsTakeMostOfItAndTheBackTheRest()
        {
            float hip, back;
            HipHinge.Split(20f, out hip, out back);
            Assert.Greater(hip, back);
            HipHinge.Split(62f, out hip, out back);
            Assert.AreEqual(HipHinge.HipMost, hip, 1e-4f);
            Assert.LessOrEqual(back, 30f, "背を丸めるのは 30 度まで");
        }

        [Test]
        public void TheWholeTrunkTiltsByTheAngle()
        {
            var body = rig.animator.transform;
            var chest = Bone(HumanBodyBones.UpperChest);
            Quaternion hips = Bone(HumanBodyBones.Hips).rotation, trunk = chest.rotation;
            HipHinge.Of(rig.animator, body).Apply(rig.animator, 50f, 0f);
            Assert.AreEqual(50f, Quaternion.Angle(trunk, chest.rotation), 0.2f);
            Assert.AreEqual(50f * HipHinge.HipShare, Quaternion.Angle(hips, Bone(HumanBodyBones.Hips).rotation), 0.2f);
            // 前へ倒れる
            Assert.Greater(Vector3.Dot(Bone(HumanBodyBones.Head).position - Bone(HumanBodyBones.Hips).position, body.forward), 0.2f);
        }

        [Test]
        public void TheTiltReadsHowFarTheTrunkLeans()
        {
            var body = rig.animator.transform;
            var before = HipHinge.Of(rig.animator, body);
            before.Apply(rig.animator, 20f, 0f);
            var gained = HipHinge.Of(rig.animator, body).Tilt - before.Tilt;
            // 股関節で折る分は丸ごと、胸で丸める分は首までの間だけ傾く
            Assert.That(gained, Is.InRange(20f * HipHinge.HipShare, 20.5f));
        }

        [Test]
        public void TheShoulderIsForetoldWithoutMovingTheBody()
        {
            var body = rig.animator.transform;
            var shoulder = Bone(HumanBodyBones.RightUpperArm);
            var hinge = HipHinge.Of(rig.animator, body);
            var told = hinge.Carried(shoulder.position, 44f, 0.05f, 15f);
            hinge.Apply(rig.animator, 44f, 0.05f);
            var neck = Bone(HumanBodyBones.Neck);
            // この体の肩は首の子か胸の子のどちらか。首の子なら、起こした首と一緒に戻る
            var level = shoulder.IsChildOf(neck) ? 15f : 0f;
            neck.rotation = Quaternion.AngleAxis(-level, body.right) * neck.rotation;
            if (level <= 0f) told = hingeWithoutNeck(told);
            Assert.Less(Vector3.Distance(told, shoulder.position), 0.005f);

            Vector3 hingeWithoutNeck(Vector3 p) { return neck.position + Quaternion.AngleAxis(15f, body.right) * (p - neck.position); }
        }
    }
}
