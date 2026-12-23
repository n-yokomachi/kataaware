using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    public class NearLightsTests
    {
        [Test]
        public void ALampFadesBetweenTheTwoDistances()
        {
            Assert.AreEqual(1f, NearLights.Share(5f, 20f, 28f));
            Assert.AreEqual(1f, NearLights.Share(20f, 20f, 28f));
            Assert.AreEqual(0.5f, NearLights.Share(24f, 20f, 28f), 1e-4f);
            Assert.AreEqual(0f, NearLights.Share(28f, 20f, 28f));
            Assert.AreEqual(0f, NearLights.Share(90f, 20f, 28f));
        }

        [Test]
        public void OnlyTheNearLampIsLit()
        {
            var root = new GameObject("root");
            try
            {
                var near = Lamp(root.transform, 4f);
                var far = Lamp(root.transform, 60f);
                var run = root.AddComponent<NearLights>();
                run.Take(new[] { near, far }, 20f, 28f);
                run.Tick(Vector3.zero);
                Assert.IsTrue(near.enabled);
                Assert.AreEqual(3f, near.intensity, 1e-4f);
                Assert.IsFalse(far.enabled);
                // 近づけば元の強さに戻る
                run.Tick(new Vector3(0f, 0f, 58f));
                Assert.IsTrue(far.enabled);
                Assert.AreEqual(3f, far.intensity, 1e-4f);
                Assert.IsFalse(near.enabled);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void OnlyAsManyLampsAsTheCapAreLit()
        {
            var root = new GameObject("root");
            try
            {
                var lamps = new[] { Lamp(root.transform, 2f), Lamp(root.transform, 9f), Lamp(root.transform, 10f), Lamp(root.transform, 14f) };
                var run = root.AddComponent<NearLights>();
                run.Take(lamps, 20f, 28f, null, 2);
                foreach (var l in lamps) Assert.IsFalse(l.enabled, "預かった灯りは消しておく");
                run.Tick(Vector3.zero);
                Assert.IsTrue(lamps[0].enabled);
                Assert.AreEqual(3f, lamps[0].intensity, 1e-4f);
                // 次の灯りまで 1 m なので、入れ替わる手前まで弱まっている
                Assert.IsTrue(lamps[1].enabled);
                Assert.AreEqual(1f, lamps[1].intensity, 1e-4f);
                Assert.IsFalse(lamps[2].enabled);
                Assert.IsFalse(lamps[3].enabled);
            }
            finally { Object.DestroyImmediate(root); }
        }

        static Light Lamp(Transform parent, float z)
        {
            var go = new GameObject("lamp");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            var l = go.AddComponent<Light>();
            l.intensity = 3f;
            return l;
        }
    }
}
