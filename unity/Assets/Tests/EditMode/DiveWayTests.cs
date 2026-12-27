using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>公営住宅の外階段を上がる間、ピンが階段の次の曲がり角を指す（DiveWay）</summary>
    public class DiveWayTests
    {
        static readonly Vector3 Door = new Vector3(4f, 5.6f, -13.9f);

        [Test]
        public void ThePinWaitsAtTheFootOfTheStairFromTheGround()
        {
            var at = DiveWay.Toward(DiveIds.Estate, new Vector3(4f, 0f, -13.9f), Door);
            Assert.AreEqual(new Vector3(DiveWay.East, 0f, DiveWay.Foot), at, "行き先の真下に立っても天井を指さない");
        }

        [Test]
        public void FromTheGardenThePinLeadsAroundTheStair()
        {
            var behind = new Vector3(0.65f, 0f, -8f);
            Assert.AreEqual(new Vector3(DiveWay.Side, 0f, DiveWay.Foot), DiveWay.Toward(DiveIds.Estate, behind, Door), "階段の裏から上の踊り場を指さない");
            Assert.AreEqual(new Vector3(DiveWay.East, 0f, DiveWay.Foot), DiveWay.Toward(DiveIds.Estate, new Vector3(DiveWay.Side, 0f, DiveWay.Foot), Door));
        }

        [Test]
        public void FollowingThePinReachesTheThirdFloor()
        {
            var foot = new Vector3(4f, 0f, -13.9f);
            var turns = 0;
            for (var step = 0; step < 2000; step++)
            {
                var to = DiveWay.Toward(DiveIds.Estate, foot, Door);
                if (to == Door) { turns++; break; }
                Assert.LessOrEqual(to.y - foot.y, DiveWay.Turn + 0.21f, "一度に指すのは次の踊り場まで");
                foot = Vector3.MoveTowards(foot, to, 0.05f);
            }
            Assert.AreEqual(1, turns, "ピンに従うと三階に着く");
            Assert.Greater(foot.y, Door.y - DiveWay.Above - 0.01f);
        }

        [Test]
        public void TheSameFloorAndOtherPlacesPointStraight()
        {
            Assert.AreEqual(Door, DiveWay.Toward(DiveIds.Estate, new Vector3(-0.6f, 5.6f, -13.5f), Door));
            var far = new Vector3(3f, 0f, 9f);
            Assert.AreEqual(far, DiveWay.Toward(DiveIds.Park, Vector3.zero, far));
            var hall = new Vector3(-1.75f, 0f, -1.9f);
            Assert.AreEqual(hall, DiveWay.Toward(DiveIds.Kitchen, new Vector3(1.2f, 0f, -0.8f), hall), "同じ廊下なら行き先を直に指す");
        }

        // 記憶5のマークが息子と話した後、台所から玄関へ行く所で壁に止められた
        [Test]
        public void FromTheKitchenThePinGoesThroughTheDoor()
        {
            var hall = new Vector3(-1.75f, 0f, -1.9f);
            Through(new Vector3(-1.1f, 0f, 1.6f), hall);
            Through(new Vector3(1.8f, 0f, 0.9f), hall);
            Through(hall, new Vector3(0.8f, 0f, 0.9f));
            Through(new Vector3(-1.4f, 0f, -4.4f), new Vector3(0.8f, 0f, 0.9f));
        }

        // 記憶6と12の廊下で、ピンが階段の下と相手の頭の間を行き来した。従って進む間に、指す所が元へ戻らない
        [Test]
        public void ThePinNeverGoesBackToAnEarlierCorner()
        {
            var son = new Vector3(1.9f, 1.2f, -2.4f);
            foreach (var from in new[] { new Vector3(-1.1f, 0f, 1.6f), new Vector3(-0.45f, 0f, -0.65f), new Vector3(0.98f, 0f, -0.52f), new Vector3(0.28f, 0f, -0.21f) })
            {
                var foot = from;
                var passed = new System.Collections.Generic.List<Vector3>();
                for (var step = 0; step < 400 && foot != son; step++)
                {
                    var to = DiveWay.Toward(DiveIds.Kitchen, foot, son);
                    var at = passed.IndexOf(to);
                    if (at < 0) passed.Add(to);
                    else Assert.AreEqual(passed.Count - 1, at, "前の角へ戻らない");
                    foot = Vector3.MoveTowards(foot, to, 0.03f);
                }
                Assert.AreEqual(son, foot);
            }
        }

        // 記憶12のダニエルは二階から始まる。奥行きだけで部屋を分けると、一階の居間の戸口を指した
        [Test]
        public void FromUpstairsThePinLeadsDownTheStair()
        {
            var top = new Vector3(1.9f, 2.6f, -4.5f);
            var at = DiveWay.Toward(DiveIds.Kitchen, top, new Vector3(0.6f, 0f, 1.2f));
            Assert.AreEqual(0f, at.y);
            Assert.AreEqual(1.9f, at.x, 1e-4f);
            Assert.Greater(at.z, -0.95f, "段の下の廊下");
            Assert.Less(at.z, DiveWay.KitchenWall);
            var up = DiveWay.Toward(DiveIds.Kitchen, new Vector3(-1f, 0f, 1.6f), top);
            Assert.Greater(up.z, DiveWay.KitchenWall, "台所からは先に戸口の正面へ");
        }

        /// <summary>ピンの方へ進み続けて、壁を越える所がいつも戸口の内で、行き先に着く</summary>
        static void Through(Vector3 foot, Vector3 goal)
        {
            for (var step = 0; step < 1000 && foot != goal; step++)
            {
                var next = Vector3.MoveTowards(foot, DiveWay.Toward(DiveIds.Kitchen, foot, goal), 0.03f);
                if ((foot.z > DiveWay.KitchenWall) != (next.z > DiveWay.KitchenWall))
                    Assert.Less(Mathf.Abs(next.x - DiveWay.KitchenDoor), 0.25f, "台所の戸口を通る");
                if ((foot.z > DiveWay.LoungeWall) != (next.z > DiveWay.LoungeWall))
                    Assert.Less(Mathf.Abs(next.x - DiveWay.LoungeDoor), 0.25f, "居間の戸口を通る");
                foot = next;
            }
            Assert.AreEqual(goal, foot);
        }
    }
}
