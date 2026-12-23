using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools.Rocketbox
{
    /// <summary>
    /// 閉じた瞼の肌の色を、頭のマテリアルに書く。
    /// Rocketbox の上瞼は、折り目のすぐ下の幅 1 画素ほどの帯が、閉じたときに瞼の全体へ引き伸ばされる。
    /// その帯は開いた目では折り目の影として見えるので、テクスチャを肌の色に塗ると開いた目の影が消える。
    /// テクスチャは変えず、面が引き伸ばされた所だけを <c>HalfAware/Person</c> が肌の色へ替える（_LidColor ほか）。
    /// 帯の折り目と縁の位置と、開いた目の密度は、小さなテクスチャ（_LidMap）に焼く。
    /// 引き伸ばしは、1mm 四方に入るテクスチャの画素の数（密度）を、同じ所の開いた目の密度と比べて測る
    /// </summary>
    public static class RocketboxLids
    {
        /// <summary>目の下の頬の色に掛ける明るさ</summary>
        const float Shade = 0.98f;
        /// <summary>まつ毛の影や瞼の傾きで、ゲームの絵の明るさが頬の 0.80〜0.95 から外れる人に掛ける値。マテリアルの名前ごと</summary>
        static readonly Dictionary<string, float> Tones = new Dictionary<string, float>
        {
            { "Priya_Head", 1.08f }, { "Linda_Head", 1.1f }, { "Mark_Head", 1.14f }, { "Male_Adult_14_Buyer_Head", 1.14f },
            { "Hanna_Head", 0.88f }, { "Lee_Head", 0.92f }, { "Mei_Head", 0.96f }, { "Giorgio_Head", 0.97f }, { "Female_Adult_15_Buyer_Head", 0.95f },
        };
        /// <summary>密度を数えるときの、テクスチャの一辺の画素の数。シェーダーの LidPixels と同じ</summary>
        const float Side = 512f;
        /// <summary>主人公の _LidMap のファイルの名前</summary>
        public const string HeadMap = "Head_lid.png";
        /// <summary>片目の _LidMap の大きさ</summary>
        const int MapW = 64, MapH = 64;
        /// <summary>閉じたときの密度が、開いた目のこの割合より下がる面を帯とみなす</summary>
        const float Stretched = 0.5f;
        /// <summary>目の奥の頂点（目玉の後ろ）を外す奥行き。m</summary>
        const float Behind = 0.013f;

        /// <summary>両目の瞼の範囲（UV の真ん中と半径）と、密度の上限</summary>
        public sealed class Lids
        {
            public Vector4 L, R;
            public float Most;
            /// <summary>_LidMap の画素。左半分が左の瞼、右半分が右の瞼</summary>
            public Vector3[] Map = new Vector3[MapW * 2 * MapH];
        }

        struct Face { public float Open, Shut; public Vector2 A, B, C; public Vector3 W; }

        /// <summary>頭の面の組から、閉じるときに引き伸ばされる帯を測る。verts は模型の根の中の束ねた姿勢。瞼のボーンが無ければ null</summary>
        public static Lids Of(SkinnedMeshRenderer smr, Transform root, Vector3[] verts, int slot)
        {
            var band = new List<Face>();
            var o = new Lids();
            o.L = One(smr, root, verts, slot, " L", band, o, 0);
            o.R = One(smr, root, verts, slot, " R", band, o, MapW);
            if (band.Count == 0) return null;
            foreach (var p in o.Map) o.Most = Mathf.Max(o.Most, p.y);
            return o;
        }

        static Vector4 One(SkinnedMeshRenderer smr, Transform root, Vector3[] verts, int slot, string side, List<Face> band, Lids into, int from)
        {
            var bones = smr.bones;
            var top = System.Array.FindIndex(bones, b => b != null && b.name.EndsWith(side + "EyeBlinkTop"));
            var low = System.Array.FindIndex(bones, b => b != null && b.name.EndsWith(side + "EyeBlinkBottom"));
            if (top < 0) return Vector4.zero;
            // 瞼のボーンは平行にずれるだけなので、閉じた形は重みとずれから決まる（PersonMotion の瞬きと同じずれ）
            var across = low < 0 ? Vector3.down * PersonMotion.LidFallback
                : root.InverseTransformPoint(bones[low].position) - root.InverseTransformPoint(bones[top].position);
            var down = low < 0 ? across : across * PersonMotion.LidTopShare;
            var up = low < 0 ? Vector3.zero : -across * PersonMotion.LidBottomShare;
            var mesh = smr.sharedMesh;
            var weights = mesh.boneWeights;
            var uv = mesh.uv;
            var tris = mesh.GetTriangles(slot);
            var front = 0f;
            var cnt = 0;
            foreach (var i in tris) if (Weight(weights[i], top) > 0.3f) { front += verts[i].z; cnt++; }
            if (cnt == 0) return Vector4.zero;
            front /= cnt;
            var lo = Vector2.one * 9f;
            var hi = -lo;
            var own = new List<Face>();
            for (var t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                if (Mathf.Min(verts[a].z, Mathf.Min(verts[b].z, verts[c].z)) < front - Behind) continue;
                System.Func<int, Vector3> shut = i => verts[i] + down * Weight(weights[i], top) + (low < 0 ? Vector3.zero : up * Weight(weights[i], low));
                var f = new Face { A = uv[a], B = uv[b], C = uv[c], W = new Vector3(Weight(weights[a], top), Weight(weights[b], top), Weight(weights[c], top)) };
                f.Open = Density(f, verts[a], verts[b], verts[c]);
                f.Shut = Density(f, shut(a), shut(b), shut(c));
                // UV がつぶれた面は密度が決まらない
                if (f.Open < 1e-3f) continue;
                // 帯の面は、動かない折り目（重みがほぼ 0）と動く縁をつなぐ。縁の下の列はまつ毛の影なので替えない
                float least = Mathf.Min(f.W.x, Mathf.Min(f.W.y, f.W.z)), most = Mathf.Max(f.W.x, Mathf.Max(f.W.y, f.W.z));
                if (f.Shut > Stretched * f.Open || least > 0.15f || most < 0.2f) continue;
                band.Add(f);
                own.Add(f);
                lo = Vector2.Min(lo, Vector2.Min(f.A, Vector2.Min(f.B, f.C)));
                hi = Vector2.Max(hi, Vector2.Max(f.A, Vector2.Max(f.B, f.C)));
            }
            if (hi.x < lo.x) return Vector4.zero;
            var mid = (lo + hi) / 2f;
            var half = (hi - lo) / 2f + Vector2.one * (2f / Side);
            var e = new Vector4(mid.x, mid.y, half.x, half.y);
            Draw(own, e, into, from);
            return e;
        }

        /// <summary>
        /// 帯を範囲の中の絵に描く。列ごとに、x に折り目、z に縁の位置（範囲の下の端 0、上の端 1）、y に開いた目の密度を入れる。
        /// 境目の画素が欠けないよう、密度は帯の上へ端まで、下へ 1 画素広げる
        /// </summary>
        static void Draw(List<Face> faces, Vector4 e, Lids into, int from)
        {
            const int Fine = 8;
            var edge = new Vector2[MapW];
            for (var x = 0; x < MapW; x++)
            {
                edge[x] = new Vector2(-1f, 2f);
                var dense = new float[MapH];
                for (var k = 0; k < MapH * Fine; k++)
                {
                    var at = (k + 0.5f) / (MapH * Fine);
                    var p = new Vector2(e.x + ((x + 0.5f) / MapW * 2f - 1f) * e.z, e.y + (at * 2f - 1f) * e.w);
                    foreach (var f in faces)
                    {
                        Vector2 u = f.B - f.A, v = f.C - f.A, q = p - f.A;
                        var d = u.x * v.y - u.y * v.x;
                        float b = (q.x * v.y - q.y * v.x) / d, c = (u.x * q.y - u.y * q.x) / d;
                        if (b < -1e-3f || c < -1e-3f || b + c > 1.001f) continue;
                        dense[k / Fine] = Mathf.Max(dense[k / Fine], f.Open);
                        edge[x] = new Vector2(Mathf.Max(edge[x].x, at), Mathf.Min(edge[x].y, at));
                    }
                }
                for (var y = 0; y < MapH; y++)
                {
                    var g = dense[y];
                    if (g <= 0f && y + 1 < MapH) g = dense[y + 1];
                    if (g <= 0f && y > 0) g = into.Map[(y - 1) * MapW * 2 + from + x].y;
                    into.Map[y * MapW * 2 + from + x].y = g;
                }
            }
            // 帯の無い端の列は、隣の列の位置を使う
            for (var x = 1; x < MapW; x++) if (edge[x].x < 0f) edge[x] = edge[x - 1];
            for (var x = MapW - 2; x >= 0; x--) if (edge[x].x < 0f) edge[x] = edge[x + 1];
            for (var x = 0; x < MapW; x++)
                for (var y = 0; y < MapH; y++)
                {
                    into.Map[y * MapW * 2 + from + x].x = edge[x].x;
                    into.Map[y * MapW * 2 + from + x].z = edge[x].y;
                }
        }

        /// <summary>_LidMap の取り込みの設定。値をそのまま読むので、色の変換と圧縮をしない</summary>
        public static void Import(TextureImporter ti)
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.alphaSource = TextureImporterAlphaSource.None;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 128;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.isReadable = false;
        }

        /// <summary>_LidMap を作る。path が null なら書かずに返す</summary>
        static Texture2D Map(Lids lids, string path)
        {
            var px = new Color32[lids.Map.Length];
            for (var i = 0; i < px.Length; i++)
            {
                px[i] = new Color(lids.Map[i].x, lids.Map[i].y / lids.Most, lids.Map[i].z);
            }
            if (path == null)
            {
                var t = new Texture2D(MapW * 2, MapH, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                t.SetPixels32(px);
                t.Apply();
                return t;
            }
            RocketboxTextures.WritePng(px, MapW * 2, MapH, path, false);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti.sRGBTexture || ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Uncompressed)
            {
                Import(ti);
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Weight(BoneWeight q, int at)
        {
            return (q.boneIndex0 == at ? q.weight0 : 0f) + (q.boneIndex1 == at ? q.weight1 : 0f)
                + (q.boneIndex2 == at ? q.weight2 : 0f) + (q.boneIndex3 == at ? q.weight3 : 0f);
        }

        static float Density(Face f, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector2 u = (f.B - f.A) * Side, v = (f.C - f.A) * Side;
            return Mathf.Abs(u.x * v.y - u.y * v.x) / Mathf.Max(1e-6f, Vector3.Cross(b - a, c - a).magnitude * 1e6f);
        }

        /// <summary>マテリアルへ書く。px は頭のテクスチャ（一辺 n）、scale は場面での体の縮尺、map は _LidMap を書くパス（null なら書かない）</summary>
        public static void Put(Material m, Lids lids, Color[] px, int n, float scale, string map)
        {
            if (lids == null || m.shader.name != PersonMaterial.ShaderName) return;
            var skin = Color.clear;
            foreach (var e in new[] { lids.L, lids.R })
            {
                if (e.z <= 0f) continue;
                var sum = Color.clear;
                var cnt = 0;
                // 目の真下の頬
                for (var i = -6; i <= 6; i++)
                    for (var j = -24; j <= -15; j++)
                    {
                        int x = Mathf.RoundToInt((e.x + i / Side) * n), y = Mathf.RoundToInt((e.y + j / Side) * n);
                        if (x < 0 || y < 0 || x >= n || y >= n) continue;
                        sum += px[y * n + x];
                        cnt++;
                    }
                // 片目のまわりにインプラントが描いてある人がいるので、肌らしい（赤みの強い）方を採る
                if (cnt > 0 && (skin.a == 0f || sum.r / cnt - sum.b / cnt > skin.r - skin.b)) { skin = sum / cnt; skin.a = 1f; }
            }
            if (skin.a == 0f) return;
            float tone;
            skin *= Tones.TryGetValue(m.name, out tone) ? Shade * tone : Shade;
            skin.a = 1f;
            m.SetColor("_LidColor", skin);
            m.SetTexture("_LidMap", Map(lids, map));
            m.SetVector("_LidL", lids.L);
            m.SetVector("_LidR", lids.R);
            m.SetFloat("_LidDensity", lids.Most / (scale * scale));
        }
    }
}
