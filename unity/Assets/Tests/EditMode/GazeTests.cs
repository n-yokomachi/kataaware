using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>調べた物へ目を向ける角度（Gaze）。PlayerController の Yaw・Pitch と同じ取り方（+z が 0 で東回り、下が正）</summary>
    public class GazeTests
    {
        // 画面の高さから、真ん中より上へ何度かを出す。縦の画角 60 度なら、上の縁が 30 度、真ん中が 0 度、下の縁が -30 度
        [TestCase(0.5f, 0f)]
        [TestCase(1f, 30f)]
        [TestCase(0f, -30f)]
        public void RiseIsTheAngleAboveTheMiddleOfTheScreen(float y, float degrees)
        {
            Assert.AreEqual(degrees, Gaze.Rise(y, 60f), 1e-3f);
        }

        // 上の縁と真ん中の間の半分の高さは、角の半分より少し大きい（画面は平らなので、縁へ行くほど同じ角が広く写る）
        [Test]
        public void RiseGrowsWithTheHeightOnTheScreen()
        {
            var quarter = Gaze.Rise(0.75f, 60f);
            Assert.That(quarter, Is.GreaterThan(15f).And.LessThan(30f));
            Assert.That(Gaze.Rise(0.8f, 60f), Is.GreaterThan(quarter));
        }

        // 看板の真下の所へ目を向けると、看板は真ん中から決めた角だけ上に見える。左右の向きは看板と同じ
        [TestCase(2.5f, 1.2f, 18f)]
        [TestCase(4f, -0.3f, 12f)]
        [TestCase(1.5f, 2.0f, 20f)]
        public void LookingUnderPutsTheTargetThatManyDegreesAboveTheMiddle(float far, float high, float degrees)
        {
            var eye = new Vector3(1f, 1.6f, -2f);
            var target = eye + new Vector3(far * 0.6f, high, far * 0.8f);
            var under = Gaze.Under(eye, target, degrees);
            var to = Gaze.Angles(eye, target);
            var at = Gaze.Angles(eye, under);
            Assert.AreEqual(to.x, at.x, 1e-3f, "左右の向きが変わった");
            // 上下の角は下向きが正。看板は目を向けた所より degrees 度だけ上
            Assert.AreEqual(degrees, at.y - to.y, 1e-3f);
            Assert.AreEqual(target.x, under.x, 1e-5f);
            Assert.AreEqual(target.z, under.z, 1e-5f);
        }

        // 真上や真下にある物は、向ける先を変えない
        [Test]
        public void LookingUnderSomethingStraightOverheadKeepsTheTarget()
        {
            var eye = new Vector3(0f, 1.6f, 0f);
            var target = new Vector3(0f, 4f, 0f);
            Assert.AreEqual(target, Gaze.Under(eye, target, 15f));
        }

        /// <summary>eye から look へ目を向けた時に、point が見える画面の高さ（下の縁が 0、上の縁が 1）。左右の向きが look と同じ所だけ</summary>
        static float Seen(Vector3 eye, Vector3 look, Vector3 point, float fov)
        {
            // 上下の角は下向きが正
            var up = Gaze.Angles(eye, look).y - Gaze.Angles(eye, point).y;
            return 0.5f + Mathf.Tan(up * Mathf.Deg2Rad) / (2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
        }

        // 枠の上の空き（画面の高さ 0.70 から 0.97）に収まる看板は、下の縁が空きの下の縁に見える。上の縁は空きの内
        [Test]
        public void ASignThatFitsAboveTheFrameSitsOnItsTopEdge()
        {
            var eye = new Vector3(0f, 1.6f, 0f);
            var board = new Bounds(new Vector3(0f, 2.22f, 4f), new Vector3(1.86f, 0.93f, 0.02f));
            var look = Gaze.Between(eye, board, 0.70f, 0.97f, 60f);
            Assert.AreEqual(0.70f, Seen(eye, look, board.center + Vector3.down * board.extents.y, 60f), 1e-3f);
            Assert.That(Seen(eye, look, board.center + Vector3.up * board.extents.y, 60f), Is.LessThan(0.97f));
            Assert.AreEqual(board.center.x, look.x, 1e-5f);
            Assert.AreEqual(board.center.z, look.z, 1e-5f);
        }

        // すぐ前の看板は空きより高く見える。真ん中を空きの真ん中に見せて、上と下をはみ出させる
        [Test]
        public void ASignTooTallForTheSpaceAboveTheFrameIsCentredInIt()
        {
            var eye = new Vector3(0f, 1.6f, 0f);
            var board = new Bounds(new Vector3(0f, 2.22f, 1.5f), new Vector3(1.86f, 0.93f, 0.02f));
            var look = Gaze.Between(eye, board, 0.70f, 0.97f, 60f);
            var middle = (Gaze.Rise(0.70f, 60f) + Gaze.Rise(0.97f, 60f)) * 0.5f;
            Assert.AreEqual(middle, Gaze.Angles(eye, look).y - Gaze.Angles(eye, board.center).y, 1e-3f);
            Assert.That(Seen(eye, look, board.center + Vector3.down * board.extents.y, 60f), Is.LessThan(0.70f));
            Assert.That(Seen(eye, look, board.center + Vector3.up * board.extents.y, 60f), Is.GreaterThan(0.97f));
        }

        // 上の縁を空きの上の縁に見せた時の下の縁の高さ。遠い看板は空きの下の縁より上に収まり、すぐ前の看板は下へはみ出す。
        // 空きの下の縁をそこまで下げると、看板はちょうど収まる（訳の枠を下げて空きを広げる幅を、この高さから決める）
        [Test]
        public void TheFootOfASignTellsHowFarTheFrameMustDrop()
        {
            var eye = new Vector3(0f, 1.6f, 0f);
            var far = new Bounds(new Vector3(0f, 2.22f, 4f), new Vector3(1.86f, 0.93f, 0.02f));
            var near = new Bounds(new Vector3(0f, 2.22f, 1.5f), new Vector3(1.86f, 0.93f, 0.02f));
            Assert.That(Gaze.Foot(eye, far, 0.97f, 60f), Is.GreaterThan(0.70f));
            var foot = Gaze.Foot(eye, near, 0.97f, 60f);
            Assert.That(foot, Is.LessThan(0.70f));
            var look = Gaze.Between(eye, near, foot, 0.97f, 60f);
            Assert.AreEqual(foot, Seen(eye, look, near.center + Vector3.down * near.extents.y, 60f), 1e-3f);
            Assert.AreEqual(0.97f, Seen(eye, look, near.center + Vector3.up * near.extents.y, 60f), 1e-3f);
        }

        // 画面の高さから向きの角（Rise）、向きの角から画面の高さ（Height）。行って戻ると元の高さ
        [Test]
        public void HeightUndoesRise()
        {
            foreach (var y in new[] { 0.1f, 0.5f, 0.76f, 0.97f })
                Assert.AreEqual(y, Gaze.Height(Gaze.Rise(y, 60f), 60f), 1e-5f);
        }

        [Test]
        public void StraightAheadIsZero()
        {
            var a = Gaze.Angles(Vector3.zero, new Vector3(0f, 0f, 5f));
            Assert.AreEqual(0f, a.x, 1e-3f);
            Assert.AreEqual(0f, a.y, 1e-3f);
        }

        [Test]
        public void EastIsNinetyAndUpIsNegative()
        {
            var east = Gaze.Angles(Vector3.zero, new Vector3(3f, 0f, 0f));
            Assert.AreEqual(90f, east.x, 1e-3f);
            var up = Gaze.Angles(Vector3.zero, new Vector3(0f, 2f, 2f));
            Assert.AreEqual(-45f, up.y, 1e-3f, "見上げるのは負");
            var down = Gaze.Angles(Vector3.zero, new Vector3(0f, -1f, 1f));
            Assert.AreEqual(45f, down.y, 1e-3f, "見下ろすのは正");
        }

        /// <summary>目の置き場から見て、向きの真ん中に target が来ているか（度のずれ）</summary>
        static float Miss(Vector3 foot, float bodyYaw, Vector3 eye, Vector2 a, Vector3 target)
        {
            var at = foot + Quaternion.Euler(0f, bodyYaw, 0f) * eye;
            var forward = Quaternion.Euler(a.y, a.x, 0f) * Vector3.forward;
            return Vector3.Angle(forward, target - at);
        }

        [Test]
        public void TurningTheBodyCarriesTheEyeAndStillCentresTheThing()
        {
            // 目は体の前へ 0.22 m。真横の近い物は、今の目の置き場から測った向きへ回すと、目が回ったぶん外れる
            var foot = Vector3.zero;
            var eye = new Vector3(0f, 1.6f, 0.22f);
            var target = new Vector3(0.8f, 1.1f, 0f);
            var a = Gaze.Toward(foot, 0f, true, eye, target);
            Assert.That(Miss(foot, a.x, eye, a, target), Is.LessThan(0.05f), "体を回したあとの目から見て真ん中に来る");
            var once = Gaze.Angles(foot + eye, target);
            Assert.That(Miss(foot, once.x, eye, once, target), Is.GreaterThan(1f), "今の目の置き場から測ると外れる");
        }

        [Test]
        public void SeatedTheEyeStaysWhereTheBodyPutsIt()
        {
            // 座っていて首だけ振るなら、目の置き場は体の向きのまま動かない
            var foot = new Vector3(1f, 0f, 2f);
            var eye = new Vector3(0f, 1.1f, 0.22f);
            var target = new Vector3(-0.5f, 0.8f, 2.6f);
            var a = Gaze.Toward(foot, 30f, false, eye, target);
            Assert.That(Miss(foot, 30f, eye, a, target), Is.LessThan(0.05f));
        }

        [Test]
        public void BlendTakesTheShortWayRound()
        {
            var mid = Gaze.Blend(new Vector2(350f, 0f), new Vector2(10f, 20f), 0.5f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, mid.x), 1e-3f, "350 度から 10 度へは 0 度を通る");
            Assert.AreEqual(10f, mid.y, 1e-3f);
            var end = Gaze.Blend(new Vector2(350f, 0f), new Vector2(10f, 20f), 2f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(end.x, 10f), 1e-3f, "寄せすぎない");
        }

        [Test]
        public void ChaseClosesMostOfTheGapInOneLag()
        {
            var now = new Vector2(0f, 0f);
            var want = new Vector2(10f, -10f);
            var step = Gaze.Chase(now, want, 0.12f, 0.12f);
            Assert.AreEqual(10f * (1f - Mathf.Exp(-1f)), step.x, 1e-3f);
            for (var i = 0; i < 60; i++) now = Gaze.Chase(now, want, 1f / 60f, 0.12f);
            Assert.AreEqual(10f, now.x, 0.01f, "一秒追えば追い付く");
            Assert.AreEqual(-10f, now.y, 0.01f);
        }

        [Test]
        public void ChaseWithNoLagSnaps()
        {
            var want = new Vector2(33f, 4f);
            Assert.AreEqual(want, Gaze.Chase(Vector2.zero, want, 0.016f, 0f));
        }

        // 目を向ける動きは端でじわりと動き出し、じわりと止まる。速さも加速も端で 0
        [Test]
        public void EaseStartsAndStopsGently()
        {
            Assert.AreEqual(0f, Gaze.Ease(0f), 1e-6f);
            Assert.AreEqual(1f, Gaze.Ease(1f), 1e-6f);
            Assert.AreEqual(0.5f, Gaze.Ease(0.5f), 1e-6f);
            Assert.AreEqual(0f, Gaze.Ease(-1f), 1e-6f);
            Assert.AreEqual(1f, Gaze.Ease(2f), 1e-6f);
            const float h = 1e-3f;
            Assert.Less(Gaze.Ease(h) / h, 1e-4f, "動き出しの速さは 0 に近い");
            Assert.Less((1f - Gaze.Ease(1f - h)) / h, 1e-4f, "止まりの速さは 0 に近い");
            // 三次（SmoothStep）より出だしがゆるい
            Assert.Less(Gaze.Ease(0.1f), Mathf.SmoothStep(0f, 1f, 0.1f));
            for (var k = 0f; k < 1f; k += 0.05f) Assert.LessOrEqual(Gaze.Ease(k), Gaze.Ease(k + 0.05f), "戻らない");
        }

        [Test]
        public void TurningTowardSomethingTakesAboutASecond()
        {
            Assert.AreEqual(1f, PlayerController.FaceSeconds, 1e-6f, "0.3 秒は速すぎると差し戻された");
        }

        [Test]
        public void EaseIsFastestInTheMiddle()
        {
            const float h = 1e-3f;
            var middle = (Gaze.Ease(0.5f + h) - Gaze.Ease(0.5f - h)) / (2f * h);
            Assert.AreEqual(Gaze.EasePeak, middle, 1e-3f);
            for (var k = 0.05f; k < 1f; k += 0.05f)
                Assert.LessOrEqual((Gaze.Ease(k + h) - Gaze.Ease(k - h)) / (2f * h), Gaze.EasePeak + 1e-3f);
        }

        [Test]
        public void AWideTurnTakesLongerSoItNeverSpins()
        {
            // 170度を1秒で回ると、いちばん速い所は毎秒319度になる。毎秒130度までに抑える
            var seconds = Gaze.Seconds(170f, 130f, 1f);
            Assert.AreEqual(170f * Gaze.EasePeak / 130f, seconds, 1e-4f);
            Assert.LessOrEqual(170f * Gaze.EasePeak / seconds, 130f + 1e-3f);
            Assert.AreEqual(seconds, Gaze.Seconds(-170f, 130f, 1f), 1e-4f, "左へ回る時も同じ");
            Assert.AreEqual(1f, Gaze.Seconds(62f, 130f, 1f), 1e-6f, "小さく回る時は元の秒のまま");
            Assert.AreEqual(1f, Gaze.Seconds(170f, 0f, 1f), 1e-6f, "上限が無ければ元の秒");
        }

        [Test]
        public void TheStartingHeadingComesNoCloserThanTheLimit()
        {
            // 声の主が右170度にいる。体の向きを、声の主の左62度の所まで近づける
            Assert.AreEqual(108f, Gaze.Near(0f, 170f, 62f), 1e-4f);
            // 声の主の右側にいた時は、右側のまま
            Assert.AreEqual(-108f, Gaze.Near(0f, -170f, 62f), 1e-4f);
            // もう内にいれば動かさない（座って始まる記憶の21度）
            Assert.AreEqual(10f, Gaze.Near(10f, 31f, 62f), 1e-4f);
            // 360度の境をまたいでも近い方で測る
            Assert.AreEqual(62f, Mathf.Abs(Mathf.DeltaAngle(Gaze.Near(350f, 120f, 62f), 120f)), 1e-3f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(Gaze.Near(350f, 20f, 62f), 350f), 1e-4f);
        }

        [Test]
        public void ALongFrameMovesTheTurnOnlyByTheLimit()
        {
            Assert.AreEqual(1f / 60f, Gaze.Step(1f / 60f), 1e-6f);
            Assert.AreEqual(Gaze.StepMost, Gaze.Step(0.333f), 1e-6f);
            Assert.AreEqual(0f, Gaze.Step(-0.1f), 1e-6f);
        }

        [Test]
        public void AMovingTargetNeverTurnsTheEyeFasterThanTheLimit()
        {
            // 360度の境をまたいで右へ10度の所へ、1フレームに2度まで
            var now = Gaze.Reach(new Vector2(350f, 0f), new Vector2(0f, 0f), 2f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(352f, now.x), 1e-4f);
            Assert.AreEqual(0f, now.y, 1e-4f);
            // 上限の内なら、そこまで回る
            Assert.AreEqual(new Vector2(1f, 1f), Gaze.Reach(Vector2.zero, new Vector2(1f, 1f), 2f));
            // 左右と上下は合わせた角度で測る
            var slant = Gaze.Reach(Vector2.zero, new Vector2(30f, 40f), 5f);
            Assert.AreEqual(3f, slant.x, 1e-4f);
            Assert.AreEqual(4f, slant.y, 1e-4f);
            Assert.AreEqual(5f, Gaze.Apart(Vector2.zero, slant), 1e-4f);
            Assert.AreEqual(10f, Gaze.Apart(new Vector2(350f, 0f), new Vector2(0f, 0f)), 1e-4f);
        }

        [Test]
        public void ASmallMoveInsideTheSlackLeavesTheEyeStill()
        {
            var now = new Vector2(350f, 2f);
            Assert.AreEqual(now, Gaze.Slack(now, new Vector2(350.5f, 2.3f), 0.9f), "内なら動かさない");
            // 360度の境をまたいで右へ10度。0.9度だけ手前まで
            var to = Gaze.Slack(now, new Vector2(0f, 2f), 0.9f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(359.1f, to.x), 1e-3f);
            Assert.AreEqual(2f, to.y, 1e-4f);
            // 左右と上下は合わせた角度で測る
            var slant = Gaze.Slack(Vector2.zero, new Vector2(3f, 4f), 1f);
            Assert.AreEqual(1f, Gaze.Apart(slant, new Vector2(3f, 4f)), 1e-4f);
            Assert.AreEqual(new Vector2(3f, 4f), Gaze.Slack(Vector2.zero, new Vector2(3f, 4f), 0f), "余りが 0 なら行き先そのもの");
        }

        // 立っている相手の頭の揺れに目が付いて行くと、背景のほうが揺れて見える
        [Test]
        public void TheEyeDoesNotFollowASwayingHead()
        {
            var body = new GameObject("GazeTests.Player");
            var target = new GameObject("GazeTests.Target");
            try
            {
                var player = body.AddComponent<PlayerController>();
                // 正面 1.5 m の、目の高さにいる相手
                var home = new Vector3(0.4f, PlayerController.StandingEyeHeight, 1.5f);
                target.transform.position = home;
                var seconds = player.Follow(target.transform, Vector3.zero, 0.3f);
                var steer = typeof(PlayerController).GetMethod("Steer", BindingFlags.Instance | BindingFlags.NonPublic);
                for (var t = 0f; t < seconds + 0.2f; t += 1f / 60f) steer.Invoke(player, new object[] { 1f / 60f });
                var settled = new Vector2(player.Yaw, player.Pitch);

                // 頭が左右に 1.5 cm、上下に 0.5 cm 揺れる（1.5 m 先で 0.6 度）
                for (var i = 0; i < 300; i++)
                {
                    target.transform.position = home + new Vector3(0.015f * Mathf.Sin(i * 0.05f), 0.005f * Mathf.Cos(i * 0.031f), 0f);
                    steer.Invoke(player, new object[] { 1f / 60f });
                    Assert.AreEqual(0f, Gaze.Apart(settled, new Vector2(player.Yaw, player.Pitch)), 1e-4f, i + "フレーム目");
                }

                // 相手が横へ 1 m 歩けば付いて行く。遅れは余りの度まで
                for (var i = 0; i < 240; i++)
                {
                    target.transform.position = home + new Vector3(Mathf.Min(1f, i / 120f), 0f, 0f);
                    steer.Invoke(player, new object[] { 1f / 60f });
                }
                Assert.IsTrue(player.Facing, "追い続けている");
                var want = Gaze.Angles(body.transform.position + Vector3.up * PlayerController.StandingEyeHeight, target.transform.position);
                Assert.Greater(Gaze.Apart(settled, new Vector2(player.Yaw, player.Pitch)), 20f, "歩いた相手へ目が回る");
                Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(player.Yaw, want.x)), PlayerController.FollowSlack + 0.1f, "相手は真ん中の近くに居る");
            }
            finally
            {
                Object.DestroyImmediate(body);
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void FollowingNeverTurnsTheEyeFasterThanItsRate()
        {
            var body = new GameObject("GazeTests.Player");
            var target = new GameObject("GazeTests.Target");
            try
            {
                var player = body.AddComponent<PlayerController>();
                // 右後ろ108度の、目の高さにいる相手
                target.transform.position = new Vector3(3f, PlayerController.StandingEyeHeight, -1f);
                var seconds = player.Follow(target.transform, Vector3.zero, 1f, 130f);
                Assert.AreEqual(Gaze.Seconds(108.435f, 130f, 1f), seconds, 1e-2f, "大きく回る時は秒が延びる");

                var steer = typeof(PlayerController).GetMethod("Steer", BindingFlags.Instance | BindingFlags.NonPublic);
                var was = new Vector2(player.Yaw, player.Pitch);
                for (var i = 0; i < 400; i++)
                {
                    // 最初は記憶の舞台を替えた直後の長いフレーム。途中で相手が反対側へ跳ぶ
                    var dt = i == 0 ? 0.333f : 1f / 60f;
                    if (i == 40) target.transform.position = new Vector3(-3f, PlayerController.StandingEyeHeight, -1f);
                    steer.Invoke(player, new object[] { dt });
                    var now = new Vector2(player.Yaw, player.Pitch);
                    Assert.LessOrEqual(Gaze.Apart(was, now), 130f * Gaze.Step(dt) + 0.01f, i + "フレーム目");
                    was = now;
                }
                Assert.IsTrue(player.Facing, "向き終えた後も追い続ける");
                Assert.AreEqual(0f, Mathf.DeltaAngle(player.Yaw, -108.435f), 1f, "最後は相手の方を向く");
            }
            finally
            {
                Object.DestroyImmediate(body);
                Object.DestroyImmediate(target);
            }
        }
    }
}
