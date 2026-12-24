using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>記憶の中で人や鳩を動かす線（<see cref="Mover"/>）の決まり</summary>
    public sealed class MoverTests
    {
        static Mover Make(out GameObject go, float nextSpan)
        {
            go = new GameObject("mover");
            go.hideFlags = HideFlags.HideAndDontSave;
            var mover = go.AddComponent<Mover>();
            var so = new SerializedObject(mover);
            so.FindProperty("from").vector3Value = Vector3.zero;
            so.FindProperty("to").vector3Value = new Vector3(0f, 0f, 2f);
            so.FindProperty("at").floatValue = 1f;
            so.FindProperty("span").floatValue = 1f;
            so.FindProperty("ease").boolValue = false;
            so.FindProperty("ground").boolValue = false;
            so.FindProperty("next").vector3Value = new Vector3(1f, 0f, 2f);
            so.FindProperty("nextAt").floatValue = 5f;
            so.FindProperty("nextSpan").floatValue = nextSpan;
            so.ApplyModifiedPropertiesWithoutUndo();
            return mover;
        }

        // 一度きりの動きの間は根を運ばず、終わったら着いた所から線の残りへ続く
        [Test]
        public void AnActTakesTheRootAndTheLineGoesOnFromWhereItEnds()
        {
            GameObject go;
            var mover = Make(out go, 2f);
            var rig = ActRig.On(go);
            try
            {
                mover.Play(0f);
                rig.motion.Restart();
                rig.motion.Late();
                rig.motion.Act(rig.forward);
                for (var i = 0; i < 6; i++) rig.motion.Step(PersonMotion.Tick);
                var there = go.transform.localPosition;
                mover.Play(1.5f);
                Assert.That(go.transform.localPosition, Is.EqualTo(there), "動きの途中で根が線へ戻った");
                for (var i = 0; i < 8; i++) rig.motion.Step(PersonMotion.Tick);
                Assert.That(rig.motion.Acting, Is.False);
                there = go.transform.localPosition;
                // 一本目（1〜2 秒）の終わった後に着いたら、二本目（5〜7 秒）が始まるまでそこに居る
                mover.Play(2.5f);
                mover.Play(4.9f);
                Assert.That(Vector3.Distance(go.transform.localPosition, there), Is.LessThan(1e-4f));
                mover.Play(6f);
                Assert.That(Vector3.Distance(go.transform.localPosition, Vector3.Lerp(there, mover.Next, 0.5f)), Is.LessThan(1e-3f));
                mover.Play(7f);
                Assert.That(Vector3.Distance(go.transform.localPosition, mover.Next), Is.LessThan(1e-4f));
            }
            finally
            {
                rig.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // 駆ける人の進み。端だけで速さを上げ下げし、途中は同じ速さ。始まりと終わりは変わらない
        [Test]
        public void ABriskLegKeepsOneSpeedBetweenItsEnds()
        {
            Assert.That(Mover.Brisk(0f, 0.1f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(Mover.Brisk(1f, 0.1f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(Mover.Brisk(0.5f, 0.1f), Is.EqualTo(0.5f).Within(1e-5f));
            var step = Mover.Brisk(0.2f, 0.1f) - Mover.Brisk(0.15f, 0.1f);
            for (var k = 0.15f; k < 0.84f; k += 0.05f)
                Assert.That(Mover.Brisk(k + 0.05f, 0.1f) - Mover.Brisk(k, 0.1f), Is.EqualTo(step).Within(1e-4f));
        }

        /// <summary>1 秒から歩き出し、span 秒で 2 m 進む人。端は ease で加減速する</summary>
        static Mover Stroller(out GameObject go, float span)
        {
            var mover = Make(out go, 0f);
            var so = new SerializedObject(mover);
            so.FindProperty("ease").boolValue = true;
            so.FindProperty("span").floatValue = span;
            so.ApplyModifiedPropertiesWithoutUndo();
            return mover;
        }

        // 歩く人の進み。端の 0.6 秒を除いた途中は同じ速さ。線の全体で加減速すると、途中で走りに切り替わる
        [Test]
        public void AnEasedLegKeepsOneSpeedBetweenItsEnds()
        {
            GameObject go;
            var mover = Stroller(out go, 4f);
            try
            {
                var speed = 2f / 4f / (1f - Mover.EaseSeconds / 4f);
                const float dt = 0.1f;
                for (var t = 1f + Mover.EaseSeconds; t + dt <= 5f - Mover.EaseSeconds + 1e-3f; t += dt)
                    Assert.That((mover.Where(t + dt).z - mover.Where(t).z) / dt, Is.EqualTo(speed).Within(1e-3f), t + " 秒");
                // 端では途中より遅い
                Assert.That((mover.Where(1f + dt).z - mover.Where(1f).z) / dt, Is.LessThan(speed * 0.5f));
                Assert.That((mover.Where(5f).z - mover.Where(5f - dt).z) / dt, Is.LessThan(speed * 0.5f));
            }
            finally { Object.DestroyImmediate(go); }
        }

        // 端の秒が線の大半を占める短い線でも、速さの頂点は平均の 1.5 倍まで
        [Test]
        public void AShortEasedLegNeverPassesOneAndAHalfTimesItsPace()
        {
            GameObject go;
            var mover = Stroller(out go, 1.2f);
            try
            {
                var most = 0f;
                const int steps = 120;
                const float dt = 1.2f / steps;
                for (var i = 0; i < steps; i++)
                    most = Mathf.Max(most, (mover.Where(1f + (i + 1) * dt).z - mover.Where(1f + i * dt).z) / dt);
                // 1e-3 は細かく刻んで割る時の丸めの分
                Assert.That(most, Is.LessThanOrEqualTo(2f / 1.2f * 1.5f + 1e-3f));
            }
            finally { Object.DestroyImmediate(go); }
        }

        // 加減速しても、始まりと終わりは置いた所のまま。真ん中の秒には真ん中に居る
        [Test]
        public void AnEasedLegKeepsItsEndsAndItsMiddle([Values(1.2f, 4f)] float span)
        {
            GameObject go;
            var mover = Stroller(out go, span);
            try
            {
                Assert.That(Vector3.Distance(mover.Where(0f), mover.From), Is.LessThan(1e-4f), "動き出す前");
                Assert.That(Vector3.Distance(mover.Where(1f), mover.From), Is.LessThan(1e-4f));
                Assert.That(Vector3.Distance(mover.Where(1f + span * 0.5f), (mover.From + mover.To) * 0.5f), Is.LessThan(1e-4f));
                Assert.That(Vector3.Distance(mover.Where(1f + span), mover.To), Is.LessThan(1e-4f));
                Assert.That(Vector3.Distance(mover.Where(9f), mover.To), Is.LessThan(1e-4f), "動き終えた後");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // 途中の点を通る線。端は点の上に来て、角は内側へ丸まる
        [Test]
        public void ALineThroughPointsRoundsItsCorners()
        {
            var by = new[] { new Vector3(0f, 0f, 2f) };
            var end = new Vector3(2f, 0f, 2f);
            Assert.That(Vector3.Distance(Mover.Along(Vector3.zero, by, end, 0f), Vector3.zero), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(Mover.Along(Vector3.zero, by, end, 1f), end), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(Mover.Along(Vector3.zero, by, end, 0.25f), new Vector3(0f, 0f, 1f)), Is.LessThan(1e-3f));
            var corner = Mover.Along(Vector3.zero, by, end, 0.5f);
            Assert.That(corner.x, Is.GreaterThan(0.02f).And.LessThan(Mover.CornerReach));
            Assert.That(corner.z, Is.LessThan(1.98f).And.GreaterThan(2f - Mover.CornerReach));
        }

        // その場で振り向く人（記憶 12 の先輩）。動き出す秒の前は置いた向き、後は振り向いた向き。
        // 背を向けたまま会話の相手をしていた、と差し戻された
        [Test]
        public void ATurnerFacesAwayUntilHerCueThenTurns()
        {
            GameObject go;
            var mover = Make(out go, 0f);
            try
            {
                var so = new SerializedObject(mover);
                so.FindProperty("turns").boolValue = true;
                so.FindProperty("yawFrom").floatValue = 20f;
                so.FindProperty("yawTo").floatValue = 182f;
                so.ApplyModifiedPropertiesWithoutUndo();
                mover.Play(0.5f);
                Assert.That(go.transform.localEulerAngles.y, Is.EqualTo(20f).Within(1e-3f));
                mover.Play(1.2f);
                Assert.That(go.transform.localEulerAngles.y, Is.EqualTo(182f).Within(1e-3f));
                mover.Play(0f);
                Assert.That(go.transform.localEulerAngles.y, Is.EqualTo(20f).Within(1e-3f), "頭から流し直しても振り向いたまま");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // 二本目が無ければ、一本目の終わりで止まったまま
        [Test]
        public void OneLineStopsAtItsEnd()
        {
            GameObject go;
            var mover = Make(out go, 0f);
            try
            {
                Assert.That(mover.Where(0f), Is.EqualTo(Vector3.zero));
                Assert.That(mover.Where(1.5f).z, Is.EqualTo(1f).Within(1e-4f));
                Assert.That(mover.Where(9f), Is.EqualTo(new Vector3(0f, 0f, 2f)));
                Assert.That(mover.Returns, Is.False);
                Assert.That(mover.Until, Is.EqualTo(2f));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // 駆け出して戻ってくる人。一本目の終わりで待ち、二本目の秒になったらそこから次の先へ
        [Test]
        public void TheSecondLineStartsWhereTheFirstEnded()
        {
            GameObject go;
            var mover = Make(out go, 2f);
            try
            {
                Assert.That(mover.Where(3f), Is.EqualTo(new Vector3(0f, 0f, 2f)), "二本目の前は一本目の終わりで待つ");
                Assert.That(mover.Where(6f).x, Is.EqualTo(0.5f).Within(1e-4f));
                Assert.That(mover.Where(20f), Is.EqualTo(new Vector3(1f, 0f, 2f)));
                Assert.That(mover.End, Is.EqualTo(new Vector3(1f, 0f, 2f)));
                Assert.That(mover.Until, Is.EqualTo(7f));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // 二本目に別の合図を持つ人（記憶 10 の孫息子）。二本目の合図が来るまでは一本目の終わりで待ち、
        // 合図からの秒で二本目を動く
        [Test]
        public void TheSecondLineWaitsForItsOwnCue()
        {
            GameObject go;
            var mover = Make(out go, 2f);
            try
            {
                var so = new SerializedObject(mover);
                so.FindProperty("nextCue").intValue = 6;
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(mover.NextCue, Is.EqualTo(6));
                Assert.That(mover.Where(30f, -1f), Is.EqualTo(new Vector3(0f, 0f, 2f)), "二本目の合図の前は一本目の終わりで待つ");
                Assert.That(mover.Where(30f, 6f).x, Is.EqualTo(0.5f).Within(1e-4f), "二本目は合図からの秒で動く");
                Assert.That(mover.Where(30f, 20f), Is.EqualTo(new Vector3(1f, 0f, 2f)));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // 歩いているあいだだけ Moving。動き出す前・一本目と二本目のあいだ・歩き終えた後は止まっている
        [Test]
        public void MovingOnlyWhileOnALine()
        {
            GameObject go;
            var mover = Make(out go, 2f);
            try
            {
                Assert.That(mover.Moving(0.5f, 0.5f), Is.False, "動き出す前");
                Assert.That(mover.Moving(1.5f, 1.5f), Is.True, "一本目");
                Assert.That(mover.Moving(3f, 3f), Is.False, "一本目と二本目のあいだ");
                Assert.That(mover.Moving(6f, 6f), Is.True, "二本目");
                Assert.That(mover.Moving(20f, 20f), Is.False, "歩き終えた後");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // 椅子に背を向けて小さく下がる二本目だけを、向きを変えずに下がる線とみなす。駆けて戻る長い線や、前へ進む線には掛けない
        [TestCase(0.3f, 180f, true)]
        [TestCase(0.3f, 0f, false)]
        [TestCase(0.3f, 70f, false)]
        [TestCase(3f, 180f, false)]
        public void OnlyAShortSecondLegAwayFromTheFaceBacks(float length, float off, bool backs)
        {
            GameObject go;
            var mover = Make(out go, 1f);
            try
            {
                var so = new SerializedObject(mover);
                so.FindProperty("turns").boolValue = true;
                so.FindProperty("settles").boolValue = true;
                so.FindProperty("next").vector3Value = new Vector3(length, 0f, 2f);
                so.FindProperty("yawEnd").floatValue = 90f + off;
                so.FindProperty("yawNext").floatValue = 90f + off;
                so.ApplyModifiedPropertiesWithoutUndo();
                mover.Play(1.5f);
                Assert.That(mover.Backing, Is.False, "一本目");
                mover.Play(4.9f);
                Assert.That(mover.Backing, Is.False, "二本目の前");
                mover.Play(5.5f);
                Assert.That(mover.Backing, Is.EqualTo(backs), "二本目");
                mover.Play(6.1f);
                Assert.That(mover.Backing, Is.False, "着いた後");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // 向き直る人。歩くあいだは歩く向き、歩き終えたら相手の方、二本目を歩き出したらその向き
        [Test]
        public void ASettlerTurnsToFaceWhenSheArrives()
        {
            GameObject go;
            var mover = Make(out go, 2f);
            try
            {
                var so = new SerializedObject(mover);
                so.FindProperty("turns").boolValue = true;
                so.FindProperty("yawFrom").floatValue = 10f;
                so.FindProperty("yawTo").floatValue = 90f;
                so.FindProperty("settles").boolValue = true;
                so.FindProperty("yawEnd").floatValue = 200f;
                so.FindProperty("yawNext").floatValue = 300f;
                so.ApplyModifiedPropertiesWithoutUndo();
                mover.Play(0.5f);
                Assert.That(go.transform.localEulerAngles.y, Is.EqualTo(10f).Within(0.01f));
                mover.Play(1.5f);
                Assert.That(go.transform.localEulerAngles.y, Is.EqualTo(90f).Within(0.01f));
                mover.Play(3f);
                Assert.That(go.transform.localEulerAngles.y, Is.EqualTo(200f).Within(0.01f));
                mover.Play(6f);
                Assert.That(go.transform.localEulerAngles.y, Is.EqualTo(300f).Within(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
