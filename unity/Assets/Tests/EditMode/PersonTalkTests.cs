using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>話す人の口・頭・手（<see cref="PersonMotion.Speak"/>）と、聞く人のうなずき（<see cref="PersonMotion.Nod"/>）、座る・立つの途中の前傾</summary>
    public sealed class PersonTalkTests
    {
        const string Idle = "Assets/Animation/Humanoid/Memory/Female_Idle.anim";
        const string Who = "Person";
        /// <summary>二秒のこまの数</summary>
        const int TwoSeconds = 24;

        // ---- 決まり ------------------------------------------------------------------------

        // down こまで上がり切り、back こまで戻る。途中で逆へ戻らず、山の外では 0
        [Test]
        public void ABeatRisesThenFalls([Values(1, 2, 3)] int down, [Values(1, 3, 4)] int back)
        {
            Assert.That(PersonMotion.Beat(-1, down, back), Is.EqualTo(0f));
            Assert.That(PersonMotion.Beat(0, down, back), Is.EqualTo(0f));
            Assert.That(PersonMotion.Beat(down, down, back), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(PersonMotion.Beat(down + back, down, back), Is.EqualTo(0f));
            Assert.That(PersonMotion.Beat(down + back + 1, down, back), Is.EqualTo(0f));
            for (var i = 0; i < down + back; i++)
            {
                var gain = PersonMotion.Beat(i + 1, down, back) - PersonMotion.Beat(i, down, back);
                if (i < down) Assert.That(gain, Is.GreaterThan(0f), i + " こま目で下がった");
                else Assert.That(gain, Is.LessThan(0f), i + " こま目で上がった");
            }
        }

        // 話す口は 0〜1 の中で、こまごとに開きが変わる。位相が違えば別の開き方になる
        [Test]
        public void TheTalkingMouthKeepsChanging([Values(0f, 1f, 2.5f, 4f, 6f)] float phase)
        {
            const int ticks = 60;
            float least = 1f, most = 0f, apart = 0f;
            var moved = 0;
            for (var i = 0; i < ticks; i++)
            {
                var now = PersonMotion.TalkMouth(i, phase);
                Assert.That(now, Is.InRange(0f, 1f));
                least = Mathf.Min(least, now);
                most = Mathf.Max(most, now);
                apart = Mathf.Max(apart, Mathf.Abs(now - PersonMotion.TalkMouth(i, phase + 1f)));
                if (Mathf.Abs(PersonMotion.TalkMouth(i + 1, phase) - now) > 0.02f) moved++;
            }
            Assert.That(moved, Is.GreaterThan(ticks * 9 / 10), "開きの変わらないこまが多い");
            Assert.That(least, Is.LessThan(0.1f));
            Assert.That(most, Is.GreaterThan(0.9f));
            Assert.That(apart, Is.GreaterThan(0.2f), "人ごとの違いが無い");
        }

        // 二回うなずくと、1こま空けてもう一度、少し小さく下がる
        [Test]
        public void TheSecondNodIsSmaller()
        {
            const int each = PersonMotion.NodDown + PersonMotion.NodBack + 1;
            Assert.That(PersonMotion.Nodding(0, 2), Is.EqualTo(0f));
            Assert.That(PersonMotion.Nodding(PersonMotion.NodDown, 2), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(PersonMotion.Nodding(each - 1, 2), Is.EqualTo(0f));
            Assert.That(PersonMotion.Nodding(each, 2), Is.EqualTo(0f));
            Assert.That(PersonMotion.Nodding(each + PersonMotion.NodDown, 2), Is.EqualTo(PersonMotion.NodAgain).Within(1e-5f));
            Assert.That(PersonMotion.Nodding(each + PersonMotion.NodDown, 1), Is.EqualTo(0f), "一回だけのはずが続いた");
            Assert.That(PersonMotion.Nodding(each * 2 + PersonMotion.NodDown, 2), Is.EqualTo(0f));
        }

        // ---- 本物の体 ----------------------------------------------------------------------

        /// <summary>本物の体と本物の立ちの動きを持つ、揺れない人。顎は組み立てで繋がない</summary>
        static ActRig Stander(GameObject go)
        {
            var rig = ActRig.On(go);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Idle);
            Assert.IsNotNull(clip, Idle);
            var head = Head(rig);
            var so = new SerializedObject(rig.motion);
            so.FindProperty("idle").objectReferenceValue = clip;
            so.FindProperty("head").objectReferenceValue = head;
            so.FindProperty("headAim").vector3Value = Quaternion.Inverse(head.rotation) * rig.motion.Body.forward;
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

        static Transform Head(ActRig rig) { return rig.animator.GetBoneTransform(HumanBodyBones.Head); }

        static Transform Jaw(ActRig rig)
        {
            foreach (var t in rig.animator.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith(" MJaw", System.StringComparison.Ordinal)) return t;
            Assert.Fail("顎のボーンが無い");
            return null;
        }

        /// <summary>頭が体の右を軸に、was から前へ倒れた度。正で下を向いた</summary>
        static float Bowed(ActRig rig, Quaternion was)
        {
            var right = rig.motion.Body.right;
            var turn = Head(rig).rotation * Quaternion.Inverse(was);
            float degrees;
            Vector3 axis;
            turn.ToAngleAxis(out degrees, out axis);
            return Mathf.DeltaAngle(0f, degrees) * Vector3.Dot(axis, right);
        }

        // 二秒話すと口が開き、頭も動く。過ぎたら口は素の向きへ戻る
        [Test]
        public void ATalkerMovesTheMouthAndTheHead()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var jaw = Jaw(rig);
                var rest = jaw.localRotation;
                var still = new Quaternion[TwoSeconds + 8];
                for (var i = 0; i < still.Length; i++) { OneTick(rig); still[i] = Head(rig).rotation; }
                Assert.That(Quaternion.Angle(jaw.localRotation, rest), Is.LessThan(0.05f), "黙っているのに口が動いた");

                Begin(rig);
                rig.motion.Speak(2f);
                Assert.IsTrue(rig.motion.Speaking);
                Assert.That(Quaternion.Angle(jaw.localRotation, rest), Is.LessThan(0.05f), "こまの頭を待たずに口が開いた");
                float mouth = 0f, head = 0f;
                for (var i = 0; i < still.Length; i++)
                {
                    OneTick(rig);
                    Assert.That(rig.motion.Speaking, Is.EqualTo(i < TwoSeconds), i + " こま目");
                    var open = Quaternion.Angle(jaw.localRotation, rest);
                    if (i < TwoSeconds) mouth = Mathf.Max(mouth, open);
                    else Assert.That(open, Is.LessThan(0.05f), i + " こま目で口が閉じていない");
                    Assert.That(open, Is.LessThan(PersonMotion.TalkJaw + 0.1f));
                    head = Mathf.Max(head, Quaternion.Angle(Head(rig).rotation, still[i]));
                }
                Assert.That(mouth, Is.GreaterThan(PersonMotion.TalkJaw * 0.5f), "口が開かない");
                Assert.That(head, Is.InRange(1f, 5f), "頭の拍");
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 演出が開けた口は、話している間も狭くならない。黙れば演出の開きへ戻る
        [Test]
        public void TheWiderMouthWins()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var jaw = Jaw(rig);
                var rest = jaw.localRotation;
                rig.motion.Jaw(PersonMotion.TalkJaw + 3f);
                rig.motion.Speak(1f);
                for (var i = 0; i < TwoSeconds; i++)
                {
                    OneTick(rig);
                    Assert.That(Quaternion.Angle(jaw.localRotation, rest), Is.EqualTo(PersonMotion.TalkJaw + 3f).Within(0.05f), i + " こま目");
                }
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 同じこまなら、何度置き直しても同じ形。入り直しても同じ話し方になる
        [Test]
        public void TheTalkDoesNotPileUp()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var bones = new[] { Jaw(rig), Head(rig), rig.animator.GetBoneTransform(HumanBodyBones.RightHand), rig.animator.GetBoneTransform(HumanBodyBones.LeftHand) };
                var first = new Quaternion[60, bones.Length];
                for (var round = 0; round < 2; round++)
                {
                    Begin(rig);
                    rig.motion.Speak(5f);
                    for (var i = 0; i < first.GetLength(0); i++)
                    {
                        OneTick(rig);
                        for (var k = 0; k < bones.Length; k++)
                        {
                            if (round == 0) first[i, k] = bones[k].rotation;
                            else Assert.That(Quaternion.Angle(bones[k].rotation, first[i, k]), Is.LessThan(0.1f), i + " こま目の " + bones[k].name);
                        }
                        if (round > 0) continue;
                        for (var n = 0; n < 3; n++) rig.motion.Refresh();
                        for (var k = 0; k < bones.Length; k++)
                            Assert.That(Quaternion.Angle(bones[k].rotation, first[i, k]), Is.LessThan(0.1f), "置き直すと動いた " + i + " こま目の " + bones[k].name);
                    }
                }
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // うなずくと六こまのうちに頭が下を向き、その後戻る。口は動かない
        [Test]
        public void AListenerNods()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var jaw = Jaw(rig).localRotation;
                // 立ちの動きと揺れも頭を動かすので、うなずかずに流した時の頭と比べる
                var plain = new Quaternion[8];
                for (var i = 0; i < plain.Length; i++) { OneTick(rig); plain[i] = Head(rig).rotation; }
                rig.motion.Restart();
                rig.motion.Late();
                OneTick(rig);
                rig.motion.Nod();
                var most = 0f;
                for (var i = 1; i < 7; i++)
                {
                    OneTick(rig);
                    most = Mathf.Max(most, Bowed(rig, plain[i]));
                }
                Assert.That(most, Is.EqualTo(PersonMotion.NodBow).Within(1f));
                OneTick(rig);
                Assert.That(Mathf.Abs(Bowed(rig, plain[7])), Is.LessThan(0.1f), "頭が戻らない");
                Assert.That(Quaternion.Angle(Jaw(rig).localRotation, jaw), Is.LessThan(0.05f));
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // エディタの絵と組み立ての実測に使う置き方では、話している途中でも動かさない
        [Test]
        public void ASampledPoseDoesNotTalk()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var bones = new[] { Jaw(rig), Head(rig), rig.animator.GetBoneTransform(HumanBodyBones.RightHand) };
                var plain = new Quaternion[bones.Length];
                rig.motion.Sample(rig.motion.Idle, 0f);
                for (var k = 0; k < bones.Length; k++) plain[k] = bones[k].rotation;
                Begin(rig);
                rig.motion.Speak(5f);
                rig.motion.Nod();
                for (var i = 0; i < 40; i++)
                {
                    OneTick(rig);
                    rig.motion.Sample(rig.motion.Idle, 0f);
                    for (var k = 0; k < bones.Length; k++)
                        Assert.That(Quaternion.Angle(bones[k].rotation, plain[k]), Is.LessThan(0.05f), i + " こま目の " + bones[k].name);
                }
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 話の途中で伏せても、口は閉じる
        [Test]
        public void LeavingInTheMiddleShutsTheMouth()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var jaw = Jaw(rig);
                var rest = jaw.localRotation;
                rig.motion.Speak(2f);
                var i = 0;
                while (i++ < TwoSeconds && Quaternion.Angle(jaw.localRotation, rest) < 2f) OneTick(rig);
                Assert.That(Quaternion.Angle(jaw.localRotation, rest), Is.GreaterThan(1.9f));
                rig.motion.Close();
                Assert.That(Quaternion.Angle(jaw.localRotation, rest), Is.LessThan(0.05f));
                Begin(rig);
                Assert.IsFalse(rig.motion.Speaking);
                OneTick(rig);
                Assert.That(Quaternion.Angle(jaw.localRotation, rest), Is.LessThan(0.05f));
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>五秒の話を何回か繰り返す間に、手が立ちの動きの所から前へ出た最大。m。右、左の順</summary>
        static Vector2 Reached(ActRig rig)
        {
            var hands = new[] { rig.animator.GetBoneTransform(HumanBodyBones.RightHand), rig.animator.GetBoneTransform(HumanBodyBones.LeftHand) };
            const int ticks = 240;
            var most = Vector2.zero;
            var at = new float[ticks, 2];
            for (var round = 0; round < 2; round++)
            {
                Begin(rig);
                for (var i = 0; i < ticks; i++)
                {
                    if (round > 0 && i % 60 == 0) rig.motion.Speak(5f);
                    OneTick(rig);
                    for (var k = 0; k < 2; k++)
                    {
                        var ahead = Vector3.Dot(hands[k].position, rig.motion.Body.forward);
                        if (round == 0) at[i, k] = ahead;
                        else most[k] = Mathf.Max(most[k], ahead - at[i, k]);
                    }
                }
            }
            return most;
        }

        // 話す人は下ろした右手を前へ上げる。右手に物があれば左手で、両手に物があれば手は動かさない
        [Test]
        public void ATalkerGesturesWithAFreeHand()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var free = Reached(rig);
                Assert.That(free.x, Is.GreaterThan(0.05f), "右手が前へ出ない");
                Assert.That(free.y, Is.LessThan(0.01f), "左手も動いた");

                var item = new GameObject("item").transform;
                item.SetParent(go.transform, false);
                rig.motion.Carry(item, rig.animator.GetBoneTransform(HumanBodyBones.RightHand));
                var left = Reached(rig);
                Assert.That(left.x, Is.LessThan(0.01f), "物を持った手が動いた");
                Assert.That(left.y, Is.GreaterThan(0.05f), "空いた左手が前へ出ない");

                rig.motion.Carry(item, rig.animator.GetBoneTransform(HumanBodyBones.LeftHand));
                var none = Reached(rig);
                Assert.That(Mathf.Max(none.x, none.y), Is.LessThan(0.01f), "両手に物があるのに動いた");
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // もう一つの構えへ移る途中だけ上体が前へ倒れ、足首は動かない。移る前と移り終えた後の背は元のまま
        [Test]
        public void ThePersonLeansForwardOnlyOnTheWay()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var leg = rig.animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                var spine = rig.animator.GetBoneTransform(HumanBodyBones.Spine);
                var so = new SerializedObject(rig.motion);
                so.FindProperty("shifted").arraySize = 1;
                so.FindProperty("shifted").GetArrayElementAtIndex(0).objectReferenceValue = leg;
                so.FindProperty("shifts").arraySize = 1;
                so.FindProperty("shifts").GetArrayElementAtIndex(0).quaternionValue = Quaternion.Inverse(rig.motion.Body.rotation) * leg.rotation;
                so.ApplyModifiedPropertiesWithoutUndo();
                Begin(rig);
                var was = spine.rotation;
                var head = Head(rig).position;
                var feet = new[] { rig.animator.GetBoneTransform(HumanBodyBones.LeftFoot), rig.animator.GetBoneTransform(HumanBodyBones.RightFoot) };
                Vector3 left = feet[0].position, other = feet[1].position;
                rig.motion.Shift(0.5f);
                rig.motion.Refresh();
                Assert.That(Quaternion.Angle(spine.rotation, was), Is.EqualTo(PersonMotion.SitLean).Within(0.1f));
                Assert.That(Vector3.Dot(Head(rig).position - head, rig.motion.Body.forward), Is.GreaterThan(0.1f), "前へ倒れない");
                Assert.That(Vector3.Distance(feet[0].position, left), Is.LessThan(0.01f), "左の足首が動いた");
                Assert.That(Vector3.Distance(feet[1].position, other), Is.LessThan(0.01f), "右の足首が動いた");
                rig.motion.Shift(1f);
                rig.motion.Refresh();
                Assert.That(Quaternion.Angle(spine.rotation, was), Is.LessThan(0.1f));
                rig.motion.Shift(0f);
                rig.motion.Refresh();
                Assert.That(Quaternion.Angle(spine.rotation, was), Is.LessThan(0.1f));
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 立っていた人が椅子に座り切った後も、胸は息で動き続ける。座った形を後から書くと、胸が一度も動かなくなる
        [Test]
        public void ThePersonKeepsBreathingAfterSittingDown()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var chest = rig.animator.GetBoneTransform(HumanBodyBones.Chest);
                var so = new SerializedObject(rig.motion);
                so.FindProperty("shifted").arraySize = 1;
                so.FindProperty("shifted").GetArrayElementAtIndex(0).objectReferenceValue = chest;
                so.FindProperty("shifts").arraySize = 1;
                so.FindProperty("shifts").GetArrayElementAtIndex(0).quaternionValue = Quaternion.Inverse(rig.motion.Body.rotation) * chest.rotation;
                so.ApplyModifiedPropertiesWithoutUndo();
                rig.motion.Life = 1f;
                Begin(rig);
                rig.motion.Shift(1f);
                OneTick(rig);
                var was = chest.rotation;
                float most = 0f, jump = 0f;
                for (var i = 0; i < 60; i++)
                {
                    var before = chest.rotation;
                    OneTick(rig);
                    most = Mathf.Max(most, Quaternion.Angle(chest.rotation, was));
                    jump = Mathf.Max(jump, Quaternion.Angle(chest.rotation, before));
                }
                Assert.That(most, Is.GreaterThan(0.2f), "座った後に息が止まった");
                Assert.That(jump, Is.LessThan(1f), "一こまで跳んだ");
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 腕の前へ離れた手ほど小さい角で同じだけ持ち上がり、近い手でも上限を超えない
        [TestCase(0.25f, 6.9f)]
        [TestCase(0.45f, 3.8f)]
        [TestCase(0.05f, PersonMotion.HeldMost)]
        [TestCase(-0.1f, PersonMotion.HeldMost)]
        public void HeldHandsRiseByTheSameLength(float ahead, float degrees)
        {
            Assert.That(PersonMotion.HeldTurn(ahead), Is.EqualTo(degrees).Within(0.1f));
        }

        /// <summary>胸から上を据えた形（両手を体の前へ出す）を持たせる</summary>
        static void Fold(ActRig rig)
        {
            var names = new[] { HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm };
            var so = new SerializedObject(rig.motion);
            so.FindProperty("head").objectReferenceValue = null;
            so.FindProperty("posed").arraySize = so.FindProperty("poses").arraySize = names.Length;
            var back = Quaternion.Inverse(rig.motion.Body.rotation);
            for (var i = 0; i < names.Length; i++)
            {
                var bone = rig.animator.GetBoneTransform(names[i]);
                // 前腕は水平に前へ出す
                var turn = i == 3 || i == 5 ? Quaternion.FromToRotation(rig.animator.GetBoneTransform(i == 3 ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand).position - bone.position, rig.motion.Body.forward) : Quaternion.identity;
                so.FindProperty("posed").GetArrayElementAtIndex(i).objectReferenceValue = bone;
                so.FindProperty("poses").GetArrayElementAtIndex(i).quaternionValue = back * turn * bone.rotation;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 胸から上を据えて立つ人も、黙っている間に息をして重心を移す。組んだ手の間は離れない
        [Test]
        public void AHeldPersonKeepsBreathingWhileSilent()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                Fold(rig);
                rig.motion.Life = 1f;
                Begin(rig);
                rig.motion.Pose(0, 1f);
                OneTick(rig);
                Transform chest = rig.animator.GetBoneTransform(HumanBodyBones.Chest), head = rig.animator.GetBoneTransform(HumanBodyBones.Head);
                Transform right = rig.animator.GetBoneTransform(HumanBodyBones.RightHand), left = rig.animator.GetBoneTransform(HumanBodyBones.LeftHand);
                var gap = Vector3.Distance(right.position, left.position);
                Quaternion chestWas = chest.rotation, headWas = head.rotation;
                float chestMost = 0f, headMost = 0f, step = 0f;
                var last = head.rotation;
                for (var i = 0; i < 120; i++)
                {
                    OneTick(rig);
                    chestMost = Mathf.Max(chestMost, Quaternion.Angle(chest.rotation, chestWas));
                    headMost = Mathf.Max(headMost, Quaternion.Angle(head.rotation, headWas));
                    step = Mathf.Max(step, Quaternion.Angle(head.rotation, last));
                    last = head.rotation;
                    Assert.That(Vector3.Distance(right.position, left.position), Is.EqualTo(gap).Within(0.005f), "組んだ手が離れた");
                }
                Assert.That(chestMost, Is.InRange(0.4f, 5f));
                Assert.That(headMost, Is.InRange(0.5f, 6f));
                Assert.That(step, Is.LessThan(1.5f), "頭が震える");
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 待つ間は卓の物と相手の目を行き来して見る。一こまの角と下向きは上限の内で、やめると元の向きへ戻る
        [Test]
        public void ABrowserLooksAtTheTableAndTheEyesInTurn()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            var eye = new GameObject("eye");
            var chips = new GameObject("chips");
            try
            {
                Fold(rig);
                Begin(rig);
                rig.motion.Pose(0, 1f);
                OneTick(rig);
                var head = rig.animator.GetBoneTransform(HumanBodyBones.Head);
                var body = rig.motion.Body;
                var aim = Quaternion.Inverse(head.rotation) * body.forward;
                eye.transform.position = new Vector3(head.position.x, head.position.y, head.position.z) + body.forward * 1.4f;
                chips.transform.position = eye.transform.position - body.forward * 0.6f + Vector3.down * 0.8f;
                rig.motion.Watch(eye.transform);
                rig.motion.Browse(chips.transform);
                float low = 0f, step = 0f;
                int turns = 0, was = 0;
                var last = head.rotation;
                for (var i = 0; i < 180; i++)
                {
                    OneTick(rig);
                    var down = -Mathf.Asin(Mathf.Clamp((head.rotation * aim).normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                    low = Mathf.Max(low, down);
                    step = Mathf.Max(step, Quaternion.Angle(last, head.rotation));
                    last = head.rotation;
                    var now = down > 18f ? 1 : down < 6f ? -1 : was;
                    if (now != was) turns++;
                    was = now;
                }
                Assert.That(low, Is.InRange(18f, 26f));
                Assert.That(step, Is.LessThanOrEqualTo(PersonMotion.GazePerTick + 0.5f));
                Assert.That(turns, Is.InRange(4, 10), "行き来していない");
                rig.motion.Browse(null);
                for (var i = 0; i < 90; i++)
                {
                    OneTick(rig);
                    if (i > 24) Assert.That(Vector3.Angle(head.rotation * aim, eye.transform.position - head.position), Is.LessThan(8f), "相手の目から外れた");
                }
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(chips);
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>腕を据えて立つ人を、主の目の前で用意する</summary>
        static ActRig Waiter(GameObject go, GameObject eye, out Transform head, out Vector3 aim)
        {
            var rig = Stander(go);
            Fold(rig);
            Begin(rig);
            rig.motion.Pose(0, 1f);
            OneTick(rig);
            head = rig.animator.GetBoneTransform(HumanBodyBones.Head);
            aim = Quaternion.Inverse(head.rotation) * rig.motion.Body.forward;
            eye.transform.position = head.position + rig.motion.Body.forward * 1.4f;
            rig.motion.Watch(eye.transform);
            return rig;
        }

        // 首振りは相手の方を向いてから左右へ一往復し、物を見る途中で頼んでも、うなずきや話す拍と重なっても一こまの角は上限の内
        [Test]
        public void AShakeFacesTheHostAndSwingsBothWays()
        {
            var go = new GameObject(Who);
            var eye = new GameObject("eye");
            var chips = new GameObject("chips");
            ActRig rig = null;
            try
            {
                Transform head;
                Vector3 aim;
                rig = Waiter(go, eye, out head, out aim);
                var body = rig.motion.Body;
                var hand = rig.animator.GetBoneTransform(HumanBodyBones.RightHand);
                var held = hand.position;
                chips.transform.position = eye.transform.position - body.forward * 0.6f + Vector3.down * 0.8f;
                rig.motion.Browse(chips.transform);
                for (var i = 0; i < 20; i++) OneTick(rig);
                Assert.That(Vector3.Distance(hand.position, held), Is.LessThan(0.02f), "頭を下げると手まで動いた");
                rig.motion.Speak(3f);
                rig.motion.Nod();
                for (var i = 0; i < 2; i++) OneTick(rig);
                rig.motion.Shake();
                float left = 0f, right = 0f, step = 0f, low = 0f;
                var last = head.rotation;
                for (var i = 0; i < 20; i++)
                {
                    OneTick(rig);
                    var face = head.rotation * aim;
                    var yaw = Vector3.SignedAngle(body.forward, Vector3.ProjectOnPlane(face, Vector3.up), Vector3.up);
                    if (yaw > right) right = yaw;
                    if (yaw < left) left = yaw;
                    if (Mathf.Abs(yaw) > 7f) low = Mathf.Max(low, -Mathf.Asin(face.normalized.y) * Mathf.Rad2Deg);
                    step = Mathf.Max(step, Quaternion.Angle(last, head.rotation));
                    last = head.rotation;
                }
                Assert.That(right, Is.InRange(7f, 12f));
                Assert.That(-left, Is.InRange(7f, 12f));
                Assert.That(low, Is.LessThan(12f), "物を見たまま振った");
                Assert.That(step, Is.LessThanOrEqualTo(PersonMotion.GazePerTick + 0.5f));
            }
            finally
            {
                if (rig != null) rig.Dispose();
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(chips);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheSecondShakeIsSmallerAndEndsAtTheCentre()
        {
            float first = 0f, second = 0f;
            for (var i = 1; i < PersonMotion.ShakeTicks * 2; i++)
                if (i < PersonMotion.ShakeTicks) first = Mathf.Max(first, Mathf.Abs(PersonMotion.Shaking(i, 2)));
                else second = Mathf.Max(second, Mathf.Abs(PersonMotion.Shaking(i, 2)));
            Assert.That(first * PersonMotion.ShakeSide, Is.InRange(8f, 10f));
            Assert.That(second, Is.LessThan(first).And.GreaterThan(0f));
            Assert.AreEqual(0f, PersonMotion.Shaking(PersonMotion.ShakeTicks * 2, 2));
        }

        // こまを何こまも飛ばすほど遅いフレームでも、届いたこまは必ず通る
        [Test]
        public void ASlowFrameStillPassesThroughTheReach()
        {
            var go = new GameObject(Who);
            var eye = new GameObject("eye");
            ActRig rig = null;
            try
            {
                Transform head;
                Vector3 aim;
                rig = Waiter(go, eye, out head, out aim);
                rig.motion.TakeFrom(head.position + rig.motion.Body.forward * 0.4f + Vector3.down * 0.7f, 0.5f, 0f);
                var most = 0f;
                for (var i = 0; i < 6; i++)
                {
                    rig.motion.Step(PersonMotion.Tick * 4f);
                    rig.motion.Late();
                    most = Mathf.Max(most, rig.motion.Taking);
                }
                Assert.AreEqual(1f, most);
                Assert.AreEqual(0f, rig.motion.Taking);
            }
            finally
            {
                if (rig != null) rig.Dispose();
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SomeoneHiddenOrBusyDoesNotReach()
        {
            var go = new GameObject(Who);
            var eye = new GameObject("eye");
            ActRig rig = null;
            try
            {
                Transform head;
                Vector3 aim;
                rig = Waiter(go, eye, out head, out aim);
                var at = head.position + rig.motion.Body.forward * 0.4f + Vector3.down * 0.7f;
                go.SetActive(false);
                Assert.IsNull(rig.motion.TakeFrom(at));
                go.SetActive(true);
                Begin(rig);
                rig.motion.Act(AssetDatabase.LoadAssetAtPath<AnimationClip>(Idle));
                OneTick(rig);
                Assert.IsTrue(rig.motion.Acting);
                Assert.IsNull(rig.motion.TakeFrom(at));
                OneTick(rig);
                Assert.AreEqual(0f, rig.motion.Taking);
            }
            finally
            {
                if (rig != null) rig.Dispose();
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(go);
            }
        }

        // 手は点へ届いて元の構えへ戻り、左手は構えに残る。遠い点では手前で止まり、残りの長さを返す
        [Test]
        public void TakingReachesThePointAndComesBack([Values(0.35f, 1.6f)] float far)
        {
            var go = new GameObject(Who);
            var eye = new GameObject("eye");
            ActRig rig = null;
            try
            {
                Transform head;
                Vector3 aim;
                rig = Waiter(go, eye, out head, out aim);
                var body = rig.motion.Body;
                var hand = rig.animator.GetBoneTransform(HumanBodyBones.RightHand);
                var other = rig.animator.GetBoneTransform(HumanBodyBones.LeftHand);
                var foot = rig.animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Vector3 rested = hand.position, kept = other.position - body.position, stood = foot.position;
                var at = new Vector3(head.position.x, 0.9f, head.position.z) + body.forward * far;
                var tip = rig.motion.TakeFrom(at);
                Assert.IsNotNull(tip);
                var least = float.MaxValue;
                float was = 0f;
                var falls = false;
                var turn = tip.localRotation;
                for (var i = 0; i < 20; i++)
                {
                    OneTick(rig);
                    // 途中で別の点を頼まれても、今の動きを続ける
                    if (rig.motion.Taking > 0f) Assert.AreSame(tip, rig.motion.TakeFrom(at + Vector3.up * 0.3f));
                    if (rig.motion.Taking < was) falls = true;
                    Assert.IsFalse(falls && rig.motion.Taking > was, "戻る途中でまた伸びた");
                    was = rig.motion.Taking;
                    Assert.That(Quaternion.Angle(tip.localRotation, turn), Is.LessThan(0.1f), "手の中で回った");
                    if (rig.motion.Taking >= 1f) least = Mathf.Min(least, Vector3.Distance(tip.position, at));
                    Assert.That(Vector3.Distance(foot.position, stood), Is.LessThan(0.02f), "足が動いた");
                }
                Assert.That(least, Is.EqualTo(rig.motion.TakeShort).Within(0.02f));
                if (far < 1f) Assert.AreEqual(0f, rig.motion.TakeShort);
                else Assert.That(rig.motion.TakeShort, Is.GreaterThan(0.2f));
                Assert.AreEqual(0f, rig.motion.Taking);
                Assert.That(Vector3.Distance(hand.position, rested), Is.LessThan(0.02f), "構えへ戻らない");
                Assert.That(Vector3.Distance(other.position - body.position, kept), Is.LessThan(0.02f), "左手が残らない");
            }
            finally
            {
                if (rig != null) rig.Dispose();
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(go);
            }
        }

        // 胸から上を据えて立つ人は、話すと組んだ手が 2〜4 cm 上がって戻る。話さない間は息と揺れの分しか動かない
        [Test]
        public void AHeldTalkerLiftsBothHandsAndLowersThem()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                Fold(rig);
                Begin(rig);
                rig.motion.Pose(0, 1f);
                OneTick(rig);
                var hand = rig.animator.GetBoneTransform(HumanBodyBones.RightHand);
                var was = hand.position.y;
                for (var i = 0; i < 40; i++) OneTick(rig);
                Assert.That(hand.position.y, Is.EqualTo(was).Within(0.015f), "黙っているのに手が大きく動いた");
                rig.motion.Speak(5f);
                var most = 0f;
                for (var i = 0; i < 90; i++) { OneTick(rig); most = Mathf.Max(most, hand.position.y - was); }
                Assert.That(most, Is.InRange(0.02f, 0.05f));
                Assert.That(hand.position.y, Is.EqualTo(was).Within(0.015f), "手が戻らない");
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 主がほぼ真後ろに居る時は、向きの僅かな差で左右が替わらず、決めた側へ振り返る。脇に居れば近い側へ
        [Test]
        public void ALeaverAlwaysLooksBackOverTheChosenShoulder([Values(1, -1)] int side)
        {
            foreach (var to in new[] { 180f, 176f, -176f, 157f, -157f })
                Assert.AreEqual(85f * side, LooksBack.Share(to, 85f, side), 1e-3f, to + " 度");
            Assert.AreEqual(85f, LooksBack.Share(120f, 85f, side), 1e-3f);
            Assert.AreEqual(-60f, LooksBack.Share(-60f, 85f, side), 1e-3f);
        }

        // 後ろの主を見ながら振り返っても、振り返る角と見る角が重なって首が回り過ぎない
        [Test]
        public void LookingBackAtTheHostDoesNotTwistTheNeckTwice()
        {
            var go = new GameObject(Who);
            var eye = new GameObject("eye");
            var rig = Stander(go);
            try
            {
                var head = Head(rig);
                var body = rig.motion.Body;
                var aim = Quaternion.Inverse(head.rotation) * body.forward;
                eye.transform.position = head.position + Quaternion.AngleAxis(140f, Vector3.up) * body.forward * 2f;
                rig.motion.Watch(eye.transform);
                rig.motion.TurnBack = 85f;
                var most = 0f;
                for (var i = 0; i < 24; i++)
                {
                    OneTick(rig);
                    var to = Vector3.ProjectOnPlane(head.rotation * aim, Vector3.up);
                    most = Mathf.Max(most, Mathf.Abs(Vector3.SignedAngle(body.forward, to, Vector3.up)));
                }
                Assert.That(most, Is.InRange(75f, 95f));
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(go);
            }
        }

        // 出ていく人は体の向きと足をそのままに、頭を 65 度まで振り返らせて、戻し切る
        [Test]
        public void ALeaverLooksBackWithoutTurningTheBody()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var head = Head(rig);
                var foot = rig.animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var was = head.rotation;
                var stood = foot.position;
                var yaw = rig.motion.Body.eulerAngles.y;
                rig.motion.TurnBack = 65f;
                for (var i = 0; i < 8; i++) OneTick(rig);
                Assert.That(Quaternion.Angle(head.rotation, was), Is.EqualTo(65f).Within(3f));
                Assert.That(Mathf.DeltaAngle(rig.motion.Body.eulerAngles.y, yaw), Is.EqualTo(0f).Within(0.1f), "体が回った");
                Assert.That(Vector3.Distance(foot.position, stood), Is.LessThan(0.01f), "足が動いた");
                rig.motion.TurnBack = 0f;
                for (var i = 0; i < 8; i++) OneTick(rig);
                Assert.That(Quaternion.Angle(head.rotation, was), Is.LessThan(3f), "戻らない");
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }
    }
}
