using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    public class ContactShadeTests
    {
        [Test]
        public void レンダラーの影の濃さを読み書きできる()
        {
            var kept = ContactShade.Read();
            Assert.GreaterOrEqual(kept, 0f, "PC_Renderer に ScreenSpaceAmbientOcclusion が無いか、URP の項目の名前が変わった");
            try
            {
                ContactShade.Put(0.85f);
                Assert.AreEqual(0.85f, ContactShade.Read(), 1e-4f);
            }
            finally
            {
                ContactShade.Put(kept);
            }
        }

        [TestCase(0.19f, 1f)]
        [TestCase(0.8f, 0f)]
        public void 顔が画面いっぱいまで寄ると影が消える(float share, float left)
        {
            Assert.AreEqual(left, ContactShade.Near(share), 1e-4f);
        }

        [TestCase(0.5f, true)]
        [TestCase(1.6f, false)]
        public void 顔に寄ったカメラほど顔の割合が大きい(float away, bool close)
        {
            var eye = new GameObject("eye");
            var head = new GameObject("Bip01 Head");
            try
            {
                var cam = eye.AddComponent<Camera>();
                cam.enabled = false;
                cam.fieldOfView = 40f;
                head.transform.position = new Vector3(0f, 0f, away);
                var share = ContactShade.Share(cam, head.transform);
                Assert.AreEqual(close ? 0f : 1f, ContactShade.Near(share), 1e-4f, "割合 " + share);
                head.transform.position = new Vector3(0f, 0f, -away);
                Assert.AreEqual(0f, ContactShade.Share(cam, head.transform), "後ろの顔は数えない");
            }
            finally
            {
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(head);
            }
        }

        [TestCase("Title")]
        [TestCase("Drive")]
        public void タイトルと夜の車では影の計算を飛ばす(string scene)
        {
            Assert.AreEqual(0f, ContactShade.Of(scene));
        }

        [TestCase("Room")]
        [TestCase("Village")]
        [TestCase("Ending")]
        public void 元の陰が深い場面は記憶の中より薄い(string scene)
        {
            Assert.Greater(ContactShade.Of(scene), 0f);
            Assert.Less(ContactShade.Of(scene), ContactShade.Of("Dive"));
        }
    }
}
