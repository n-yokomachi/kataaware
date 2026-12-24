using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面8の朝の道の終わり。村の入口を霧の奥へ置く所と、停める案内と、車が自分で停まる所</summary>
    public class TownApproachTests
    {
        /// <summary><c>DriveDirector</c> の既定と同じ値。入口までの距離の下限、入口の手前の真っ直ぐな道の下限、案内の距離、自分で停まる所</summary>
        const float Ahead = 320f;
        const float Straight = 80f;
        static readonly Vector2 Span = new Vector2(10f, 75f);
        const float StopAt = 30f;

        /// <summary>自分で停まる時の減速。ブレーキ6.5 m/s²の8割</summary>
        const float Brake = 6.5f * 0.8f;

        /// <summary>朝の道の曲がり。50 m走った所から150 mの曲がりを30 mの間を挟んで繰り返す</summary>
        const float BendFirst = 50f;
        const float BendLength = 150f;
        const float BendGap = 30f;
        const float Pitch = BendLength + BendGap;

        /// <summary>沿道の区切りの長さ。入口は区切りの長さの倍数の所へ置く（<c>DriveWorld.Stand</c>）</summary>
        const float Tile = 20f;

        [Test]
        public void BeforeTheEntranceIsPlacedNothingIsNear()
        {
            var town = new TownApproach();
            Assert.IsFalse(town.Placed);
            Assert.IsTrue(float.IsPositiveInfinity(town.Ahead(100f)));
            Assert.IsFalse(town.Near(100f, Span));
            Assert.IsFalse(town.Halt(100f, 13.75f, StopAt, Brake), "置く前は自分で停まらない");
            Assert.IsFalse(town.Halting);
        }

        [Test]
        public void TheEntranceComesNearerByTheDistanceRun()
        {
            var town = new TownApproach();
            town.Place(500f);
            Assert.IsTrue(town.Placed);
            Assert.AreEqual(380f, town.Ahead(120f), 1e-4f);
            Assert.AreEqual(40f, town.Ahead(460f), 1e-4f);
        }

        [Test]
        public void TheHintShowsOnlyWithinTheSpan()
        {
            var town = new TownApproach();
            town.Place(500f);
            Assert.IsFalse(town.Near(424f, Span), "76 m先はまだ遠い");
            Assert.IsTrue(town.Near(425f, Span), "75 m先から案内を出す");
            Assert.IsTrue(town.Near(470f, Span));
            Assert.IsTrue(town.Near(490f, Span), "手前の端も含む");
            Assert.IsFalse(town.Near(491f, Span));
        }

        [Test]
        public void TheSiteIsFarEnoughAheadAndPastTheLastBend()
        {
            // 曲がりの終わりが近ければ、入口までの距離の下限で決まる
            Assert.AreEqual(420f, TownApproach.Site(100f, Ahead, 260f, Straight), 1e-4f);
            // 曲がりの終わりが遠ければ、その先に真っ直ぐな道を残す
            Assert.AreEqual(480f, TownApproach.Site(100f, Ahead, 400f, Straight), 1e-4f);
            // 曲がらない道
            Assert.AreEqual(420f, TownApproach.Site(100f, Ahead, float.NegativeInfinity, Straight), 1e-4f);
        }

        [Test]
        public void TheCarStopsItselfInFrontOfTheEntrance()
        {
            var town = new TownApproach();
            town.Place(500f);
            // 13.75 m/sから5.2 m/s²で止まるまでに18.2 m走る。入口の30 m手前で停まるには48.2 m手前で始める
            var room = 13.75f * 13.75f / (2f * Brake);
            Assert.IsFalse(town.Halt(500f - StopAt - room - 1f, 13.75f, StopAt, Brake));
            Assert.IsFalse(town.Halting);
            Assert.IsTrue(town.Halt(500f - StopAt - room + 0.1f, 13.75f, StopAt, Brake));
            Assert.IsTrue(town.Halting);
            // 遅い車はもっと近くまで走ってから始める
            var slow = new TownApproach();
            slow.Place(500f);
            Assert.IsFalse(slow.Halt(500f - StopAt - 5f, 2.5f, StopAt, Brake));
            Assert.IsTrue(slow.Halt(500f - StopAt - 0.5f, 2.5f, StopAt, Brake));
        }

        [Test]
        public void OnceTheCarBeginsToStopItKeepsStopping()
        {
            var town = new TownApproach();
            town.Place(500f);
            Assert.IsTrue(town.Halt(460f, 13.75f, StopAt, Brake));
            // 速さが落ちると止まるまでの距離は縮むが、始めたブレーキは止めない
            Assert.IsTrue(town.Halt(462f, 1f, StopAt, Brake));
            Assert.IsTrue(town.Halt(462f, 0f, StopAt, Brake));
        }

        [Test]
        public void TheCarThatStopsItselfEndsWhereTheHintStillShows()
        {
            // 上限の速さで何も踏まずに入口へ向かう。自分でブレーキを掛け始めた所から同じ減速で止まるまで進める
            var town = new TownApproach();
            town.Place(500f);
            const float dt = 1f / 60f;
            var travelled = 380f;
            var speed = 13.75f;
            while (speed > 0f && travelled < 600f)
            {
                if (town.Halt(travelled, speed, StopAt, Brake)) speed = Mathf.MoveTowards(speed, 0f, Brake * dt);
                travelled += speed * dt;
            }
            Assert.AreEqual(StopAt, town.Ahead(travelled), 0.5f, "入口の30 m手前で停まる");
            Assert.IsTrue(town.Near(travelled, Span), "停まった所は案内の距離の中にある");
        }

        [Test]
        public void ResetForgetsTheEntrance()
        {
            var town = new TownApproach();
            town.Place(500f);
            town.Halt(480f, 5f, StopAt, Brake);
            town.Reset();
            Assert.IsFalse(town.Placed);
            Assert.IsFalse(town.Halting);
            Assert.IsFalse(town.Near(450f, Span));
        }

        [Test]
        public void PlacingAgainLetsTheCarRunAgain()
        {
            var town = new TownApproach();
            town.Place(500f);
            Assert.IsTrue(town.Halt(480f, 5f, StopAt, Brake));
            town.Place(900f);
            Assert.IsFalse(town.Halting);
            Assert.IsFalse(town.Halt(480f, 5f, StopAt, Brake));
        }

        /// <summary>
        /// 朝の道の寸法で、独白をどこで送り切っても入口が霧の奥に置かれ、曲がりを抜けた後の真っ直ぐな道の脇に来る。
        /// 入口までの距離は320 mから430 m、入口の手前の真っ直ぐな道は80 mから190 mに収まる
        /// </summary>
        [Test]
        public void OnTheMorningRoadTheEntranceIsPlacedInTheHazePastTheLastBend()
        {
            var lead = TownApproach.BendLead(Ahead, Straight, Pitch);
            Assert.AreEqual(150f, lead, 1e-4f);
            for (var spoken = 0f; spoken <= 900f; spoken += 7f)
            {
                var bend = new RoadBend(BendFirst, BendLength, BendGap, 30f);
                bend.Close(spoken, lead);
                // 区切りの長さの倍数へ切り上げる所は DriveWorld.Stand と同じ
                var at = Mathf.Ceil(TownApproach.Site(spoken, Ahead, bend.End, Straight) / Tile) * Tile;
                var what = spoken + " m走った所で送り切った時";
                Assert.GreaterOrEqual(at - spoken, Ahead, what + "。霧の奥に置く");
                Assert.Less(at - spoken, Ahead + Pitch * 0.5f + Tile, what + "。遠すぎない");
                Assert.GreaterOrEqual(at - bend.End, Straight, what + "。曲がりを抜けてから真っ直ぐな道が残る");
                Assert.LessOrEqual(at - bend.End, Straight + Pitch * 0.5f + Tile, what + "。真っ直ぐな道が長すぎない");
                Assert.Greater(at - bend.End, Span.y, what + "。停める案内は曲がりを抜けてから出る");
                // 無くなる曲がりは見えている道（130 m先まで）より先にある。終える時に見えている道が動かない
                Assert.GreaterOrEqual(bend.End + BendGap, spoken + 130f, what + "。見えている道は変わらない");
            }
        }
    }
}
