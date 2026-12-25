using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// ブラウザ版の書き出し。組み立ての一覧（EditorBuildSettings）に入っているシーンを、公開と同じリリースの設定で書き出す。
    /// シーンのメッシュに欠けがあれば、始める前に止まる（<see cref="CheckSceneMeshes"/>）。
    ///
    /// コマンドラインからは <c>-batchmode -quit -executeMethod HalfAware.EditorTools.WebBuild.Release -haOut 出力先</c>。
    /// <see cref="Bench"/> は計測の道具（<c>WebBench</c>）を加えた書き出しで、公開には使わない。
    /// PlayerSettings は書き換えない（計測の HALFAWARE_BENCH は、この書き出しの間だけ渡す）。
    /// <c>-haNames</c> を付けると関数の名前を残す。Chrome のプロファイラで、時間のかかる関数を名前で読むため（run.mjs の --profile）。
    /// build.wasm が大きくなるので、容量の比較には使わない
    /// </summary>
    public static class WebBuild
    {
        const string DefaultRelease = "Builds/web";
        const string DefaultBench = "Builds/web-bench";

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
            try
            {
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                PlayerSettings.WebGL.debugSymbolMode = symbols;
            }
            var text = Summary(report, output);
            Debug.Log(text);
            if (Directory.Exists(output)) File.WriteAllText(Path.Combine(output, "build-report.txt"), text);
            if (report.summary.result == BuildResult.Succeeded) return;
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else Debug.LogError("書き出しに失敗した: " + report.summary.result);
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
