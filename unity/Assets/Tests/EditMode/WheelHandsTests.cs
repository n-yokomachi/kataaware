using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面8のハンドルの回る向き、輪を握った手の行き先、自動で走る帯の輪の動き、シーンにある部品の名</summary>
    public class WheelHandsTests
    {
        [Test]
        public void TurningRightBringsTheTopOfTheWheelToTheRight()
        {
            // ローカルのzは運転席から奥へ向く。運転席から見て上にある所が右へ回る
            Assert.Less(Vector3.Angle(WheelHands.Turn(90f) * Vector3.up, Vector3.right), 0.01f);
            Assert.Less(Vector3.Angle(WheelHands.Turn(-90f) * Vector3.up, Vector3.left), 0.01f);
            Assert.Less(Quaternion.Angle(WheelHands.Turn(0f), Quaternion.identity), 0.01f);
        }

        [Test]
        public void AHandOnTheRimGoesAroundWithIt()
        {
            var hub = new Vector3(0.38f, 1.18f, 0.4f);
            // 柱が25度倒れたハンドル
            var frame = Quaternion.Euler(25f, 0f, 0f);
            var spin = frame * WheelHands.Turn(90f) * Quaternion.Inverse(frame);
            var nine = hub + frame * Vector3.left * 0.18f;
            var held = Quaternion.Euler(10f, 20f, 30f);
            Vector3 at;
            Quaternion turn;
            WheelHands.Carry(hub, spin, nine, held, out at, out turn);
            Assert.Less(Vector3.Distance(at, hub + frame * Vector3.up * 0.18f), 1e-4f, "右へ90度切ると9時を握った手は12時へ行く");
            Assert.AreEqual(0.18f, Vector3.Distance(at, hub), 1e-4f, "輪の真ん中からの長さは変わらない");
            Assert.Less(Quaternion.Angle(turn, spin * held), 0.01f, "手の向きも輪と一緒に回る");
            Assert.Less(Vector3.Angle(turn * Quaternion.Inverse(held) * (frame * Vector3.forward), frame * Vector3.forward), 0.01f, "回る軸は柱の軸");
        }

        [Test]
        public void AStraightWheelLeavesTheHandWhereItIs()
        {
            Vector3 at;
            Quaternion turn;
            var hand = new Vector3(0.2f, 1.2f, 0.35f);
            var held = Quaternion.Euler(40f, -15f, 5f);
            WheelHands.Carry(new Vector3(0.38f, 1.18f, 0.4f), Quaternion.identity, hand, held, out at, out turn);
            Assert.Less(Vector3.Distance(at, hand), 1e-6f);
            Assert.Less(Quaternion.Angle(turn, held), 0.01f);
        }

        [Test]
        public void TheSceneHasTheWheelAndBothNeedles()
        {
            var scene = File.ReadAllText("Assets/Scenes/Drive.unity");
            foreach (var name in new[] { WheelHands.WheelName, DriveDirector.SpeedNeedleName, DriveDirector.RevNeedleName })
                Assert.IsTrue(Regex.IsMatch(scene, "m_Name: " + Regex.Escape(name) + "\r?\n"), "場面8のシーンに " + name + " が無い");
        }

        [Test]
        public void TheWheelDriftsOnItsOwnWithinItsWidth()
        {
            var low = 0f;
            var high = 0f;
            var was = DriveDirector.AutoWheel(0f, 2.5f, 0.045f);
            for (var s = 0f; s < 2000f; s += 0.5f)
            {
                var now = DriveDirector.AutoWheel(s, 2.5f, 0.045f);
                Assert.LessOrEqual(Mathf.Abs(now), 2.5f + 1e-4f);
                // 28m/sで走っても1フレームに進むのは0.5mほど。その間の動きは小さい
                Assert.Less(Mathf.Abs(now - was), 0.35f, s + "mの所");
                low = Mathf.Min(low, now);
                high = Mathf.Max(high, now);
                was = now;
            }
            Assert.Less(low, -0.5f, "左へも動く");
            Assert.Greater(high, 0.5f, "右へも動く");
            Assert.AreEqual(0f, DriveDirector.AutoWheel(123f, 0f, 0.045f), 1e-6f, "幅が0なら動かない");
        }
    }
}
