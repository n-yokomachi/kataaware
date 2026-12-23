using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools.Rocketbox
{
    /// <summary>
    /// 閉じた瞼の肌の色を、頭のマテリアルに書く。
    /// Rocketbox の上瞼は、折り目のすぐ下の幅 1 画素ほどの帯が、閉じたときに瞼の全体へ引き伸ばされる。
    /// その帯は開いた目では折り目の影として見えるので、テクスチャを肌の色に塗ると開いた目の影が消える。
    /// テクスチャは変えず、その帯だけを、瞼が下がったときに <c>HalfAware/Person</c> が肌の色へ替える（_LidColor ほか）。
    /// 下がり方は <see cref="PersonMotion"/> が毎こま渡す（_LidShut）。
    /// 帯の折り目と縁の位置は、小さなテクスチャ（_LidMap）に焼く。
    /// 帯は、1mm 四方に入るテクスチャの画素の数（密度）が、閉じると大きく下がる面として探す
    /// </summary>
    public static class RocketboxLids
    {
        /// <summary>目の下の頬の色に掛ける明るさ</summary>
        const float Shade = 0.98f;
        /// <summary>まつ毛の影や瞼の傾きで、ゲームの絵の明るさが頬の 0.80〜0.95 から外れる人に掛ける値。マテリアルの名前ごと</summary>
        static readonly Dictionary<string, float> Tones = new Dictionary<string, float>
        {
            { "Linda_Head", 1.1f }, { "Mark_Head", 1.14f }, { "Male_Adult_14_Buyer_Head", 1.14f },
            { "Hanna_Head", 0.88f }, { "Lee_Head", 0.92f }, { "Mei_Head", 0.96f }, { "Giorgio_Head", 0.97f }, { "Female_Adult_15_Buyer_Head", 0.95f },
        };
        /// <summary>化粧のある瞼の明るさ。頬に掛ける</summary>
        const float MakeupShade = 0.62f;
        /// <summary>密度を数えるときの、テクスチャの一辺の画素の数</summary>
        const float Side = 512f;
        /// <summary>主人公の _LidMap のファイルの名前</summary>
        public const string HeadMap = "Head_lid.png";
        /// <summary>片目の _LidMap の大きさ</summary>
        const int MapW = 64, MapH = 64;
        /// <summary>閉じたときの密度が、開いた目のこの割合より下がる面を帯とみなす</summary>
        const float Stretched = 0.5f;
        /// <summary>目の奥の頂点（目玉の後ろ）を外す奥行き。m</summary>
        const float Behind = 0.013f;

        /// <summary>両目の瞼の範囲（UV の真ん中と半径）</summary>
        public sealed class Lids
        {
            public Vector4 L, R;
            /// <summary>帯の中の UV。帯の元の色を平均するのに使う</summary>
            public readonly List<Vector2> Band = new List<Vector2>();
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
        /// 帯を範囲の中の絵に描く。列ごとに、x に折り目、z に縁の位置（範囲の下の端 0、上の端 1）を入れる
        /// </summary>
        static void Draw(List<Face> faces, Vector4 e, Lids into, int from)
        {
            const int Fine = 8;
            var edge = new Vector2[MapW];
            for (var x = 0; x < MapW; x++)
            {
                edge[x] = new Vector2(-1f, 2f);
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
                        into.Band.Add(p);
                        edge[x] = new Vector2(Mathf.Max(edge[x].x, at), Mathf.Min(edge[x].y, at));
                    }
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

        /// <summary>_LidMap を作る。path が null なら書かずに返す。under なら縁の下の黒い線も替える（G に 1 を入れる）</summary>
        static Texture2D Map(Lids lids, string path, bool under)
        {
            var px = new Color32[lids.Map.Length];
            for (var i = 0; i < px.Length; i++)
            {
                px[i] = new Color(lids.Map[i].x, under ? 1f : 0f, lids.Map[i].z);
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

        /// <summary>
        /// 瞼に化粧があるか。帯の色が頬と 15 度以上違う色相か、頬の 8 割 5 分に満たない彩度なら化粧とみなす。
        /// 化粧の無い人の帯は、頬と同じ色の影になっている
        /// </summary>
        public static bool MadeUp(Color band, Color skin)
        {
            return HueGap(band, skin) >= 15f || Saturation(band) < 0.85f * Saturation(skin);
        }

        static float HueGap(Color a, Color b)
        {
            float h, g, s, v;
            Color.RGBToHSV(a, out h, out s, out v);
            Color.RGBToHSV(b, out g, out s, out v);
            return Mathf.Abs(Mathf.DeltaAngle(h * 360f, g * 360f));
        }

        static float Saturation(Color c)
        {
            float h, s, v;
            Color.RGBToHSV(c, out h, out s, out v);
            return s;
        }

        static float Luma(Color c) { return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b; }

        /// <summary>マテリアルへ書く。px は頭のテクスチャ（一辺 n）、map は _LidMap を書くパス（null なら書かない）。under は縁の下の黒い線も替えるか</summary>
        public static void Put(Material m, Lids lids, Color[] px, int n, string map, bool under = false)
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
            var band = Color.clear;
            foreach (var p in lids.Band)
                band += px[Mathf.Clamp(Mathf.FloorToInt(p.y * n), 0, n - 1) * n + Mathf.Clamp(Mathf.FloorToInt(p.x * n), 0, n - 1)];
            band /= lids.Band.Count;
            var made = MadeUp(band, skin);
            Debug.Log(string.Format("瞼 {0}: 帯 {1}、頬 {2}、色相の差 {3:0.0}°、彩度の比 {4:0.00}、明るさの比 {5:0.00}{6}", m.name,
                ColorUtility.ToHtmlStringRGB(band), ColorUtility.ToHtmlStringRGB(skin), HueGap(band, skin), Saturation(band) / Saturation(skin),
                Luma(band) / Luma(skin), made ? "、化粧" : ""));
            if (made)
            {
                // 化粧の色を残す。暗い筋も平均に入るので、明るさだけは頬との比で決める
                skin = band * (MakeupShade * Luma(skin) / Luma(band)) / Shade;
            }
            float tone;
            skin *= Tones.TryGetValue(m.name, out tone) ? Shade * tone : Shade;
            skin.a = 1f;
            m.SetColor("_LidColor", skin);
            m.SetTexture("_LidMap", Map(lids, map, under));
            m.SetVector("_LidL", lids.L);
            m.SetVector("_LidR", lids.R);
        }
    }
}
