using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    public class SmokePuffsTests
    {
        [Test]
        public void NothingBurnsBeforeItIsLit()
        {
            Assert.IsFalse(SmokePuffs.Lit(12f, -1f, 8f), "火を点けていない");
        }

        [Test]
        public void ItSmokesWhileItLasts()
        {
            Assert.IsTrue(SmokePuffs.Lit(10f, 10f, 8f));
            Assert.IsTrue(SmokePuffs.Lit(17.9f, 10f, 8f));
        }

        [Test]
        public void ItStopsAtTheEnd()
        {
            Assert.IsFalse(SmokePuffs.Lit(18f, 10f, 8f));
            Assert.IsFalse(SmokePuffs.Lit(40f, 10f, 8f));
        }

        [Test]
        public void NotBeforeItStarted()
        {
            Assert.IsFalse(SmokePuffs.Lit(9.9f, 10f, 8f));
        }

        // ---- 吸い終えた後に立ち続けた煙を、細くして止める（場面 1、2026-09-29） ----------------

        [Test]
        public void TheLingeringSmokeThinsOutRatherThanStoppingAtOnce()
        {
            Assert.AreEqual(1f, SmokePuffs.Thin(0f, 4f), 1e-4f, "始めは今のまま");
            Assert.AreEqual(0.5f, SmokePuffs.Thin(2f, 4f), 1e-4f);
            Assert.AreEqual(0f, SmokePuffs.Thin(4f, 4f), 1e-4f, "秒が来たら 0");
            Assert.AreEqual(0f, SmokePuffs.Thin(9f, 4f), 1e-4f);
            // なだらかに減る（両端が緩い）
            Assert.Greater(SmokePuffs.Thin(0.4f, 4f), 0.97f);
            Assert.Less(SmokePuffs.Thin(3.6f, 4f), 0.03f);
            var last = 1f;
            for (var t = 0f; t <= 4f; t += 0.25f)
            {
                var k = SmokePuffs.Thin(t, 4f);
                Assert.LessOrEqual(k, last + 1e-6f, "戻らない");
                last = k;
            }
        }

        [Test]
        public void ZeroSecondsStopsAtOnce()
        {
            Assert.AreEqual(0f, SmokePuffs.Thin(0f, 0f), 1e-4f);
        }

        // ---- 一筋を流す空気の流れ（場面 1、2026-09-29） ----------------------------------

        [Test]
        public void TheDraftStaysWithinItsSwing()
        {
            for (var t = 0f; t < 400f; t += 0.7f)
            {
                var d = SmokePuffs.Draft(t);
                Assert.That(d.x, Is.InRange(-28f, 28f), "向きの揺らぎは左右 28 度まで");
                Assert.That(d.y, Is.InRange(0.7f, 1.3f), "強さの揺らぎは 3 割まで");
            }
        }

        [Test]
        public void TheDraftChangesSlowly()
        {
            // 毎こまでがくがく振れない（0.1 秒で 1 度未満）
            for (var t = 0f; t < 200f; t += 1.3f)
            {
                Assert.Less(Mathf.Abs(SmokePuffs.Draft(t + 0.1f).x - SmokePuffs.Draft(t).x), 1f);
                Assert.Less(Mathf.Abs(SmokePuffs.Draft(t + 0.1f).y - SmokePuffs.Draft(t).y), 0.02f);
            }
        }

        [Test]
        public void TheDraftTurnsOverTime()
        {
            // 同じ向きのままではない（時間がたつと左右へ振れる）
            float lo = 99f, hi = -99f;
            for (var t = 0f; t < 120f; t += 0.5f)
            {
                var x = SmokePuffs.Draft(t).x;
                lo = Mathf.Min(lo, x);
                hi = Mathf.Max(hi, x);
            }
            Assert.Greater(hi - lo, 10f);
            Assert.AreEqual(SmokePuffs.Draft(37.2f), SmokePuffs.Draft(37.2f), "同じ時刻なら同じ流れ");
        }

        [Test]
        public void ThePuffsGetThinnerAsTheyFade()
        {
            Assert.AreEqual(1f, SmokePuffs.Size(1f), 1e-4f);
            Assert.AreEqual(0.5f, SmokePuffs.Size(0f), 1e-4f, "消える前は半分の太さ");
            Assert.AreEqual(0.75f, SmokePuffs.Size(0.5f), 1e-4f);
        }

        [Test]
        public void TheWispStaysAThinLineBeforeItComesApart()
        {
            Assert.Less(SmokePuffs.WispWidth(0f), 0.01f, "火の所は煙草より細い");
            Assert.Less(SmokePuffs.WispWidth(0.18f), 0.012f, "ほどける前は細い筋のまま");
            Assert.AreEqual(0f, SmokePuffs.Loose(0.18f), 1e-4f, "ほどける前は散らない");
            Assert.AreEqual(1f, SmokePuffs.Loose(0.7f), 1e-4f);
        }

        [Test]
        public void TheWispFadesAsItSpreads()
        {
            var wide = 0f;
            var ink = 2f;
            for (var l = 0f; l <= 1.0001f; l += 0.05f)
            {
                Assert.GreaterOrEqual(SmokePuffs.WispWidth(l), wide, "細くは戻らない");
                Assert.LessOrEqual(SmokePuffs.WispInk(l), ink, "濃くは戻らない");
                wide = SmokePuffs.WispWidth(l);
                ink = SmokePuffs.WispInk(l);
                // 太いまま濃いと、紐がうねって見える
                if (wide > 0.05f) Assert.Less(ink, 0.2f, "広がった所が濃いまま");
            }
            Assert.AreEqual(0f, SmokePuffs.WispInk(1f), 1e-4f, "消えきる");
        }

        [Test]
        public void TheBreathIsThickestAtTheMouthAndThinsAsItSpreads()
        {
            var wide = 0f;
            var ink = 2f;
            for (var l = 0f; l <= 1.0001f; l += 0.05f)
            {
                Assert.GreaterOrEqual(SmokePuffs.BreathWidth(l), wide, "細くは戻らない");
                Assert.LessOrEqual(SmokePuffs.BreathInk(l), ink, "濃くは戻らない");
                wide = SmokePuffs.BreathWidth(l);
                ink = SmokePuffs.BreathInk(l);
                // 広がった所まで濃いと、湯気のかたまりに見える
                if (wide > 0.12f) Assert.Less(ink, 0.25f, "広がった所が濃いまま");
            }
            Assert.AreEqual(0f, SmokePuffs.BreathInk(1f), 1e-4f, "消えきる");
        }

        [Test]
        public void TheBreathGoesDownFromTheFace()
        {
            var way = SmokePuffs.BreathWay(Vector3.forward);
            Assert.Less(way.y, -0.1f, "目の高さへ上がると、画面に映った目に掛かる");
            Assert.Greater(way.z, 0.9f, "前へ出る");
            var aside = SmokePuffs.BreathWay(Vector3.forward, new Vector3(0.4f, 0.3f, 0f));
            Assert.Greater(aside.x, 0.3f, "開いた窓の方へ寄せられる");
            Assert.Greater(aside.y, 0f, "計器盤より上へ出せる");
        }

        [Test]
        public void ACigaretteNearTheEyeTakesTheShortStrand()
        {
            Assert.AreEqual(1f, SmokePuffs.Nearness(0.19f), 1e-4f, "口元へ上げた煙草は短い一筋だけ");
            Assert.AreEqual(0f, SmokePuffs.Nearness(0.55f), 1e-4f, "肘掛けに置いた手は長い一筋だけ");
            Assert.That(SmokePuffs.Nearness(0.33f), Is.InRange(0.2f, 0.8f), "間は混ぜる");
        }

        [Test]
        public void TheStrandsStartAtTheTipAndHaveEnoughPuffs()
        {
            var go = new GameObject("Puffs");
            var tip = new GameObject(SmokePuffs.TipName);
            try
            {
                tip.transform.position = new Vector3(1f, 2f, 3f);
                var strands = go.AddComponent<SmokePuffs>().MakeStrands(tip.transform, tip.transform.position + Vector3.back * 0.19f);
                Assert.AreEqual(2, strands.Length);
                foreach (var strand in strands)
                {
                    Assert.AreEqual(0f, Vector3.Distance(tip.transform.position, strand.transform.position), 1e-4f, "火の先から離れていると、煙草から出ていないように見える");
                    Assert.Less(strand.emission.rateOverTime.constant * strand.main.startLifetime.constantMax, strand.main.maxParticles, "粒が足りなくなると筋が途切れる");
                }
                Assert.IsFalse(strands[0].emission.enabled, "目の近くでは長い一筋を出さない");
                Assert.IsTrue(strands[1].emission.enabled);
                Assert.Less(strands[1].main.startLifetime.constantMax, strands[0].main.startLifetime.constantMin, "短い一筋は早くほどける");
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(tip);
            }
        }

        [Test]
        public void TheWindowPullsUnevenly()
        {
            float lo = 9f, hi = 0f;
            for (var t = 0f; t < 120f; t += 0.2f)
            {
                var g = SmokePuffs.Gust(t);
                Assert.That(g, Is.InRange(0.49f, 1.51f));
                lo = Mathf.Min(lo, g);
                hi = Mathf.Max(hi, g);
            }
            Assert.Greater(hi - lo, 0.3f);
        }

        [Test]
        public void TheWispThickensAndThinsAsItBurns()
        {
            var least = float.MaxValue;
            var most = 0f;
            for (var t = 0f; t < 60f; t += 0.1f)
            {
                var p = SmokePuffs.Pulse(t);
                Assert.That(p, Is.InRange(0.19f, 1.26f));
                least = Mathf.Min(least, p);
                most = Mathf.Max(most, p);
            }
            Assert.That(least, Is.LessThan(0.4f), "切れかけの所が無い");
            Assert.That(most, Is.GreaterThan(1f), "濃い所が無い");
        }

        // ---- 手を動かした跡（場面 7 で煙草を口元へ運ぶ所） ----------------------------------

        [Test]
        public void AMovingHandDrawsTheSameSmokeOutThinner()
        {
            Assert.AreEqual(1f, SmokePuffs.Dilute(0f), 1e-4f, "止まっている間は今のまま");
            Assert.AreEqual(1f, SmokePuffs.Dilute(-1f), 1e-4f);
            Assert.Greater(SmokePuffs.Dilute(0.01f), 0.95f, "座った体の揺れでは変わらない");
            Assert.Less(SmokePuffs.Dilute(1.5f), 0.15f, "手を上げ下ろしする速さでは跡がほとんど見えない");
        }

        [Test]
        public void SmokeLeftBehindByTheHandGoesWithoutAFlash()
        {
            foreach (var rate in new[] { 30f, 60f, 144f })
            {
                byte a = 51;
                var first = SmokePuffs.Faint(a, 1f / rate);
                Assert.Greater(first, a * 0.7f, "ひとこまで消えると、切り替わって見える");
                var t = 0f;
                while (a > 0)
                {
                    var next = SmokePuffs.Faint(a, 1f / rate);
                    Assert.Less(next, a, "減らないまま残る濃さがある");
                    a = next;
                    t += 1f / rate;
                }
                Assert.LessOrEqual(t, 0.6f, "手を上げた後も、元の場所に筋が残る");
            }
        }

        [Test]
        public void TheTrailOfAMovingHandHasNoGaps()
        {
            var go = new GameObject("Puffs");
            var tip = new GameObject("Tip");
            try
            {
                var wisp = go.AddComponent<SmokePuffs>().MakeWisp(tip.transform);
                Assert.Greater(wisp.emission.rateOverDistance.constant, 1f / SmokePuffs.WispWidth(0f), "粒の太さより間が空くと点々に見える");
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(tip);
            }
        }
    }
}
