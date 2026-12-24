using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面8の朝の道の曲がりの並び。走った距離から道の向きと曲がりの強さと道の先の横の位置を出す</summary>
    public class RoadBendTests
    {
        const float First = 50f, Length = 150f, Gap = 30f, Degrees = 30f;
        const float Pitch = Length + Gap;

        /// <summary>DriveDirector の既定で農家を出し始める所から最後の曲がりの終わりまで。m</summary>
        const float Lead = 73f;

        /// <summary>DriveDirector の既定と同じ並び</summary>
        static RoadBend Bends()
        {
            return new RoadBend(First, Length, Gap, Degrees);
        }

        [Test]
        public void TheRoadIsStraightBeforeTheFirstBend()
        {
            var bend = Bends();
            Assert.AreEqual(0f, bend.Heading(0f), 1e-6f);
            Assert.AreEqual(0f, bend.Heading(First), 1e-6f);
            Assert.AreEqual(0f, bend.Curve(First * 0.5f), 1e-6f);
            Assert.IsFalse(bend.Closed);
            Assert.IsTrue(float.IsPositiveInfinity(bend.End), "繰り返している間は終わりが無い");
        }

        [Test]
        public void OneBendTurnsTheRoadByItsDegrees()
        {
            var bend = Bends();
            Assert.AreEqual(Degrees * 0.5f, bend.Heading(First + Length * 0.5f), 1e-4f, "真ん中で半分");
            Assert.AreEqual(Degrees, bend.Heading(First + Length), 1e-4f, "右へ曲がりきった");
            Assert.AreEqual(1.5f * Degrees / Length, bend.Curve(First + Length * 0.5f), 1e-5f, "真ん中がいちばん強い");
            Assert.AreEqual(0f, bend.Curve(First + 1e-3f), 1e-4f, "始めは曲がりの強さが0から上がる");
            Assert.AreEqual(0f, bend.Curve(First + Length - 1e-3f), 1e-4f, "終わりも0へ下がる");
        }

        [Test]
        public void TheGapBetweenBendsIsStraight()
        {
            var bend = Bends();
            Assert.AreEqual(Degrees, bend.Heading(First + Length + Gap * 0.5f), 1e-4f);
            Assert.AreEqual(0f, bend.Curve(First + Length + Gap * 0.5f), 1e-6f);
        }

        [Test]
        public void TheBendsGoRightLeftLeftRightAndComeBack()
        {
            var bend = Bends();
            Assert.AreEqual(Degrees, bend.Heading(First + Pitch), 1e-4f, "右");
            Assert.AreEqual(0f, bend.Heading(First + Pitch * 2f), 1e-4f, "左で戻る");
            Assert.AreEqual(-Degrees, bend.Heading(First + Pitch * 3f), 1e-4f, "もう一度左");
            Assert.AreEqual(0f, bend.Heading(First + Pitch * 4f), 1e-4f, "右で元の向き");
            Assert.AreEqual(Degrees, bend.Heading(First + Pitch * 5f), 1e-4f, "同じ並びを繰り返す");
            Assert.Greater(bend.Curve(First + Length * 0.5f), 0f);
            Assert.Less(bend.Curve(First + Pitch + Length * 0.5f), 0f);
            Assert.Less(bend.Curve(First + Pitch * 2f + Length * 0.5f), 0f);
            Assert.Greater(bend.Curve(First + Pitch * 3f + Length * 0.5f), 0f);
        }

        [Test]
        public void TheCurveIsTheSlopeOfTheHeading()
        {
            var bend = Bends();
            bend.Close(First + Pitch + 20f, Lead);
            const float step = 0.01f;
            for (var d = 5f; d < 520f; d += 7f)
            {
                var slope = (bend.Heading(d + step) - bend.Heading(d - step)) / (2f * step);
                Assert.AreEqual(slope, bend.Curve(d), 2e-3f, d + " m");
            }
        }

        [Test]
        public void ClosingInAGapMakesTheNextBendTheLast()
        {
            var bend = Bends();
            bend.Close(First + Length + 10f, Lead);
            Assert.IsTrue(bend.Closed);
            Assert.AreEqual(First + Pitch + Length, bend.End, 1e-4f, "2つ目の曲がりの終わり");
            Assert.AreEqual(0f, bend.Heading(bend.End), 1e-4f, "2つ目は左なので元の向きへ戻る");
            Assert.AreEqual(0f, bend.Heading(bend.End + 600f), 1e-4f, "その先は真っ直ぐ。繰り返しの曲がりは出ない");
            Assert.AreEqual(0f, bend.Curve(bend.End + Gap + Length * 0.5f), 1e-6f);
        }

        [Test]
        public void ClosingEarlyInABendMakesThatBendTheLast()
        {
            var bend = Bends();
            bend.Close(First + Pitch + 30f, Lead);
            Assert.AreEqual(First + Pitch + Length, bend.End, 1e-4f, "終わりまで120m残っているのでこの曲がりで終える");
        }

        [Test]
        public void ClosingLateInABendLeavesOneMoreBend()
        {
            var bend = Bends();
            bend.Close(First + Pitch + Length - 60f, Lead);
            Assert.AreEqual(First + Pitch * 2f + Length, bend.End, 1e-4f, "終わりまで60mしか残っていないので次の曲がりまで走る");
            Assert.AreEqual(-Degrees, bend.Heading(bend.End), 1e-4f);
            Assert.AreEqual(-Degrees, bend.Heading(bend.End + 600f), 1e-4f);
        }

        [Test]
        public void ClosingBeforeTheFirstBendLeavesOnlyThatBend()
        {
            var bend = Bends();
            bend.Close(10f, Lead);
            Assert.AreEqual(First + Length, bend.End, 1e-4f);
            Assert.AreEqual(Degrees, bend.Heading(bend.End), 1e-4f);
            Assert.AreEqual(Degrees, bend.Heading(First + Pitch * 3f), 1e-4f);
        }

        [Test]
        public void ClosingTwiceKeepsTheFirst()
        {
            var bend = Bends();
            bend.Close(10f, Lead);
            bend.Close(300f, Lead);
            Assert.AreEqual(First + Length, bend.End, 1e-4f);
        }

        [Test]
        public void ClosingDoesNotMoveTheRoadInSight()
        {
            // 区切りは車の後ろ70 mから前110 mまでに並ぶ。どこで終えてもこの間の道は横へ1 cmも動かない。
            // いちばん奥の区切りの奥の端は130 m先まで届く。そこは無くなる曲がりの始めに掛かるので動くが50 cmより小さい
            for (var at = 0f; at < First + Pitch * 4f; at += 9f)
            {
                var open = Bends();
                var closed = Bends();
                closed.Close(at, Lead);
                for (var z = -70f; z <= 110f; z += 10f)
                    Assert.AreEqual(open.Shift(at, at + z), closed.Shift(at, at + z), 0.01f, at + " mで終えた時の " + z + " m先");
                Assert.AreEqual(open.Shift(at, at + 130f), closed.Shift(at, at + 130f), 0.5f, at + " mで終えた時の130 m先");
            }
        }

        [Test]
        public void TheRoadAheadDoesNotShiftOnAStraightRoad()
        {
            var bend = Bends();
            Assert.AreEqual(0f, bend.Shift(0f, 40f), 1e-6f);
            Assert.AreEqual(0f, bend.Shift(40f, 10f), 1e-6f, "手前の位置も真後ろ");
        }

        [Test]
        public void TheRoadAheadSwingsTowardTheBend()
        {
            var bend = Bends();
            var right = bend.Shift(First, First + Length);
            Assert.Greater(right, 5f, "右の曲がりの先は右にある");
            Assert.Less(right, Length * Mathf.Tan(Degrees * Mathf.Deg2Rad));
            var left = bend.Shift(First + Pitch, First + Pitch + Length);
            Assert.AreEqual(-right, left, 1e-3f, "左の曲がりは同じ形で逆");
        }

        [Test]
        public void BehindARightBendTheRoadLiesToTheRight()
        {
            var bend = Bends();
            var back = bend.Shift(First + Length, First);
            Assert.Greater(back, 5f, "右へ曲がり終えた所から振り返ると、来た道は右後ろにある");
        }

        [Test]
        public void TheRoadAtTheCarAlwaysPointsAhead()
        {
            var bend = Bends();
            for (var d = 0f; d < 600f; d += 13f)
                Assert.AreEqual(0f, bend.Shift(d, d + 1f, 0.25f), 4e-3f, d + " m");
        }

        [Test]
        public void SmallerStepsGiveTheSamePlace()
        {
            var bend = Bends();
            Assert.AreEqual(bend.Shift(70f, 180f, 0.1f), bend.Shift(70f, 180f), 5e-3f);
        }
    }
}
