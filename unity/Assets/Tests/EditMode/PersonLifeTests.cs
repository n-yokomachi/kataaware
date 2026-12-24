using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>立っている人の揺れ（<see cref="PersonMotion.Life"/>）と、足を着けた所に留める脚の曲げ（<see cref="PersonMotion.Plant"/>）</summary>
    public sealed class PersonLifeTests
    {
        const string Idle = "Assets/Animation/Humanoid/Memory/Female_Idle.anim";
        /// <summary>名前から揺れの乱数の列が決まる。この名前の人は、初めの三秒で頭がふつうの幅（1 cm ほど）に動く</summary>
        const string Who = "Person";
        /// <summary>三秒のこまの数と、重心を少なくとも一度は移し終える十五秒のこまの数</summary>
        const int ThreeSeconds = 36, Long = 180;

        // ---- 息 --------------------------------------------------------------------------

        // 四割で吸い切り、残りで吐き切る。途中で逆へ戻らず、次の一息へ切れ目なく続く
        [Test]
        public void ABreathRisesThenFalls()
        {
            Assert.That(PersonMotion.Breath(0f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(PersonMotion.Breath(PersonMotion.BreathIn), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(PersonMotion.Breath(1f), Is.EqualTo(0f).Within(1e-5f));
            const int steps = 100;
            for (var i = 0; i < steps; i++)
            {
                float a = i / (float)steps, b = (i + 1) / (float)steps;
                var gain = PersonMotion.Breath(b) - PersonMotion.Breath(a);
                if (b <= PersonMotion.BreathIn + 1e-5f) Assert.That(gain, Is.GreaterThan(0f), "吸う途中で下がった " + a);
                else Assert.That(gain, Is.LessThan(0f), "吐く途中で上がった " + a);
            }
        }

        // ---- 脚の曲げ --------------------------------------------------------------------

        /// <summary>腿・脛・足首だけの脚。体は +z を向き、forward は膝を付け根より前へ出す長さ</summary>
        static Transform[] Leg(float forward)
        {
            var leg = new Transform[3];
            for (var i = 0; i < 3; i++)
            {
                leg[i] = new GameObject("leg" + i).transform;
                leg[i].gameObject.hideFlags = HideFlags.HideAndDontSave;
                if (i > 0) leg[i].SetParent(leg[i - 1], false);
            }
            leg[0].position = new Vector3(0.1f, 0.9f, 0f);
            leg[1].position = new Vector3(0.1f, 0.49f, forward);
            leg[2].position = new Vector3(0.1f, 0.08f, 0f);
            leg[2].rotation = Quaternion.Euler(10f, 20f, 5f);
            return leg;
        }

        // 付け根が横と下へずれても、足首と足の向きは元のまま。膝は前のまま
        [Test]
        public void APlantedFootStaysWhereItWas()
        {
            var leg = Leg(0.06f);
            try
            {
                var ankle = leg[2].position;
                var turn = leg[2].rotation;
                leg[0].position += new Vector3(0.02f, -0.01f, 0f);
                PersonMotion.Plant(leg[0], leg[1], leg[2], ankle, turn, Vector3.left);
                Assert.That(Vector3.Distance(leg[2].position, ankle), Is.LessThan(1e-3f));
                Assert.That(Quaternion.Angle(leg[2].rotation, turn), Is.LessThan(0.1f));
                Assert.That(leg[1].position.z, Is.GreaterThan(0.06f), "腰が下がったのに膝が前へ出ない");
            }
            finally { Object.DestroyImmediate(leg[0].gameObject); }
        }

        // まっすぐの脚は、渡した軸の向きへ膝を出す
        [Test]
        public void AStraightLegBendsForward()
        {
            var leg = Leg(0f);
            try
            {
                var ankle = leg[2].position;
                var turn = leg[2].rotation;
                leg[0].position += Vector3.down * 0.005f;
                PersonMotion.Plant(leg[0], leg[1], leg[2], ankle, turn, Vector3.left);
                Assert.That(Vector3.Distance(leg[2].position, ankle), Is.LessThan(1e-3f));
                Assert.That(Quaternion.Angle(leg[2].rotation, turn), Is.LessThan(0.1f));
                Assert.That(leg[1].position.z, Is.GreaterThan(0.01f), "膝が前へ出ない");
                Assert.That(leg[1].position.x, Is.EqualTo(0.1f).Within(1e-3f), "膝が横へ出た");
            }
            finally { Object.DestroyImmediate(leg[0].gameObject); }
        }

        // 届かない所を渡しても、その方へ伸びるだけで壊れない
        [Test]
        public void ALegOutOfReachPointsAtTheAnkle()
        {
            var leg = Leg(0.06f);
            try
            {
                var far = leg[0].position + new Vector3(0.3f, -1f, 0.2f);
                PersonMotion.Plant(leg[0], leg[1], leg[2], far, Quaternion.identity, Vector3.left);
                Assert.That(Vector3.Angle(leg[2].position - leg[0].position, far - leg[0].position), Is.LessThan(0.1f));
                Assert.That(Vector3.Distance(leg[2].position, leg[0].position), Is.EqualTo(2f * Mathf.Sqrt(0.41f * 0.41f + 0.06f * 0.06f)).Within(1e-3f));
            }
            finally { Object.DestroyImmediate(leg[0].gameObject); }
        }

        // ---- 立っている人 ----------------------------------------------------------------

        [Test]
        public void TheSizeOfTheSwayIsNeverNegative()
        {
            var go = new GameObject("life");
            try
            {
                var motion = go.AddComponent<PersonMotion>();
                Assert.That(motion.Life, Is.EqualTo(1f), "何も書いていない人が揺れない");
                motion.Life = -1f;
                Assert.That(motion.Life, Is.EqualTo(0f));
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>本物の体と本物の立ちの動きを持つ人</summary>
        static ActRig Stander(GameObject go)
        {
            var rig = ActRig.On(go);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Idle);
            Assert.IsNotNull(clip, Idle);
            var so = new SerializedObject(rig.motion);
            so.FindProperty("idle").objectReferenceValue = clip;
            so.ApplyModifiedPropertiesWithoutUndo();
            return rig;
        }

        /// <summary>頭から流し直し、十五秒ぶんのこまごとの、頭・左の足首・右の足首の場所を取る</summary>
        static Vector3[,] Track(ActRig rig, float life)
        {
            var of = new[] { HumanBodyBones.Head, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
            var at = new Vector3[Long, of.Length];
            rig.motion.Life = life;
            rig.motion.Restart();
            rig.motion.Late();
            for (var i = 0; i < Long; i++)
            {
                rig.motion.Step(PersonMotion.Tick);
                rig.motion.Late();
                for (var k = 0; k < of.Length; k++) at[i, k] = rig.animator.GetBoneTransform(of[k]).position;
            }
            return at;
        }

        /// <summary>初めの三秒の、頭のいちばん離れた二つのこまの間</summary>
        static float HeadSpread(Vector3[,] at)
        {
            var most = 0f;
            for (var i = 0; i < ThreeSeconds; i++)
                for (var j = 0; j < i; j++) most = Mathf.Max(most, Vector3.Distance(at[i, 0], at[j, 0]));
            return most;
        }

        // 立っている人の頭は三秒で 0.5〜2.5 cm 動き、足首は重心を移す間も揺らさない時と同じ所に居る。揺らさなければ立ちの動きのまま
        [Test]
        public void AStandingPersonSwaysOverPlantedFeet()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var still = Track(rig, 0f);
                var alive = Track(rig, 1f);
                Assert.That(HeadSpread(still), Is.LessThan(0.005f), "揺らさないのに頭が動いた");
                Assert.That(HeadSpread(alive), Is.InRange(0.005f, 0.025f));
                for (var i = 0; i < Long; i++)
                    for (var k = 1; k < 3; k++)
                        Assert.That(Vector3.Distance(alive[i, k], still[i, k]), Is.LessThan(1e-3f), i + " こま目で足首が動いた");
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 重心が片側へ移ると、その側の腰が上がり、肩の線は逆へ傾く。模型の腿は背骨の、鎖骨は首の子なので、戻す所を誤ると傾きが消える
        [Test]
        public void TheHipsAndTheShouldersTiltOppositeWays()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                System.Func<HumanBodyBones, Vector3> at = b => rig.animator.GetBoneTransform(b).position;
                Vector3 left = Vector3.positiveInfinity, right = Vector3.negativeInfinity;
                rig.motion.Life = 1f;
                rig.motion.Restart();
                rig.motion.Late();
                for (var i = 0; i < Long; i++)
                {
                    rig.motion.Step(PersonMotion.Tick);
                    rig.motion.Late();
                    // 腰の横の場所と、右の腰と右の肩が左より高い分
                    var now = new Vector3(at(HumanBodyBones.Hips).x,
                        at(HumanBodyBones.RightUpperLeg).y - at(HumanBodyBones.LeftUpperLeg).y,
                        at(HumanBodyBones.RightUpperArm).y - at(HumanBodyBones.LeftUpperArm).y);
                    if (now.x < left.x) left = now;
                    if (now.x > right.x) right = now;
                }
                Assert.That(right.x - left.x, Is.GreaterThan(0.01f), "重心が移らない");
                Assert.That(right.y - left.y, Is.GreaterThan(0.002f), "右へ移っても右の腰が上がらない");
                Assert.That(right.z - left.z, Is.LessThan(-0.002f), "肩の線が逆へ傾かない");
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 同じこまなら、何度置き直しても同じ形。入り直しても同じ揺れになる
        [Test]
        public void TheSwayDoesNotPileUp()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var first = Track(rig, 1f);
                var head = rig.animator.GetBoneTransform(HumanBodyBones.Head);
                var at = head.position;
                var turn = head.rotation;
                for (var i = 0; i < 5; i++) rig.motion.Refresh();
                Assert.That(Vector3.Distance(head.position, at), Is.LessThan(1e-4f));
                Assert.That(Quaternion.Angle(head.rotation, turn), Is.LessThan(0.1f));
                var again = Track(rig, 1f);
                for (var i = 0; i < Long; i++)
                    Assert.That(Vector3.Distance(again[i, 0], first[i, 0]), Is.LessThan(1e-4f), i + " こま目");
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // エディタの絵と組み立ての実測に使う置き方では揺らさない
        [Test]
        public void ASampledPoseDoesNotSway()
        {
            var go = new GameObject(Who);
            var rig = Stander(go);
            try
            {
                var head = rig.animator.GetBoneTransform(HumanBodyBones.Head);
                Track(rig, 0f);
                rig.motion.Sample(rig.motion.Idle, 0f);
                var at = head.position;
                var turn = head.rotation;
                Track(rig, 1f);
                rig.motion.Sample(rig.motion.Idle, 0f);
                Assert.That(Vector3.Distance(head.position, at), Is.LessThan(1e-5f));
                Assert.That(Quaternion.Angle(head.rotation, turn), Is.LessThan(0.05f));
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }
    }
}
