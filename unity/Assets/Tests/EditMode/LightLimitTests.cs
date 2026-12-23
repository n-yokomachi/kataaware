using System;
using System.Collections.Generic;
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
                Assert.LessOrEqual(Count(File.ReadAllText(scene.path)), limit, scene.path + " の灯り");
            }
        }

        /// <summary>
        /// 同時に点く灯りの数。点けて保存した灯りと、NearLights が再生中に点ける上限（most）を足す。
        /// 場面 8 の帯（Band0・Band1…）は一つしか出ないので、同じ親の下では多い方だけを数える
        /// </summary>
        static int Count(string text)
        {
            var names = new Dictionary<string, string>();
            var bodies = new Dictionary<string, string>();
            var fathers = new Dictionary<string, string>();
            var owners = new Dictionary<string, string>();
            var lit = new List<string>();
            var total = 0;
            foreach (var block in Regex.Split(text, @"^--- ", RegexOptions.Multiline))
            {
                var head = Regex.Match(block, @"^!u!(\d+) &(-?\d+)");
                if (!head.Success) continue;
                var id = head.Groups[2].Value;
                switch (head.Groups[1].Value)
                {
                    case "1":
                        names[id] = Regex.Match(block, @"\n  m_Name: ([^\r\n]*)").Groups[1].Value;
                        break;
                    case "4":
                    case "224":
                        var owner = Link(block, "m_GameObject");
                        bodies[owner] = id;
                        owners[id] = owner;
                        fathers[id] = Link(block, "m_Father");
                        break;
                    case "108":
                        if (block.Contains("\n  m_Enabled: 1")) lit.Add(Link(block, "m_GameObject"));
                        break;
                    case "114":
                        var near = Regex.Match(block, @"\n  gone: [^\r\n]*\r?\n  most: (\d+)");
                        if (near.Success) total += int.Parse(near.Groups[1].Value);
                        break;
                }
            }
            var bands = new Dictionary<string, Dictionary<string, int>>();
            foreach (var light in lit)
            {
                string band = null, row = null, at;
                bodies.TryGetValue(light, out at);
                while (at != null && band == null)
                {
                    string owner, name, father;
                    fathers.TryGetValue(at, out father);
                    if (owners.TryGetValue(at, out owner) && names.TryGetValue(owner, out name) && Regex.IsMatch(name, @"^Band\d+$"))
                    {
                        band = name;
                        row = father ?? "";
                    }
                    at = father;
                }
                if (band == null) { total++; continue; }
                if (!bands.ContainsKey(row)) bands[row] = new Dictionary<string, int>();
                int had;
                bands[row].TryGetValue(band, out had);
                bands[row][band] = had + 1;
            }
            foreach (var row in bands.Values)
            {
                var most = 0;
                foreach (var n in row.Values) most = Math.Max(most, n);
                total += most;
            }
            return total;
        }

        static string Link(string block, string field)
        {
            return Regex.Match(block, @"\n  " + field + @": \{fileID: (-?\d+)").Groups[1].Value;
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
