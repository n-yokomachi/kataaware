using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面8の車の計器の針が指す所。速さとエンジンの回り具合から速度計と回転計の割合を出す</summary>
    public class DriveDialsTests
    {
        const float Frame = 1f / 60f;

        static void Run(DriveDials dials, float seconds, float speed, float pace, float pedal, float engine)
        {
            for (var t = 0f; t < seconds - 1e-4f; t += Frame) dials.Tick(Frame, speed, pace, pedal, engine);
        }

        [Test]
        public void TheSpeedNeedleSettlesOnTheSpeed()
        {
            var dials = new DriveDials();
            Run(dials, 3f, 26.8f, 1f, 0f, 1f);
            Assert.AreEqual(0.5f, dials.Speed, 2e-3f, "26.8m/sは盤の真ん中");
            Run(dials, 3f, 0f, 0f, 0f, 1f);
            Assert.AreEqual(0f, dials.Speed, 2e-3f, "止まると0へ戻る");
        }

        [Test]
        public void TheRevNeedleRestsWithTheEngineOffAndIdlesWithItOn()
        {
            Assert.AreEqual(0f, DriveDials.RevOf(1f, 1f, 0f), 1e-6f, "エンジンが止まっていれば0");
            Assert.AreEqual(DriveDials.IdleRev, DriveDials.RevOf(0f, 0f, 1f), 1e-6f, "掛かっていて止まっていればアイドリングの所");
            Assert.AreEqual(DriveDials.CruiseRev, DriveDials.RevOf(1f, 0f, 1f), 1e-6f, "帯の速さで走っている所");
        }

        [Test]
        public void TheRevNeedleRisesWithSpeedAndGas()
        {
            Assert.Greater(DriveDials.RevOf(0.5f, 0f, 1f), DriveDials.RevOf(0.2f, 0f, 1f), "速いほど高い");
            Assert.Greater(DriveDials.RevOf(0.5f, 1f, 1f), DriveDials.RevOf(0.5f, 0f, 1f), "アクセルを踏むと上がる");
            Assert.AreEqual(DriveDials.RevOf(0.5f, 0f, 1f), DriveDials.RevOf(0.5f, -1f, 1f), 1e-6f, "ブレーキでは上がらない");
            Assert.AreEqual(DriveDials.RevOf(DriveDials.PaceMost, 0f, 1f), DriveDials.RevOf(9f, 0f, 1f), 1e-6f, "上限より速くても上がらない");
            Assert.LessOrEqual(DriveDials.RevOf(9f, 1f, 1f), 1f, "振り切らない");
        }

        [Test]
        public void StartingTheEngineFlaresTheNeedleOnce()
        {
            var dials = new DriveDials();
            dials.Fire();
            var peak = 0f;
            for (var t = 0f; t < 4f; t += Frame)
            {
                dials.Tick(Frame, 0f, 0f, 0f, 1f);
                peak = Mathf.Max(peak, dials.Rev);
            }
            Assert.Greater(peak, DriveDials.IdleRev + 0.05f, "掛かった瞬間に一度上がる");
            Assert.AreEqual(DriveDials.IdleRev, dials.Rev, 2e-3f, "アイドリングの所へ落ち着く");
        }

        [Test]
        public void TheNeedlesMoveWithoutAJump()
        {
            var dials = new DriveDials();
            dials.Fire();
            var speed = 0f;
            var rev = 0f;
            for (var i = 0; i < 240; i++)
            {
                // 60フレーム目でアクセルを踏んで120フレーム目で離す。速さは踏んでいる1秒の間に上がる
                var run = Mathf.Clamp01((i - 60) / 60f);
                dials.Tick(Frame, 13.75f * run, 1.25f * run, i >= 60 && i < 120 ? 1f : 0f, 1f);
                Assert.Less(Mathf.Abs(dials.Speed - speed), 0.05f, i + "フレーム目の速度計");
                Assert.Less(Mathf.Abs(dials.Rev - rev), 0.05f, i + "フレーム目の回転計");
                speed = dials.Speed;
                rev = dials.Rev;
            }
        }

        [Test]
        public void SnapPutsTheNeedlesOnTheValue()
        {
            var dials = new DriveDials();
            dials.Fire();
            dials.Snap(16f, 1f, 0f, 1f);
            Assert.AreEqual(GaugeNeedle.OfSpeed(16f), dials.Speed, 1e-6f);
            Assert.AreEqual(DriveDials.CruiseRev, dials.Rev, 1e-6f);
            dials.Tick(Frame, 16f, 1f, 0f, 1f);
            Assert.AreEqual(DriveDials.CruiseRev, dials.Rev, 1e-4f, "掛かった瞬間の上乗せは残っていない");
        }

        [Test]
        public void AStoppedClockKeepsTheNeedles()
        {
            var dials = new DriveDials();
            dials.Snap(16f, 1f, 0f, 1f);
            dials.Tick(0f, 0f, 0f, 0f, 0f);
            Assert.AreEqual(GaugeNeedle.OfSpeed(16f), dials.Speed, 1e-6f);
            Assert.AreEqual(DriveDials.CruiseRev, dials.Rev, 1e-6f);
        }
    }
}
