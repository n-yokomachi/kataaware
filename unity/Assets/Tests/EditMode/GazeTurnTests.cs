using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>人の首と頭の回し方（PersonMotion.LevelTurn）</summary>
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
    }
}
