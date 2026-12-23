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
    }
}
