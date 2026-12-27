using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HalfAware.Tests
{
    /// <summary>止まる・歩き出す・その場で回る・一度きりの動きに出入りする時に、体を支える足が床を滑らない</summary>
    public sealed class PersonFeetTests
    {
        const string Idle = "Assets/Animation/Humanoid/Memory/Female_Idle.anim";
        const string Walk = "Assets/Animation/Humanoid/Memory/Female_Walk.anim";
        const string Kneel = "Assets/Animation/Humanoid/Mocap/kneel.anim";
        /// <summary>一こまで支える足が滑ってよい m</summary>
        const float Most = 0.03f;
        const float Pace = 1.2f;

        static readonly HumanBodyBones[] Soles = { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes };

        static ActRig Person(GameObject go, bool plants = true)
        {
            var rig = ActRig.On(go);
            var so = new SerializedObject(rig.motion);
            so.FindProperty("idle").objectReferenceValue = Load(Idle);
            so.FindProperty("walk").objectReferenceValue = Load(Walk);
            // 足首を付け直す模型には、足の固定を掛けない
            if (!plants) so.FindProperty("feet").arraySize = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            rig.motion.Restart();
            rig.motion.Late();
            return rig;
        }

        static AnimationClip Load(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            Assert.IsNotNull(clip, path);
            return clip;
        }

        /// <summary>count こま流し、足首とつま先のうち最も動かなかった所の、一こまの動きの最大を返す</summary>
        static float Slide(ActRig rig, int count, Action<int> each)
        {
            var was = new Vector3[Soles.Length];
            for (var k = 0; k < was.Length; k++) was[k] = rig.animator.GetBoneTransform(Soles[k]).position;
            var worst = 0f;
            for (var i = 0; i < count; i++)
            {
                each(i);
                rig.motion.Step(PersonMotion.Tick);
                rig.motion.Late();
                var least = float.MaxValue;
                for (var k = 0; k < was.Length; k++)
                {
                    var now = rig.animator.GetBoneTransform(Soles[k]).position;
                    least = Mathf.Min(least, new Vector2(now.x - was[k].x, now.z - was[k].z).magnitude);
                    was[k] = now;
                }
                worst = Mathf.Max(worst, least);
            }
            return worst;
        }

        static void With(Action<GameObject> act)
        {
            var go = new GameObject("Person");
            try { act(go); }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TurningOnTheSpotStepsInsteadOfSliding()
        {
            With(go =>
            {
                var rig = Person(go);
                Slide(rig, 6, i => { });
                var yaw = rig.motion.Body.eulerAngles.y;
                var fastest = 0f;
                var worst = Slide(rig, 40, i =>
                {
                    if (i == 0) { go.transform.rotation = Quaternion.Euler(0f, 180f, 0f); return; }
                    var now = rig.motion.Body.eulerAngles.y;
                    fastest = Mathf.Max(fastest, Mathf.Abs(Mathf.DeltaAngle(yaw, now)));
                    yaw = now;
                });
                Assert.That(worst, Is.LessThan(0.01f));
                Assert.That(fastest, Is.EqualTo(PersonMotion.StandTurnPerTick).Within(0.1f));
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(rig.motion.Body.eulerAngles.y, 180f)), Is.LessThan(0.1f), "向き終わらない");
                rig.Dispose();
            });
        }

        [Test]
        public void ARootTurnedByTheDirectorIsFollowedWithoutSliding()
        {
            With(go =>
            {
                var rig = Person(go);
                Slide(rig, 6, i => { });
                const float Rate = 16f;
                var late = 0f;
                // 根を一こまに 16 度ずつ、10 こまで 160 度回す
                var worst = Slide(rig, 24, i =>
                {
                    if (i > 1) late = Mathf.Max(late, Mathf.Abs(Mathf.DeltaAngle(rig.motion.Body.eulerAngles.y, go.transform.eulerAngles.y)));
                    if (i < 10) go.transform.rotation = Quaternion.Euler(0f, Rate * (i + 1), 0f);
                });
                Assert.That(late, Is.LessThan(10f), "体が根に遅れる");
                Assert.That(worst, Is.LessThan(Most));
                rig.Dispose();
            });
        }

        [Test]
        public void SteppingBackWhileFacingForwardSwapsTheFeet()
        {
            With(go =>
            {
                var rig = Person(go);
                rig.motion.KeepFacing = true;
                Slide(rig, 6, i => { });
                var hips = rig.animator.GetBoneTransform(HumanBodyBones.Hips);
                float high = hips.position.y, low = high;
                const int Long = 18;
                var worst = Slide(rig, 30, i =>
                {
                    low = Mathf.Min(low, hips.position.y);
                    var k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((i + 1) / (float)Long));
                    go.transform.position = Vector3.back * (0.75f * k);
                    Assert.AreEqual(PersonMotion.Gait.Stand, rig.motion.Current);
                });
                Assert.That(worst, Is.LessThan(Most));
                Assert.That(high - low, Is.LessThan(0.05f), "腰が沈む");
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(rig.motion.Body.eulerAngles.y, 0f)), Is.LessThan(0.1f));
                rig.Dispose();
            });
        }

        [Test]
        public void APersonMovedElsewhereFacesTheNewWayAtOnce()
        {
            With(go =>
            {
                var rig = Person(go);
                Slide(rig, 6, i => { });
                go.transform.SetPositionAndRotation(new Vector3(6f, 0f, 2f), Quaternion.Euler(0f, 150f, 0f));
                rig.motion.Step(PersonMotion.Tick);
                rig.motion.Late();
                Assert.AreEqual(PersonMotion.Gait.Stand, rig.motion.Current);
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(rig.motion.Body.eulerAngles.y, 150f)), Is.LessThan(0.1f));
                rig.Dispose();
            });
        }

        // 歩きから走りへ移る間、床に着いた足は前へ滑らない
        [Test]
        public void SpeedingUpToARunKeepsThePlantedFootStill()
        {
            With(go =>
            {
                var rig = Person(go);
                var so = new SerializedObject(rig.motion);
                so.FindProperty("run").objectReferenceValue = Load("Assets/Animation/Humanoid/Memory/Female_Run.anim");
                so.ApplyModifiedPropertiesWithoutUndo();
                rig.motion.Restart();
                rig.motion.Late();
                Slide(rig, 6, i => { });
                var rest = new float[4];
                for (var k = 0; k < 4; k++) rest[k] = rig.animator.GetBoneTransform(Soles[k]).position.y + 0.012f;
                for (var wait = 8; wait < 20; wait += 3)
                {
                    var was = new Vector3[4];
                    var speed = 1.2f;
                    for (var i = 0; i < wait + 6; i++)
                    {
                        for (var k = 0; k < 4; k++) was[k] = rig.animator.GetBoneTransform(Soles[k]).position;
                        if (i >= wait) speed = Mathf.Min(2.8f, speed + 0.4f);
                        go.transform.position += Vector3.forward * (speed * PersonMotion.Tick);
                        rig.motion.Step(PersonMotion.Tick);
                        rig.motion.Late();
                        if (i < wait) continue;
                        for (var k = 0; k < 2; k++)
                        {
                            Vector3 foot = rig.animator.GetBoneTransform(Soles[k]).position, toe = rig.animator.GetBoneTransform(Soles[k + 2]).position;
                            if (was[k].y > rest[k] || foot.y > rest[k] || was[k + 2].y > rest[k + 2] || toe.y > rest[k + 2]) continue;
                            Assert.That(Mathf.Min(new Vector2(foot.x - was[k].x, foot.z - was[k].z).magnitude, new Vector2(toe.x - was[k + 2].x, toe.z - was[k + 2].z).magnitude), Is.LessThan(Most), "走り出しの " + (i - wait) + " こま目");
                        }
                    }
                    for (var i = 0; i < 24; i++) { rig.motion.Step(PersonMotion.Tick); rig.motion.Late(); }
                }
                rig.Dispose();
            });
        }

        [Test]
        public void StartingAndStoppingKeepsAFootDown()
        {
            With(go =>
            {
                var rig = Person(go);
                Slide(rig, 6, i => { });
                // 横へ向き直りながら歩き出し、曲がって、止まる
                var worst = Slide(rig, 60, i =>
                {
                    if (i < 16) go.transform.position += Vector3.right * (Pace * PersonMotion.Tick);
                    else if (i < 32) go.transform.position += Vector3.forward * (Pace * PersonMotion.Tick);
                });
                Assert.That(worst, Is.LessThan(Most));
                Assert.AreEqual(PersonMotion.Gait.Stand, rig.motion.Current);
                rig.Dispose();
            });
        }

        [Test]
        public void StartingBackwardsStepsAroundWithoutCrossingTheLegs()
        {
            With(go =>
            {
                var rig = Person(go);
                Slide(rig, 6, i => { });
                var hips = rig.animator.GetBoneTransform(HumanBodyBones.Hips);
                float high = hips.position.y, jump = 0f, apart = float.MaxValue;
                // 真後ろへ歩き出し、止まる
                var worst = Slide(rig, 50, i =>
                {
                    jump = Mathf.Max(jump, hips.position.y - high);
                    high = hips.position.y;
                    var side = rig.animator.GetBoneTransform(HumanBodyBones.RightFoot).position - rig.animator.GetBoneTransform(HumanBodyBones.LeftFoot).position;
                    if (i > 0) apart = Mathf.Min(apart, Vector3.Dot(side, rig.motion.Body.right));
                    if (i < 30) go.transform.position += Vector3.back * (Pace * PersonMotion.Tick);
                });
                Assert.That(worst, Is.LessThan(Most));
                Assert.That(apart, Is.GreaterThan(-0.2f), "脚が大きく交差する");
                Assert.That(jump, Is.LessThan(0.055f), "腰が跳ねる");
                rig.Dispose();
            });
        }

        [TestCase(30f)]
        [TestCase(-30f)]
        public void StartingDoesNotTurnTheHipsForwardAndBack(float turn)
        {
            With(go =>
            {
                var rig = Person(go);
                Slide(rig, 6, i => { });
                Transform left = rig.animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), right = rig.animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                Func<float> yaw = () => Vector3.SignedAngle(Vector3.right, Vector3.ProjectOnPlane(right.position - left.position, Vector3.up), Vector3.up);
                var way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
                float was = yaw(), back = 0f;
                for (var i = 0; i < 4; i++)
                {
                    Slide(rig, 1, n => go.transform.position += way * (Pace * PersonMotion.Tick));
                    back = Mathf.Min(back, Mathf.DeltaAngle(was, yaw()) * Mathf.Sign(turn));
                    was = yaw();
                }
                Assert.That(-back, Is.LessThan(5f), "歩き出しで腰が行って戻る");
                rig.Dispose();
            });
        }

        [TestCase(100f)]
        [TestCase(-100f)]
        [TestCase(180f)]
        public void StartingAroundDoesNotSpreadTheLegsWiderThanWalking(float turn)
        {
            With(go =>
            {
                var rig = Person(go);
                Slide(rig, 6, i => { });
                Transform left = rig.animator.GetBoneTransform(HumanBodyBones.LeftFoot), right = rig.animator.GetBoneTransform(HumanBodyBones.RightFoot);
                var way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
                float first = 0f, usual = 0f;
                var worst = Slide(rig, 40, i =>
                {
                    var gap = right.position - left.position;
                    gap.y = 0f;
                    // 回っている間と、普通の歩きの一周期
                    if (i <= 8) first = Mathf.Max(first, gap.magnitude);
                    else if (i >= 20) usual = Mathf.Max(usual, gap.magnitude);
                    go.transform.position += way * (Pace * PersonMotion.Tick);
                });
                Assert.That(worst, Is.LessThan(Most));
                Assert.That(first, Is.LessThan(usual * 1.15f), "一歩目が普通の歩きより深い");
                rig.Dispose();
            });
        }

        [Test]
        public void AnActEntersAndLeavesWithoutSliding()
        {
            With(go =>
            {
                var rig = Person(go);
                var clip = Load(Kneel);
                Action<int> walkOn = i => { if (!rig.motion.Acting) go.transform.position += go.transform.forward * (Pace * PersonMotion.Tick); };
                Slide(rig, 14, walkOn);
                rig.motion.Act(clip);
                Assert.That(Slide(rig, 4, walkOn), Is.LessThan(Most), "入る時");
                for (var i = 0; i < 400 && rig.motion.Acting; i++) Slide(rig, 1, k => { });
                Assert.IsFalse(rig.motion.Acting);
                Assert.That(Slide(rig, 10, walkOn), Is.LessThan(Most), "歩きへ戻る時");
                rig.Dispose();
            });
        }

        // 手をつないで歩く人の体は、こまの間も根に付いて動く。着いた足は一緒に動かない
        [Test]
        public void TheFeetOfALedPersonStayPutBetweenTicks()
        {
            With(go =>
            {
                var rig = Person(go);
                rig.motion.Led = true;
                const int frames = 5;
                for (var i = 0; i < 60; i++)
                {
                    var ticks = rig.motion.Ticks;
                    var was = Array.ConvertAll(Soles, k => rig.animator.GetBoneTransform(k).position);
                    go.transform.position += go.transform.forward * (Pace * PersonMotion.Tick / frames);
                    rig.motion.Step(PersonMotion.Tick / frames);
                    rig.motion.Late();
                    if (i < 20 || rig.motion.Ticks != ticks) continue;
                    for (var k = 0; k < Soles.Length; k++)
                        Assert.That(Vector3.Distance(rig.animator.GetBoneTransform(Soles[k]).position, was[k]), Is.LessThan(0.01f), Soles[k] + " " + i);
                }
                rig.Dispose();
            });
        }

        [Test]
        public void ModelsWithReattachedAnklesAreLeftAlone()
        {
            With(go =>
            {
                var rig = Person(go, false);
                Slide(rig, 6, i => { });
                go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                Slide(rig, 1, i => { });
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, rig.motion.Body.eulerAngles.y)), Is.EqualTo(PersonMotion.TurnPerTick).Within(0.1f));
                rig.Dispose();
            });
        }
    }
}
