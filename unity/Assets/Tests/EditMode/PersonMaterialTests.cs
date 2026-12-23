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
                Assert.Greater(m.GetFloat("_LidDensity"), 0f, path);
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
    }
}
