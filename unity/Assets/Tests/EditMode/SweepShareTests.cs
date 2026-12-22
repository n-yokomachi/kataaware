using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>
    /// 走る車を照らす灯りの付け替え。街灯の間隔 36 m・届く距離 22 m（BuildDriveLight）で、
    /// 付け替わる瞬間に明るさが飛ばないことを見る
    /// </summary>
    public class SweepShareTests
    {
        const float Step = 36f;
        const float Reach = 22f;
        const float Power = 62f;

        /// <summary>車から見て phase だけ前にある街灯の列が、車を照らす強さ</summary>
        static float Lit(float phase)
        {
            float best = 0f, second = 0f;
            for (var k = -3; k <= 3; k++)
            {
                var z = phase + k * Step;
                var felt = Power * SweepShare.Fade(z, Reach) / (z * z + 33f);
                if (felt > best) { second = best; best = felt; }
                else if (felt > second) second = felt;
            }
            return best * SweepShare.Share(best, second);
        }

        [Test]
        public void 灯りを付け替えても明るさは飛ばない()
        {
            // 28 m/s・60 fps で 1 フレーム 0.47 m
            var last = Lit(0f);
            for (var z = 0f; z <= Step; z += 0.47f)
            {
                var now = Lit(z);
                Assert.Less(Mathf.Abs(now - last), 0.20f, "z=" + z);
                last = now;
            }
            Assert.AreEqual(0f, Lit(Step * 0.5f), 0.0001f, "並んだところで消える");
        }

        [Test]
        public void 頭の上を過ぎるところが一番明るい()
        {
            Assert.Greater(Lit(0f), Lit(5f));
            Assert.Greater(Lit(5f), Lit(12f));
        }

        [Test]
        public void 車内へ入る光は前から来る灯りが一番多く後ろへ抜けると消える()
        {
            Assert.Greater(SweepShare.Enter(7f), 0.95f);
            Assert.Less(SweepShare.Enter(0f), 0.5f);
            Assert.Less(SweepShare.Enter(-7f), 0.01f);
        }

        [Test]
        public void 前照灯は車の後ろへ回ると照らさない()
        {
            var back = Vector3.back;
            Assert.Greater(SweepShare.Lobe(back, new Vector3(-3.5f, 0f, -20f), 5f), 0.8f);
            Assert.AreEqual(0f, SweepShare.Lobe(back, new Vector3(-3.5f, 0f, 4f), 5f));
            Assert.AreEqual(1f, SweepShare.Lobe(back, new Vector3(-3.5f, 0f, 4f), 0f));
        }

        [Test]
        public void 円錐は車がちょうど収まる()
        {
            var half = SweepShare.Cone(8f, 2.2f) * 0.5f * Mathf.Deg2Rad;
            Assert.AreEqual(2.2f, 8f * Mathf.Sin(half), 0.001f);
        }
    }
}
