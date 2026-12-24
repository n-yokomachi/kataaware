using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>机の天板に映る画面の置き場と、点いた時だけ出す所</summary>
    public sealed class DeskSheenTests
    {
        GameObject root;

        [SetUp]
        public void SetUp() { root = new GameObject("DeskSheenTests"); }

        [TearDown]
        public void TearDown() { Object.DestroyImmediate(root); }

        [Test]
        public void TheFaceOfAScreenLooksAtTheSeat()
        {
            var screen = new GameObject("Face").transform;
            screen.SetParent(root.transform, false);
            screen.position = new Vector3(1.5f, 1.1f, 2.6f);
            screen.localScale = new Vector3(0.81f, 0.48f, 0.012f);
            DeskSheen.Lay(screen, out var at, out var right, out var up, out var front);
            Assert.AreEqual(2.594f, at.z, 1e-4f, "面は座る側（−z）の表");
            Assert.AreEqual(-1f, front.z, 1e-4f);
            Assert.AreEqual(0.405f, right.w, 1e-4f);
            Assert.AreEqual(0.24f, up.w, 1e-4f);
            Assert.AreEqual(1f, right.x, 1e-4f);
            Assert.AreEqual(1f, up.y, 1e-4f);
        }

        [Test]
        public void TheSheenHidesWhileTheScreensAreDark()
        {
            var board = GameObject.CreatePrimitive(PrimitiveType.Quad);
            board.transform.SetParent(root.transform, false);
            var face = board.GetComponent<Renderer>();
            var sheen = root.AddComponent<DeskSheen>();
            var so = new SerializedObject(sheen);
            so.FindProperty("top").objectReferenceValue = face;
            so.ApplyModifiedPropertiesWithoutUndo();
            sheen.Show(Vector3.zero);
            Assert.IsFalse(face.enabled);
            sheen.Show(new Vector3(0.02f, 0.1f, 0.04f));
            Assert.IsTrue(face.enabled);
            sheen.Show(Vector3.zero);
            Assert.IsFalse(face.enabled);
        }
    }
}
