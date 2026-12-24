using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// ブラウザ版の書き出し。組み立ての一覧（EditorBuildSettings）に入っているシーンを、公開と同じリリースの設定で書き出す。
    ///
    /// コマンドラインからは <c>-batchmode -quit -executeMethod HalfAware.EditorTools.WebBuild.Release -haOut 出力先</c>。
    /// <see cref="Bench"/> は計測の道具（<c>WebBench</c>）を加えた書き出しで、公開には使わない。
    /// PlayerSettings は書き換えない（計測の HALFAWARE_BENCH は、この書き出しの間だけ渡す）。
    /// <c>-haNames</c> を付けると関数の名前を残す。Chrome のプロファイラで、時間のかかる関数を名前で読むため（run.mjs の --profile）。
    /// build.wasm が大きくなるので、容量の比較には使わない。
    /// <c>-haMesh low</c>（medium、high、off）で、書き出しの間だけメッシュを圧縮する（<see cref="Meshes"/>）
    /// </summary>
    public static class WebBuild
    {
        const string DefaultRelease = "Builds/web";
        const string DefaultBench = "Builds/web-bench";
        const ModelImporterMeshCompression DefaultMesh = ModelImporterMeshCompression.Off;
        /// <summary>圧縮を入れる前のメッシュのファイルを取っておく所</summary>
        const string Kept = "Library/WebBuildMeshes";
        static readonly Regex Squeezed = new Regex("m_MeshCompression: [1-3]");

        [MenuItem("HalfAware/Web: build")]
        public static void Release()
        {
            Run(Argument("-haOut") ?? DefaultRelease);
        }

        [MenuItem("HalfAware/Web: build for the benchmark")]
        public static void Bench()
        {
            Run(Argument("-haOut") ?? DefaultBench, "HALFAWARE_BENCH");
        }

        static void Run(string output, params string[] defines)
        {
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
                extraScriptingDefines = defines,
            };
            var symbols = PlayerSettings.WebGL.debugSymbolMode;
            if (Environment.GetCommandLineArgs().Contains("-haNames")) PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Embedded;
            BuildReport report;
            // 前の書き出しが途中で落ちていたら、圧縮したままのメッシュが残っている
            Restore();
            try
            {
                Meshes(MeshOption());
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                PlayerSettings.WebGL.debugSymbolMode = symbols;
                Restore();
            }
            var text = Summary(report, output);
            Debug.Log(text);
            if (Directory.Exists(output)) File.WriteAllText(Path.Combine(output, "build-report.txt"), text);
            if (report.summary.result == BuildResult.Succeeded) return;
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else Debug.LogError("書き出しに失敗した: " + report.summary.result);
        }

        static ModelImporterMeshCompression MeshOption()
        {
            var name = Argument("-haMesh");
            if (name == null) return DefaultMesh;
            return (ModelImporterMeshCompression)Enum.Parse(typeof(ModelImporterMeshCompression), name, true);
        }

        /// <summary>
        /// 組み立てたメッシュ（Models の下の .asset）に、書き出しで使う圧縮の段を入れる。
        /// 組み立ての側で入れると、組み直した場所だけ圧縮が抜ける。書き出しの前にまとめて入れ、終わったら元へ戻す。
        /// 保存すると頂点の値も丸めて書かれ、段を Off に戻しても元の値にはならないので、
        /// 先にファイルを <see cref="Kept"/> へ写しておき、<see cref="Restore"/> でファイルごと戻す
        /// </summary>
        static void Meshes(ModelImporterMeshCompression level)
        {
            if (level == ModelImporterMeshCompression.Off) return;
            // 保存していない変更まで一緒に書き出して失わないよう、先に全部を保存してから写す
            AssetDatabase.SaveAssets();
            var paths = AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/Models" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".asset", StringComparison.Ordinal))
                .Distinct()
                .Where(p => Held(p).Any(m => MeshUtility.GetMeshCompression(m) == ModelImporterMeshCompression.Off))
                .ToArray();
            foreach (var path in paths)
            {
                var copy = Path.Combine(Kept, path);
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                File.Copy(path, copy, true);
            }
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var path in paths)
                    foreach (var mesh in Held(path))
                    {
                        MeshUtility.SetMeshCompression(mesh, level);
                        EditorUtility.SetDirty(mesh);
                        AssetDatabase.SaveAssetIfDirty(mesh);
                    }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            Debug.Log("メッシュの圧縮: " + level + "、" + paths.Length + " 個");
        }

        /// <summary>
        /// 写しておいたメッシュのファイルを元の所へ戻す。写しが無ければ何もしない。
        /// 書き出しが落ちた後に組み直したメッシュは圧縮の段が 0 に戻っているので、古い写しで上書きしない
        /// </summary>
        static void Restore()
        {
            if (!Directory.Exists(Kept)) return;
            var files = Directory.GetFiles(Kept, "*.asset", SearchOption.AllDirectories);
            var back = 0;
            foreach (var copy in files)
            {
                var path = copy.Substring(Kept.Length + 1).Replace('\\', '/');
                if (!File.Exists(path) || !Squeezed.IsMatch(File.ReadAllText(path))) continue;
                File.Copy(copy, path, true);
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
                back++;
            }
            Directory.Delete(Kept, true);
            AssetDatabase.Refresh();
            Debug.Log("メッシュを圧縮の前へ戻した: " + back + " 個");
        }

        static Mesh[] Held(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray();
        }

        /// <summary>出来上がりの容量と、容量の大きいアセットの一覧</summary>
        static string Summary(BuildReport report, string output)
        {
            var sb = new StringBuilder();
            var s = report.summary;
            sb.AppendLine("ブラウザ版の書き出し: " + s.result + "、" + s.totalTime.TotalMinutes.ToString("0.0") + " 分、エラー " + s.totalErrors + "、警告 " + s.totalWarnings);
            var folder = Path.Combine(output, "Build");
            if (Directory.Exists(folder))
                foreach (var f in new DirectoryInfo(folder).GetFiles().OrderByDescending(f => f.Length))
                    sb.AppendLine("  " + f.Name + "  " + Megabytes((ulong)f.Length));
            var assets = report.packedAssets.SelectMany(p => p.contents).ToArray();
            sb.AppendLine("種類ごとの容量（圧縮する前）");
            foreach (var g in assets.GroupBy(c => c.type.Name).OrderByDescending(g => g.Sum(c => (long)c.packedSize)).Take(12))
                sb.AppendLine("  " + g.Key + "  " + Megabytes((ulong)g.Sum(c => (long)c.packedSize)));
            sb.AppendLine("容量の大きいアセット（圧縮する前）");
            foreach (var g in assets.GroupBy(c => c.sourceAssetPath).OrderByDescending(g => g.Sum(c => (long)c.packedSize)).Take(60))
                sb.AppendLine("  " + Megabytes((ulong)g.Sum(c => (long)c.packedSize)) + "  " + g.Key);
            return sb.ToString();
        }

        static string Megabytes(ulong bytes)
        {
            return (bytes / 1048576.0).ToString("0.00") + " MB";
        }

        /// <summary>コマンドラインの name の次の語。無ければ null</summary>
        static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
