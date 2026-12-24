using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>座って話す人の手、頭を渡していない人の話す頭、足元が揺れた時の上体（PersonMotion.Seat）と、物を運ぶ歩きの抑え方</summary>
    public sealed class PersonSeatTests
    {
        static ActRig Rig(GameObject go, bool seated)
        {
            var rig = ActRig.On(go);
            var so = new SerializedObject(rig.motion);
            so.FindProperty("seated").boolValue = seated;
            so.ApplyModifiedPropertiesWithoutUndo();
            Begin(rig);
            return rig;
        }

        static void Begin(ActRig rig)
        {
            rig.motion.Restart();
            rig.motion.Late();
        }

        static void OneTick(ActRig rig)
        {
            rig.motion.Step(PersonMotion.Tick);
            rig.motion.Late();
        }

        static Transform Bone(ActRig rig, HumanBodyBones bone) { return rig.animator.GetBoneTransform(bone); }

        // 座った人も手で話す。載せた手を持ち上げ、下へは動かさず、黙ると元の所へ戻る
        [Test]
        public void ASeatedTalkerLiftsAHandAndPutsItBack()
        {
            var go = new GameObject("Person");
            var rig = Rig(go, true);
            try
            {
                var hands = new[] { Bone(rig, HumanBodyBones.RightHand), Bone(rig, HumanBodyBones.LeftHand) };
                var rest = new[] { hands[0].position, hands[1].position };
                float up = 0f, down = 0f;
                for (var round = 0; round < 4; round++)
                {
                    rig.motion.Speak(5f);
                    for (var i = 0; i < 60; i++)
                    {
                        OneTick(rig);
                        for (var k = 0; k < 2; k++)
                        {
                            var gain = hands[k].position.y - rest[k].y;
                            up = Mathf.Max(up, gain);
                            down = Mathf.Min(down, gain);
                        }
                    }
                }
                rig.motion.Hush();
                for (var i = 0; i < 12; i++) OneTick(rig);
                Assert.That(up, Is.InRange(0.06f, 0.14f), "手の上がり");
                Assert.That(down, Is.GreaterThan(-0.005f), "手が載せた所より下がった");
                for (var k = 0; k < 2; k++) Assert.That(Vector3.Distance(hands[k].position, rest[k]), Is.LessThan(0.01f), "手が戻らない");
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 頭を渡していない人は、話すと頭が動き、頼まれなければ動かない
        [Test]
        public void AHeadlessWiringStillNodsWhileTalking()
        {
            var go = new GameObject("Person");
            var rig = Rig(go, false);
            try
            {
                var head = Bone(rig, HumanBodyBones.Head);
                var plain = head.rotation;
                for (var i = 0; i < 40; i++)
                {
                    OneTick(rig);
                    Assert.That(Quaternion.Angle(head.rotation, plain), Is.LessThan(0.02f), i + " こま目。黙っているのに頭が動いた");
                }
                rig.motion.Nod();
                var most = 0f;
                for (var i = 0; i < 8; i++)
                {
                    OneTick(rig);
                    most = Mathf.Max(most, Quaternion.Angle(head.rotation, plain));
                    rig.motion.Refresh();
                    Assert.That(Quaternion.Angle(head.rotation, plain), Is.LessThan(PersonMotion.NodBow + 0.5f), "置き直すと頭の動きが重なった");
                }
                Assert.That(most, Is.EqualTo(PersonMotion.NodBow).Within(1f));
                OneTick(rig);
                Assert.That(Quaternion.Angle(head.rotation, plain), Is.LessThan(0.05f), "頭が戻らない");
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 揺れると頭が揺れた向きへ動き、足は動かない。0 へ戻せば元の形
        [Test]
        public void AJoltTipsTheBodyOverStillFeet()
        {
            var go = new GameObject("Person");
            var rig = Rig(go, false);
            try
            {
                Transform head = Bone(rig, HumanBodyBones.Head), foot = Bone(rig, HumanBodyBones.LeftFoot);
                Vector3 headAt = head.position, footAt = foot.position;
                rig.motion.Jolt(5f, Vector3.right);
                OneTick(rig);
                Assert.That(head.position.x - headAt.x, Is.InRange(0.02f, 0.10f));
                Assert.That(Vector3.Distance(foot.position, footAt), Is.LessThan(0.002f));
                rig.motion.Jolt(0f, Vector3.right);
                OneTick(rig);
                Assert.That(Vector3.Distance(head.position, headAt), Is.LessThan(0.002f));
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AJoltComesQuicklyAndGoesSlowly()
        {
            Assert.That(PersonMotion.JoltShare(0f), Is.EqualTo(0f));
            Assert.That(PersonMotion.JoltShare(PersonMotion.JoltIn), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(PersonMotion.JoltShare(PersonMotion.JoltIn + PersonMotion.JoltOut * 0.5f), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(PersonMotion.JoltShare(PersonMotion.JoltIn + PersonMotion.JoltOut + 1f), Is.EqualTo(0f));
        }

        /// <summary>1.2 m/s で三秒歩いた間に進んだ歩きの周期</summary>
        static float Cycles(float steady)
        {
            var go = new GameObject("Person");
            var rig = Rig(go, false);
            try
            {
                var so = new SerializedObject(rig.motion);
                var table = so.FindProperty("strides");
                for (var i = 0; i < table.arraySize; i++) table.GetArrayElementAtIndex(i).floatValue = 1.2f * PersonMotion.Reaches[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                Begin(rig);
                rig.motion.Steady = steady;
                var was = rig.motion.Phase;
                var turned = 0f;
                for (var i = 0; i < 36; i++)
                {
                    go.transform.position += Vector3.forward * (1.2f * PersonMotion.Tick);
                    OneTick(rig);
                    turned += Mathf.Repeat(rig.motion.Phase - was, 1f);
                    was = rig.motion.Phase;
                }
                return turned;
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 物を運ぶ人は、同じ速さを歩幅でなく歩数で合わせる
        [Test]
        public void ACarrierTakesMoreAndShorterSteps()
        {
            Assert.That(Cycles(1f) / Cycles(0f), Is.EqualTo(1f / PersonMotion.SteadyReach).Within(0.15f));
        }
    }
}
