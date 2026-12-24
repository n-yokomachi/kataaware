using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>道の区切りを横へ歪める形を親の回転と拡大と子の回転へ分ける</summary>
    public class RoadSkewTests
    {
        GameObject outer;
        Transform inner;

        [SetUp]
        public void Make()
        {
            outer = new GameObject("Slice");
            outer.hideFlags = HideFlags.HideAndDontSave;
            inner = new GameObject("Part").transform;
            inner.SetParent(outer.transform, false);
        }

        [TearDown]
        public void Clear()
        {
            Object.DestroyImmediate(outer);
        }

        void Apply(float k)
        {
            float a, b;
            Vector3 scale;
            RoadSkew.Split(k, out a, out scale, out b);
            outer.transform.localRotation = Quaternion.Euler(0f, a, 0f);
            outer.transform.localScale = scale;
            inner.localRotation = Quaternion.Euler(0f, b, 0f);
        }

        [Test]
        public void ParentAndChildTogetherShearSideways()
        {
            var points = new[]
            {
                new Vector3(0f, 0f, 20f), new Vector3(50f, 1f, 0f), new Vector3(-50f, 0f, 20f),
                new Vector3(4f, 0.5f, 7f), new Vector3(-120f, 2f, 13f),
            };
            foreach (var k in new[] { -0.3f, -0.05f, 0.02f, 0.176f, 0.4f })
            {
                Apply(k);
                foreach (var p in points)
                {
                    var want = new Vector3(p.x + k * p.z, p.y, p.z);
                    Assert.Less(Vector3.Distance(want, inner.TransformPoint(p)), 2e-3f, "k=" + k + " の " + p);
                }
            }
        }

        [Test]
        public void NoShearLeavesEverythingInPlace()
        {
            Apply(0f);
            var p = new Vector3(80f, 1f, 20f);
            Assert.Less(Vector3.Distance(p, inner.TransformPoint(p)), 1e-3f);
        }

        [Test]
        public void TheGroundKeepsItsArea()
        {
            foreach (var k in new[] { -0.3f, 0f, 0.176f })
            {
                float a, b;
                Vector3 scale;
                RoadSkew.Split(k, out a, out scale, out b);
                Assert.AreEqual(1f, scale.x * scale.z, 1e-5f, "k=" + k);
                Assert.AreEqual(1f, scale.y, 1e-6f, "高さは変えない");
            }
        }

        [Test]
        public void TheSplitRunsSmoothlyThroughZero()
        {
            float left, right, b;
            Vector3 scale;
            RoadSkew.Split(-1e-4f, out left, out scale, out b);
            RoadSkew.Split(1e-4f, out right, out scale, out b);
            Assert.AreEqual(left, right, 0.01f, "右の歪みと左の歪みの境で向きが飛ばない");
        }
    }
}
