using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 路地裏の濡れた路面に映る看板・窓・街灯を組む（シェーダーは <c>HalfAware/WetMirror</c>）。
    ///
    /// 光る物を一つずつ、路面の高さで上下に返した板にして、通りと、小路から中庭まで、の 2 枚の mesh にまとめる。
    /// 場面をもう一度描く鏡のカメラは使わないので、増えるドローコールは見えている側の 1 回か 2 回だけになる。
    ///
    /// 光る物は組み上がった場面から拾う。看板（<c>Neon_</c>）と光る面（<c>Glow_</c>）のマテリアルを使う物が対象で、
    /// ここに置き場所を書き写さない。箱をまとめる前（<c>Merge</c> の前）に呼ぶ
    /// </summary>
    public static class BuildAlleyWet
    {
        const string Textures = "Assets/Textures/";
        const int CellSize = 128;
        const int Columns = 4;
        const int Rows = 3;

        /// <summary>地図の 1 画素の大きさ。m</summary>
        const float MapTexel = 0.0625f;
        /// <summary>水たまりの縁をぼかす幅の半分。m</summary>
        const float MapSoft = 0.25f;

        /// <summary>映り込みが縦と横へ伸びる長さの上限。m。シェーダーの荒さで伸びる分をこの板の余白で受ける</summary>
        const float StretchHigh = 2.6f;
        const float StretchWide = 0.35f;

        /// <summary>路地裏の水面のうねりの傾き</summary>
        const float Swell = 0.006f;

        /// <summary>これより高い灯りは、路面に映っても霧と荒さで見えない</summary>
        const float Ceiling = 13f;

        struct Glow
        {
            public Vector3 at;
            public Vector3 right;
            public float halfWide;
            public float halfHigh;
            public bool billboard;
            public int cell;
            public Color tint;
        }

        public static void Build(Transform root, Transform parent, List<Vector2[]> pools)
        {
            for (var i = parent.childCount - 1; i >= 0; i--) Object.DestroyImmediate(parent.GetChild(i).gameObject);
            var cells = new List<string>();
            var glows = Gather(root, cells, new Vector2(BuildAlley.StreetSouth - 4f, BuildAlley.StreetNorth + 6f));
            var neon = Atlas(cells, "WetNeon");
            var covers = Covers(root);

            var street = new Rect(-BuildAlley.StreetHalf, BuildAlley.StreetSouth, BuildAlley.StreetHalf * 2f, BuildAlley.StreetNorth - BuildAlley.StreetSouth);
            Lay(parent, "WetStreet", glows.FindAll(g => g.at.x > -BuildAlley.StreetHalf - 0.8f), neon,
                Map("WetPuddlesStreet", street, pools, covers), street,
                new Vector4(0f, BuildAlley.KerbRise, BuildAlley.RoadHalf, 0f), Swell, BuildAlley.Generated, BuildAlley.Materials);

            var yard = Rect.MinMaxRect(BuildAlley.YardWest, BuildAlley.YardSouth, -BuildAlley.StreetHalf, BuildAlley.YardNorth);
            Lay(parent, "WetYard", glows.FindAll(g => g.at.x < -BuildAlley.StreetHalf + 0.2f && g.at.z > BuildAlley.YardSouth - 2f && g.at.z < BuildAlley.YardNorth + 2f), neon,
                Map("WetPuddlesYard", yard, pools, covers), yard,
                new Vector4(0.02f, 0.02f, 1000f, 0f), Swell, BuildAlley.Generated, BuildAlley.Materials);
        }

        /// <summary>
        /// 映す窓。material はマテリアルの名、tint は映る色（リニア）。
        /// picture に絵の名を書くと、窓ごとの絵の柄まで映す（アトラスの升を使うので、柄は 12 種類から看板のぶんを引いた数まで）。
        /// 書かなければ一色の板で映す。遠い窓はこれで足りるが、足元の水たまりに映る大きい窓は、貼った紙に見える
        /// </summary>
        public struct Pane
        {
            public string material;
            public Color tint;
            public string picture;
        }

        /// <summary>ほかの場面へ貸す水たまりの置き方</summary>
        public struct Loan
        {
            /// <summary>作る物の名の頭。絵とメッシュとマテリアルの名にもなる</summary>
            public string name;
            /// <summary>水たまりの地図の範囲。x と z。m</summary>
            public Rect region;
            /// <summary>映す灯りの z の範囲。目の後ろの物は入れない</summary>
            public Vector2 span;
            /// <summary>目から見える灯りかどうか。壁の向こうの灯りは路面に映らないが、返した板は壁に隠れないので先に外す</summary>
            public System.Predicate<Vector3> seen;
            /// <summary>水たまり。真ん中の x と z、幅、奥行き。m</summary>
            public Vector4[] pools;
            public int seed;
            /// <summary>濡れた縁と水面のマテリアル。下の路面と同じ絵を貼る</summary>
            public Material damp;
            public Material water;
            public Pane[] panes;
            /// <summary>水たまりに広がる雨粒の輪の強さ。0〜1。看板の字を読ませたい所は弱くする</summary>
            public float rain;
            /// <summary>水面のうねりの傾き。路地裏は <see cref="Swell"/>。小さいほど映る形が崩れない</summary>
            public float swell;
            /// <summary>メッシュとマテリアルを書く先。/ で終わる</summary>
            public string meshes;
            public string materials;
        }

        /// <summary>
        /// 平らな路面（y = 0）の場面に、水たまりと映り込みを組む。
        /// glowing の下の看板（<c>Neon_</c>）と、loan.panes に挙げた窓を映す
        /// </summary>
        public static void Lend(Transform parent, Transform glowing, Loan loan)
        {
            var damp = new Bank { Texel = 0.22f };
            var water = new Bank { Texel = 0.22f };
            var rims = new List<Vector2[]>();
            var rng = new System.Random(loan.seed);
            foreach (var p in loan.pools) BuildAlley.Pool(damp, water, 0.006f, p.x, p.y, p.z, p.w, rng, rims);
            damp.Emit(parent, loan.name + "Damp", loan.damp, false, loan.meshes);
            water.Emit(parent, loan.name + "Water", loan.water, false, loan.meshes);

            var cells = new List<string>();
            var glows = Gather(glowing, cells, loan.span);
            foreach (var r in glowing.GetComponentsInChildren<MeshRenderer>(false))
                foreach (var p in loan.panes)
                    if (r.sharedMaterial != null && r.sharedMaterial.name == p.material)
                        Panes(glows, r.GetComponent<MeshFilter>().sharedMesh, r.transform, p.tint, loan.span, p.picture, cells);
            if (loan.seen != null) glows.RemoveAll(g => !loan.seen(g.at));
            Lay(parent, loan.name, glows, Atlas(cells, loan.name + "Neon"), Map(loan.name + "Puddles", loan.region, rims, new List<Rect>(), loan.rain), loan.region,
                new Vector4(0f, 0f, 1000f, 0f), loan.swell, loan.meshes, loan.materials);
        }

        // ---- 光る物を拾う ------------------------------------------------------------

        static List<Glow> Gather(Transform root, List<string> cells, Vector2 span)
        {
            var found = new List<Glow>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                var m = r.sharedMaterial;
                if (m == null || !r.enabled) continue;
                var neon = m.name.StartsWith("Neon_");
                if (!neon && !m.name.StartsWith("Glow_")) continue;
                var tint = m.GetColor("_BaseColor").linear;
                var t = r.transform;
                if (neon)
                {
                    if (r.name.EndsWith(".Back")) continue;
                    var texture = m.name.Substring("Neon_".Length);
                    var cell = cells.IndexOf(texture);
                    if (cell < 0)
                    {
                        cell = cells.Count;
                        cells.Add(texture);
                    }
                    var size = t.lossyScale;
                    Add(found, new Glow
                    {
                        at = t.position, right = t.right, halfWide = Mathf.Abs(size.x) * 0.5f, halfHigh = Mathf.Abs(size.y) * 0.5f, cell = cell, tint = tint,
                    }, span);
                    continue;
                }
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                if (mesh == null) continue;
                if (r.name.StartsWith("Window")) Panes(found, mesh, t, tint, span);
                else Add(found, Lump(r.bounds, tint), span);
            }
            // 自動販売機の面は店の絵と同じ mesh に焼いてあるので、前に置いた灯りから板に戻す
            var clutter = root.Find("Clutter");
            if (clutter != null)
                foreach (Transform t in clutter)
                {
                    if (!t.name.StartsWith(BuildAlley.LeakName)) continue;
                    var l = t.GetComponent<Light>();
                    if (l == null || l.range > BuildAlley.VendReach) continue;
                    var n = t.forward;
                    n.y = 0f;
                    var hue = l.color.linear;
                    Add(found, new Glow
                    {
                        at = t.position - n.normalized * 0.06f - Vector3.up * 0.30f, right = Vector3.Cross(Vector3.up, n.normalized),
                        halfWide = BuildAlley.VendWide * 0.5f, halfHigh = BuildAlley.VendHigh * 0.5f, cell = -1, tint = hue * 0.45f,
                    }, span);
                }
            return found;
        }

        static void Add(List<Glow> found, Glow g, Vector2 span)
        {
            if (g.at.y > Ceiling || g.at.y < 0.2f) return;
            if (g.at.z < span.x || g.at.z > span.y) return;
            found.Add(g);
        }

        /// <summary>窓の灯り。まとめて焼いた mesh の面（4 隅ずつ）を一つずつの板に戻す</summary>
        static void Panes(List<Glow> found, Mesh mesh, Transform t, Color tint, Vector2 span, string picture = null, List<string> cells = null)
        {
            var v = mesh.vertices;
            var uv = picture != null ? mesh.uv : null;
            for (var i = 0; i + 3 < v.Length; i += 4)
            {
                var a = t.TransformPoint(v[i]);
                var across = t.TransformPoint(v[i + 1]) - a;
                var up = t.TransformPoint(v[i + 3]) - a;
                if (Mathf.Abs(across.y) > Mathf.Abs(up.y))
                {
                    var swap = across;
                    across = up;
                    up = swap;
                }
                // 横を向いた面だけ。窓の台の上面のような物は映らない
                if (Mathf.Abs(up.y) < 0.12f || Mathf.Abs(across.y) > 0.05f || across.magnitude < 0.08f) continue;
                Add(found, new Glow
                {
                    at = a + (across + up) * 0.5f, right = across.normalized, halfWide = across.magnitude * 0.5f, halfHigh = Mathf.Abs(up.y) * 0.5f,
                    cell = uv != null ? Cell(cells, picture, uv[i], uv[i + 2]) : -1, tint = tint,
                }, span);
            }
        }

        /// <summary>絵の一部を切り出した升。同じ所を使う窓は同じ升を指す</summary>
        static int Cell(List<string> cells, string picture, Vector2 min, Vector2 max)
        {
            var key = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}|{1:0.000}|{2:0.000}|{3:0.000}|{4:0.000}", picture, min.x, min.y, max.x, max.y);
            var at = cells.IndexOf(key);
            if (at >= 0) return at;
            cells.Add(key);
            return cells.Count - 1;
        }

        /// <summary>管と電球と街灯。長い物は壁に沿った帯、ほかは目の方へ向く板にする</summary>
        static Glow Lump(Bounds b, Color tint)
        {
            var s = b.size;
            var g = new Glow { at = b.center, cell = -1, tint = tint, right = Vector3.forward };
            var wide = Mathf.Max(s.x, s.z);
            if (wide > 0.8f || s.y > 0.8f)
            {
                if (s.x > s.z && s.x > 0.8f) g.right = Vector3.right;
                g.halfWide = wide * 0.5f;
                g.halfHigh = s.y * 0.5f;
                return g;
            }
            g.billboard = true;
            g.halfWide = wide * 0.5f;
            // 下から見上げる形で映るので、薄い街灯の面も厚みがあるように見える
            g.halfHigh = Mathf.Max(s.y, wide * 0.6f) * 0.5f;
            return g;
        }

        // ---- mesh --------------------------------------------------------------------

        static void Lay(Transform parent, string name, List<Glow> glows, Texture2D neon, Texture2D map, Rect region, Vector4 ground, float swell, string meshes, string materials)
        {
            var verts = new List<Vector3>();
            var local = new List<Vector2>();
            var shape = new List<Vector4>();
            var tint = new List<Vector4>();
            var tris = new List<int>();
            foreach (var g in glows)
            {
                var wide = g.halfWide + StretchWide;
                var top = g.halfHigh + StretchHigh;
                // 地面より下へは伸ばさない。返した板が路面の上へ出てしまう
                var bottom = -Mathf.Min(g.halfHigh + StretchHigh, g.at.y - 0.02f);
                var at = new Vector3(g.at.x, 2f * ground.x - g.at.y, g.at.z);
                var n = verts.Count;
                for (var k = 0; k < 4; k++)
                {
                    var p = new Vector2(k == 1 || k == 2 ? wide : -wide, k >= 2 ? top : bottom);
                    local.Add(p);
                    verts.Add(g.billboard ? at : at + g.right * p.x + Vector3.down * p.y);
                    shape.Add(new Vector4(g.halfWide, g.halfHigh, g.billboard ? 1f : 0f, g.cell));
                    tint.Add(new Vector4(g.tint.r, g.tint.g, g.tint.b, 1f));
                }
                tris.Add(n); tris.Add(n + 1); tris.Add(n + 2);
                tris.Add(n); tris.Add(n + 2); tris.Add(n + 3);
            }
            if (tris.Count == 0)
            {
                Debug.LogWarning("映り込みに載せる灯りが無い: " + name);
                return;
            }

            var mesh = new Mesh();
            mesh.name = name;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, local);
            mesh.SetUVs(1, shape);
            mesh.SetUVs(2, tint);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var b = mesh.bounds;
            b.Expand(new Vector3(1f, 0f, 1f));
            mesh.bounds = b;
            var path = meshes + name + ".asset";
            // ProcMesh.Save は uv を 2 組までしか写さない。ここは 3 組を 4 成分で使うので、丸ごと写して GUID を保つ
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved != null) EditorUtility.CopySerialized(mesh, saved);
            else
            {
                AssetDatabase.CreateAsset(mesh, path);
                saved = mesh;
            }
            EditorUtility.SetDirty(saved);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = saved;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Skin(name, neon, map, region, ground, swell, materials);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Debug.Log("路面の映り込み: " + name + "、灯り " + glows.Count + " 枚");
        }

        static Material Skin(string name, Texture2D neon, Texture2D map, Rect region, Vector4 ground, float swell, string materials)
        {
            var path = materials + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("HalfAware/WetMirror"));
                m.name = name;
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", neon);
            m.SetTexture("_Puddles", map);
            m.SetVector("_Region", new Vector4(region.xMin, region.yMin, region.width, region.height));
            m.SetVector("_Ground", ground);
            var rough = m.GetVector("_Rough");
            m.SetVector("_Rough", new Vector4(rough.x, swell, rough.z, 0f));
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- 看板の絵のアトラス ------------------------------------------------------

        /// <summary>看板の絵を 128×128 の升へ縮めて 1 枚に並べる。映り込みは荒れるので、元の細かさは要らない</summary>
        static Texture2D Atlas(List<string> cells, string name)
        {
            if (cells.Count > Columns * Rows) Debug.LogWarning("看板の絵が " + cells.Count + " 種類ある。映り込みのアトラスには " + Columns * Rows + " 種類まで");
            var atlas = new Texture2D(CellSize * Columns, CellSize * Rows, TextureFormat.RGB24, false, false);
            var pixels = new Color32[atlas.width * atlas.height];
            for (var i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 255);
            for (var c = 0; c < cells.Count && c < Columns * Rows; c++)
            {
                var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                // 「名前|左|下|右|上」なら、絵のその所だけを升に入れる
                var part = cells[c].Split('|');
                source.LoadImage(File.ReadAllBytes(Textures + part[0] + ".png"));
                var from = source.GetPixels32();
                var box = new RectInt(0, 0, source.width, source.height);
                if (part.Length == 5)
                {
                    var at = System.Array.ConvertAll(new[] { part[1], part[2], part[3], part[4] }, n => float.Parse(n, System.Globalization.CultureInfo.InvariantCulture));
                    box.SetMinMax(new Vector2Int(Mathf.RoundToInt(at[0] * source.width), Mathf.RoundToInt(at[1] * source.height)),
                        new Vector2Int(Mathf.RoundToInt(at[2] * source.width), Mathf.RoundToInt(at[3] * source.height)));
                }
                // 升の 1 画素が受け持つ元の画素の数。切り出した所が升より小さければ、同じ画素を続けて使う
                var stepX = Mathf.Max(1, box.width / CellSize);
                var stepY = Mathf.Max(1, box.height / CellSize);
                var x0 = c % Columns * CellSize;
                var y0 = c / Columns * CellSize;
                for (var y = 0; y < CellSize; y++)
                    for (var x = 0; x < CellSize; x++)
                    {
                        // 看板は透けた所を明るさに含めない（NeonMat は α を掛けて足す）
                        var sum = Vector3.zero;
                        for (var v = 0; v < stepY; v++)
                            for (var u = 0; u < stepX; u++)
                            {
                                var px = Mathf.Min(box.xMax - 1, box.xMin + x * box.width / CellSize + u);
                                var py = Mathf.Min(box.yMax - 1, box.yMin + y * box.height / CellSize + v);
                                Color p = from[py * source.width + px];
                                var l = p.linear;
                                sum += new Vector3(l.r, l.g, l.b) * p.a;
                            }
                        sum /= stepX * stepY;
                        pixels[(y0 + y) * atlas.width + x0 + x] = new Color(sum.x, sum.y, sum.z, 1f).gamma;
                    }
                Object.DestroyImmediate(source);
            }
            atlas.SetPixels32(pixels);
            atlas.Apply();
            return Png(atlas, name, true, true);
        }

        // ---- 水たまりの地図 ----------------------------------------------------------

        static Texture2D Map(string name, Rect region, List<Vector2[]> pools, List<Rect> covers, float rain = 1f)
        {
            var w = Mathf.RoundToInt(region.width / MapTexel);
            var h = Mathf.RoundToInt(region.height / MapTexel);
            var wet = new float[w * h];
            foreach (var rim in pools)
            {
                var lo = rim[0];
                var hi = rim[0];
                foreach (var p in rim)
                {
                    lo = Vector2.Min(lo, p);
                    hi = Vector2.Max(hi, p);
                }
                var x0 = Mathf.Max(0, Mathf.FloorToInt((lo.x - MapSoft - region.xMin) / region.width * w));
                var x1 = Mathf.Min(w - 1, Mathf.CeilToInt((hi.x + MapSoft - region.xMin) / region.width * w));
                var y0 = Mathf.Max(0, Mathf.FloorToInt((lo.y - MapSoft - region.yMin) / region.height * h));
                var y1 = Mathf.Min(h - 1, Mathf.CeilToInt((hi.y + MapSoft - region.yMin) / region.height * h));
                for (var y = y0; y <= y1; y++)
                    for (var x = x0; x <= x1; x++)
                    {
                        var at = Spot(region, x, y, w, h);
                        var v = Mathf.Clamp01(0.5f + Inside(rim, at) / (MapSoft * 2f));
                        if (v > wet[y * w + x]) wet[y * w + x] = v;
                    }
            }
            var pixels = new Color32[w * h];
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var at = Spot(region, x, y, w, h);
                    var open = true;
                    foreach (var c in covers) open &= !c.Contains(at);
                    pixels[y * w + x] = new Color32((byte)Mathf.RoundToInt(wet[y * w + x] * 255f), (byte)(open ? Mathf.RoundToInt(rain * 255f) : 0), 0, 255);
                }
            var map = new Texture2D(w, h, TextureFormat.RGB24, false, true);
            map.SetPixels32(pixels);
            map.Apply();
            return Png(map, name, false, false);
        }

        static Vector2 Spot(Rect region, int x, int y, int w, int h)
        {
            return new Vector2(region.xMin + (x + 0.5f) / w * region.width, region.yMin + (y + 0.5f) / h * region.height);
        }

        /// <summary>輪郭までの距離。内側が正</summary>
        static float Inside(Vector2[] rim, Vector2 p)
        {
            var near = float.MaxValue;
            var inside = false;
            for (int i = 0, j = rim.Length - 1; i < rim.Length; j = i++)
            {
                var a = rim[j];
                var b = rim[i];
                var ab = b - a;
                var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                near = Mathf.Min(near, (a + ab * t - p).magnitude);
                if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside ? near : -near;
        }

        /// <summary>雨を受け止める物の下。雨粒の輪を出さない</summary>
        static List<Rect> Covers(Transform root)
        {
            var found = new List<Rect>();
            foreach (var c in root.GetComponentsInChildren<BoxCollider>(false))
            {
                if (c.gameObject.layer != BuildAlley.RoofLayer) continue;
                var lo = new Vector2(float.MaxValue, float.MaxValue);
                var hi = -lo;
                for (var i = 0; i < 8; i++)
                {
                    var corner = c.center + Vector3.Scale(c.size, new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2 & 1) - 0.5f));
                    var p = c.transform.TransformPoint(corner);
                    lo = Vector2.Min(lo, new Vector2(p.x, p.z));
                    hi = Vector2.Max(hi, new Vector2(p.x, p.z));
                }
                found.Add(Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y));
            }
            return found;
        }

        // ---- 絵の保存 ----------------------------------------------------------------

        static Texture2D Png(Texture2D texture, string name, bool srgb, bool mips)
        {
            var path = Textures + name + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = srgb;
            importer.mipmapEnabled = mips;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
