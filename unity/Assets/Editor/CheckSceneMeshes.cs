using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 書き出しの前に、シーンが指すメッシュとプレハブがそろっているかを数え、欠けがあれば書き出しを止める。
    ///
    /// 路地裏とエンディングのメッシュは大きいのでリポジトリに入れていない。clone した直後や、別の clone で組んだシーンを取り込んだ後は、
    /// シーンが指すメッシュがプロジェクトに無い。Unity はそれでも書き出しを通すので、景色と人の無い場面がそのまま公開される。
    /// <c>HalfAware/Web: build</c> でも、エディタの Build Settings からの書き出しでも、最初にここを通る。
    ///
    /// シーンは開かず、ファイルの文字（YAML）から guid を拾って、その guid のアセットがあるかを見る。
    /// 開いているシーンに触らず、全部の場面を数秒で数えられる
    /// </summary>
    public sealed class CheckSceneMeshes : IPreprocessBuildWithReport
    {
        /// <summary>メッシュを組み直すメニュー。ここに無いシーンのメッシュはリポジトリに入っている</summary>
        static readonly Dictionary<string, string> Rebuild = new Dictionary<string, string>
        {
            { "Alley", "HalfAware/Build the alley" },
            { "Ending", "HalfAware/Build the ending" },
        };

        /// <summary>メッシュ（MeshFilter・SkinnedMeshRenderer・MeshCollider）と、置いたプレハブやモデルの元</summary>
        static readonly Regex Reference = new Regex(@"^\s*(?:m_Mesh|m_SourcePrefab): \{fileID: -?\d+, guid: ([0-9a-f]{32})", RegexOptions.Multiline);

        /// <summary>Unity に入っている物（四角・球など）の guid の頭</summary>
        const string BuiltIn = "0000000000000000";

        public int callbackOrder { get { return 0; } }

        public void OnPreprocessBuild(BuildReport report)
        {
            string text;
            if (Missing(out text) > 0) throw new BuildFailedException(text);
            Debug.Log(text);
        }

        [MenuItem("HalfAware/Web: check the scene meshes")]
        public static void Run()
        {
            string text;
            var missing = Missing(out text);
            if (missing == 0) { Debug.Log(text); return; }
            Debug.LogError(text);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }

        /// <summary>書き出すシーンの全部で欠けている数。text には場面ごとの数と、組み直すメニューを書く</summary>
        static int Missing(out string text)
        {
            var sb = new StringBuilder();
            var total = 0;
            foreach (var path in EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path))
            {
                var all = References(File.ReadAllText(path));
                var lost = all.Count(guid => !Exists(guid));
                total += lost;
                if (lost == 0) continue;
                var name = Path.GetFileNameWithoutExtension(path);
                string menu;
                sb.Append("  ").Append(name).Append(": ").Append(all.Count).Append("個のうち").Append(lost).Append("個が見つからない。");
                sb.AppendLine(Rebuild.TryGetValue(name, out menu) ? menu + " を走らせてシーンを保存する" : "メッシュのファイルがプロジェクトに入っていない");
            }
            text = total == 0
                ? "シーンのメッシュの検査: 欠けは無い"
                : "シーンのメッシュが" + total + "個欠けているので書き出しを止めた。このまま書き出すと、欠けた場面の景色や人が出ない\n" + sb;
            return total;
        }

        /// <summary>シーンのファイルの文字から、指しているメッシュとプレハブの guid を重なり無しで拾う。Unity に入っている物は除く</summary>
        public static HashSet<string> References(string scene)
        {
            var found = new HashSet<string>();
            foreach (Match m in Reference.Matches(scene))
            {
                var guid = m.Groups[1].Value;
                if (!guid.StartsWith(BuiltIn, StringComparison.Ordinal)) found.Add(guid);
            }
            return found;
        }

        /// <summary>
        /// guid のアセットがあるか。アセットの一覧には消したファイルの行が残ることがあるので、Assets の中はファイルの有る無しも見る
        /// </summary>
        static bool Exists(string guid)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) return false;
            return !path.StartsWith("Assets/", StringComparison.Ordinal) || File.Exists(path);
        }
    }
}
