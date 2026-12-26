using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.Tests
{
    /// <summary>近くで見る人物のマテリアルが人物のシェーダーで、髪の房だけが影を落とさないこと</summary>
    public class PersonMaterialTests
    {
        const string Models = "Assets/Models/rocketbox/";
        const string People = "Assets/Models/generated/dive/People/";

        static Material Load(string path)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.IsNotNull(m, path);
            Assert.AreEqual("HalfAware/Person", m.shader.name, path);
            return m;
        }

        /// <summary>人物のシェーダーは _BaseMap を読むので、空だと白く写る</summary>
        [Test]
        public void EveryPersonMaterialHasItsPicture()
        {
            var seen = 0;
            var bare = new System.Collections.Generic.List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Models/rocketbox" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader.name != "HalfAware/Person") continue;
                seen++;
                if (m.GetTexture("_BaseMap") == null) bare.Add(path);
            }
            Assert.Greater(seen, 0);
            Assert.IsEmpty(bare);
        }

        [Test]
        public void TheShaderCompiles()
        {
            var shader = Shader.Find("HalfAware/Person");
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
        }

        /// <summary>WebGL（GLES3）で、ゲームが使うキーワードの組が組めること</summary>
        [Test]
        public void EveryPassCompilesForWebGL()
        {
            var sub = ShaderUtil.GetShaderData(Shader.Find("HalfAware/Person")).GetSubshader(0);
            for (var i = 0; i < sub.PassCount; i++)
            {
                var pass = sub.GetPass(i);
                var words = pass.Name == "ForwardLit"
                    ? new[] { "_MAIN_LIGHT_SHADOWS_CASCADE", "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS", "_SHADOWS_SOFT", "_LIGHT_LAYERS", "_CLUSTER_LIGHT_LOOP", "_METALLICSPECGLOSSMAP", "_EMISSION", "_ALPHATEST_ON", "FOG_EXP2" }
                    : new[] { "_ALPHATEST_ON" };
                foreach (var stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
                {
                    var made = pass.CompileVariant(stage, words, ShaderCompilerPlatform.GLES3x, BuildTarget.WebGL);
                    Assert.IsTrue(made.Success, pass.Name + " " + stage + ": " + string.Join("\n", System.Array.ConvertAll(made.Messages, m => m.message)));
                }
            }
        }

        [TestCase(Models + "Face14_Hair14_BodySports02/Painted/")]
        [TestCase(Models + "Face14_Hair14_GardenWear/Painted/")]
        [TestCase(Models + "Face14_Hair14_MadeDress/Painted/")]
        public void OnlyTheStrandsOfTheSistersCastNoShadow(string dir)
        {
            Assert.IsTrue(Load(dir + "Head_self.mat").GetShaderPassEnabled("ShadowCaster"));
            Assert.IsTrue(Load(dir + "Body.mat").GetShaderPassEnabled("ShadowCaster"));
            var hair = Load(dir + "Hair.mat");
            Assert.IsTrue(hair.IsKeywordEnabled("_ALPHATEST_ON"));
            Assert.IsFalse(hair.GetShaderPassEnabled("ShadowCaster"));
        }

        [Test]
        public void EveryoneInTheMemoriesUsesThePersonShader()
        {
            var found = AssetDatabase.FindAssets("t:Material", new[] { People.TrimEnd('/') });
            Assert.Greater(found.Length, 0);
            foreach (var guid in found)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                Assert.AreEqual(!path.EndsWith("_Hair.mat"), Load(path).GetShaderPassEnabled("ShadowCaster"), path);
            }
        }

        /// <summary>閉じた瞼を肌の色へ替える値が、記憶の全員と主人公・片割れ・庭の女性の頭に入っていること</summary>
        [Test]
        public void EveryHeadHasTheColorOfClosedLids()
        {
            var heads = new System.Collections.Generic.List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { People.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith("_Head.mat")) heads.Add(path);
            }
            Assert.AreEqual(16, heads.Count);
            foreach (var who in new[] { "Face14_Hair14_BodySports02", "Face14_Hair14_GardenWear", "Face14_Hair14_MadeDress" }) heads.Add(Models + who + "/Painted/Head_self.mat");
            foreach (var path in heads)
            {
                var m = Load(path);
                var skin = m.GetColor("_LidColor");
                Assert.AreEqual(1f, skin.a, path);
                Assert.Greater(skin.r, skin.b, path);
                Assert.AreEqual(Vector4.zero, m.GetVector("_LidShut"), path);
                foreach (var name in new[] { "_LidL", "_LidR" })
                {
                    var at = m.GetVector(name);
                    // 目の幅は顔の絵の 5〜10% ほど。広がりすぎると瞼でない所まで替わる
                    Assert.That(at.z, Is.InRange(0.015f, 0.06f), path + " " + name);
                    Assert.That(at.w, Is.InRange(0.003f, 0.03f), path + " " + name);
                }
                var map = m.GetTexture("_LidMap");
                Assert.IsNotNull(map, path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(map));
                Assert.IsFalse(ti.sRGBTexture, path);
                Assert.IsFalse(ti.mipmapEnabled, path);
            }
        }

        /// <summary>瞼の色が、閉じた目でだけ、頭のテクスチャの瞼の範囲の中だけに出ること。頬や口元や首の画素は替わらない</summary>
        [Test]
        public void TheLidColorStaysInsideTheLids()
        {
            const int Side = 256;
            foreach (var path in new[] { Models + "Face14_Hair14_MadeDress/Painted/Head_self.mat", People + "Emily_Head.mat", People + "Priya_Head.mat" })
            {
                OnPage(Load(path), Side, (m, eye, target) =>
                {
                    Vector4 l = m.GetVector("_LidL"), r = m.GetVector("_LidR");
                    // 頭の絵の全体と、両目の寄り。ゲームの絵の粗さでは、全体の絵の瞼は 1 画素ほどに潰れる
                    foreach (var view in new[] { new Vector3(0.5f, 0.5f, 0.5f), new Vector3((l.x + r.x) / 2f, (l.y + r.y) / 2f, 0.12f) })
                    {
                        eye.transform.position = new Vector3(view.x - 0.5f, 500f + view.y - 0.5f, -1f);
                        eye.orthographicSize = view.z;
                        m.SetColor("_LidColor", Color.green);
                        m.SetVector("_LidShut", Vector4.zero);
                        var open = Shot(eye, target);
                        m.SetVector("_LidShut", new Vector4(1f, 1f, 0f, 0f));
                        var shut = Shot(eye, target);
                        m.SetColor("_LidColor", Color.clear);
                        var none = Shot(eye, target);
                        var pixel = 2f * view.z / Side;
                        // 粗くした画素の 1 つ分は、範囲の縁からはみ出してよい
                        var slack = 4f * pixel;
                        var inside = 0;
                        for (var i = 0; i < open.Length; i++)
                        {
                            Assert.AreEqual(none[i], open[i], path + " の開いた目が替わった");
                            if (none[i].Equals(shut[i])) continue;
                            var uv = new Vector2(view.x - view.z + (i % Side + 0.5f) * pixel, view.y - view.z + (i / Side + 0.5f) * pixel);
                            System.Func<Vector4, bool> within = e => Mathf.Abs(uv.x - e.x) <= e.z + slack && Mathf.Abs(uv.y - e.y) <= e.w + slack;
                            Assert.IsTrue(within(l) || within(r), path + " の瞼の外が替わった: " + uv);
                            inside++;
                        }
                        if (view.z < 0.5f) Assert.Greater(inside, 50, path);
                    }
                });
            }
        }

        /// <summary>片割れの上唇に描いてある閉じた口の影が、開いた口でだけ、唇の範囲の中だけで明るくなること。閉じた口の絵は替わらない</summary>
        [Test]
        public void TheShadowOnTheUpperLipGoesOnlyFromAnOpenMouth()
        {
            const int Side = 256;
            OnPage(Load(Models + "Face14_Hair14_GardenWear/Painted/Head_self.mat"), Side, (m, eye, target) =>
            {
                var at = m.GetVector("_LipAt");
                Assert.AreEqual(1f, m.GetColor("_LipColor").a);
                Assert.AreEqual(0f, m.GetFloat("_LipPart"));
                const float Half = 0.1f;
                eye.transform.position = new Vector3(at.x - 0.5f, 500f + at.y - 0.5f, -1f);
                eye.orthographicSize = Half;
                var shut = Shot(eye, target);
                m.SetFloat("_LipPart", 1f);
                var open = Shot(eye, target);
                var pixel = 2f * Half / Side;
                var slack = 4f * pixel;
                var inside = 0;
                for (var i = 0; i < shut.Length; i++)
                {
                    if (shut[i].Equals(open[i])) continue;
                    var off = new Vector2(-Half + (i % Side + 0.5f) * pixel, -Half + (i / Side + 0.5f) * pixel);
                    Assert.IsTrue(Mathf.Abs(off.x) <= at.z + slack && Mathf.Abs(off.y) <= at.w + slack, "唇の外が替わった: " + off);
                    Assert.IsTrue(open[i].r >= shut[i].r && open[i].g >= shut[i].g && open[i].b >= shut[i].b, "暗くなった: " + off);
                    inside++;
                }
                Assert.Greater(inside, 200);
            });
        }

        /// <summary>唇の間に細い影ができるだけのほほえみ（1 度）では影を残し、歯を見せる笑み（5 度）では消し切る</summary>
        [Test]
        public void TheLipShadowStaysInAClosedSmile()
        {
            Assert.AreEqual(0f, PersonMotion.LipPart(0f));
            Assert.AreEqual(0f, PersonMotion.LipPart(1f));
            Assert.AreEqual(1f, PersonMotion.LipPart(5f));
        }

        /// <summary>マテリアルの写しを正方形の板に貼り、正面から side 画素角の絵に写すカメラを渡す。板の真ん中は (0, 500, 0) で、一辺 1 m が UV の 0〜1</summary>
        static void OnPage(Material of, int side, System.Action<Material, Camera, RenderTexture> look)
        {
            var m = new Material(of);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var eye = new GameObject("eye").AddComponent<Camera>();
            var target = new RenderTexture(side, side, 24, RenderTextureFormat.ARGB32);
            try
            {
                quad.transform.position = new Vector3(0f, 500f, 0f);
                quad.GetComponent<Renderer>().sharedMaterial = m;
                eye.orthographic = true;
                eye.nearClipPlane = 0.1f;
                eye.farClipPlane = 2f;
                eye.allowMSAA = false;
                eye.targetTexture = target;
                look(m, eye, target);
            }
            finally
            {
                eye.targetTexture = null;
                Object.DestroyImmediate(eye.gameObject);
                Object.DestroyImmediate(quad);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(m);
            }
        }

        /// <summary>続けて撮った二枚が同じになるまで撮り直す。シーンを開いた直後の一枚目は明るさが揃わない</summary>
        static Color32[] Shot(Camera eye, RenderTexture target)
        {
            var last = Once(eye, target);
            for (var i = 0; i < 5; i++)
            {
                var again = Once(eye, target);
                var same = System.Linq.Enumerable.SequenceEqual(last, again);
                last = again;
                if (same) return last;
            }
            Assert.Fail("続けて撮った絵が揃わない");
            return last;
        }

        static Color32[] Once(Camera eye, RenderTexture target)
        {
            eye.Render();
            var was = RenderTexture.active;
            RenderTexture.active = target;
            var t = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = was;
            var px = t.GetPixels32();
            Object.DestroyImmediate(t);
            return px;
        }
    }
}
