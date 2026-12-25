using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>人の首と頭の回し方（PersonMotion.LevelTurn）と、一こまに回す角（PersonMotion.GazeStep）</summary>
    public class GazeTurnTests
    {
        /// <summary>横 yaw 度（右が正）、縦 pitch 度（下が正）の向き</summary>
        static Vector3 Way(float yaw, float pitch)
        {
            return Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
        }

        // 下を向いた顔を横へ向けても、頭が横へ倒れない
        [Test]
        public void TurningALoweredFaceSidewaysKeepsTheHeadLevel()
        {
            var from = Way(0f, 30f);
            var to = Way(46f, 30f);
            var turn = PersonMotion.LevelTurn(from, to, Vector3.up);
            Assert.That(Vector3.Distance(turn * from, to), Is.LessThan(1e-3f), "向ける先へ届く");
            Assert.That((turn * Vector3.right).y, Is.EqualTo(0f).Within(0.01f), "横へ倒れない");
            var shortest = Quaternion.FromToRotation(from, to);
            Assert.That(Mathf.Abs((shortest * Vector3.right).y), Is.GreaterThan(0.1f), "一番短い回り方では倒れる");
        }

        [Test]
        public void NoddingKeepsTheSidesStill()
        {
            var from = Way(0f, 10f);
            var to = Way(0f, 40f);
            var turn = PersonMotion.LevelTurn(from, to, Vector3.up);
            Assert.That(Vector3.Distance(turn * from, to), Is.LessThan(1e-3f), "向ける先へ届く");
            Assert.That(Vector3.Distance(turn * Vector3.right, Vector3.right), Is.LessThan(1e-3f), "上下だけなら左右の軸は動かない");
        }

        // 真上や真下を向いた顔は横の向きが決まらない。それでも向ける先へ届く
        [Test]
        public void AFaceAlongTheUpAxisStillTurns()
        {
            var to = Way(20f, 10f);
            foreach (var from in new[] { Vector3.up, Vector3.down })
            {
                var got = PersonMotion.LevelTurn(from, to, Vector3.up) * from;
                Assert.IsFalse(float.IsNaN(got.x) || float.IsNaN(got.y) || float.IsNaN(got.z), "NaN が出た");
                Assert.That(Vector3.Distance(got, to), Is.LessThan(1e-3f));
            }
        }

        // 止まった顔は、一こまで上限の速さにならない
        [Test]
        public void TheFirstTickStartsGently()
        {
            foreach (var gap in new[] { 1f, 10f, 55f, 120f })
                Assert.That(PersonMotion.GazeStep(gap, 0f), Is.GreaterThan(0f).And.LessThanOrEqualTo(PersonMotion.GazeGain), "残り " + gap);
        }

        [Test]
        public void NoTickPassesTheLimitOrTheGap()
        {
            for (var gap = 0f; gap <= 120f; gap += 0.5f)
                for (var last = 0f; last <= PersonMotion.GazePerTick; last += 1f)
                {
                    var step = PersonMotion.GazeStep(gap, last);
                    Assert.That(step, Is.InRange(0f, PersonMotion.GazePerTick), "残り " + gap + "、前のこま " + last);
                    Assert.That(step, Is.LessThanOrEqualTo(gap), "残り " + gap + "、前のこま " + last);
                }
        }

        [Test]
        public void AWideTurnSettlesWithinEightTicks()
        {
            float left = 55f, pace = 0f;
            for (var i = 0; i < 8; i++)
            {
                pace = PersonMotion.GazeStep(left, pace);
                left -= pace;
                Assert.That(left, Is.GreaterThanOrEqualTo(0f), i + " こま目。行き過ぎた");
            }
            Assert.That(left, Is.LessThanOrEqualTo(0.01f), "向き切らない");
        }

        [Test]
        public void TheLastTicksSlowDown()
        {
            var most = 5f * PersonMotion.GazeBrake + PersonMotion.GazeCreep;
            Assert.That(PersonMotion.GazeStep(5f, 15f), Is.GreaterThan(0f).And.LessThanOrEqualTo(most + 1e-4f));
            Assert.That(PersonMotion.GazeStep(0f, 15f), Is.EqualTo(0f), "向き切っていれば回さない");
        }
    }
}
