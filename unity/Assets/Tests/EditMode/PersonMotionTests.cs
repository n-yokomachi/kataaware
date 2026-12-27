using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>記憶の中の人の動き（<see cref="PersonMotion"/>）の決まり</summary>
    public sealed class PersonMotionTests
    {
        [Test]
        public void StillBelowTheFloorSpeed()
        {
            Assert.That(PersonMotion.Choose(0f, 1.2f, PersonMotion.Gait.Walk, true), Is.EqualTo(PersonMotion.Gait.Stand));
            Assert.That(PersonMotion.Choose(PersonMotion.StandBelow * 0.5f, 1.2f, PersonMotion.Gait.Run, true),
                Is.EqualTo(PersonMotion.Gait.Stand));
        }

        [Test]
        public void WalksAtItsOwnPace()
        {
            Assert.That(PersonMotion.Choose(1.2f, 1.2f, PersonMotion.Gait.Stand, true), Is.EqualTo(PersonMotion.Gait.Walk));
            Assert.That(PersonMotion.Choose(0.2f, 1.2f, PersonMotion.Gait.Stand, true), Is.EqualTo(PersonMotion.Gait.Walk));
        }

        [Test]
        public void RunsWhenFarFasterThanItsWalk()
        {
            Assert.That(PersonMotion.Choose(1.2f * PersonMotion.RunEnter + 0.01f, 1.2f, PersonMotion.Gait.Walk, true),
                Is.EqualTo(PersonMotion.Gait.Run));
            Assert.That(PersonMotion.Choose(5f, 1.2f, PersonMotion.Gait.Walk, false), Is.EqualTo(PersonMotion.Gait.Walk),
                "走りの動きが無ければ歩く");
        }

        // 境目で歩きと走りが行き来しないよう、戻る速さは移る速さより低い
        [Test]
        public void RunningKeepsRunningBetweenTheTwoLines()
        {
            var between = 1.2f * (PersonMotion.RunEnter + PersonMotion.RunLeave) * 0.5f;
            Assert.That(PersonMotion.Choose(between, 1.2f, PersonMotion.Gait.Run, true), Is.EqualTo(PersonMotion.Gait.Run));
            Assert.That(PersonMotion.Choose(between, 1.2f, PersonMotion.Gait.Walk, true), Is.EqualTo(PersonMotion.Gait.Walk));
        }

        [Test]
        public void SlowWalkersShortenTheirStride()
        {
            Assert.That(PersonMotion.ReachOf(1.2f, 1.2f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(PersonMotion.ReachOf(3f, 1.2f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(PersonMotion.ReachOf(0.3f, 1.2f), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(PersonMotion.ReachOf(0.01f, 1.2f), Is.EqualTo(PersonMotion.Reaches[0]));
        }

        [Test]
        public void StrideIsReadBetweenTheMeasuredSteps()
        {
            var table = new[] { 0.3f, 0.5f, 0.7f, 0.9f, 1.1f };
            Assert.That(PersonMotion.StrideAt(table, 0.1f), Is.EqualTo(0.3f));
            Assert.That(PersonMotion.StrideAt(table, 1f), Is.EqualTo(1.1f));
            Assert.That(PersonMotion.StrideAt(table, 0.575f), Is.EqualTo(0.6f).Within(1e-4f));
        }

        [Test]
        public void TicksComeTwelveASecond()
        {
            Assert.That(PersonMotion.Fps, Is.InRange(10f, 12f));
            Assert.That(PersonMotion.TicksIn(PersonMotion.Tick * 0.9f), Is.EqualTo(0));
            Assert.That(PersonMotion.TicksIn(PersonMotion.Tick), Is.EqualTo(1));
            Assert.That(PersonMotion.TicksIn(PersonMotion.Tick * 2.5f), Is.EqualTo(2));
        }

        // ---- 目線 ------------------------------------------------------------------------

        // 主が上限の内にいれば、首と頭はそのまま主の目へ向く
        [Test]
        public void TheHeadTurnsToThePlayerWithinReach()
        {
            var rest = new Vector2(0f, 20f);
            Assert.That(PersonMotion.GazeAt(new Vector2(10f, 30f), rest), Is.EqualTo(new Vector2(10f, 30f)));
            Assert.That(PersonMotion.GazeAt(new Vector2(-20f, -10f), rest), Is.EqualTo(new Vector2(-20f, -10f)));
        }

        // 上限の外は上限で止める。首が折れて見えない
        [Test]
        public void TheHeadStopsAtItsLimits()
        {
            var rest = Vector2.zero;
            Assert.That(PersonMotion.GazeAt(new Vector2(80f, 0f), rest).x, Is.EqualTo(PersonMotion.GazeSide));
            Assert.That(PersonMotion.GazeAt(new Vector2(-80f, 0f), rest).x, Is.EqualTo(-PersonMotion.GazeSide));
            Assert.That(PersonMotion.GazeAt(new Vector2(0f, 70f), rest).y, Is.EqualTo(PersonMotion.GazeDown));
            Assert.That(PersonMotion.GazeAt(new Vector2(0f, -30f), rest).y, Is.EqualTo(-PersonMotion.GazeUp));
        }

        // 主が後ろ寄りや真上に近ければ見るのをやめ、姿勢の顔の向き（机のノートなど）に戻す
        [Test]
        public void TheHeadLetsGoWhenThePlayerIsBehindOrRightAbove()
        {
            var rest = new Vector2(0f, 30f);
            Assert.That(PersonMotion.GazeAt(new Vector2(150f, 0f), rest), Is.EqualTo(rest));
            Assert.That(PersonMotion.GazeAt(new Vector2(0f, -PersonMotion.GazeUpRelease - 1f), rest), Is.EqualTo(rest));
        }

        // 子どもは、そばの大人の顔を見上げられるだけ上限を広げて渡せる
        [Test]
        public void AChildMayLookFurtherUp()
        {
            var rest = Vector2.zero;
            Assert.That(PersonMotion.GazeAt(new Vector2(0f, -38f), rest), Is.EqualTo(rest));
            Assert.That(PersonMotion.GazeAt(new Vector2(0f, -38f), rest, 40f, 60f).y, Is.EqualTo(-38f));
            Assert.That(PersonMotion.GazeAt(new Vector2(0f, -50f), rest, 40f, 60f).y, Is.EqualTo(-40f));
        }

        // ---- 瞬き ------------------------------------------------------------------------

        // 閉じる → 半分 → 開く。三こま目からは開いたまま
        [Test]
        public void ABlinkClosesThenHalfOpensThenOpens()
        {
            Assert.That(PersonMotion.BlinkWeight(0), Is.EqualTo(1f));
            Assert.That(PersonMotion.BlinkWeight(1), Is.EqualTo(0.45f));
            for (var i = 2; i < 10; i++) Assert.That(PersonMotion.BlinkWeight(i), Is.EqualTo(0f));
            Assert.That(PersonMotion.BlinkWeight(-1), Is.EqualTo(0f));
        }

        [Test]
        public void BlinksComeWithinTheGapAndSometimesTwice()
        {
            var state = PersonMotion.BlinkSeed("Mei", 0.3f);
            var twices = 0;
            for (var i = 0; i < 1000; i++)
            {
                bool twice;
                Assert.That(PersonMotion.BlinkGap(ref state, out twice),
                    Is.InRange(PersonMotion.BlinkGapLeast, PersonMotion.BlinkGapMost));
                if (twice) twices++;
            }
            Assert.That(twices, Is.InRange(100, 200), "続けて瞬く割合がおよそ 15% から外れた");
        }

        // 同じ人はいつも同じ列。名前かこまの頭のずらしが違えば、列も違う
        [Test]
        public void EachPersonBlinksToTheirOwnRow()
        {
            var first = Gaps("Walker 1", 0.25f);
            Assert.That(Gaps("Walker 1", 0.25f), Is.EqualTo(first));
            Assert.That(Gaps("Walker 2", 0.25f), Is.Not.EqualTo(first));
            Assert.That(Gaps("Walker 1", 0.5f), Is.Not.EqualTo(first));
        }

        static float[] Gaps(string name, float lag)
        {
            var state = PersonMotion.BlinkSeed(name, lag);
            var row = new float[8];
            bool twice;
            for (var i = 0; i < row.Length; i++) row[i] = PersonMotion.BlinkGap(ref state, out twice);
            return row;
        }

        // ---- 動かしてみる ----------------------------------------------------------------

        static AnimationClip Clip(float length)
        {
            var clip = new AnimationClip();
            clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, length, 0f));
            return clip;
        }

        static PersonMotion Walker(out GameObject go)
        {
            go = new GameObject("walker");
            go.hideFlags = HideFlags.HideAndDontSave;
            var motion = go.AddComponent<PersonMotion>();
            var so = new SerializedObject(motion);
            so.FindProperty("idle").objectReferenceValue = Clip(2f);
            so.FindProperty("walk").objectReferenceValue = Clip(1.5f);
            var row = so.FindProperty("strides");
            row.arraySize = PersonMotion.Reaches.Length;
            for (var i = 0; i < row.arraySize; i++) row.GetArrayElementAtIndex(i).floatValue = 1.5f * PersonMotion.Reaches[i];
            so.FindProperty("lag").floatValue = 0.25f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return motion;
        }

        // 一こまに入るフレームの数は fps と揺れで変わる。一定の速さで動く人の測った速さは、それで揺れない
        [Test]
        public void TheMeasuredSpeedDoesNotDependOnTheFrameRate([Values(30, 60, 0)] int fps)
        {
            GameObject go;
            var motion = Walker(out go);
            try
            {
                motion.Restart();
                motion.Late();
                var random = new System.Random(1);
                const float speed = 1.5f;
                for (var i = 0; i < 300; i++)
                {
                    var dt = fps > 0 ? 1f / fps : 0.02f + 0.03f * (float)random.NextDouble();
                    var ticks = motion.Ticks;
                    go.transform.position += Vector3.forward * (speed * dt);
                    motion.Step(dt);
                    motion.Late();
                    if (motion.Ticks != ticks) Assert.That(motion.Speed, Is.EqualTo(speed).Within(speed * 0.05f), i + " フレーム目");
                }
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        // 境目の速さを行き来しても、歩きと走りは続けて入れ替わらない
        [Test]
        public void RunningIsKeptForAFewTicksOnceItStarts()
        {
            GameObject go;
            var motion = Walker(out go);
            try
            {
                var so = new SerializedObject(motion);
                so.FindProperty("run").objectReferenceValue = Clip(0.8f);
                so.FindProperty("runStride").floatValue = 2.4f;
                so.ApplyModifiedPropertiesWithoutUndo();
                motion.Restart();
                motion.Late();
                var was = motion.Current;
                int kept = 0, flips = 0;
                for (var i = 0; i < 40; i++)
                {
                    var speed = motion.Natural * (i % 2 == 0 ? PersonMotion.RunEnter + 0.2f : PersonMotion.RunLeave - 0.2f);
                    go.transform.position += Vector3.forward * (speed * PersonMotion.Tick);
                    motion.Step(PersonMotion.Tick);
                    motion.Late();
                    kept++;
                    if (PersonMotion.Flips(was, motion.Current))
                    {
                        if (flips++ > 0) Assert.That(kept, Is.GreaterThanOrEqualTo(PersonMotion.GaitHold));
                        kept = 0;
                    }
                    was = motion.Current;
                }
                Assert.That(flips, Is.GreaterThan(1), "境目を跨いでいない");
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        // 走りへも歩きへも一こまでは替わらず、三こま以上かけて混ざる
        [Test]
        public void RunningComesAndGoesOverSeveralTicks()
        {
            GameObject go;
            var motion = Walker(out go);
            var so = new SerializedObject(motion);
            so.FindProperty("run").objectReferenceValue = Clip(0.8f);
            so.FindProperty("runStride").floatValue = 2.4f;
            so.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                motion.Restart();
                motion.Late();
                System.Func<float, float> tick = speed =>
                {
                    var was = motion.Phase;
                    go.transform.position += Vector3.forward * (speed * PersonMotion.Tick);
                    motion.Step(PersonMotion.Tick);
                    motion.Late();
                    // 足の運びは、混ぜる間も歩きと走りの歩幅の間で進む
                    Assert.That(Mathf.Repeat(motion.Phase - was, 1f),
                        Is.InRange(speed * PersonMotion.Tick / 2.4f - 1e-3f, speed * PersonMotion.Tick / 1.5f + 1e-3f));
                    return motion.Running;
                };
                Assert.That(PersonMotion.RunBlendTicks, Is.GreaterThanOrEqualTo(3));
                for (var i = 0; i < 3; i++) Assert.That(tick(1f), Is.EqualTo(0f));
                for (var i = 1; i <= PersonMotion.RunBlendTicks + 2; i++)
                    Assert.That(tick(3f), Is.EqualTo(Mathf.Min(1f, i / (float)PersonMotion.RunBlendTicks)).Within(1e-4f), "走り出して" + i + "こま");
                Assert.That(motion.Current, Is.EqualTo(PersonMotion.Gait.Run));
                for (var i = 1; i <= PersonMotion.RunBlendTicks + 2; i++)
                    Assert.That(tick(1f), Is.EqualTo(Mathf.Max(0f, 1f - i / (float)PersonMotion.RunBlendTicks)).Within(1e-4f), "歩きに戻って" + i + "こま");
                Assert.That(motion.Current, Is.EqualTo(PersonMotion.Gait.Walk));
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        // 足の運びは時計でなく進んだ距離で進む。一周期の進みぶん歩けば周期がちょうど一回りする
        [Test]
        public void TheCycleFollowsTheDistanceWalked()
        {
            GameObject go;
            var motion = Walker(out go);
            try
            {
                motion.Restart();
                motion.Late();
                // 自然な速さ（1 m/s）で 0.75 m。歩幅は詰めないので、一周期 1.5 m の半分
                var step = 1f * PersonMotion.Tick;
                for (var i = 0; i < 9; i++)
                {
                    go.transform.position += Vector3.forward * step;
                    motion.Step(PersonMotion.Tick);
                    motion.Late();
                }
                Assert.That(motion.Current, Is.EqualTo(PersonMotion.Gait.Walk));
                Assert.That(motion.Reach, Is.EqualTo(1f).Within(1e-3f));
                Assert.That(motion.Phase, Is.EqualTo(9f * step / 1.5f).Within(1e-3f));
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        // 立ち方は歩き出すと解け、止まると戻る
        [Test]
        public void TheStanceLetsGoWhileWalkingAndComesBack()
        {
            GameObject go;
            var motion = Walker(out go);
            try
            {
                var so = new SerializedObject(motion);
                so.FindProperty("stance").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                motion.Restart();
                motion.Late();
                Assert.That(motion.Released, Is.EqualTo(0f));
                for (var i = 0; i < 12; i++)
                {
                    go.transform.position += Vector3.forward * PersonMotion.Tick;
                    motion.Step(PersonMotion.Tick);
                    motion.Late();
                }
                Assert.That(motion.Released, Is.EqualTo(1f));
                for (var i = 0; i < 12; i++)
                {
                    motion.Step(PersonMotion.Tick);
                    motion.Late();
                }
                Assert.That(motion.Current, Is.EqualTo(PersonMotion.Gait.Stand));
                Assert.That(motion.Released, Is.EqualTo(0f));
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        // 物を提げた腕は、歩くあいだ立った形へ寄る。止まっている時と、物が手に無い時は動きのまま
        [Test]
        public void TheArmHoldingAThingStaysDownWhileWalking([Values(false, true)] bool shown)
        {
            GameObject go;
            var motion = Walker(out go);
            var body = new GameObject("body").transform;
            body.SetParent(go.transform, false);
            var arm = new Transform[3];
            for (var i = 0; i < 3; i++)
            {
                arm[i] = new GameObject("arm" + i).transform;
                arm[i].SetParent(i == 0 ? body : arm[i - 1], false);
            }
            var bag = new GameObject("bag").AddComponent<MeshRenderer>();
            bag.transform.SetParent(go.transform, false);
            bag.enabled = shown;
            var so = new SerializedObject(motion);
            so.FindProperty("body").objectReferenceValue = body;
            so.ApplyModifiedPropertiesWithoutUndo();
            motion.Hang(bag, arm[0], arm[1], arm[2]);
            // 動きが腕を前へ 60 度振った形
            var swung = Quaternion.Euler(-60f, 0f, 0f);
            System.Action<float> tick = far =>
            {
                go.transform.position += Vector3.forward * far;
                arm[0].localRotation = swung;
                arm[1].localRotation = arm[2].localRotation = Quaternion.identity;
                motion.Step(PersonMotion.Tick);
                motion.Late();
                // Animator の無い人は動きを置かないので、上書きだけを呼ぶ
                motion.Settle();
            };
            try
            {
                motion.Restart();
                motion.Late();
                tick(0f);
                Assert.That(motion.Current, Is.EqualTo(PersonMotion.Gait.Stand));
                Assert.That(Quaternion.Angle(arm[0].localRotation, swung), Is.EqualTo(0f).Within(0.05f), "立っている腕を動かした");
                for (var i = 0; i < 3; i++) tick(PersonMotion.Tick);
                Assert.That(motion.Current, Is.EqualTo(PersonMotion.Gait.Walk));
                var kept = shown ? 60f * (1f - PersonMotion.LadenKeep) : 60f;
                Assert.That(Quaternion.Angle(arm[0].localRotation, Quaternion.identity), Is.EqualTo(kept).Within(0.05f));
                Assert.That(Quaternion.Angle(arm[2].rotation, Quaternion.identity), Is.EqualTo(kept).Within(0.05f), "手の向きが腕と揃わない");

                // 物が消えても一こまでは戻らない。消えた後は動きのまま
                bag.enabled = false;
                tick(PersonMotion.Tick);
                if (shown) Assert.Less(Quaternion.Angle(arm[0].localRotation, Quaternion.identity), 45f, "物が消えたこまで腕が跳ねた");
                for (var i = 0; i < 6; i++) tick(PersonMotion.Tick);
                Assert.That(Quaternion.Angle(arm[0].localRotation, swung), Is.EqualTo(0f).Within(0.05f));
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        // こまのあいだは模型が止まっている。根が進んでも模型はこまの頭の置き場に留まる
        [Test]
        public void TheBodyWaitsForTheNextTick()
        {
            GameObject go;
            var motion = Walker(out go);
            var body = new GameObject("body").transform;
            body.SetParent(go.transform, false);
            var so = new SerializedObject(motion);
            so.FindProperty("body").objectReferenceValue = body;
            so.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                motion.Restart();
                motion.Late();
                var held = body.position;
                go.transform.position += Vector3.forward * 0.02f;
                motion.Step(PersonMotion.Tick * 0.3f);
                motion.Late();
                Assert.That(body.position, Is.EqualTo(held), "こまの途中で模型が動いた");
                go.transform.position += Vector3.forward * 0.02f;
                motion.Step(PersonMotion.Tick);
                motion.Late();
                Assert.That(body.position.z, Is.EqualTo(go.transform.position.z).Within(1e-4f), "こまの頭で追いついていない");
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        // 同じ記憶へ入り直すと、動きも頭から。周期も立ちの時計も、組み立てで決めたずらしの所へ戻る
        [Test]
        public void EnteringAgainStartsFromTheTop()
        {
            GameObject go;
            var motion = Walker(out go);
            try
            {
                motion.Restart();
                motion.Late();
                var first = motion.IdleTime;
                for (var i = 0; i < 20; i++)
                {
                    go.transform.position += Vector3.forward * 0.1f;
                    motion.Step(PersonMotion.Tick);
                    motion.Late();
                }
                Assert.That(motion.Phase, Is.Not.EqualTo(0f));
                motion.Close();
                motion.Restart();
                motion.Late();
                Assert.That(motion.Phase, Is.EqualTo(0f));
                Assert.That(motion.Current, Is.EqualTo(PersonMotion.Gait.Stand));
                Assert.That(motion.IdleTime, Is.EqualTo(first));
                Assert.That(first, Is.EqualTo(0.25f * 2f).Within(1e-5f));
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>瞼のボーンを持つ頭を付けた人。上瞼から下瞼まで 0.02 m</summary>
        static PersonMotion Blinker(out GameObject go, out Transform top, out Transform bottom)
        {
            var motion = Walker(out go);
            var head = new GameObject("Bip01 Head").transform;
            head.SetParent(go.transform, false);
            top = new GameObject("Bip01 LEyeBlinkTop").transform;
            top.SetParent(head, false);
            top.localPosition = new Vector3(0.03f, 0.1f, 0.1f);
            bottom = new GameObject("Bip01 LEyeBlinkBottom").transform;
            bottom.SetParent(head, false);
            bottom.localPosition = new Vector3(0.03f, 0.08f, 0.1f);
            var so = new SerializedObject(motion);
            so.FindProperty("head").objectReferenceValue = head;
            so.ApplyModifiedPropertiesWithoutUndo();
            return motion;
        }

        /// <summary>一こま進めてボーンを置き直す。動きのグラフを持たない人なので、上書きは直に呼ぶ</summary>
        static void OneTick(PersonMotion motion)
        {
            motion.Step(PersonMotion.Tick);
            motion.Late();
            motion.Settle();
        }

        // 演出が頼むと次のこまで閉じ、二こまで開く。何度置き直しても同じ所
        [Test]
        public void TheLidsMeetAndOpenAgain()
        {
            GameObject go;
            Transform top, bottom;
            var motion = Blinker(out go, out top, out bottom);
            try
            {
                motion.Restart();
                motion.Late();
                motion.Blink();
                motion.Settle();
                Assert.That(top.localPosition.y, Is.EqualTo(0.1f).Within(1e-5f), "こまの頭を待たずに閉じた");
                OneTick(motion);
                motion.Settle();
                Assert.That(motion.Blinking, Is.EqualTo(1f));
                Assert.That(top.localPosition.y, Is.EqualTo(0.1f - 0.02f * PersonMotion.LidTopShare).Within(1e-5f));
                Assert.That(bottom.localPosition.y, Is.EqualTo(0.08f + 0.02f * PersonMotion.LidBottomShare).Within(1e-5f));
                OneTick(motion);
                Assert.That(motion.Blinking, Is.EqualTo(0.45f));
                OneTick(motion);
                Assert.That(motion.Blinking, Is.EqualTo(0f));
                Assert.That(top.localPosition.y, Is.EqualTo(0.1f).Within(1e-5f));
                Assert.That(bottom.localPosition.y, Is.EqualTo(0.08f).Within(1e-5f));
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        // 瞼の下がり方が頭のマテリアルへ渡り、開いた目では何も残らない。瞼の無い側は 0 のまま
        [Test]
        public void TheHeadIsToldHowFarTheLidsAreDown()
        {
            GameObject go;
            Transform top, bottom;
            var motion = Blinker(out go, out top, out bottom);
            var skin = new GameObject("Head").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(go.transform, false);
            var body = new Material(Shader.Find("HalfAware/Person"));
            var head = new Material(Shader.Find("HalfAware/Person"));
            head.SetColor("_LidColor", Color.white);
            skin.sharedMaterials = new[] { body, head };
            var block = new MaterialPropertyBlock();
            System.Func<int, Vector4> told = i => { skin.GetPropertyBlock(block, i); return block.GetVector("_LidShut"); };
            try
            {
                motion.Restart();
                motion.Late();
                Assert.IsFalse(skin.HasPropertyBlock());
                motion.Blink();
                OneTick(motion);
                Assert.That(told(1).x, Is.EqualTo(1f).Within(1e-4f));
                Assert.That(told(1).y, Is.EqualTo(0f));
                Assert.AreEqual(Vector4.zero, told(0), "瞼の色の無いマテリアルへ渡した");
                OneTick(motion);
                Assert.That(told(1).x, Is.EqualTo(0.45f).Within(1e-4f));
                OneTick(motion);
                Assert.IsFalse(skin.HasPropertyBlock(), "開いた目にブロックが残った");
                // ほかの演出が書いた色は消さない
                block.Clear();
                block.SetColor("_BaseColor", Color.red);
                skin.SetPropertyBlock(block, 1);
                motion.Blink();
                OneTick(motion);
                motion.Close();
                Assert.AreEqual(Vector4.zero, told(1));
                Assert.AreEqual(Color.red, block.GetColor("_BaseColor"));
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(body);
                Object.DestroyImmediate(head);
            }
        }

        // 表情が上瞼を下げていても、閉じ切る所は同じ。上瞼が下瞼を通り越さない
        [Test]
        public void ALoweredLidShutsAtTheSamePlace()
        {
            GameObject go;
            Transform top, bottom;
            var motion = Blinker(out go, out top, out bottom);
            var so = new SerializedObject(motion);
            so.FindProperty("faced").arraySize = 1;
            so.FindProperty("faced").GetArrayElementAtIndex(0).objectReferenceValue = top;
            so.FindProperty("faceRest").arraySize = 1;
            so.FindProperty("faceRest").GetArrayElementAtIndex(0).vector3Value = top.localPosition;
            so.FindProperty("faceShift").arraySize = 1;
            so.FindProperty("faceShift").GetArrayElementAtIndex(0).vector3Value = new Vector3(0f, -0.006f, 0f);
            so.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                motion.Restart();
                motion.Late();
                motion.Mood(0, 1f);
                OneTick(motion);
                Assert.That(top.localPosition.y, Is.EqualTo(0.094f).Within(1e-5f));
                motion.Blink();
                OneTick(motion);
                Assert.That(top.localPosition.y, Is.EqualTo(0.1f - 0.02f * PersonMotion.LidTopShare).Within(1e-5f));
                OneTick(motion);
                OneTick(motion);
                Assert.That(top.localPosition.y, Is.EqualTo(0.094f).Within(1e-5f));
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        // ゆっくりした瞬きは、頼んだこまの数だけ閉じたまま置く。次に自分から瞬く時は普段の速さへ戻る
        [Test]
        public void ASlowBlinkStaysShutForTheAskedTicks()
        {
            var seen = new float[6];
            for (var i = 0; i < seen.Length; i++) seen[i] = PersonMotion.BlinkWeight(i, 3);
            CollectionAssert.AreEqual(new[] { 0.45f, 1f, 1f, 1f, 0.45f, 0f }, seen);
            GameObject go;
            Transform top, bottom;
            var motion = Blinker(out go, out top, out bottom);
            try
            {
                motion.Restart();
                motion.Late();
                motion.Blink(3);
                for (var i = 0; i < seen.Length; i++)
                {
                    OneTick(motion);
                    Assert.That(motion.Blinking, Is.EqualTo(seen[i]).Within(1e-5f), "こま " + i);
                }
                motion.Blink();
                OneTick(motion);
                Assert.That(motion.Blinking, Is.EqualTo(1f));
                OneTick(motion);
                OneTick(motion);
                Assert.That(motion.Blinking, Is.EqualTo(0f));
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        // 瞬きの途中で伏せても、瞼は閉じたまま残らない
        [Test]
        public void ClosingMidBlinkLeavesTheEyesOpen()
        {
            GameObject go;
            Transform top, bottom;
            var motion = Blinker(out go, out top, out bottom);
            try
            {
                motion.Restart();
                motion.Late();
                motion.Blink();
                OneTick(motion);
                Assert.That(top.localPosition.y, Is.LessThan(0.09f));
                motion.Close();
                Assert.That(motion.Blinking, Is.EqualTo(0f));
                Assert.That(top.localPosition.y, Is.EqualTo(0.1f).Within(1e-5f));
                Assert.That(bottom.localPosition.y, Is.EqualTo(0.08f).Within(1e-5f));
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        // 演出が止めている間と、表情が動いている間は瞬かない。終われば瞬く
        [Test]
        public void BlinksWaitForTheStageAndTheMood()
        {
            GameObject go;
            Transform top, bottom;
            var motion = Blinker(out go, out top, out bottom);
            try
            {
                motion.Restart();
                motion.Late();
                motion.Blinks = false;
                Assert.That(Closings(motion, 240, false), Is.EqualTo(0), "止めているのに瞬いた");
                motion.Blinks = true;
                Assert.That(Closings(motion, 240, true), Is.EqualTo(0), "表情が動いている間に瞬いた");
                Assert.That(Closings(motion, 240, false), Is.InRange(3, 18), "二十秒の瞬きの数");
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>ticks こま進める間に瞼が閉じた回数。moody なら毎こま表情の効きを変える</summary>
        static int Closings(PersonMotion motion, int ticks, bool moody)
        {
            var n = 0;
            for (var i = 0; i < ticks; i++)
            {
                if (moody) motion.Mood(0, i % 2 == 0 ? 1f : 0f);
                OneTick(motion);
                if (motion.Blinking >= 1f) n++;
            }
            return n;
        }

        // ---- 顎 ----

        /// <summary>頭のメッシュを持つ人。mirrored は、片割れと同じく根の縮尺で左右を裏返す</summary>
        static GameObject Talker(bool mirrored, out Transform jaw)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/generated/dive/People/Emily.prefab"));
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (mirrored) go.transform.localScale = new Vector3(-1f, 1f, 1f);
            jaw = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == "Bip01 MJaw") jaw = t;
            Assert.IsNotNull(jaw);
            return go;
        }

        /// <summary>顎のボーンだけに付く頂点の高さの平均（顎先と下唇）</summary>
        static float Chin(GameObject go, Transform jaw)
        {
            var sum = 0f;
            var n = 0;
            var baked = new Mesh();
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var at = System.Array.IndexOf(smr.bones, jaw);
                if (at < 0) continue;
                smr.BakeMesh(baked, true);
                var v = baked.vertices;
                var w = smr.sharedMesh.boneWeights;
                for (var i = 0; i < v.Length; i++)
                {
                    if (w[i].boneIndex0 != at || w[i].weight0 < 0.9f) continue;
                    sum += smr.transform.TransformPoint(v[i]).y;
                    n++;
                }
            }
            Object.DestroyImmediate(baked);
            Assert.Greater(n, 0, "顎のボーンに付く頂点が無い");
            return sum / n;
        }

        // 正の開きで顎が下がる。裏返した体でも同じ。0 では元の形のまま
        [Test]
        public void TheJawOpensDownward([Values(false, true)] bool mirrored)
        {
            Transform jaw;
            var go = Talker(mirrored, out jaw);
            var motion = go.AddComponent<PersonMotion>();
            var so = new SerializedObject(motion);
            so.FindProperty("jaw").objectReferenceValue = jaw;
            so.FindProperty("jawRest").quaternionValue = jaw.localRotation;
            so.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                var rest = jaw.localRotation;
                var shut = Chin(go, jaw);
                motion.Restart();
                motion.Jaw(0f);
                OneTick(motion);
                Assert.That(Quaternion.Angle(jaw.localRotation, rest), Is.EqualTo(0f).Within(1e-3f));
                Assert.That(Chin(go, jaw), Is.EqualTo(shut).Within(1e-5f));
                motion.Jaw(7f);
                OneTick(motion);
                Assert.Less(Chin(go, jaw), shut - 0.003f);
            }
            finally
            {
                motion.Close();
                Object.DestroyImmediate(go);
            }
        }

        // 庭の女性も、口が動く間に顎が上がらない
        [Test]
        public void TheWomanInTheGardenOpensHerJawDownward([Values(false, true)] bool mirrored)
        {
            Transform jaw;
            var go = Talker(mirrored, out jaw);
            var host = new GameObject("garden");
            host.SetActive(false);
            var garden = host.AddComponent<GardenMemoryDirector>();
            var hid = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            System.Action<string, object> put = (name, value) => typeof(GardenMemoryDirector).GetField(name, hid).SetValue(garden, value);
            try
            {
                var shut = Chin(go, jaw);
                put("jaw", jaw);
                put("jawRest", jaw.localRotation);
                put("jawKept", true);
                put("beat", GardenMemoryDirector.Beat.Calling);
                put("voiceAt", 0f);
                var most = 0f;
                for (var i = 0; i < 12; i++)
                {
                    put("clock", (i + 0.5f) * PersonMotion.Tick);
                    garden.Mouth();
                    var down = shut - Chin(go, jaw);
                    Assert.Greater(down, -1e-5f, "顎が上がった");
                    most = Mathf.Max(most, down);
                }
                Assert.Greater(most, 0.003f);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(go);
            }
        }

        // 一度きりの動きは根を腰の下へ運び、見えている腰は一こまも跳ばない。流し直すと元の置き場へ戻る
        [Test]
        public void AnActCarriesTheRootUnderTheHips()
        {
            var go = new GameObject("actor");
            var rig = ActRig.On(go);
            var motion = rig.motion;
            try
            {
                go.transform.SetPositionAndRotation(new Vector3(3f, 0f, -2f), Quaternion.Euler(0f, 90f, 0f));
                motion.Restart();
                motion.Late();
                var gap = rig.Hips - go.transform.position;
                motion.Act(rig.forward);
                Assert.That(motion.Acting, Is.True);
                var most = rig.animator.humanScale * PersonMotion.Tick * 1.5f;
                var was = rig.Hips;
                for (var i = 0; i < 16; i++)
                {
                    motion.Step(PersonMotion.Tick);
                    motion.Late();
                    Assert.That(Vector3.Distance(rig.Hips, was), Is.LessThan(most), i + " こま目で腰が跳んだ");
                    was = rig.Hips;
                }
                Assert.That(motion.Acting, Is.False);
                var far = go.transform.position - new Vector3(3f, 0f, -2f);
                Assert.That(far.x, Is.EqualTo(rig.animator.humanScale).Within(0.05f));
                Assert.That(Mathf.Abs(far.z), Is.LessThan(0.05f));
                Assert.That(Mathf.DeltaAngle(go.transform.eulerAngles.y, 130f), Is.EqualTo(0f).Within(1f));
                var now = rig.Hips - go.transform.position;
                Assert.That(new Vector2(now.x, now.z).magnitude, Is.LessThan(new Vector2(gap.x, gap.z).magnitude + 0.03f));
                motion.Restart();
                Assert.That(Vector3.Distance(go.transform.position, new Vector3(3f, 0f, -2f)), Is.LessThan(1e-4f));
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 止まる動きは放すまで終わりの姿勢に居る。着く所を渡せば、終わりがそこへ来る
        [Test]
        public void AHeldActWaitsAndLandsWhereItIsTold()
        {
            var go = new GameObject("actor");
            var rig = ActRig.On(go);
            var motion = rig.motion;
            try
            {
                motion.Restart();
                motion.Late();
                var goal = new Vector3(0.1f, 0f, rig.animator.humanScale * 1.1f);
                motion.Act(rig.forward, 2, 3, true, 1f, goal, 30f);
                for (var i = 0; i < 30; i++) motion.Step(PersonMotion.Tick);
                Assert.That(motion.Acting, Is.True);
                Assert.That(Vector3.Distance(go.transform.position, goal), Is.LessThan(1e-3f));
                Assert.That(Mathf.DeltaAngle(go.transform.eulerAngles.y, 30f), Is.EqualTo(0f).Within(0.1f));
                motion.Release();
                Assert.That(motion.Acting, Is.False);
                for (var i = 0; i < 6; i++) motion.Step(PersonMotion.Tick);
                Assert.That(Vector3.Distance(go.transform.position, goal), Is.LessThan(1e-3f));
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }
    }
}
