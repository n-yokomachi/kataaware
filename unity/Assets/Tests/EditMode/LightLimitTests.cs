using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

namespace HalfAware.Tests
{
    /// <summary>
    /// ブラウザ版の灯りの数の上限。URP の WebGL はカメラ 1 台につき 32 個までで、超えた灯りは黙って消える。
    /// 路地裏は 57 個あり、通りを見渡すと看板の光が壁と路面から消えていた。
    /// そこで URP の設定パッケージ（Packages/com.unity.render-pipelines.universal-config）で上限を上げてある。
    /// URP を上げて設定パッケージを取り込み直したときに上限が戻っていないか、場面の灯りが上限を超えていないかをここで見る
    /// </summary>
    public class LightLimitTests
    {
        static int Limit(string name)
        {
            var type = Type.GetType("UnityEngine.Rendering.Universal.ShaderOptions, Unity.RenderPipelines.Universal.Config.Runtime");
            Assert.NotNull(type, "URP の設定パッケージが見つからない");
            var field = type.GetField(name);
            Assert.NotNull(field, name + " が無い。URP の設定パッケージの作りが変わった");
            return (int)field.GetRawConstantValue();
        }

        [Test]
        public void 場面の灯りはブラウザ版の上限に収まる()
        {
            var limit = Math.Min(Limit("k_MaxVisibleLightCountMobile"), Limit("k_MaxVisibleLightCountLowEndMobile"));
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (!scene.enabled) continue;
                var lights = 0;
                foreach (var block in Regex.Split(File.ReadAllText(scene.path), @"^--- ", RegexOptions.Multiline))
                {
                    if (block.StartsWith("!u!108 ") && block.Contains("\n  m_Enabled: 1")) lights++;
                    // NearLights の受け持つ灯りは消した形で保存され、再生中に most 個まで点く
                    var near = Regex.Match(block, @"\n  gone: [^\n]*\n  most: (\d+)");
                    if (near.Success) lights += int.Parse(near.Groups[1].Value);
                }
                Assert.LessOrEqual(lights, limit, scene.path + " の灯り");
            }
        }

        [Test]
        public void シェーダーとスクリプトの上限が同じ()
        {
            var shader = File.ReadAllText("Packages/com.unity.render-pipelines.universal-config/Runtime/ShaderConfig.cs.hlsl");
            foreach (var pair in new[]
            {
                new[] { "MAX_VISIBLE_LIGHT_COUNT_LOW_END_MOBILE", "k_MaxVisibleLightCountLowEndMobile" },
                new[] { "MAX_VISIBLE_LIGHT_COUNT_MOBILE", "k_MaxVisibleLightCountMobile" },
                new[] { "MAX_VISIBLE_LIGHT_COUNT_DESKTOP", "k_MaxVisibleLightCountDesktop" },
            })
            {
                var found = Regex.Match(shader, @"#define\s+" + pair[0] + @"\s*\(?(\d+)\)?");
                Assert.IsTrue(found.Success, pair[0]);
                Assert.AreEqual(Limit(pair[1]), int.Parse(found.Groups[1].Value), pair[0]);
            }
        }
    }
}
