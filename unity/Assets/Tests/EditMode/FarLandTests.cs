using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面8の朝の道の、遠い丘と一本の木</summary>
    public class FarLandTests
    {
        /// <summary>運転席の目の高さ。m</summary>
        const float Eye = 1.45f;

        /// <summary>車線の真ん中は道の中心から左へ寄っている。目から見た木は、その分だけ右へ寄る。m</summary>
        const float Lane = 1.75f;

        /// <summary>木の後ろの丘の背が木の足より高く見えること。低いと、道の曲がりで手前の畑が退いた時に木が宙に浮く</summary>
        [Test]
        public void TheTreeStandsOnTheHillBehindIt()
        {
            // 1/20 の速さで動くので、帯を 900 m 走っても 45 m
            for (var gone = 0f; gone <= 45f; gone += 5f)
            {
                var foot = new Vector3(Lane - FarHills.TreeAcross, FarHills.TreeFoot, FarHills.TreeFrom - gone);
                var bearing = Mathf.Atan2(foot.x, foot.z) * Mathf.Rad2Deg;
                var away = new Vector2(foot.x, foot.z).magnitude;
                // 樹冠は左右へ 9 m ほど張る。その端まで丘が続いていること
                for (var side = -1; side <= 1; side++)
                {
                    var at = bearing + side * Mathf.Atan2(7f, away) * Mathf.Rad2Deg;
                    var hill = (FarHills.Height(at, false) - Eye) / FarHills.Near;
                    Assert.Greater(hill, (foot.y - Eye) / away, "木が " + gone + " m 動いた所の方位 " + at + " 度");
                }
            }
        }

        [Test]
        public void TheHillsCloseTheCircle()
        {
            foreach (var far in new[] { false, true })
                Assert.AreEqual(FarHills.Height(0f, far), FarHills.Height(360f, far), 0.01f);
        }

        /// <summary>右へ曲がったら、遠い丘は左へ流れること</summary>
        [Test]
        public void TheLandTurnsAgainstTheCar()
        {
            var root = new GameObject("Drive") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var world = root.AddComponent<DriveWorld>();
                var land = new GameObject("Distance").AddComponent<FarLand>();
                land.transform.SetParent(root.transform, false);
                world.Heading = 6f;
                land.Turn(world);
                var ahead = land.transform.localRotation * Vector3.forward;
                Assert.Less(ahead.x, 0f);
                Assert.AreEqual(6f, Vector3.Angle(Vector3.forward, ahead), 0.01f);
                world.Bend = new RoadBend(0f, 150f, 30f, 30f);
                Assert.AreEqual(6f, FarLand.Faced(world), 0.01f, "走り出しでは道の向きは変わっていない");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
