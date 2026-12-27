using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>手をつなぐ二人の手の置き所（<see cref="HandInHand"/>）</summary>
    public sealed class HandInHandTests
    {
        static Vector3 PalmOf(HandHold hold, float size)
        {
            return hold.wrist + hold.fingers * (size * 0.85f) - hold.back * (size * 0.32f);
        }

        // 大きい手と小さい手は、手のひらの真ん中が同じ所に来て向き合う
        [TestCase(1f)]
        [TestCase(-1f)]
        public void PalmsMeetFaceToFace(float side)
        {
            var at = new Vector3(0.3f, 0.8f, 1.2f);
            var way = Quaternion.Euler(0f, 37f, 0f);
            var big = HandInHand.Clasp(at, way, true, -side, 0.1f);
            var small = HandInHand.Clasp(at, way, false, side, 0.06f);
            Assert.That(Vector3.Distance(PalmOf(big, 0.1f), at), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(PalmOf(small, 0.06f), at), Is.LessThan(1e-4f));
            Assert.That(Vector3.Dot(big.back, small.back), Is.EqualTo(-1f).Within(1e-4f));
            // 手の甲は、つなぐ相手と反対の側を向く
            Assert.That(Vector3.Dot(small.back, way * Vector3.right) * side, Is.LessThan(0f));
        }

        // 立ち止まりは 0.8 秒、違う方への歩きは 0.6 秒を越えたら手を引く
        [TestCase(0.7f, 0f, false)]
        [TestCase(0.9f, 0f, true)]
        [TestCase(0f, 0.5f, false)]
        [TestCase(0f, 0.7f, true)]
        public void PullsWhenTheHostLingersOrStrays(float still, float away, bool pulls)
        {
            Assert.That(HandInHand.Pulls(still, away), Is.EqualTo(pulls));
        }

        // 行き先と違う方は、進む向きと行き先への向きの内積が 0 以下。止まっている間は違う方とみなさない
        [TestCase(0f, 1.4f, false)]
        [TestCase(1f, 1f, false)]
        [TestCase(1.4f, 0f, true)]
        [TestCase(0.5f, -1.2f, true)]
        [TestCase(0f, -0.2f, false)]
        public void AstrayIsWalkingAwayFromTheGoal(float x, float z, bool astray)
        {
            Assert.That(HandInHand.Astray(new Vector3(x, 0f, z), new Vector3(0f, 0.3f, 2f)), Is.EqualTo(astray));
        }

        // いちばん近づいた時より 1.2 m 遠くなるか、行き先の方へ歩かないまま 4 秒たったら前へ回り込む。まだつないでいない（負）間は長さで見ない
        [TestCase(3f, 4.1f, 0f, false)]
        [TestCase(3f, 4.3f, 0f, true)]
        [TestCase(-1f, 9f, 0f, false)]
        [TestCase(3f, 3f, 4.1f, true)]
        public void FetchesTheHostWhoKeepsStraying(float nearest, float now, float lost, bool fetches)
        {
            Assert.That(HandInHand.Fetches(nearest, now, lost), Is.EqualTo(fetches));
        }

        /// <summary>公園の門（z 9.25 から外）と、小径の東の生け垣</summary>
        static bool Shut(Vector3 p)
        {
            return p.z > 9.25f || p.x > 1.5f && p.x < 2.4f && p.z > 3.2f && p.z < 8.7f;
        }

        // 門へ歩き続ける主、生け垣沿いに歩く主、門の前で外を向いて止まった主の、どの前にも立てる所がある。
        // 門の外と生け垣には立たず、主の目の絵に入る斜め前（30 度）までに収まる
        [TestCase(0.25f, 5.5f)]
        [TestCase(0.25f, 7.8f)]
        [TestCase(1.2f, 4.6f)]
        [TestCase(1.2f, 7.5f)]
        [TestCase(0.25f, 8.3f)]
        public void StandsInFrontOfTheHostNearTheGate(float x, float z)
        {
            foreach (var side in new[] { -1f, 1f })
            {
                Vector3 spot;
                var foot = new Vector3(x, 0f, z);
                Assert.That(HandInHand.Stands(foot, Vector3.forward, 1.7f, side, Shut, out spot), Is.True);
                Assert.That(Shut(spot), Is.False);
                Assert.That(Vector3.Distance(foot, spot), Is.InRange(0.69f, 1.71f));
                Assert.That(Vector3.Angle(Vector3.forward, spot - foot), Is.LessThan(30.1f));
            }
        }

        // 正面が塞がっていれば、いま居る側の斜め前を先に選ぶ。どこも塞がっていれば立てない
        [Test]
        public void StandsAsideWhenTheFrontIsBlocked()
        {
            Vector3 spot;
            System.Func<Vector3, bool> front = p => Mathf.Abs(p.x) < 0.2f;
            Assert.That(HandInHand.Stands(Vector3.zero, Vector3.forward, 1.7f, -1f, front, out spot), Is.True);
            Assert.That(spot.x, Is.LessThan(-0.2f));
            Assert.That(HandInHand.Stands(Vector3.zero, Vector3.forward, 1.7f, -1f, p => true, out spot), Is.False);
        }

        // 着いた後に 0.4 秒を越えて離れ続け、1.5 m より遠くなったら通り過ぎたとみなす
        [TestCase(0.3f, 1.8f, false)]
        [TestCase(0.5f, 1.2f, false)]
        [TestCase(0.5f, 1.6f, true)]
        public void AHostWhoWalksByIsFetched(float passed, float far, bool leaves)
        {
            Assert.That(HandInHand.WalksBy(passed, far), Is.EqualTo(leaves));
        }

        // 行き先の内を横切るだけの主は着いたとみなさない。立ち止まるか、行き先の近くへ向かって歩いていれば着いている
        [TestCase(0f, 0f, 1.5f, 0f, true)]
        [TestCase(0f, 1.4f, 1.4f, 0.3f, false)]
        [TestCase(1.4f, 0f, 1.4f, 0.3f, true)]
        [TestCase(-1.4f, 0f, 1.4f, 0.3f, false)]
        public void AHostWhoCrossesByDoesNotSettle(float strideX, float strideZ, float wayX, float wayZ, bool settles)
        {
            Assert.That(HandInHand.Settles(new Vector3(strideX, 0f, strideZ), new Vector3(wayX, 0f, wayZ)), Is.EqualTo(settles));
        }

        // 手招きは、上げて下ろし終えてから次を始める
        [Test]
        public void BeckoningRisesAndComesBackDown()
        {
            Assert.That(HandInHand.Beckoning(0f), Is.EqualTo(0f));
            Assert.That(HandInHand.Beckoning(0.65f), Is.EqualTo(1f));
            Assert.That(HandInHand.Beckoning(1.3f), Is.EqualTo(0f));
        }

        // 主の右に居る相手は左手でつなぐ。つなぐ所が相手の体の右か後ろへ回ったら、腕が胴を通る。体の前へ十分出ていれば通らない
        [TestCase(-0.3f, 0.1f, 1f, false)]
        [TestCase(0.1f, 0.1f, 1f, true)]
        [TestCase(0f, -0.2f, 1f, true)]
        [TestCase(0.1f, 0.35f, 1f, false)]
        [TestCase(0.3f, 0.1f, -1f, false)]
        [TestCase(-0.1f, 0.1f, -1f, true)]
        public void TheArmCrossesTheBodyWhenThePalmIsOnTheOtherSide(float x, float z, float side, bool crosses)
        {
            Assert.That(HandInHand.Crosses(new Vector3(x, 0.8f, z), side), Is.EqualTo(crosses));
        }

        [Test]
        public void TallPeopleStayFurtherFromTheEyesThanChildren()
        {
            Assert.That(HandInHand.Clearance(0f), Is.GreaterThanOrEqualTo(0.45f));
            Assert.That(HandInHand.Clearance(0.45f), Is.InRange(0.2f, 0.4f));
            Assert.That(HandInHand.Clearance(1f), Is.EqualTo(0f));
        }

        // 着いたかは水平の距離で見る。行き先の無い手つなぎ（0）は着かない
        [TestCase(1.6f, 1.7f, true)]
        [TestCase(1.8f, 1.7f, false)]
        [TestCase(0f, 0f, false)]
        public void ReachesWithinTheGivenLength(float far, float arrive, bool reaches)
        {
            Assert.That(HandInHand.Reaches(Vector3.zero, new Vector3(far, 0.9f, 0f), arrive), Is.EqualTo(reaches));
        }

        // 主の目を渡されていない人は、主が歩けるようになったとみなさない
        // 前へ 3 m 進む道の途中に主がいれば、主と反対の側へよける。離れているか、道の先や後ろにいるならよけない
        [TestCase(0.2f, 1.5f, -1f)]
        [TestCase(-0.2f, 1.5f, 1f)]
        [TestCase(0.9f, 1.5f, 0f)]
        [TestCase(0.2f, 3.5f, 0f)]
        [TestCase(0.2f, -0.5f, 0f)]
        public void SkirtsTheHostOnTheWay(float x, float z, float side)
        {
            Vector3 right;
            Assert.AreEqual(side, HandInHand.Skirting(Vector3.zero, new Vector3(0f, 0f, 3f), new Vector3(x, 1.5f, z), 0.8f, out right));
        }

        [Test]
        public void NobodyIsFreeWithoutEyes()
        {
            Assert.That(HandInHand.Free(null), Is.False);
        }

        // 主とつなぐ手は、合図の行が出てからつなぎきるまで、次の会話を待たせる（DiveDirector.Joining）。
        // 合図の前と、終わりの行が出た後と、ほかの人とつなぐ手は待たせない
        [Test]
        public void AJoinWithTheHostIsPendingFromItsCueUntilItsLastLine()
        {
            var go = new GameObject("HandInHandTests.Joined");
            var person = new GameObject("HandInHandTests.Other");
            try
            {
                var gesture = go.AddComponent<Gesture>();
                var so = new UnityEditor.SerializedObject(gesture);
                so.FindProperty("cue").intValue = 6;
                so.FindProperty("until").intValue = 7;
                so.ApplyModifiedPropertiesWithoutUndo();
                var hands = go.AddComponent<HandInHand>();
                Assert.That(hands.Pending(5), Is.False, "合図の行が出る前から待たせている");
                Assert.That(hands.Pending(6), Is.True, "合図の行が出たのに待たせていない");
                Assert.That(hands.Pending(7), Is.False, "終わりの行が出た後も待たせている");
                hands.Clear();
                Assert.That(hands.Pending(6), Is.True, "頭から流し直した後に待たせていない");
                so = new UnityEditor.SerializedObject(hands);
                so.FindProperty("other").objectReferenceValue = person.AddComponent<PersonMotion>();
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(hands.Pending(6), Is.False, "ほかの人とつなぐ手が主を待たせている");
            }
            finally
            {
                Object.DestroyImmediate(person);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheFollowerSlowsDownOnlyWhenMovingSidewaysOrBackwards()
        {
            Assert.AreEqual(1f, HandInHand.Askew(0f, 0.3f), 1e-4f);
            Assert.AreEqual(1f, HandInHand.Askew(45f, 0.3f), 1e-4f, "角を曲がる間は緩めない");
            Assert.That(HandInHand.Askew(90f, 0.3f), Is.InRange(0.4f, 0.8f));
            Assert.AreEqual(0.3f, HandInHand.Askew(180f, 0.3f), 1e-4f);
        }

        // 差し出した手を下ろすのも手をつなぐのも、会話が終わってから。歩けるまま行が流れている間（場面4の聞いた会話）は、まだ終わっていない
        [Test]
        public void TheHostIsNotFreeWhileTheLinesOfAConversationFlow()
        {
            var body = new GameObject("HandInHandTests.Player");
            var person = new GameObject("HandInHandTests.Person");
            try
            {
                var player = body.AddComponent<PlayerController>();
                var eye = new GameObject("Eye").transform;
                eye.SetParent(body.transform, false);
                var motion = person.AddComponent<PersonMotion>();
                motion.Watch(eye);
                Assert.That(HandInHand.Free(motion), Is.True);
                player.Listening = true;
                Assert.That(HandInHand.Free(motion), Is.False, "行が流れている間");
                player.Listening = false;
                Assert.That(HandInHand.Free(motion), Is.True);
                player.HoldMove(this);
                Assert.That(HandInHand.Free(motion), Is.False, "相手を選んで始めた会話の間");
            }
            finally
            {
                Object.DestroyImmediate(person);
                Object.DestroyImmediate(body);
            }
        }
    }
}
