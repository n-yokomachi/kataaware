using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 背景と小物を、決めた目の位置からゲームの見え方で撮る。batchmode から呼ぶ。
    ///
    ///   -executeMethod HalfAware.EditorTools.SceneryShots.Batch -views 一覧のファイル -shots 出力のフォルダ [-only 名前の頭,…] [-menus "メニュー;メニュー"]
    ///
    /// 一覧は 1 行に一つ、<c>場面 名前 x y z 向き 俯き [e]</c>。e は村の夕方。# で始まる行は読まない。
    /// 場面 4 は <c>Dive:park</c> のように場所の id を付け、目の位置は場所のローカルで書く（人も置いた最初の記憶で撮る）。
    /// 目の位置をファイルで渡すので、見る所を変えるたびにコンパイルし直さない。
    /// menus を渡すと、撮る前にメニューを順に走らせる。<c>場面=メニュー</c> と書けば、その場面を開いてから走らせて保存する。
    /// 場面ごとに、見える物の mesh の数・ポリゴン数・影を落とす数をログに出す。撮る間の変更は保存しない
    /// </summary>
    public static class SceneryShots
    {
        static readonly StringBuilder log = new StringBuilder();

        sealed class Line
        {
            public string Scene;
            /// <summary>場面 4 の場所の id。ほかの場面では空</summary>
            public string Place;
            public bool Evening;
            public CheckVillage.View View;
        }

        public static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            string views = null, dir = null, only = null, menus = null;
            for (var i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-views") views = args[i + 1];
                if (args[i] == "-shots") dir = args[i + 1];
                if (args[i] == "-only") only = args[i + 1];
                if (args[i] == "-menus") menus = args[i + 1];
            }
            if (string.IsNullOrEmpty(dir)) throw new ArgumentException("-shots <フォルダ> が無い");
            Directory.CreateDirectory(dir);
            log.Length = 0;
            var async = ShaderUtil.allowAsyncCompilation;
            Application.LogCallback hear = (text, stack, type) =>
            {
                if (type != LogType.Log) log.AppendLine(type + " " + text);
            };
            Application.logMessageReceived += hear;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                if (!string.IsNullOrEmpty(menus))
                    foreach (var m in menus.Split(';')) Press(m.Trim());
                if (!string.IsNullOrEmpty(views)) Shoot(Read(views, only), dir);
            }
            finally
            {
                Application.logMessageReceived -= hear;
                ShaderUtil.allowAsyncCompilation = async;
                File.WriteAllText(Path.Combine(dir, "shots.log"), log.ToString());
            }
        }

        static void Press(string menu)
        {
            if (menu.Length == 0) return;
            var eq = menu.IndexOf('=');
            var scene = eq > 0 ? menu.Substring(0, eq) : null;
            var item = eq > 0 ? menu.Substring(eq + 1) : menu;
            if (scene != null) EditorSceneManager.OpenScene("Assets/Scenes/" + scene + ".unity", OpenSceneMode.Single);
            var from = EditorApplication.timeSinceStartup;
            if (!EditorApplication.ExecuteMenuItem(item)) throw new Exception("メニューが無い: " + item);
            if (scene != null)
            {
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
            }
            log.AppendLine(string.Format("[済] {0}（{1:0} 秒）", menu, EditorApplication.timeSinceStartup - from));
        }

        static List<Line> Read(string path, string only)
        {
            var picks = string.IsNullOrEmpty(only) ? null : only.Split(',');
            var all = new List<Line>();
            foreach (var raw in File.ReadAllLines(path))
            {
                var p = raw.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 7 || p[0][0] == '#') continue;
                if (picks != null && !Array.Exists(picks, x => p[1].StartsWith(x.Trim(), StringComparison.Ordinal))) continue;
                Func<int, float> f = i => float.Parse(p[i], CultureInfo.InvariantCulture);
                all.Add(new Line
                {
                    Scene = p[0].Split(':')[0],
                    Place = p[0].IndexOf(':') > 0 ? p[0].Split(':')[1] : null,
                    Evening = p.Length > 7 && p[7] == "e",
                    View = new CheckVillage.View(p[1], new Vector3(f(2), f(3), f(4)), f(5), f(6)),
                });
            }
            return all;
        }

        static void Shoot(List<Line> lines, string dir)
        {
            var scenes = new List<string>();
            foreach (var l in lines) if (!scenes.Contains(l.Scene)) scenes.Add(l.Scene);
            foreach (var scene in scenes)
            {
                EditorSceneManager.OpenScene("Assets/Scenes/" + scene + ".unity", OpenSceneMode.Single);
                log.AppendLine(scene + ": " + Weigh());
                var first = true;
                foreach (var l in lines)
                {
                    if (l.Scene != scene) continue;
                    if (scene == "Village") BuildVillage.SetHour(l.Evening ? VillageHour.Hour.Evening : VillageHour.Hour.Morning);
                    // 自室の最初の一枚はモニターの面がまだ用意されていない
                    if (first && l.Place == null) Object.DestroyImmediate(TitleShots.Game(l.View));
                    first = false;
                    var shot = l.Place == null ? TitleShots.Game(l.View) : TitleShots.Dive(l.View, TakeAt(l.Place));
                    if (shot == null) { log.AppendLine(l.View.Name + ": カメラが無い"); continue; }
                    CheckDiveSky.Save(shot, Path.Combine(dir, l.View.Name + ".png"));
                    Object.DestroyImmediate(shot);
                }
            }
        }

        /// <summary>その場所の最初の記憶の番号</summary>
        static int TakeAt(string place)
        {
            var roster = AssetDatabase.LoadAssetAtPath<DiveRoster>(BuildDive.RosterPath);
            for (var i = 0; roster != null && i < roster.Count; i++)
                if (roster[i].place == place) return i;
            throw new ArgumentException("場面 4 にその場所の記憶が無い: " + place);
        }

        /// <summary>開いている場面の、起きているレンダラーの数・ポリゴン数・影を落とす数</summary>
        static string Weigh()
        {
            int meshes = 0, casts = 0, slots = 0;
            long tris = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var f = r.GetComponent<MeshFilter>();
                if (!r.enabled || f == null || f.sharedMesh == null) continue;
                meshes++;
                slots += r.sharedMaterials.Length;
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) casts++;
                for (var i = 0; i < f.sharedMesh.subMeshCount; i++) tris += f.sharedMesh.GetIndexCount(i) / 3;
            }
            return string.Format("レンダラー {0}、マテリアルの枠 {1}、影を落とす {2}、ポリゴン数 {3:N0}", meshes, slots, casts, tris);
        }
    }
}
