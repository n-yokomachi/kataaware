using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面 2 の露店で、買い手に渡すチップを卓から選ぶ所の計算（<see cref="ChipPick"/>）</summary>
    public class ChipPickTests
    {
        // 露店の売り手の目（高さ 1.6 m）と、1.13 m 先の卓（高さ 0.812 m）に 0.098 m おきに並んだチップ。組み立て（BuildAlleyItems の Stall）と同じ寸法
        static readonly Vector3 Eye = new Vector3(0f, 1.6f, 0f);
        static readonly Vector3[] Spots =
        {
            new Vector3(-0.098f, 0.812f, 1.13f),
            new Vector3(0f, 0.812f, 1.13f),
            new Vector3(0.098f, 0.812f, 1.13f),
        };
        static readonly bool[] All = { true, true, true };

        [Test]
        public void TheChipLookedAtIsTheOneAimed()
        {
            for (var i = 0; i < Spots.Length; i++)
                Assert.AreEqual(i, ChipPick.Aimed(Eye, Spots[i] - Eye, Spots, All, ChipPick.Within));
        }

        [Test]
        public void LookingBetweenTwoChipsAimsTheNearer()
        {
            var between = Vector3.Lerp(Spots[1], Spots[2], 0.3f);
            Assert.AreEqual(1, ChipPick.Aimed(Eye, between - Eye, Spots, All, ChipPick.Within));
            between = Vector3.Lerp(Spots[1], Spots[2], 0.7f);
            Assert.AreEqual(2, ChipPick.Aimed(Eye, between - Eye, Spots, All, ChipPick.Within));
        }

        // 買い手の顔や卓の外を見ている時は、どのチップも選ばれない
        [Test]
        public void LookingAwayAimsNothing()
        {
            Assert.AreEqual(-1, ChipPick.Aimed(Eye, new Vector3(0f, -0.1f, 1f), Spots, All, ChipPick.Within));
            Assert.AreEqual(-1, ChipPick.Aimed(Eye, new Vector3(0.6f, -0.7f, 1f), Spots, All, ChipPick.Within));
        }

        // 卓に出ていないチップは、そこを見ていても選ばれない。1 枚抜けた間の真ん中を見ていれば、隣のどちらかになる
        [Test]
        public void AChipOffTheTableIsNotAimed()
        {
            var shown = new[] { true, false, true };
            Assert.That(ChipPick.Aimed(Eye, Spots[1] - Eye, Spots, shown, ChipPick.Within), Is.EqualTo(0).Or.EqualTo(2));
            Assert.AreEqual(2, ChipPick.Aimed(Eye, Vector3.Lerp(Spots[1], Spots[2], 0.2f) - Eye, Spots, shown, ChipPick.Within));
            Assert.AreEqual(-1, ChipPick.Aimed(Eye, Spots[1] - Eye, Spots, new[] { false, false, false }, ChipPick.Within));
        }

        [Test]
        public void TheEyeDropsToTheMiddleOfTheChipsOnTheTable()
        {
            var shown = new[] { true, false, true };
            Assert.That(Vector3.Distance(Spots[1], ChipPick.Middle(Spots, shown, Vector3.zero)), Is.LessThan(1e-5f));
            Assert.AreEqual(Vector3.one, ChipPick.Middle(Spots, new[] { false, false, false }, Vector3.one));
        }

        // 差し出すチップは、持ち上がった所から始まり、買い手の方へ出た卓の上で終わる
        [Test]
        public void TheOfferedChipEndsOnTheTableTowardTheBuyer()
        {
            var rest = Spots[1];
            var start = ChipPick.Offered(rest, 1f, Vector3.forward, 0f);
            Assert.That(Vector3.Distance(rest + Vector3.up * ChipPick.Lift, start), Is.LessThan(1e-5f));
            var end = ChipPick.Offered(rest, 1f, Vector3.forward, ChipPick.OfferSeconds);
            Assert.That(Vector3.Distance(rest + Vector3.forward * ChipPick.Offer, end), Is.LessThan(1e-5f));
            var late = ChipPick.Offered(rest, 1f, Vector3.forward, ChipPick.OfferSeconds * 3f);
            Assert.That(Vector3.Distance(end, late), Is.LessThan(1e-5f));
            var flat = ChipPick.Offered(rest, 0f, Vector3.forward, 0f);
            Assert.That(Vector3.Distance(rest, flat), Is.LessThan(1e-5f));
        }

        // 違うチップを押した時は、画面の上に切れている買い手の顔が見える高さまで目を上げる。もう見えていれば上げない
        [Test]
        public void TheEyeLiftsJustEnoughToShowTheBuyersFace()
        {
            const float fov = 70f;
            var edge = Gaze.Rise(1f, fov);
            var shown = Gaze.Rise(ChipPick.GlanceHeight, fov);
            // 目は 35 度下を向き、顔は水平から 5 度下。顔は画面の真ん中から 30 度上で、上の縁（35 度）のすぐ下
            Assert.That(edge, Is.EqualTo(35f).Within(1e-3f));
            Assert.That(ChipPick.GlanceNeed(35f, 5f, fov), Is.EqualTo(30f - shown).Within(1e-4f));
            // 顔が画面の外でも、上げるのは上限まで
            Assert.That(ChipPick.GlanceNeed(60f, 0f, fov), Is.EqualTo(ChipPick.GlanceMost));
            // 顔がもう見せる高さより下にある
            Assert.That(ChipPick.GlanceNeed(20f, 5f, fov), Is.EqualTo(0f));
        }

        // 差し出したチップは、買い手の手が半分伸びるまで卓の上にあり、手が届いた時に手のつまむ所に着く
        [Test]
        public void TheOfferedChipMeetsTheBuyersHandAsItArrives()
        {
            var rest = Spots[1];
            var pinch = rest + new Vector3(0.02f, 0.04f, 0.03f);
            Assert.That(Vector3.Distance(rest, ChipPick.Taken(rest, pinch, 0f)), Is.LessThan(1e-6f));
            Assert.That(Vector3.Distance(rest, ChipPick.Taken(rest, pinch, ChipPick.TakeNear)), Is.LessThan(1e-6f));
            Assert.That(Vector3.Distance(pinch, ChipPick.Taken(rest, pinch, 1f)), Is.LessThan(1e-6f));
            var last = float.MaxValue;
            for (var taking = ChipPick.TakeNear; taking <= 1f; taking += 0.05f)
            {
                var left = Vector3.Distance(pinch, ChipPick.Taken(rest, pinch, taking));
                Assert.That(left, Is.LessThanOrEqualTo(last + 1e-6f));
                last = left;
            }
        }

        // 手を戻す間にチップを伏せるのは、手に付けた後で、手が戻りきる前
        [Test]
        public void TheTakenChipIsHiddenWhileTheHandIsStillOnItsWayBack()
        {
            Assert.That(ChipPick.TakeHide, Is.GreaterThan(0f).And.LessThan(1f));
        }

        // 違うチップは、持ち上がったまま買い手の方へ出かけて止まり、元の所へ戻って卓へ下りる。合うチップの四分の一も出ない
        [Test]
        public void TheRefusedChipGoesOutPartWayAndComesBackToTheTable()
        {
            var rest = Spots[1];
            var start = ChipPick.Refused(rest, 1f, Vector3.forward, 0f);
            Assert.That(Vector3.Distance(rest + Vector3.up * ChipPick.Lift, start), Is.LessThan(1e-5f));
            var held = ChipPick.Refused(rest, 1f, Vector3.forward, ChipPick.RefuseOutSeconds + ChipPick.RefuseHold * 0.5f);
            Assert.That(Vector3.Distance(rest + Vector3.forward * ChipPick.RefuseOut + Vector3.up * ChipPick.Lift, held), Is.LessThan(1e-5f));
            Assert.That(ChipPick.RefuseOut, Is.LessThan(ChipPick.Offer * 0.25f));
            var down = ChipPick.Refused(rest, 1f, Vector3.forward, ChipPick.RefuseOutSeconds + ChipPick.RefuseHold + ChipPick.RefuseBackSeconds);
            Assert.That(Vector3.Distance(rest, down), Is.LessThan(1e-5f));
            var resting = ChipPick.Refused(rest, 1f, Vector3.forward, ChipPick.RefuseSeconds);
            Assert.That(Vector3.Distance(rest, resting), Is.LessThan(1e-5f));
        }

        // 持ち上がる前に押したチップも、卓の上を滑らずに、出る間に持ち上がりきる
        [Test]
        public void AChipPressedBeforeItRoseStillLiftsOnItsWayOut()
        {
            var rest = Spots[1];
            var start = ChipPick.Refused(rest, 0f, Vector3.forward, 0f);
            Assert.That(Vector3.Distance(rest, start), Is.LessThan(1e-5f));
            var held = ChipPick.Refused(rest, 0f, Vector3.forward, ChipPick.RefuseOutSeconds);
            Assert.That(Vector3.Distance(rest + Vector3.forward * ChipPick.RefuseOut + Vector3.up * ChipPick.Lift, held), Is.LessThan(1e-5f));
        }

        // 出かけてから戻るまで、チップは卓より下へ沈まず、元の所より手前へも来ない
        [Test]
        public void TheRefusedChipNeverSinksOrPassesItsPlace()
        {
            var rest = Spots[1];
            for (var t = 0f; t <= ChipPick.RefuseSeconds; t += 0.01f)
            {
                var at = ChipPick.Refused(rest, 1f, Vector3.forward, t) - rest;
                Assert.That(at.y, Is.GreaterThanOrEqualTo(-1e-6f).And.LessThanOrEqualTo(ChipPick.Lift + 1e-6f));
                Assert.That(at.z, Is.GreaterThanOrEqualTo(-1e-6f).And.LessThanOrEqualTo(ChipPick.RefuseOut + 1e-6f));
            }
        }
    }
}
