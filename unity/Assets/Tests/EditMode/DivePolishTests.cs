using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>
    /// 場面 4 の作り込み（設計書 2026-12-14 の 3.2 節）の決まり。人の体が奥の人を遮るか（6）、
    /// 座って始まる記憶で目の高さが上がる速さ（7）、仕草の効き（5）、板を画面の内へ詰めるずらし（12）
    /// </summary>
    public class DivePolishTests
    {
        // 目と奥の人の顔を結ぶ線の途中に手前の人の体（腰から顔の筒）があれば遮る
        [Test]
        public void ABodyInBetweenHidesTheOneBehind()
        {
            var eye = new Vector3(0f, 1.15f, 0f);
            var far = new Vector3(0f, 1.5f, 8f);
            Assert.That(DiveDirector.Crosses(eye, far, new Vector3(0f, 0.9f, 3f), new Vector3(0f, 1.6f, 3f), DiveDirector.BodyRadius), Is.True);
        }

        // 横へ肩幅ほど外れていれば遮らない
        [Test]
        public void ABodyAsideDoesNotHide()
        {
            var eye = new Vector3(0f, 1.15f, 0f);
            var far = new Vector3(0f, 1.5f, 8f);
            Assert.That(DiveDirector.Crosses(eye, far, new Vector3(0.5f, 0.9f, 3f), new Vector3(0.5f, 1.6f, 3f), DiveDirector.BodyRadius), Is.False);
        }

        // 奥の人のすぐ脇（線の終わり）に立つ人と、目より後ろの人は数えない
        [Test]
        public void SomeoneBesideTheTargetOrBehindTheEyeDoesNotHide()
        {
            var eye = new Vector3(0f, 1.5f, 0f);
            var far = new Vector3(0f, 1.5f, 4f);
            Assert.That(DiveDirector.Crosses(eye, far, new Vector3(0.05f, 0.9f, 3.95f), new Vector3(0.05f, 1.6f, 3.95f), DiveDirector.BodyRadius), Is.False);
            Assert.That(DiveDirector.Crosses(eye, far, new Vector3(0f, 0.9f, -1f), new Vector3(0f, 1.6f, -1f), DiveDirector.BodyRadius), Is.False);
        }

        // 歩き出す前は座った高さ、0.8 秒で立った高さ。途中は二つのあいだ
        [Test]
        public void TheEyeRisesToStandingInPointEightSeconds()
        {
            Assert.That(DiveDirector.RiseHeight(1.2f, 1.75f, 0f), Is.EqualTo(1.2f).Within(1e-4f));
            Assert.That(DiveDirector.RiseHeight(1.2f, 1.75f, DiveDirector.RiseSeconds), Is.EqualTo(1.75f).Within(1e-4f));
            var mid = DiveDirector.RiseHeight(1.2f, 1.75f, DiveDirector.RiseSeconds * 0.5f);
            Assert.That(mid, Is.GreaterThan(1.2f).And.LessThan(1.75f));
            Assert.That(DiveDirector.RiseSeconds, Is.EqualTo(0.8f).Within(1e-4f));
        }

        // 記憶に入ると、目は主人公の高さから主の高さへ動く。座って始まる記憶には座った高さから入る
        [Test]
        public void TheEyeMovesFromHerOwnHeightToTheHosts()
        {
            var child = new DiveEntry { eyeHeight = 1.0f };
            Assert.That(DiveDirector.WearHeight(child, 0f), Is.EqualTo(PlayerController.StandingEyeHeight).Within(1e-4f));
            Assert.That(DiveDirector.WearHeight(child, DiveDirector.WearSeconds), Is.EqualTo(1.0f).Within(1e-4f));
            var mid = DiveDirector.WearHeight(child, DiveDirector.WearSeconds * 0.5f);
            Assert.That(mid, Is.GreaterThan(1.0f).And.LessThan(PlayerController.StandingEyeHeight));
            var seated = new DiveEntry { eyeHeight = 1.2f, standHeight = 1.75f };
            Assert.That(DiveDirector.WearHeight(seated, 0f), Is.EqualTo(DiveDirector.OwnSeatedHeight).Within(1e-4f));
            Assert.That(DiveDirector.WearHeight(seated, 9f), Is.EqualTo(1.2f).Within(1e-4f));
        }

        // 仕草は、行の数で見ると、合図の行から終わりの行の前まで続く。終わりの行を持たなければ、合図の後はずっと続く。
        // 続いている間だけ、寄って来る人を流れる行が待ち（Gesture.Coming）、手をつなぎきるまで次の会話が待つ（HandInHand.Pending）
        [TestCase(8, 9, 0, false)]
        [TestCase(9, 9, 0, true)]
        [TestCase(30, 9, 0, true)]
        [TestCase(5, 6, 7, false)]
        [TestCase(6, 6, 7, true)]
        [TestCase(7, 6, 7, false)]
        public void AGestureLastsFromItsCueUntilItsLastLine(int spoken, int cue, int until, bool lasting)
        {
            Assert.AreEqual(lasting, Gesture.Lasting(spoken, cue, until));
        }

        // 主のそばへ寄る仕草は、合図の行から手を出しきるまでが寄って来る途中。寄らない仕草と、終わりの行が出た仕草は途中に数えない
        [Test]
        public void SomeoneComingOverIsOnTheWayUntilTheHandIsOut()
        {
            var comer = new GameObject("comer");
            var stayer = new GameObject("stayer");
            var late = new GameObject("late");
            try
            {
                System.Func<GameObject, float, Gesture> make = (go, near) =>
                {
                    var g = go.AddComponent<Gesture>();
                    var so = new SerializedObject(g);
                    so.FindProperty("cue").intValue = 8;
                    so.FindProperty("until").intValue = 10;
                    so.FindProperty("at").floatValue = 0f;
                    so.FindProperty("rise").floatValue = 0.4f;
                    so.FindProperty("near").floatValue = near;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    return g;
                };
                var coming = make(comer, 1f);
                var staying = make(stayer, 0f);
                Assert.IsFalse(coming.Coming(7), "合図の行が出る前から途中に数えている");
                Assert.IsTrue(coming.Coming(8), "合図の行が出たのに途中に数えていない");
                Assert.IsFalse(staying.Coming(8), "寄らない仕草を途中に数えている");
                // 主の目を渡していない仕草は寄る先が無く、その場で手を出す
                coming.Show(8, 5f, true);
                coming.Show(8, 5.2f, true);
                Assert.IsTrue(coming.Coming(8), "手を出しきる前に済んだ事にしている");
                coming.Show(9, 5.5f, true);
                Assert.IsFalse(coming.Coming(9), "手を出しきった後も途中に数えている");
                Assert.IsFalse(make(late, 1f).Coming(10), "終わりの行が出た後も途中に数えている");
            }
            finally
            {
                Object.DestroyImmediate(comer);
                Object.DestroyImmediate(stayer);
                Object.DestroyImmediate(late);
            }
        }

        // 仕草は合図から at 秒で動き出し、rise 秒で掛かりきり、hold の後に戻る。hold が 0 なら戻らない
        // 受け取る物は、合図の行が出ても、手を出しきるまで手に現れない
        [Test]
        public void AThingArrivesOnlyAfterTheHandIsOut()
        {
            var go = new GameObject("taker");
            try
            {
                var gesture = go.AddComponent<Gesture>();
                var so = new SerializedObject(gesture);
                so.FindProperty("cue").intValue = 7;
                so.FindProperty("at").floatValue = 0f;
                so.FindProperty("rise").floatValue = 0.4f;
                so.FindProperty("hold").floatValue = 0.6f;
                so.ApplyModifiedPropertiesWithoutUndo();
                var bag = new GameObject("bag").AddComponent<MeshRenderer>();
                bag.transform.SetParent(go.transform, false);
                var handed = bag.gameObject.AddComponent<Handed>();
                so = new SerializedObject(handed);
                so.FindProperty("cue").intValue = 7;
                so.FindProperty("arrives").boolValue = true;
                so.FindProperty("reach").objectReferenceValue = gesture;
                so.ApplyModifiedPropertiesWithoutUndo();
                System.Func<int, float, bool> seen = (spoken, clock) =>
                {
                    gesture.Show(spoken, clock, true);
                    handed.Show(spoken);
                    return bag.enabled;
                };
                Assert.IsFalse(seen(6, 10f));
                Assert.IsFalse(handed.Reaching(6), "合図の行が出る前から待たせている");
                Assert.IsFalse(seen(7, 11f), "合図の行と同時に現れた");
                Assert.IsFalse(seen(7, 11.3f), "手を出しきる前に現れた");
                // 手を出しきるまでの間は、秒で流れる行を待たせる（DiveDirector.Handing）
                Assert.IsTrue(handed.Reaching(7), "手を出しきる前なのに待たせていない");
                Assert.IsTrue(seen(7, 11.5f));
                Assert.IsFalse(handed.Reaching(7), "手に現れた後も待たせている");
                Assert.IsTrue(seen(8, 20f), "手を戻した後に消えた");
                Assert.IsFalse(handed.Reaching(8));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AGestureRisesHoldsAndFalls()
        {
            Assert.That(Gesture.Weight(0.2f, 0.5f, 0.4f, 1f), Is.EqualTo(0f));
            Assert.That(Gesture.Weight(0.9f, 0.5f, 0.4f, 1f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Gesture.Weight(1.5f, 0.5f, 0.4f, 1f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Gesture.Weight(2.5f, 0.5f, 0.4f, 1f), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(Gesture.Weight(9f, 0.5f, 0.4f, 0f), Is.EqualTo(1f).Within(1e-4f));
        }

        // 戸を叩く手は、打つ前に引いて打つ時刻に戻る。上げたまま止まっていると叩いて見えない
        [Test]
        public void AKnockingHandDrawsBackBeforeEachRap()
        {
            Assert.That(Gesture.Rap(1f, 1f, 0.37f, 2), Is.EqualTo(0f), "打つ時刻には戻っている");
            Assert.That(Gesture.Rap(0.7f, 1f, 0.37f, 2), Is.EqualTo(0f), "引くのは打つ前だけ");
            Assert.That(Gesture.Rap(1f - Gesture.RapBack * 0.4f, 1f, 0.37f, 2), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Gesture.Rap(1.27f, 1f, 0.37f, 2), Is.GreaterThan(0.4f), "二度目の前にも引く");
            Assert.That(Gesture.Rap(1.27f, 1f, 0.37f, 1), Is.EqualTo(0f), "一度だけなら二度目は引かない");
            // 人のこまの間ごとに見ても、引いたこまが必ず一つ入る
            for (var phase = 0f; phase < PersonMotion.Tick; phase += 0.01f)
            {
                var most = 0f;
                for (var t = phase; t < 2f; t += PersonMotion.Tick) most = Mathf.Max(most, Gesture.Rap(t, 1f, 0.37f, 1));
                Assert.That(most, Is.GreaterThan(0.45f), "こまの頭のずれ " + phase);
            }
        }

        // 画面の右へはみ出した板は、はみ出した分だけ左へ寄せる。収まっていれば動かさない
        [Test]
        public void ABoardPastTheEdgeComesBackInside()
        {
            var m = HoloPanel.EdgeMargin;
            var shift = HoloPanel.Inside(Rect.MinMaxRect(0.8f, 0.4f, 1.1f, 0.6f), m);
            Assert.That(shift.x, Is.EqualTo(1f - m - 1.1f).Within(1e-4f));
            Assert.That(shift.y, Is.EqualTo(0f));
            Assert.That(HoloPanel.Inside(Rect.MinMaxRect(0.3f, 0.3f, 0.6f, 0.5f), m), Is.EqualTo(Vector2.zero));
            var low = HoloPanel.Inside(Rect.MinMaxRect(0.3f, -0.05f, 0.6f, 0.2f), m);
            Assert.That(low.y, Is.EqualTo(m + 0.05f).Within(1e-4f));
        }

        // 右に余裕が無ければ相手の左へ。相手の体に掛からない
        [Test]
        public void ABoardGoesLeftWhenTheRightIsFull()
        {
            float cost;
            var body = Rect.MinMaxRect(0.70f, 0.10f, 0.90f, 0.80f);
            var at = HoloPanel.Choose(body, new Rect[0], new Vector2(0.25f, 0.12f), 0.6f, 1f, out cost);
            Assert.That(HoloPanel.Overlap(at, body), Is.EqualTo(0f));
            Assert.That(at.xMax, Is.LessThanOrEqualTo(body.xMin));
            Assert.That(cost, Is.EqualTo(0f));
        }

        // 左右どちらにもほかの人がいれば、上か下の空いた側へ
        [Test]
        public void ABoardGoesAboveWhenBothSidesHoldSomeone()
        {
            float cost;
            var body = Rect.MinMaxRect(0.45f, 0.10f, 0.55f, 0.50f);
            var others = new[] { Rect.MinMaxRect(0.20f, 0.05f, 0.44f, 0.50f), Rect.MinMaxRect(0.56f, 0.05f, 0.80f, 0.50f) };
            var at = HoloPanel.Choose(body, others, new Vector2(0.25f, 0.12f), 0.4f, 1f, out cost);
            Assert.That(cost, Is.EqualTo(0f));
            Assert.That(at.yMin, Is.GreaterThanOrEqualTo(body.yMax));
        }

        // 相手がすぐ前に居ると、空いているのは頭の上だけになる。そこが右上の行に重なるなら、行に掛からない所を選ぶ
        [Test]
        public void ABoardKeepsOffTheRowsAtTheTopRight()
        {
            float cost;
            var body = Rect.MinMaxRect(0.30f, 0f, 0.70f, 0.72f);
            var rows = Rect.MinMaxRect(0.45f, 0.80f, 0.99f, 0.97f);
            var size = new Vector2(0.30f, 0.20f);
            var free = HoloPanel.Choose(body, new Rect[0], size, 0.6f, 1f, out cost);
            Assert.That(HoloPanel.Overlap(free, rows), Is.GreaterThan(0f), "掛けない四角を渡さなければ頭の上へ出て行に重なる形");
            var kept = HoloPanel.Choose(body, new Rect[0], size, 0.6f, 1f, out cost, rows);
            Assert.That(HoloPanel.Overlap(kept, rows), Is.EqualTo(0f));
            Assert.That(kept.yMax, Is.LessThanOrEqualTo(rows.yMin));
        }

        // 目の前に立つ人は画面のほとんどを塞ぐ。体に掛かるのは避けられないが、顔と案内の字は空ける
        [Test]
        public void ABoardForSomeoneFillingTheScreenLeavesTheFaceAndThePromptClear()
        {
            float cost;
            var body = Rect.MinMaxRect(0.1f, -0.4f, 0.9f, 1.05f);
            var face = Rect.MinMaxRect(0.36f, 0.55f, 0.64f, 0.95f);
            foreach (var prefer in new[] { 1f, -1f })
            {
                var at = HoloPanel.Choose(body, new Rect[0], new Vector2(0.34f, 0.2f), 0.45f, prefer, out cost, default(Rect), face);
                Assert.AreEqual(0f, HoloPanel.Overlap(at, face), 1e-5f, "顔に掛かる " + at);
                Assert.AreEqual(0f, HoloPanel.Overlap(at, HoloPanel.PromptBand), 1e-5f, "案内の字に掛かる " + at);
                // 案内を下げて出す場面 4
                at = HoloPanel.Choose(body, new Rect[0], new Vector2(0.34f, 0.2f), 0.45f, prefer, out cost, default(Rect), face, HoloPanel.LowPromptBand);
                Assert.AreEqual(0f, HoloPanel.Overlap(at, face), 1e-5f, "顔に掛かる " + at);
                Assert.AreEqual(0f, HoloPanel.Overlap(at, HoloPanel.LowPromptBand), 1e-5f, "下げた案内の字に掛かる " + at);
            }
        }

        // 行に掛かる板は行の下へ下げる。掛からない板と、渡していない時は動かさない
        [Test]
        public void ABoardDropsBelowTheRowsItWouldCover()
        {
            var rows = Rect.MinMaxRect(0.45f, 0.80f, 0.99f, 0.97f);
            var m = HoloPanel.PromptMargin;
            var over = Rect.MinMaxRect(0.35f, 0.73f, 0.65f, 0.93f);
            Assert.That(HoloPanel.Drop(over, rows, m), Is.EqualTo(0.93f - (0.80f - m)).Within(1e-5f));
            Assert.That(HoloPanel.Drop(Rect.MinMaxRect(0.05f, 0.73f, 0.35f, 0.93f), rows, m), Is.EqualTo(0f), "行の左に外れている");
            Assert.That(HoloPanel.Drop(Rect.MinMaxRect(0.50f, 0.40f, 0.80f, 0.60f), rows, m), Is.EqualTo(0f), "行より下にある");
            Assert.That(HoloPanel.Drop(over, new Rect(), m), Is.EqualTo(0f), "掛けない四角が無い");
        }

        // 板と相手をつなぐ線は、板の縁のうち相手にいちばん近い所から出る。相手が板の横なら横の縁、斜めなら角、板に重なっていればその点
        [Test]
        public void TheLineLeavesTheBoardAtTheEdgeNearestTheHost()
        {
            var board = Rect.MinMaxRect(0.50f, 0.40f, 0.80f, 0.52f);
            Assert.That(HoloPanel.Nearest(board, new Vector2(0.30f, 0.45f)), Is.EqualTo(new Vector2(0.50f, 0.45f)));
            Assert.That(HoloPanel.Nearest(board, new Vector2(0.90f, 0.70f)), Is.EqualTo(new Vector2(0.80f, 0.52f)));
            Assert.That(HoloPanel.Nearest(board, new Vector2(0.60f, 0.10f)), Is.EqualTo(new Vector2(0.60f, 0.40f)));
            Assert.That(HoloPanel.Nearest(board, new Vector2(0.60f, 0.45f)), Is.EqualTo(new Vector2(0.60f, 0.45f)));
        }

        // 線を出すかは、板と相手の体の四角の空きで決める。肩の脇に置いた板（横の空きは画面の幅の0.012）では出さず、
        // ほかの人を避けて離れた板では出す。体に掛かった板の空きは0
        [Test]
        public void TheLineShowsOnlyWhenTheBoardSitsAwayFromTheBody()
        {
            const float aspect = 16f / 9f;
            var body = Rect.MinMaxRect(0.40f, 0.20f, 0.50f, 0.70f);
            var beside = Rect.MinMaxRect(0.50f + HoloPanel.BodyGap, 0.50f, 0.74f, 0.62f);
            Assert.That(HoloPanel.Apart(beside, body, aspect), Is.EqualTo(HoloPanel.BodyGap * aspect).Within(1e-5f));
            Assert.Less(HoloPanel.Apart(beside, body, aspect), HoloPanel.TetherLeast);
            var above = Rect.MinMaxRect(0.36f, 0.70f + HoloPanel.BodyGap, 0.60f, 0.84f);
            Assert.Less(HoloPanel.Apart(above, body, aspect), HoloPanel.TetherLeast, "頭の上へ置いた板にも出さない");
            var away = Rect.MinMaxRect(0.60f, 0.76f, 0.84f, 0.88f);
            Assert.That(HoloPanel.Apart(away, body, aspect), Is.EqualTo(Mathf.Sqrt(0.1f * aspect * 0.1f * aspect + 0.06f * 0.06f)).Within(1e-5f));
            Assert.Greater(HoloPanel.Apart(away, body, aspect), HoloPanel.TetherLeast);
            var over = Rect.MinMaxRect(0.45f, 0.60f, 0.69f, 0.72f);
            Assert.AreEqual(0f, HoloPanel.Apart(over, body, aspect), 1e-6f);
            Assert.That(HoloPanel.Apart(body, away, aspect), Is.EqualTo(HoloPanel.Apart(away, body, aspect)).Within(1e-6f), "どちらから測っても同じ");
            Assert.IsFalse(HoloPanel.Tethered(beside, body, aspect));
            Assert.IsFalse(HoloPanel.Tethered(above, body, aspect));
            Assert.IsTrue(HoloPanel.Tethered(away, body, aspect));
            Assert.IsFalse(HoloPanel.Tethered(over, body, aspect));
        }

        // 遠くて板より低く写る相手は、板がすぐ脇にあっても線でつなぐ。手前に大きく写る人の板に見えるから。
        // 板より高く写る相手は、すぐ脇の板をつながない
        [Test]
        public void TheLineAlsoShowsForAPartnerWhoLooksSmallerThanTheBoard()
        {
            const float aspect = 16f / 9f;
            var board = Rect.MinMaxRect(0.20f, 0.44f, 0.44f, 0.63f);
            var far = Rect.MinMaxRect(0.44f + HoloPanel.BodyGap, 0.42f, 0.48f, 0.56f);
            Assert.Less(HoloPanel.Apart(board, far, aspect), HoloPanel.TetherLeast);
            Assert.IsTrue(HoloPanel.Tethered(board, far, aspect));
            var taller = Rect.MinMaxRect(0.44f + HoloPanel.BodyGap, 0.40f, 0.50f, 0.62f);
            Assert.IsFalse(HoloPanel.Tethered(board, taller, aspect));
            var tall = Rect.MinMaxRect(0.44f + HoloPanel.BodyGap, 0.10f, 0.56f, 0.80f);
            Assert.IsFalse(HoloPanel.Tethered(board, tall, aspect));
        }

        // 会話の間は目の疲れを上限までに抑える。会話の外では渡り歩いた分がそのまま出る。上限より軽い疲れは会話の間も変えない
        [Test]
        public void TalkingHoldsTheEyeStrainUnderACeiling()
        {
            Assert.That(DiveDirector.Strained(1f, 0f, 0.6f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(DiveDirector.Strained(1f, 1f, 0.6f), Is.EqualTo(0.6f).Within(1e-4f));
            Assert.That(DiveDirector.Strained(1f, 0.5f, 0.6f), Is.EqualTo(0.8f).Within(1e-4f));
            Assert.That(DiveDirector.Strained(0.25f, 1f, 0.6f), Is.EqualTo(0.25f).Within(1e-4f));
        }

        // 眩暈を薄める円は、相手が遠いほど画面の上で小さい。縦の画角 70 度で 2 m 先の 0.46 m は画面の高さの 0.164
        [Test]
        public void TheClearCircleShrinksWithDistance()
        {
            Assert.That(DazeVolume.Apparent(0.46f, 2f, 70f), Is.EqualTo(0.1642f).Within(1e-3f));
            Assert.That(DazeVolume.Apparent(0.46f, 4f, 70f), Is.EqualTo(0.0821f).Within(1e-3f));
            Assert.That(DazeVolume.Apparent(0.46f, 0f, 70f), Is.GreaterThan(1f), "目のすぐ前でも割り算で止まらない");
        }

        // 年寄りの耳（詰まりが正）には詰まった環境音、ほかの耳には元の音。表に無い場所は null
        [Test]
        public void AgedEarsHearTheDullLoop()
        {
            var clip = AudioClip.Create("a", 10, 1, 22050, false);
            var dull = AudioClip.Create("b", 10, 1, 22050, false);
            var table = new[] { new DiveDirector.PlaceSound { place = DiveIds.Estate, clip = clip, dull = dull } };
            Assert.That(DiveDirector.SoundFor(DiveIds.Estate, 0f, table), Is.SameAs(clip));
            Assert.That(DiveDirector.SoundFor(DiveIds.Estate, 0.4f, table), Is.SameAs(dull));
            Assert.That(DiveDirector.SoundFor(DiveIds.Park, 0f, table), Is.Null);
            Object.DestroyImmediate(clip);
            Object.DestroyImmediate(dull);
        }

        // 耳鳴りは、次の記憶の照合で「切断」が押せるようになるかも知れない所（照合した人があと3人まで）から小さく、押せるようになって一段上がる。それより前は鳴らない
        [Test]
        public void TheRingStartsOneMemoryBeforeTheCut()
        {
            Assert.That(DiveDirector.RingLevel(false, 5, 9, 0.02f, 0.05f), Is.EqualTo(0f));
            Assert.That(DiveDirector.RingLevel(false, 6, 9, 0.02f, 0.05f), Is.EqualTo(0.02f));
            Assert.That(DiveDirector.RingLevel(false, 8, 9, 0.02f, 0.05f), Is.EqualTo(0.02f));
            Assert.That(DiveDirector.RingLevel(true, 9, 9, 0.02f, 0.05f), Is.EqualTo(0.05f));
            Assert.That(DiveDirector.RingLevel(true, 8, 9, 0.02f, 0.05f), Is.EqualTo(0.05f), "9人に届く前に押せるようになった時も一段上げる");
        }

        // 板の小さい行は、数の字だけを大きくする
        [Test]
        public void TheNoteOnTheBoardShowsItsNumberLarger()
        {
            Assert.AreEqual("未照合　" + HoloPanel.NoteBig + "3" + HoloPanel.NoteBigEnd + "人", HoloPanel.Enlarge("未照合　3人"));
            Assert.AreEqual("未照合　" + HoloPanel.NoteBig + "12" + HoloPanel.NoteBigEnd + "人", HoloPanel.Enlarge("未照合　12人"), "並んだ数字はまとめて挟む");
            Assert.AreEqual(HoloPanel.NoteBig + "0" + HoloPanel.NoteBigEnd, HoloPanel.Enlarge("0"));
            Assert.AreEqual("未照合", HoloPanel.Enlarge("未照合"));
            Assert.AreEqual("", HoloPanel.Enlarge(null));
            // 一行目の字の上限は 0.74。周りの字はそれより小さく、数はそれより大きい
            Assert.That(HoloPanel.NoteFont, Is.LessThan(0.74f));
            Assert.That(HoloPanel.NoteFont * 1.20f, Is.GreaterThan(0.74f));
        }

        // 切断が押せるようになった所の点滅は、点いた所から始まって3回点き、消えた所で終わる
        [Test]
        public void TheOpenedCutBlinksThreeTimesAndEndsUnlit()
        {
            Assert.IsTrue(DiveDirector.Flaring(DiveDirector.FlareSeconds));
            Assert.IsFalse(DiveDirector.Flaring(0f));
            Assert.IsFalse(DiveDirector.Flaring(-1f));
            var turns = 0;
            var lit = false;
            for (var left = DiveDirector.FlareSeconds; left > 0f; left -= 0.01f)
            {
                var now = DiveDirector.Flaring(left);
                if (now && !lit) turns++;
                lit = now;
            }
            Assert.AreEqual(3, turns);
            Assert.IsFalse(lit);
        }

        // 板の「切断」は、押せる間だけ白くできる
        [Test]
        public void TheCutOnTheBoardTurnsWhiteOnlyWhileItCanBePressed()
        {
            var go = new GameObject("HoloPanel");
            try
            {
                var panel = go.AddComponent<HoloPanel>();
                panel.Flash(true);
                StringAssert.DoesNotContain("#FFFFFF", panel.Action);
                panel.Grow(1f);
                StringAssert.Contains("<color=#FFFFFF>", panel.Action);
                panel.Flash(false);
                StringAssert.DoesNotContain("#FFFFFF", panel.Action);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
