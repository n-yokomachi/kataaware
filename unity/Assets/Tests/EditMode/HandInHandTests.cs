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

        // 主の目を渡されていない人は、主が歩けるようになったとみなさない
        [Test]
        public void NobodyIsFreeWithoutEyes()
        {
            Assert.That(HandInHand.Free(null), Is.False);
        }
    }
}
