using System.Collections.Generic;
using UnityEngine;

namespace HalfAware.EditorTools.Rocketbox
{
    /// <summary>
    /// 閉じた瞼の肌を描く。
    /// Rocketbox の上瞼は、折り目のすぐ下の幅 1 画素ほどの帯が、閉じたときに瞼の全体へ引き伸ばされる。
    /// 元の絵ではその帯が折り目の暗い線なので、閉じた瞼が赤茶の面に縦の筋が入って見える。
    /// その帯だけを、折り目の上の肌を少し暗くした色で塗る。縁のまつ毛の線と、目を開けて見える所のほかの画素には触らない
    /// </summary>
    public static class RocketboxLids
    {
        /// <summary>折り目の上の肌に掛ける暗さ</summary>
        const float Shade = 0.88f;
        /// <summary>その場の色から、瞼全体で均した色へ寄せる割合。残りが左右の明るさの傾きになる</summary>
        const float Even = 0.5f;
        /// <summary>
        /// 帯の元の色（瞼ごとに均した色）を残す割合。帯は目を開けた時も折り目の影として見えているので、
        /// 肌の色だけで塗ると、開いた目の上の影が消えて目元が薄くなる
        /// </summary>
        const float Keep = 0.45f;
        /// <summary>折り目の帯の上の、肌の色を読む行（帯の上の端から何画素上か。512 の絵で）</summary>
        const float FromRow = 2f, ToRow = 5.5f;
        /// <summary>目の奥の頂点（目玉の後ろ）を外す奥行き。m</summary>
        const float Behind = 0.013f;

        /// <summary>片方の瞼の、塗る画素と濃さ</summary>
        public sealed class Lid
        {
            public readonly Dictionary<int, float> W = new Dictionary<int, float>();
        }

        /// <summary>頭の面の組から、閉じるときに引き伸ばされる帯の画素を拾う。verts は模型の根の中の束ねた姿勢</summary>
        public static Lid[] Of(SkinnedMeshRenderer smr, Vector3[] verts, int slot, int n)
        {
            return new[] { One(smr, verts, slot, n, "LEyeBlinkTop"), One(smr, verts, slot, n, "REyeBlinkTop") };
        }

        static Lid One(SkinnedMeshRenderer smr, Vector3[] verts, int slot, int n, string bone)
        {
            var lid = new Lid();
            var bones = smr.bones;
            var at = System.Array.FindIndex(bones, b => b != null && b.name.EndsWith(bone));
            if (at < 0) return lid;
            var mesh = smr.sharedMesh;
            var weights = mesh.boneWeights;
            var uv = mesh.uv;
            System.Func<int, float> w = i =>
            {
                var q = weights[i];
                return (q.boneIndex0 == at ? q.weight0 : 0f) + (q.boneIndex1 == at ? q.weight1 : 0f)
                    + (q.boneIndex2 == at ? q.weight2 : 0f) + (q.boneIndex3 == at ? q.weight3 : 0f);
            };
            var tris = mesh.GetTriangles(slot);
            var front = 0f;
            var cnt = 0;
            foreach (var i in tris) if (w(i) > 0.3f) { front += verts[i].z; cnt++; }
            if (cnt == 0) return lid;
            front /= cnt;
            for (var t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                float wa = w(a), wb = w(b), wc = w(c);
                var span = Mathf.Max(wa, Mathf.Max(wb, wc)) - Mathf.Min(wa, Mathf.Min(wb, wc));
                // 帯の内と外で重みが大きく変わる面だけが伸びる
                var full = Mathf.InverseLerp(0.12f, 0.35f, span);
                if (full <= 0f) continue;
                if (Mathf.Min(verts[a].z, Mathf.Min(verts[b].z, verts[c].z)) < front - Behind) continue;
                const int Step = 24;
                for (var i = 0; i <= Step; i++)
                    for (var j = 0; j <= Step - i; j++)
                    {
                        var p = (uv[a] * i + uv[b] * j + uv[c] * (Step - i - j)) / Step * n - Vector2.one * 0.5f;
                        int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
                        float fx = p.x - x, fy = p.y - y;
                        for (var k = 0; k < 4; k++)
                        {
                            int xx = x + (k & 1), yy = y + (k >> 1);
                            if (xx < 0 || yy < 0 || xx >= n || yy >= n) continue;
                            // 双線形で混ざる画素を、混ざる割合に応じて塗る
                            var share = ((k & 1) == 1 ? fx : 1f - fx) * ((k >> 1) == 1 ? fy : 1f - fy);
                            var v = full * Mathf.Clamp01((share - 0.15f) / 0.35f);
                            if (v <= 0f) continue;
                            float now;
                            lid.W.TryGetValue(yy * n + xx, out now);
                            if (v > now) lid.W[yy * n + xx] = v;
                        }
                    }
            }
            return lid;
        }

        /// <summary>帯を瞼の肌の色で塗る。塗った画素の数を返す</summary>
        public static int Paint(Color[] px, int n, Lid[] lids)
        {
            var painted = 0;
            var src = (Color[])px.Clone();
            foreach (var lid in lids)
            {
                if (lid.W.Count == 0) continue;
                // 列ごとの、帯の上の端
                var top = new SortedDictionary<int, int>();
                foreach (var k in lid.W.Keys)
                {
                    int x = k % n, y = k / n, was;
                    if (!top.TryGetValue(x, out was) || y > was) top[x] = y;
                }
                var over = new Dictionary<int, Color>();
                var all = new List<Color>();
                int y0 = Mathf.RoundToInt(FromRow * n / 512f), y1 = Mathf.Max(y0, Mathf.RoundToInt(ToRow * n / 512f));
                foreach (var c in top)
                {
                    var sum = Color.clear;
                    var cnt = 0;
                    for (var y = c.Value + y0; y <= c.Value + y1 && y < n; y++) { var q = src[y * n + c.Key]; sum += q; all.Add(q); cnt++; }
                    if (cnt > 0) over[c.Key] = sum / cnt;
                }
                if (all.Count == 0) continue;
                // 眉と折り目の影を拾わないよう、明るい方の半分だけを均す
                all.Sort((a, b) => RocketboxPaint.Lum(b).CompareTo(RocketboxPaint.Lum(a)));
                var even = Color.clear;
                var half = Mathf.Max(1, all.Count / 2);
                for (var i = 0; i < half; i++) even += all[i];
                even /= half;
                // 帯の元の色。均すので、閉じた瞼に筋は残らない
                var fold = Color.clear;
                var mass = 0f;
                foreach (var kv in lid.W) { fold += src[kv.Key] * kv.Value; mass += kv.Value; }
                fold /= Mathf.Max(1e-4f, mass);
                var reach = Mathf.Max(1, Mathf.RoundToInt(4 * n / 512f));
                foreach (var kv in lid.W)
                {
                    int x = kv.Key % n;
                    var local = Color.clear;
                    var cnt = 0;
                    for (var d = -reach; d <= reach; d++)
                    {
                        Color c;
                        if (!over.TryGetValue(x + d, out c)) continue;
                        local += c;
                        cnt++;
                    }
                    var skin = Color.Lerp(cnt > 0 ? local / cnt : even, even, Even) * Shade;
                    skin = Color.Lerp(skin, fold, Keep);
                    var o = Color.Lerp(src[kv.Key], skin, kv.Value);
                    o.a = src[kv.Key].a;
                    px[kv.Key] = o;
                    painted++;
                }
            }
            return painted;
        }
    }
}
