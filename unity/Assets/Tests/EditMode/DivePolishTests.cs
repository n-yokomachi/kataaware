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
                Assert.IsFalse(seen(7, 11f), "合図の行と同時に現れた");
                Assert.IsFalse(seen(7, 11.3f), "手を出しきる前に現れた");
                Assert.IsTrue(seen(7, 11.5f));
                Assert.IsTrue(seen(8, 20f), "手を戻した後に消えた");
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

        // 耳鳴りは「切断」が押せる一人前から小さく、押せるようになって一段上がる。それより前は鳴らない
        [Test]
        public void TheRingStartsOneHopBeforeTheCut()
        {
            Assert.That(DiveDirector.RingLevel(false, 4, 6, 0.02f, 0.05f), Is.EqualTo(0f));
            Assert.That(DiveDirector.RingLevel(false, 5, 6, 0.02f, 0.05f), Is.EqualTo(0.02f));
            Assert.That(DiveDirector.RingLevel(true, 6, 6, 0.02f, 0.05f), Is.EqualTo(0.05f));
        }
    }
}
