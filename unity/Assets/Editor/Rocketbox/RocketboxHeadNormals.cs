using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools.Rocketbox
{
    /// <summary>
    /// 頭のメッシュの法線。鼻を直した頂点の法線を面から求め直すと、模型の作者が付けたなだらかな法線が失われ、
    /// 鼻と口のまわりに面ごとの陰が出る。元の法線を、面の傾きが変わった分だけ回して使う。
    /// 同じ位置に重なった頂点（UV の継ぎ目）は、法線の開きが <see cref="Rim"/> より小さい組だけを平均する。
    /// 目の縁や唇の内側のように大きく折れた所は、折れたまま残る
    /// </summary>
    public static class RocketboxHeadNormals
    {
        /// <summary>これより開いた法線の組は、形の折れ目とみなして平均しない（度）</summary>
        public const float Rim = 50f;

        /// <summary>
        /// 鼻を直した面の傾きへ、法線を合わせる割合。1 にすると、鼻と一緒に後ろへ下げた上唇の上の面が上を向き、
        /// 上からの光で口の上だけが四角く明るく浮く
        /// </summary>
        public const float Follow = 0.25f;

        /// <summary>moved（鼻を直したメッシュ）の slot の面の組の法線を付け直す。source は直す前のメッシュで、頂点の並びが同じ物</summary>
        public static string Fix(Mesh moved, Mesh source, int slot)
        {
            var v = moved.vertices;
            var before = source.vertices;
            var o = source.normals;
            var n = moved.normals;
            if (before.Length != v.Length) throw new System.InvalidOperationException("頂点の数が違う: " + moved.name);
            var tris = moved.GetTriangles(slot);
            var groups = Groups(before, tris);
            var from = Faces(before, tris, groups);
            var to = Faces(v, tris, groups);
            var turned = 0;
            foreach (var kv in groups)
            {
                var a = from[kv.Value];
                var b = to[kv.Value];
                var i = kv.Key;
                n[i] = o[i];
                if (a.sqrMagnitude < 1e-20f || b.sqrMagnitude < 1e-20f || Vector3.Angle(a, b) < 0.01f) continue;
                n[i] = (Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(a, b), Follow) * o[i]).normalized;
                turned++;
            }
            var joined = Join(n, groups);
            Lip(n, moved.uv, tris, groups);
            moved.normals = n;
            return string.Format("{0}: 頭の頂点 {1}、鼻に合わせて回した {2}、継ぎ目で平均した {3}", moved.name, groups.Count, turned, joined);
        }

        /// <summary>頂点を位置でまとめた組の番号（0.01 mm の升）</summary>
        static Dictionary<int, int> Groups(Vector3[] v, int[] tris)
        {
            var ids = new Dictionary<Vector3Int, int>();
            var o = new Dictionary<int, int>();
            foreach (var i in tris)
            {
                if (o.ContainsKey(i)) continue;
                var key = Vector3Int.RoundToInt(v[i] * 100000f);
                int id;
                if (!ids.TryGetValue(key, out id)) { id = ids.Count; ids[key] = id; }
                o[i] = id;
            }
            return o;
        }

        /// <summary>組ごとの、まわりの面の法線の和（面の広さで重みが付く）</summary>
        static Dictionary<int, Vector3> Faces(Vector3[] v, int[] tris, Dictionary<int, int> groups)
        {
            var o = new Dictionary<int, Vector3>();
            foreach (var id in groups.Values) o[id] = Vector3.zero;
            for (var t = 0; t < tris.Length; t += 3)
            {
                var f = Vector3.Cross(v[tris[t + 1]] - v[tris[t]], v[tris[t + 2]] - v[tris[t]]);
                for (var k = 0; k < 3; k++) o[groups[tris[t + k]]] += f;
            }
            return o;
        }

        static int Join(Vector3[] n, Dictionary<int, int> groups)
        {
            var members = new Dictionary<int, List<int>>();
            foreach (var kv in groups)
            {
                List<int> l;
                if (!members.TryGetValue(kv.Value, out l)) members[kv.Value] = l = new List<int>();
                l.Add(kv.Key);
            }
            var joined = 0;
            foreach (var l in members.Values)
            {
                if (l.Count < 2) continue;
                var old = l.ConvertAll(i => n[i]);
                for (var a = 0; a < l.Count; a++)
                {
                    var sum = Vector3.zero;
                    for (var b = 0; b < l.Count; b++) if (Vector3.Angle(old[a], old[b]) < Rim) sum += old[b];
                    sum.Normalize();
                    if (Vector3.Angle(sum, old[a]) < 0.5f) continue;
                    n[l[a]] = sum;
                    joined++;
                }
            }
            return joined;
        }

        /// <summary>
        /// 鼻の下から上唇の縁までの面の法線を、となりの点となだらかに繋ぐ。
        /// ここの法線は上を向いていて、口の端の外の頬は横を向いている。間に点が無く、上からの光で鼻の下だけが、
        /// 口の端の真上で縦に切れた明るい帯になる。場所は顔のテクスチャの上（女大 14 の頭。512 の画素、上が 0）で決める
        /// </summary>
        static void Lip(Vector3[] n, Vector2[] uv, int[] tris, Dictionary<int, int> groups)
        {
            var w = new Dictionary<int, float>();
            var near = new Dictionary<int, HashSet<int>>();
            for (var t = 0; t < tris.Length; t += 3)
                for (var k = 0; k < 3; k++)
                {
                    var i = tris[t + k];
                    float x = Mathf.Abs(uv[i].x * 512f - 256f), y = (1f - uv[i].y) * 512f;
                    var a = Mathf.InverseLerp(44f, 30f, x) * Mathf.InverseLerp(189f, 192f, y) * Mathf.InverseLerp(203.5f, 200f, y);
                    if (a <= 0f) continue;
                    w[i] = a;
                    HashSet<int> set;
                    if (!near.TryGetValue(i, out set)) near[i] = set = new HashSet<int>();
                    set.Add(tris[t + (k + 1) % 3]);
                    set.Add(tris[t + (k + 2) % 3]);
                }
            for (var pass = 0; pass < LipPasses; pass++)
            {
                var old = (Vector3[])n.Clone();
                foreach (var kv in w)
                {
                    var sum = Vector3.zero;
                    foreach (var j in near[kv.Key]) if (Vector3.Angle(old[j], old[kv.Key]) < Rim) sum += old[j];
                    if (sum.sqrMagnitude < 1e-8f) continue;
                    n[kv.Key] = Vector3.Slerp(old[kv.Key], sum.normalized, kv.Value * 0.7f).normalized;
                }
            }
        }

        /// <summary>鼻の下の法線を均す回数</summary>
        const int LipPasses = 5;

        [MenuItem("HalfAware/Rocketbox/Fix the head normals")]
        public static void FixAll()
        {
            var sb = new StringBuilder();
            foreach (var who in new[] { RocketboxPerson.Face14Hair14BodySports02, RocketboxPerson.Face14Hair14GardenWear, RocketboxPerson.Face14Hair14MadeDress })
            {
                var moved = AssetDatabase.LoadAssetAtPath<Mesh>(who.Dir + who.Name + "_nose_mesh.asset");
                var source = AssetDatabase.LoadAssetAtPath<Mesh>(who.CompositeMesh);
                if (moved == null || source == null) throw new System.InvalidOperationException("メッシュが無い: " + who.Name);
                // 面の組の順は体・頭・髪（RocketboxCompose）
                sb.AppendLine(Fix(moved, source, 1));
                EditorUtility.SetDirty(moved);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("頭の法線を付け直した\n" + sb);
        }
    }
}
