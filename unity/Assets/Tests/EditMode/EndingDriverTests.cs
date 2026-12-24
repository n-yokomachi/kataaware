using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>エンディングのハンドルの動き。止まっている間は動かず、走っている間は場面8の自動で走る帯と同じに動く</summary>
    public class EndingDriverTests
    {
        const float Drift = 2.5f;
        const float Rate = 0.045f;

        [Test]
        public void TheWheelStaysStraightWhileTheCarIsStill()
        {
            for (var s = 0f; s < 500f; s += 7.3f)
                Assert.AreEqual(0f, EndingDriver.Steer(false, s, Drift, Rate), s + "mの所");
        }

        [Test]
        public void TheWheelDriftsAsItDoesInTheDriveScene()
        {
            var most = 0f;
            for (var s = 0f; s < 2000f; s += 0.5f)
            {
                var now = EndingDriver.Steer(true, s, Drift, Rate);
                Assert.AreEqual(DriveDirector.AutoWheel(s, Drift, Rate), now, 1e-6f, s + "mの所");
                Assert.LessOrEqual(Mathf.Abs(now), Drift + 1e-4f, s + "mの所");
                most = Mathf.Max(most, Mathf.Abs(now));
            }
            Assert.Greater(most, 0.5f, "走っている間は動く");
        }

        [Test]
        public void NoWidthMeansNoDrift()
        {
            for (var s = 0f; s < 500f; s += 7.3f)
                Assert.AreEqual(0f, EndingDriver.Steer(true, s, 0f, Rate), 1e-6f, s + "mの所");
        }
    }
}
