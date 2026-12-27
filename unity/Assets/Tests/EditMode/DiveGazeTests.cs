using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    public class DiveGazeTests
    {
        [Test]
        public void AFaceBelowTheLowestGazeCountsAsTheLowestGaze()
        {
            // 目の高さ 1.83 m の大人のそば 0.57 m に、顔の高さ 1.07 m の子どもがいる。見下ろせるのは 40 度まで
            var toward = new Vector3(0f, 1.07f - 1.83f, 0.57f);
            var eye = Quaternion.Euler(40f, 0f, 0f) * Vector3.forward;
            Assert.Greater(Vector3.Angle(eye, toward), 12f, "そのまま測ると目を留める角の外");
            Assert.Less(Vector3.Angle(eye, DiveDirector.Within(toward, 40f)), 0.1f);
        }

        [Test]
        public void TheHeadKeepsItsDirectionWhileTheBodyTurns()
        {
            // 体が右へ 22 度回ったら、首は左へ 22 度戻る
            Assert.AreEqual(-12f, PersonMotion.Steadied(10f, 0f, 22f), 1e-4f);
            Assert.AreEqual(-17f, PersonMotion.Steadied(10f, 5f, 27f), 1e-4f, "姿勢の頭の向きが横でも同じだけ戻る");
            Assert.AreEqual(-PersonMotion.GazeSide, PersonMotion.Steadied(-50f, 0f, 22f), 1e-4f, "首の回る範囲で止まる");
        }

        [Test]
        public void TheHeadTurnsWithTheBodyWhenTheBodyTurnsTowardTheFace()
        {
            Assert.AreEqual(22f, PersonMotion.Undone(22f, -40f), 1e-4f, "主から離れる向きに回る時は、回った分を全部戻す");
            Assert.AreEqual(PersonMotion.GazePerTick, PersonMotion.Undone(22f, 100f), 1e-4f, "主へ向き直る時は、首が回す分だけ戻す");
            Assert.AreEqual(-17f, PersonMotion.Undone(-22f, -5f), 1e-4f, "主を行き過ぎる分は戻す");
            Assert.AreEqual(6f, PersonMotion.Undone(6f, 100f), 1e-4f, "体がゆっくり回る時は、首が追い付く");
        }

        [Test]
        public void TheHeadNeverTurnsFasterThanItsLimitInTheWorld()
        {
            const float most = PersonMotion.GazePerTick;
            Assert.AreEqual(most - 22f, PersonMotion.Slowed(0f, 0f, 22f, 0f, most), 1e-4f, "体が速く回る分だけ、首は逆へ残る");
            Assert.AreEqual(20f + most - 22f, PersonMotion.Slowed(33f, 0f, 22f, 20f, most), 1e-4f, "首も同じ側へ回る時は、合わせて上限まで");
            Assert.AreEqual(5f, PersonMotion.Slowed(5f, 0f, 6f, 0f, most), 1e-4f, "上限の内なら変えない");
            Assert.AreEqual(-PersonMotion.GazeSide, PersonMotion.Slowed(-40f, 0f, 22f, -50f, most), 1e-4f, "首の回る範囲で止まる");
        }

        [Test]
        public void ThingsOnTheTableAreLookedAtNoSteeperThanTheLimit()
        {
            var from = new Vector3(0f, 1.6f, 0f);
            var low = PersonMotion.Dipped(new Vector3(0f, 0.8f, 1f), from, PersonMotion.BrowseDown);
            Assert.AreEqual(PersonMotion.BrowseDown, Mathf.Atan2(from.y - low.y, low.z) * Mathf.Rad2Deg, 0.01f);
            var level = new Vector3(0f, 1.5f, 1f);
            Assert.AreEqual(level, PersonMotion.Dipped(level, from, PersonMotion.BrowseDown), "届く所はそのまま");
        }

        [Test]
        public void AFaceTheGazeCanReachIsLeftAlone()
        {
            var toward = new Vector3(0.3f, -0.4f, 1.5f);
            Assert.AreEqual(toward, DiveDirector.Within(toward, 40f));
            var above = new Vector3(0f, 1f, 0.2f);
            Assert.AreEqual(above, DiveDirector.Within(above, 40f));
        }

        [Test]
        public void AFlockAtTheFeetIsLookedAtNoSteeperThanTheLimit()
        {
            // 目の高さ 1.32 m。足元の群れの真ん中は目の 0.4 m 先の地面で、そのまま見ると 73 度の見下ろしになる
            var eye = new Vector3(2f, 1.32f, -3f);
            var point = new Vector3(2f, 0f, -2.6f);
            var at = DiveDirector.Shallow(eye, point, Vector3.forward, 50f);
            Assert.AreEqual(0f, at.y, 1e-4f, "高さは変えない");
            Assert.AreEqual(2f, at.x, 1e-4f, "目から見た向きは変えない");
            var toward = at - eye;
            var down = Mathf.Atan2(-toward.y, new Vector2(toward.x, toward.z).magnitude) * Mathf.Rad2Deg;
            Assert.AreEqual(50f, down, 0.01f);
        }

        [Test]
        public void AFlockStraightBelowIsLookedAtAhead()
        {
            var eye = new Vector3(0f, 1.32f, 0f);
            var at = DiveDirector.Shallow(eye, Vector3.zero, new Vector3(1f, -0.5f, 0f), 50f);
            Assert.Greater(at.x, 1f, "見ている向きの先へ動く");
            Assert.AreEqual(0f, at.z, 1e-4f);
            Assert.AreEqual(0f, at.y, 1e-4f);
        }

        [Test]
        public void AFlockInTheSkyOrFarOnTheGroundIsLeftAlone()
        {
            var eye = new Vector3(0f, 1.32f, 0f);
            var sky = new Vector3(1f, 6f, 2f);
            Assert.AreEqual(sky, DiveDirector.Shallow(eye, sky, Vector3.forward, 50f));
            var far = new Vector3(0f, 0f, 4f);
            Assert.AreEqual(far, DiveDirector.Shallow(eye, far, Vector3.forward, 50f));
        }

        [Test]
        public void AChildAtTheFeetKeepsThePromptThoughSheIsBelowTheScreen()
        {
            var eye = new GameObject("eye");
            var child = new GameObject("child");
            try
            {
                var lens = eye.AddComponent<Camera>();
                lens.enabled = false;
                lens.fieldOfView = 70f;
                lens.aspect = 16f / 9f;
                // 目の高さ 1.83 m の大人が、目の 0.12 m 先に立つ子どもをいちばん下（40 度）まで見下ろす。
                // 骨もレンダラーも無い人は足元の 1.2 m 上が顔、0.9 m 上が胸と腰なので、顔が 1.07 m に来るように足元を下げる
                eye.transform.position = new Vector3(0f, 1.83f, 0f);
                eye.transform.rotation = Quaternion.Euler(40f, 0f, 0f);
                child.transform.position = new Vector3(0f, 1.07f - 1.2f, 0.12f);
                Vector3 face, chest, hips;
                DiveDirector.Aims(child.transform, out face, out chest, out hips);
                Assert.Less(lens.WorldToViewportPoint(face).y, -0.08f, "顔は画面の下の縁より外");
                Assert.Less(lens.WorldToViewportPoint(chest).y, -0.08f, "胸も外");
                Assert.Less(lens.WorldToViewportPoint(hips).y, -0.08f, "腰も外");
                Assert.IsTrue(DiveDirector.Held(lens, eye.transform, child.transform, 0.08f, 40f, 12f),
                    "拾う側と同じ角の内側にいる間は残す");

                // 横を向けば、目を留める角からも画面からも外れるので消す
                eye.transform.rotation = Quaternion.Euler(40f, 90f, 0f);
                Assert.IsFalse(DiveDirector.Held(lens, eye.transform, child.transform, 0.08f, 40f, 12f));

                // 画面に映っている人は、中央から 12 度より外れていても残す
                eye.transform.rotation = Quaternion.identity;
                child.transform.position = new Vector3(1.2f, 0f, 2f);
                Assert.IsTrue(DiveDirector.Held(lens, eye.transform, child.transform, 0.08f, 40f, 12f));
            }
            finally
            {
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(child);
            }
        }

        [Test]
        public void TheLurchGoesOutOnceAndComesBackWithoutSwingingPast()
        {
            Assert.AreEqual(0f, DiveDirector.Lurched(0f));
            Assert.AreEqual(1f, DiveDirector.Lurched(DiveDirector.LurchOut), 1e-4f, "0.25 秒で出きる");
            Assert.AreEqual(0f, DiveDirector.Lurched(DiveDirector.LurchOut + DiveDirector.LurchBack), "0.8 秒で戻りきる");
            Assert.AreEqual(0f, DiveDirector.Lurched(5f), "その後は揺れない");
            var was = 0f;
            for (var t = 0f; t <= DiveDirector.LurchOut; t += 0.01f)
            {
                var k = DiveDirector.Lurched(t);
                Assert.GreaterOrEqual(k, was - 1e-5f, "出る間は増えるだけ");
                was = k;
            }
            was = 1f;
            for (var t = DiveDirector.LurchOut; t <= DiveDirector.LurchOut + DiveDirector.LurchBack + 0.2f; t += 0.01f)
            {
                var k = DiveDirector.Lurched(t);
                Assert.LessOrEqual(k, was + 1e-5f, "戻る間は減るだけ");
                Assert.GreaterOrEqual(k, 0f, "行き過ぎて逆へ振れない");
                was = k;
            }
        }

        [Test]
        public void TheLurchTiltsTheEyesTowardTheWayTheTrainRuns()
        {
            var way = Vector3.forward;
            // 進む向きが目の右にあれば右へ、左にあれば左へ。上下は動かない
            var right = DiveDirector.LurchTilt(way, Vector3.left, 2.5f);
            Assert.AreEqual(2.5f, right.y, 1e-4f);
            Assert.AreEqual(0f, right.x, 1e-4f);
            var left = DiveDirector.LurchTilt(way, Vector3.right, 2.5f);
            Assert.AreEqual(-2.5f, left.y, 1e-4f);
            // 進む向きを向いていれば下へ、背にしていれば上へ
            Assert.AreEqual(2.5f, DiveDirector.LurchTilt(way, Vector3.forward, 2.5f).x, 1e-4f);
            Assert.AreEqual(-2.5f, DiveDirector.LurchTilt(way, Vector3.back, 2.5f).x, 1e-4f);
            // 見上げていても見下ろしていても、揺れの大きさは水平の向きだけで決まる
            var down = DiveDirector.LurchTilt(way, new Vector3(-1f, -0.6f, 0f), 2.5f);
            Assert.AreEqual(2.5f, down.y, 1e-4f);
            Assert.AreEqual(Vector2.zero, DiveDirector.LurchTilt(Vector3.up, Vector3.forward, 2.5f));
        }

        [Test]
        public void TheLurchCarriesTheBodyTheSameWay()
        {
            // 体が +z を向いていれば前へ、+x を向いていれば（進む向きが体の左にあるので）左へ出る
            var ahead = DiveDirector.LurchStep(Vector3.forward, Quaternion.identity, 0.075f);
            Assert.AreEqual(0.075f, ahead.z, 1e-5f);
            Assert.AreEqual(0f, ahead.x, 1e-5f);
            var left = DiveDirector.LurchStep(Vector3.forward, Quaternion.Euler(0f, 90f, 0f), 0.075f);
            Assert.AreEqual(-0.075f, left.x, 1e-5f);
            Assert.AreEqual(0f, left.z, 1e-5f);
            Assert.AreEqual(0f, left.y, 1e-5f, "上下へは動かない");
            Assert.AreEqual(Vector3.zero, DiveDirector.LurchStep(Vector3.up, Quaternion.identity, 0.075f));
        }

        [Test]
        public void TheLurchStopsShortOfAWall()
        {
            // ほかのテストの物が無い離れた所に、+z を塞ぐ壁を1枚立てる
            var from = new Vector3(-700f, 300f, 700f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.transform.localScale = new Vector3(2f, 2f, 0.1f);
                // 壁の手前の面が目から 0.25 m 先
                wall.transform.position = from + new Vector3(0f, 0f, 0.3f);
                Physics.SyncTransforms();
                Assert.AreEqual(0.25f - DiveDirector.LurchKeep, DiveDirector.LurchRoom(from, Vector3.forward, 0.075f), 1e-3f, "壁の手前で止まる");
                Assert.AreEqual(0.075f, DiveDirector.LurchRoom(from, Vector3.back, 0.075f), 1e-5f, "壁の無い向きへは全部出る");
                wall.transform.position = from + new Vector3(0f, 0f, 0.15f);
                Physics.SyncTransforms();
                Assert.AreEqual(0f, DiveDirector.LurchRoom(from, Vector3.forward, 0.075f), 1e-5f, "すぐ前が壁なら出ない");
                wall.transform.position = from + new Vector3(0f, 0f, 1f);
                Physics.SyncTransforms();
                Assert.AreEqual(0.075f, DiveDirector.LurchRoom(from, Vector3.forward, 0.075f), 1e-5f, "遠い壁には止められない");
            }
            finally
            {
                Object.DestroyImmediate(wall);
            }
        }
    }
}
