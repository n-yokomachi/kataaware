using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>場面8の対向車。こちらが速さを落としても対向車は帯の速さから決まる自分の速さで来続ける</summary>
    public class DriveOncomingTests
    {
        /// <summary>BuildDrive.OncomingRate と同じ</summary>
        const float Rate = 2.2f;
        /// <summary>夜の高速の帯の速さ。m/s</summary>
        const float Cruise = 28f;

        [Test]
        public void TheClosingSpeedIsTheSumOfBothCars()
        {
            // こちらが止まっていても対向車は自分の速さで来る。帯の速さで走っている間は走った距離に倍率を掛けた分と同じになる
            foreach (var speed in new[] { 0f, 7f, 14f, 28f, 35f })
            {
                var closing = speed * Rate + DriveWorld.Gain(Rate, Cruise, speed, 1f);
                Assert.AreEqual(speed + (Rate - 1f) * Cruise, closing, 1e-3f, "こちらが " + speed + " m/s の時");
            }
        }

        [Test]
        public void NothingIsAddedWithoutABandSpeed()
        {
            Assert.AreEqual(0f, DriveWorld.Gain(Rate, 0f, 10f, 1f), 1e-6f, "帯の速さを渡していない時は走った距離だけで流れる");
            Assert.AreEqual(0f, DriveWorld.Gain(Rate, -1f, 10f, 1f), 1e-6f);
        }

        [Test]
        public void ARateOfOneAddsNothing()
        {
            Assert.AreEqual(0f, DriveWorld.Gain(1f, Cruise, 0f, 1f), 1e-6f, "道と同じ速さで流す対向車は自分では進まない");
        }
    }
}
