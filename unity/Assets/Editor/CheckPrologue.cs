using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 冒頭の回想を、再生せずにゲームと同じ見え方で撮る。
    /// -afterimage を付けると、場面 1 の瞬きの間に見える景色（<see cref="Afterimage.Picture"/>）も最後のカットから撮り直す。
    /// -shots フォルダ、-cuts 1,6,7（無ければ全部）、-at 0.2,0.5,0.9（カットの長さの割合）
    /// </summary>
    public static class CheckPrologue
    {
        /// <summary>組んでから撮る</summary>
        public static void BuildAndShoot()
        {
            var said = BuildPrologue.Build();
            Debug.Log(said);
            Batch();
        }

        public static void Batch()
        {
            var dir = Argument("-shots");
            if (dir == null) throw new ArgumentException("-shots <フォルダ> が要る");
            Directory.CreateDirectory(dir);
            var log = Shoot(dir, Numbers(Argument("-cuts")), Numbers(Argument("-at")));
            Debug.Log(log);
            File.WriteAllText(Path.Combine(dir, "log.txt"), log);
            if (log.Contains("例外: ")) throw new Exception("撮る途中で止まった");
        }

        static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static float[] Numbers(string list)
        {
            if (string.IsNullOrEmpty(list)) return null;
            return Array.ConvertAll(list.Split(','), s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>cuts はカットの番号（1 から）、at はカットの長さの割合</summary>
        public static string Shoot(string dir, float[] cuts, float[] at)
        {
            var sb = new StringBuilder();
            var async = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var d = Open();
                if (d == null) return "例外: PrologueDirector が無い";
                if (at == null) at = new[] { 0.15f, 0.5f, 0.88f };
                for (var i = 0; i < PrologueBeats.Count; i++)
                {
                    if (cuts != null && Array.IndexOf(cuts, i + 1f) < 0) continue;
                    var cut = (PrologueCut)i;
                    var fresh = true;
                    foreach (var k in at)
                    {
                        var clock = PrologueBeats.From(cut) + PrologueBeats.Length(cut) * k;
                        d.Apply(clock);
                        // 出したばかりの人は、一度描くまで前の姿勢のまま写る
                        if (fresh) CheckEnding.Grab(Path.Combine(dir, "warm.png"), () => d.Apply(clock));
                        fresh = false;
                        var name = string.Format("p{0:00}_{1:000}.png", i + 1, Mathf.RoundToInt(k * 100f));
                        sb.AppendLine(name + " " + cut + " " + clock.ToString("F2") + ": " + CheckEnding.Grab(Path.Combine(dir, name), () => d.Apply(clock)));
                    }
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-afterimage") >= 0) sb.AppendLine(Linger(d, dir));
                sb.AppendLine(Weight(d));
                d.Drop();
            }
            catch (Exception e)
            {
                sb.AppendLine("例外: " + e);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                Shader.SetGlobalFloat(LostColor.GlobalName, 0f);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>回想のシーンを、撮れる形で開く。進行が無ければ null</summary>
        internal static PrologueDirector Open()
        {
            EditorSceneManager.OpenScene(BuildPrologue.ScenePath, OpenSceneMode.Single);
            var d = UnityEngine.Object.FindFirstObjectByType<PrologueDirector>(FindObjectsInactive.Include);
            if (d == null) return null;
            var hud = UnityEngine.Object.FindFirstObjectByType<HudView>(FindObjectsInactive.Include);
            if (hud != null)
            {
                // 組み立てた形では字幕の帯が出ている。再生では HudView.Awake が伏せる
                hud.SetSubtitle(null);
                hud.SetMemory(true);
            }
            // 同じフレームの中で何枚も撮るので、描くたびにボーンを読み直させる。無いと一つ前のカットの姿勢が写る
            foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                smr.forceMatrixRecalculationPerRender = true;
            return d;
        }

        /// <summary>雨の夜の路地を、手が上がる前の秒で撮って Resources の絵に替える</summary>
        static string Linger(PrologueDirector d, string dir)
        {
            var clock = PrologueBeats.From(PrologueCut.Night) + 0.8f;
            var path = "Assets/Resources/" + Afterimage.Picture + ".png";
            var said = Lift(d, clock, Path.Combine(dir, "afterimage.png"), path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return path + ": " + said;
        }

        /// <summary>回想の秒 clock の画を full に撮り、粗い画面の一画素が絵の一画素になる 320×180 にして path に書く</summary>
        internal static string Lift(PrologueDirector d, float clock, string full, string path)
        {
            // Grab はカメラを写し取ってから refresh を呼ぶので、先に当てておく。出したばかりの人は、一度描くまで前の姿勢のまま写る
            d.Apply(clock);
            CheckEnding.Grab(full, () => d.Apply(clock));
            d.Apply(clock);
            var said = CheckEnding.Grab(full, () => d.Apply(clock));
            var from = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            from.LoadImage(File.ReadAllBytes(full));
            const int wide = 320, high = 180;
            var to = new Texture2D(wide, high, TextureFormat.RGBA32, false);
            for (var y = 0; y < high; y++)
                for (var x = 0; x < wide; x++)
                    to.SetPixel(x, y, from.GetPixel((int)((x + 0.5f) * from.width / wide), (int)((y + 0.5f) * from.height / high)));
            to.Apply();
            File.WriteAllBytes(path, to.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(from);
            UnityEngine.Object.DestroyImmediate(to);
            return said;
        }

        /// <summary>カットごとの、ボーンで動く人の数と頂点の数</summary>
        static string Weight(PrologueDirector d)
        {
            var sb = new StringBuilder();
            foreach (var s in d.Shots)
            {
                int people = 0, verts = 0;
                foreach (var a in s.cast)
                {
                    people++;
                    foreach (var smr in a.Model.body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (smr.sharedMesh != null) verts += smr.sharedMesh.vertexCount;
                }
                sb.AppendLine(s.name + ": " + people + " 人、" + verts + " 頂点");
            }
            return sb.ToString().TrimEnd();
        }
    }
}
