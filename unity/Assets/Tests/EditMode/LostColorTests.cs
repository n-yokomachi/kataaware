using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    public class LostColorTests
    {
        [TestCase("Room")]
        [TestCase("Alley")]
        [TestCase("Connect")]
        [TestCase("Rest")]
        [TestCase("Notice")]
        public void 現実のロンドンでは黄と緑と茶が薄い(string scene)
        {
            Assert.AreEqual(LostColor.London, LostColor.Of(scene, -1));
        }

        [TestCase("Title")]
        [TestCase("Dive")]
        [TestCase("Village")]
        [TestCase("Ending")]
        public void 記憶と村には全部の色がある(string scene)
        {
            Assert.AreEqual(0f, LostColor.Of(scene, -1));
        }

        [Test]
        public void 車の場面では帯が進むほど色が戻り最後には全部戻る()
        {
            Assert.AreEqual(LostColor.London, LostColor.Of("Drive", -1));
            for (var band = 1; band < 5; band++)
                Assert.LessOrEqual(LostColor.Of("Drive", band), LostColor.Of("Drive", band - 1));
            Assert.AreEqual(0f, LostColor.Of("Drive", 4));
        }

        [TestCase(-1, 0, false)]
        [TestCase(0, 1, false)]
        [TestCase(2, 2, false)]
        [TestCase(-1, 2, true)]
        [TestCase(2, 0, true)]
        public void 帯を飛ばして入った時だけすぐにその帯の色になる(int from, int to, bool skipped)
        {
            Assert.AreEqual(skipped, LostColor.Skipped(from, to));
        }

        [Test]
        public void 黄は薄まり赤と青緑は変わらない()
        {
            Assert.Less(Chroma(Lose(new Color(1f, 0.85f, 0.2f))), Chroma(new Color(1f, 0.85f, 0.2f)) * 0.5f);
            foreach (var kept in new[] { new Color(0.8f, 0.15f, 0.25f), new Color(0.2f, 0.7f, 0.9f), new Color(0.8f, 0.3f, 0.9f) })
                Assert.AreEqual(Chroma(kept), Chroma(Lose(kept)), 0.02f, kept.ToString());
        }

        static float Chroma(Color c)
        {
            return Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
        }

        /// <summary>Ps1 のパスを標準の型で 1 画素に掛ける。段の刻みは外す</summary>
        static Color Lose(Color c)
        {
            var source = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            source.SetPixel(0, 0, c);
            source.Apply();
            var target = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var material = new Material(Shader.Find("HalfAware/Ps1"));
            var active = RenderTexture.active;
            try
            {
                material.SetFloat("_Levels", 64f);
                material.SetFloat("_Dither", 0f);
                material.SetTexture("_BlitTexture", source);
                material.SetVector("_BlitScaleBias", new Vector4(1f, 1f, 0f, 0f));
                Shader.SetGlobalFloat(LostColor.GlobalName, LostColor.London);
                Graphics.SetRenderTarget(target);
                material.SetPass(0);
                Graphics.DrawProceduralNow(MeshTopology.Triangles, 3);
                var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                read.Apply();
                var seen = read.GetPixel(0, 0);
                Object.DestroyImmediate(read);
                return seen;
            }
            finally
            {
                Shader.SetGlobalFloat(LostColor.GlobalName, 0f);
                RenderTexture.active = active;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(material);
            }
        }
    }
}
