using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面8の朝の道の車の動き。ペダルとハンドルから速さと道の上の位置を出す</summary>
    public class ManualDriveTests
    {
        const float Step = 0.02f;

        /// <summary>轍のある道の中心。車はここから走り出す</summary>
        const float Centre = 1.75f;

        /// <summary>DriveDirector の既定と同じ値。帯の速さは朝靄の未舗装路の11m/s。half は道の幅と車の幅の差の半分</summary>
        static DriveTune Tune()
        {
            return new DriveTune
            {
                cruise = 11f,
                top = 13.75f,
                creep = 2.5f,
                gas = 2.4f,
                brake = 6.5f,
                coast = 0.9f,
                turn = 2.5f,
                yaw = 9f,
                align = 6f,
                swing = 7f,
                centre = Centre,
                half = DriveDirector.TrackHalf,
                verge = 0.5f,
                drag = 0.5f,
                slip = 0.7f,
            };
        }

        static ManualDrive Start()
        {
            var car = new ManualDrive();
            car.Reset(11f, Centre);
            return car;
        }

        /// <summary>seconds 秒の間、同じ入力を踏み続ける</summary>
        static void Hold(ManualDrive car, float seconds, float pedal, float steer)
        {
            Hold(car, seconds, pedal, steer, Tune());
        }

        static void Hold(ManualDrive car, float seconds, float pedal, float steer, DriveTune tune)
        {
            for (var t = 0f; t < seconds - 1e-4f; t += Step) car.Tick(Step, pedal, steer, tune);
        }

        [Test]
        public void TheBandStartsAtItsSpeedOnItsOwnLine()
        {
            var car = Start();
            Assert.AreEqual(11f, car.Speed, 1e-6f);
            Assert.AreEqual(Centre, car.Lateral, 1e-6f, "轍のある道の真ん中から始まる");
            Assert.AreEqual(0f, car.Heading, 1e-6f);
            Assert.AreEqual(1f, car.Rumble, 1e-6f, "帯の頭の位置は揺れが増えない幅の内側");
        }

        /// <summary>切りきったまま走って揺れが増え始めた時に道の中心からどれだけ動いていたか</summary>
        static float RoomBeforeTheRumble(float steer)
        {
            var car = Start();
            var tune = Tune();
            for (var t = 0f; t < 20f && car.Rumble <= 1f; t += Step) car.Tick(Step, 1f, steer, tune);
            Assert.Greater(car.Rumble, 1f, "道の外へ出れば揺れが増える");
            return Mathf.Abs(car.Lateral - Centre);
        }

        [Test]
        public void TheRumbleBeginsEquallyFarOnBothSides()
        {
            var left = RoomBeforeTheRumble(-1f);
            var right = RoomBeforeTheRumble(1f);
            Assert.AreEqual(left, right, 1e-3f, "左右のどちらへも同じだけ動いた所で揺れが増え始める");
            Assert.Greater(left, 1.3f, "車体が轍のある道からはみ出すまでは揺れが増えない");
        }

        [Test]
        public void ThePedalReadIsKept()
        {
            var car = Start();
            car.Tick(Step, 0.8f, 0f, Tune());
            Assert.AreEqual(0.8f, car.Pedal, 1e-6f);
            car.Tick(Step, 0.1f, 0f, Tune());
            Assert.AreEqual(0f, car.Pedal, 1e-6f, "遊びの内は踏んでいないと読む");
            car.Tick(Step, -3f, 0f, Tune());
            Assert.AreEqual(-1f, car.Pedal, 1e-6f);
            car.Reset(11f);
            Assert.AreEqual(0f, car.Pedal, 1e-6f);
        }

        [Test]
        public void WithNoPedalTheCarSlowsToACrawlAndKeepsMoving()
        {
            var car = Start();
            Hold(car, 5f, 0f, 0f);
            Assert.AreEqual(11f - 0.9f * 5f, car.Speed, 0.05f, "何も踏まなければゆっくり落ちる");
            Hold(car, 30f, 0f, 0f);
            Assert.AreEqual(2.5f, car.Speed, 1e-4f, "止まりはしない");
            Assert.AreEqual(0f, car.Halted, 1e-6f);
        }

        [Test]
        public void TheGasRaisesTheSpeedUpToTheTop()
        {
            var car = Start();
            Hold(car, 0.5f, 1f, 0f);
            Assert.AreEqual(11f + 2.4f * 0.5f, car.Speed, 0.05f);
            Assert.Greater(car.Surge, 0f, "加速している");
            Hold(car, 10f, 1f, 0f);
            Assert.AreEqual(13.75f, car.Speed, 1e-4f, "上限で止まる");
            Assert.AreEqual(10.5f, car.Gassed, 0.05f, "踏んだ秒を数える");
        }

        [Test]
        public void TheBrakeStopsTheCarAndHoldingItCountsTheHalt()
        {
            var car = Start();
            Hold(car, 1f, -1f, 0f);
            Assert.AreEqual(11f - 6.5f, car.Speed, 0.05f);
            Assert.Less(car.Surge, 0f, "減速している");
            Assert.AreEqual(0f, car.Halted, 1e-6f, "まだ動いている");
            Hold(car, 1f, -1f, 0f);
            Assert.AreEqual(0f, car.Speed, 1e-6f);
            Hold(car, 1f, -1f, 0f);
            Assert.Greater(car.Halted, 0.9f, "踏んだまま止まっている秒");
        }

        [Test]
        public void ReleasingTheBrakeLetsTheCarCreepAgain()
        {
            var car = Start();
            Hold(car, 3f, -1f, 0f);
            Assert.AreEqual(0f, car.Speed, 1e-6f);
            Hold(car, 0.1f, 0f, 0f);
            Assert.AreEqual(0f, car.Halted, 1e-6f, "離したら0から数える");
            Hold(car, 10f, 0f, 0f);
            Assert.AreEqual(2.5f, car.Speed, 1e-4f, "離すと自分で進み出す");
        }

        [Test]
        public void SteeringRightMovesTheCarRightAndLettingGoStraightens()
        {
            // 道の端の押し戻しが入らない広い道で見る
            var tune = Tune();
            tune.half = 100f;
            var car = Start();
            Hold(car, 1f, 1f, 1f, tune);
            Assert.Greater(car.Wheel, 0.99f, "切りきった");
            Assert.Greater(car.Heading, 0f);
            Assert.Greater(car.Lateral, Centre + 0.3f, "右へ動く");
            var turned = car.Lateral;
            Hold(car, 3f, 1f, 0f, tune);
            Assert.AreEqual(0f, car.Wheel, 1e-6f, "離すとハンドルが戻る");
            Assert.AreEqual(0f, car.Heading, 1e-4f, "車の向きも道の向きへ戻る");
            Assert.GreaterOrEqual(car.Lateral, turned, "動いた分は残る");
        }

        [Test]
        public void SteeringLeftIsTheMirror()
        {
            var right = Start();
            var left = Start();
            var tune = Tune();
            for (var t = 0f; t < 1f; t += Step)
            {
                right.Tick(Step, 1f, 1f, tune);
                left.Tick(Step, 1f, -1f, tune);
            }
            Assert.AreEqual(right.Lateral - Centre, Centre - left.Lateral, 1e-4f);
            Assert.AreEqual(right.Heading, -left.Heading, 1e-4f);
        }

        [Test]
        public void AStoppedCarDoesNotTurn()
        {
            var car = Start();
            Hold(car, 3f, -1f, 0f);
            Hold(car, 2f, -1f, 1f);
            Assert.AreEqual(0f, car.Heading, 1e-6f);
            Assert.AreEqual(Centre, car.Lateral, 1e-6f);
        }

        [Test]
        public void TheCarCannotLeaveTheVerge()
        {
            var tune = Tune();
            var limit = tune.half + tune.verge;
            var car = Start();
            Hold(car, 20f, 1f, -1f);
            Assert.GreaterOrEqual(car.Lateral - tune.centre, -limit - 1e-4f, "左の麦の列より先へは出ない");
            Assert.Greater(car.Rumble, 1f, "道の外は揺れが増える");
            car = Start();
            Hold(car, 20f, 1f, 1f);
            Assert.LessOrEqual(car.Lateral - tune.centre, limit + 1e-4f, "右も同じ");
            Assert.Greater(car.Rumble, 1f);
        }

        [Test]
        public void TheVergeTellsWhichSideTheCarLeftTheTrackOn()
        {
            var car = Start();
            Hold(car, 2f, 1f, 0f);
            Assert.AreEqual(0f, car.Verge, 1e-6f, "道の上は0");
            Hold(car, 20f, 1f, 1f);
            Assert.AreEqual(1f, car.Verge, 1e-3f, "右の外のいちばん奥で1");
            Assert.AreEqual(1f + ManualDrive.RumbleGain * car.Verge, car.Rumble, 1e-4f, "揺れと同じ深さから出す");
            car = Start();
            Hold(car, 20f, 1f, -1f);
            Assert.AreEqual(-1f, car.Verge, 1e-3f, "左の外のいちばん奥で-1");
        }

        [Test]
        public void TheVergeSlowsTheCar()
        {
            var tune = Tune();
            var car = Start();
            Hold(car, 20f, 1f, 0f);
            Assert.AreEqual(tune.top, car.Speed, 1e-3f, "道の上はアクセルを踏み続ければ上限まで出る");
            Hold(car, 20f, 1f, 1f);
            Assert.AreEqual(tune.top * 0.5f, car.Speed, 0.05f, "道の外のいちばん奥ではアクセルを踏み続けても上限の半分まで落ちる");
            Assert.Less(car.Surge, 0.05f, "落ちきった後は目の傾きが残らない");
        }

        [Test]
        public void TheVergeSlowsTheCarMoreTheDeeperItGoes()
        {
            var tune = Tune();
            Assert.AreEqual(tune.top, ManualDrive.Top(0f, tune), 1e-6f);
            Assert.AreEqual(tune.top * 0.75f, ManualDrive.Top(0.5f, tune), 1e-4f);
            Assert.AreEqual(tune.top * 0.5f, ManualDrive.Top(1f, tune), 1e-4f);
            tune.drag = 0f;
            Assert.AreEqual(tune.top, ManualDrive.Top(1f, tune), 1e-6f, "引く割合が0なら道の外でも上限は変わらない");
        }

        [Test]
        public void TheVergeNeverStopsTheCar()
        {
            var tune = Tune();
            tune.drag = 1f;
            Assert.AreEqual(tune.creep, ManualDrive.Top(1f, tune), 1e-6f, "止まると向きを変えられず道の上へ戻れないので自分で進む速さより下げない");
            var car = Start();
            Hold(car, 20f, 1f, 1f, tune);
            Assert.GreaterOrEqual(car.Speed, tune.creep - 1e-4f);
        }

        [Test]
        public void BackOnTheTrackTheCarPicksUpSpeedAgain()
        {
            var tune = Tune();
            var car = Start();
            Hold(car, 20f, 1f, 1f);
            Hold(car, 12f, 1f, 0f);
            Assert.AreEqual(1f, car.Rumble, 0.1f, "ハンドルを離すと道の上へ戻る");
            Assert.AreEqual(tune.top, car.Speed, 0.05f, "道の上へ戻ると上限まで出る");
        }

        [Test]
        public void LettingGoOnTheVergeBringsTheCarBackToTheTrack()
        {
            var tune = Tune();
            var car = Start();
            Hold(car, 20f, 1f, 1f);
            Hold(car, 10f, 1f, 0f);
            Assert.LessOrEqual(Mathf.Abs(car.Lateral - tune.centre), tune.half + 0.05f, "押し戻されて道の上へ戻る");
            Assert.AreEqual(1f, car.Rumble, 0.1f);
        }

        /// <summary>曲がり1つのいちばん強い所。30度を150mで曲がる道の真ん中</summary>
        const float Bend = 1.5f * 30f / 150f;

        [Test]
        public void ABendCarriesTheCarOutward()
        {
            var tune = Tune();
            tune.bend = Bend;
            var car = Start();
            Hold(car, 2f, 1f, 0f, tune);
            Assert.Less(car.Heading, -1f, "右へ曲がる道でハンドルを離していると車は左（曲がりの外）を向く");
            Assert.Less(car.Lateral, Centre - 0.2f, "外へ流れる");
            tune.bend = -Bend;
            car = Start();
            Hold(car, 2f, 1f, 0f, tune);
            Assert.Greater(car.Heading, 1f, "左へ曲がる道では右");
            Assert.Greater(car.Lateral, Centre + 0.2f);
        }

        [Test]
        public void LettingGoThroughABendEndsOnTheOuterVergeAndComesBackAfterIt()
        {
            var tune = Tune();
            tune.bend = Bend;
            var car = Start();
            Hold(car, 8f, 1f, 0f, tune);
            Assert.Greater(car.Rumble, 1f, "外の縁まで流れる");
            Assert.Less(car.Speed, tune.top, "速さも落ちる");
            Assert.GreaterOrEqual(car.Lateral - tune.centre, -(tune.half + tune.verge) - 1e-4f, "麦の列より先へは出ない");
            tune.bend = 0f;
            Hold(car, 10f, 1f, 0f, tune);
            Assert.AreEqual(1f, car.Rumble, 0.1f, "曲がりを抜けると道の上へ戻る");
        }

        [Test]
        public void SteeringIntoTheBendKeepsTheCarOnTheTrack()
        {
            var tune = Tune();
            tune.bend = Bend;
            var car = Start();
            var worst = 0f;
            for (var t = 0f; t < 10f; t += Step)
            {
                // 道の真ん中から0.4m流れたら戻す向きへ切りきる。鍵盤の操作と同じ
                var off = car.Lateral - tune.centre;
                var steer = off < -0.4f ? 1f : off > 0.4f ? -1f : 0f;
                car.Tick(Step, 1f, steer, tune);
                worst = Mathf.Max(worst, Mathf.Abs(car.Lateral - tune.centre));
            }
            Assert.Less(worst, tune.half, "曲がりの内へ切れば道の上に残れる");
            Assert.AreEqual(tune.top, car.Speed, 1e-3f, "速さも落ちない");
        }

        [Test]
        public void AStoppedCarDoesNotDriftOnABend()
        {
            var tune = Tune();
            var car = Start();
            Hold(car, 3f, -1f, 0f, tune);
            tune.bend = Bend;
            Hold(car, 3f, -1f, 0f, tune);
            Assert.AreEqual(0f, car.Heading, 1e-6f);
            Assert.AreEqual(Centre, car.Lateral, 1e-6f);
        }

        [Test]
        public void AFasterCarDriftsMoreOnTheSameBend()
        {
            var tune = Tune();
            tune.bend = Bend;
            var slow = Start();
            Hold(slow, 1.5f, 0f, 0f, tune);
            var fast = Start();
            Hold(fast, 1.5f, 1f, 0f, tune);
            Assert.Less(fast.Lateral, slow.Lateral, "アクセルを踏んでいる方が外へ流れる");
        }

        [Test]
        public void TheHeadingStaysWithinTheSwing()
        {
            var tune = Tune();
            tune.half = 100f;
            var car = Start();
            for (var t = 0f; t < 10f; t += Step) car.Tick(Step, 1f, 1f, tune);
            Assert.AreEqual(7f, car.Heading, 1e-4f, "切り続けても向きは上限まで");
        }

        [Test]
        public void SmallStickNoiseIsIgnored()
        {
            var car = Start();
            Hold(car, 2f, 0.1f, 0.1f);
            Assert.AreEqual(0f, car.Wheel, 1e-6f);
            Assert.AreEqual(0f, car.Gassed, 1e-6f);
            Assert.Less(car.Speed, 11f, "踏んでいない扱いで速さが落ちる");
        }

        [Test]
        public void ResetClearsEverything()
        {
            var car = Start();
            Hold(car, 3f, 1f, 1f);
            car.Reset(11f, Centre);
            Assert.AreEqual(11f, car.Speed, 1e-6f);
            Assert.AreEqual(Centre, car.Lateral, 1e-6f);
            Assert.AreEqual(0f, car.Heading, 1e-6f);
            Assert.AreEqual(0f, car.Wheel, 1e-6f);
            Assert.AreEqual(0f, car.Surge, 1e-6f);
            Assert.AreEqual(0f, car.Gassed, 1e-6f);
            Assert.AreEqual(1f, car.Rumble, 1e-6f);
            Assert.AreEqual(0f, car.Verge, 1e-6f);
        }

        [Test]
        public void ZeroTimeChangesNothing()
        {
            var car = Start();
            car.Tick(0f, -1f, 1f, Tune());
            Assert.AreEqual(11f, car.Speed, 1e-6f, "コンソールを開いて時が止まっている間は動かない");
            Assert.AreEqual(0f, car.Wheel, 1e-6f);
        }
    }
}
