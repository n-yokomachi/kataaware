using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>身を乗り出す動きの形（LeanShape）</summary>
    public class LeanShapeTests
    {
        static readonly LeanShape Shape = new LeanShape(0.7f, 0.5f, 0.8f, 0.10f, 0.02f);

        [Test]
        public void ItGoesOutStaysAndComesBack()
        {
            Assert.AreEqual(0f, Shape.Weight(0f), 1e-5f);
            Assert.AreEqual(0.5f, Shape.Weight(0.35f), 1e-4f);
            Assert.AreEqual(1f, Shape.Weight(0.7f), 1e-5f);
            Assert.AreEqual(1f, Shape.Weight(1.19f), 1e-5f);
            Assert.AreEqual(0.5f, Shape.Weight(1.6f), 1e-4f);
            Assert.AreEqual(0f, Shape.Weight(2.0f), 1e-5f);
            Assert.AreEqual(0f, Shape.Weight(5f), 1e-5f);
            Assert.AreEqual(2.0f, Shape.Length, 1e-5f);
        }

        [Test]
        public void TheEyeMovesAheadAndDown()
        {
            var at = Shape.Offset(0.7f, Vector3.forward);
            Assert.AreEqual(0f, at.x, 1e-6f);
            Assert.AreEqual(-0.02f, at.y, 1e-6f);
            Assert.AreEqual(0.10f, at.z, 1e-6f);
            Assert.AreEqual(0f, Shape.Offset(0f, Vector3.forward).magnitude, 1e-6f);
        }

        [Test]
        public void TheDefaultIsTheGardenMemorysShape()
        {
            var go = new GameObject("garden");
            try
            {
                var made = go.AddComponent<GardenMemoryDirector>().LeanForm;
                var kept = LeanShape.Default;
                Assert.AreEqual(kept.Out, made.Out);
                Assert.AreEqual(kept.Hold, made.Hold);
                Assert.AreEqual(kept.Back, made.Back);
                Assert.AreEqual(kept.Reach, made.Reach);
                Assert.AreEqual(kept.Drop, made.Drop);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
