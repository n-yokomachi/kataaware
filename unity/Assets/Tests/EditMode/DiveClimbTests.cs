using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>公営住宅の外階段を上がる間、ピンが階段の次の曲がり角を指す（DiveClimb）</summary>
    public class DiveClimbTests
    {
        static readonly Vector3 Door = new Vector3(4f, 5.6f, -13.9f);

        [Test]
        public void ThePinWaitsAtTheFootOfTheStairFromTheGround()
        {
            var at = DiveClimb.Toward(DiveIds.Estate, new Vector3(4f, 0f, -13.9f), Door);
            Assert.AreEqual(new Vector3(DiveClimb.East, 0f, DiveClimb.Foot), at, "行き先の真下に立っても天井を指さない");
        }

        [Test]
        public void FromTheGardenThePinLeadsAroundTheStair()
        {
            var behind = new Vector3(0.65f, 0f, -8f);
            Assert.AreEqual(new Vector3(DiveClimb.Side, 0f, DiveClimb.Foot), DiveClimb.Toward(DiveIds.Estate, behind, Door), "階段の裏から上の踊り場を指さない");
            Assert.AreEqual(new Vector3(DiveClimb.East, 0f, DiveClimb.Foot), DiveClimb.Toward(DiveIds.Estate, new Vector3(DiveClimb.Side, 0f, DiveClimb.Foot), Door));
        }

        [Test]
        public void FollowingThePinReachesTheThirdFloor()
        {
            var foot = new Vector3(4f, 0f, -13.9f);
            var turns = 0;
            for (var step = 0; step < 2000; step++)
            {
                var to = DiveClimb.Toward(DiveIds.Estate, foot, Door);
                if (to == Door) { turns++; break; }
                Assert.LessOrEqual(to.y - foot.y, DiveClimb.Turn + 0.21f, "一度に指すのは次の踊り場まで");
                foot = Vector3.MoveTowards(foot, to, 0.05f);
            }
            Assert.AreEqual(1, turns, "ピンに従うと三階に着く");
            Assert.Greater(foot.y, Door.y - DiveClimb.Above - 0.01f);
        }

        [Test]
        public void TheSameFloorAndOtherPlacesPointStraight()
        {
            Assert.AreEqual(Door, DiveClimb.Toward(DiveIds.Estate, new Vector3(-0.6f, 5.6f, -13.5f), Door));
            var up = new Vector3(1.9f, 2.4f, -4f);
            Assert.AreEqual(up, DiveClimb.Toward(DiveIds.Kitchen, Vector3.zero, up));
        }
    }
}
