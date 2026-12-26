using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 店の中。硝子の奥に本当の奥行きの部屋を作り、棚・台・品・灯りと、店の人と客を立体で置く。
    /// 路地裏の通りとヤード（BuildAlleyClutter.cs）、場面 8 の市街（BuildDriveClutter.cs）、冒頭の回想の街（BuildPrologueStreet.cs）が使う。
    ///
    /// 灯りは置かない。吊り灯りの当たり方を頂点カラーへ焼き、<c>HalfAware/ShopInside</c> で描く。
    /// 絵は 1 枚（tools/make-shop-inside.py の ShopInside.png）で、呼ぶ側の入れ物ひとつに溜めれば、店が何軒あっても 1 回で描ける。
    /// 人は Rocketbox の群衆と同じ模型を減らした形（<see cref="BuildAlleyCrowd.BakeShopPeople"/> が <see cref="PeopleFolder"/> に焼く）を写す
    /// </summary>
    public sealed class ShopInside
    {
        const string Skin = "Assets/Textures/ShopInside.png";
        internal const string PeopleFolder = "Assets/Models/shops/";

        /// <summary>棚の品と床と壁の升（ShopInside.png の下の 2 段）</summary>
        enum Cell { Tins, Phones, Bowls, Books, Boards, Jars, Bottles, Drawers, Washer, Crt, Menu, Plank, Tile, Plain, Cloth, Fridge }

        /// <summary>店の人と客。番号が絵の升の並び。pose は台の奥の立ち方と、台の前や棚の前の立ち方の二通り</summary>
        internal static readonly string[] People =
        {
            "Business_Male_06", "Business_Male_04", "Male_Adult_20", "Male_Adult_16",
            "Business_Female_01", "Business_Female_02", "Female_Adult_01", "Male_Adult_08",
        };
        internal static readonly string[] Poses = { "Keep", "Look" };

        /// <summary>人の絵の升。part は 0 が体、1 が頭、2 が髪の房</summary>
        internal static Rect Face(int who, int part)
        {
            return part == 0 ? BuildAlley.Px(who % 4 * 256, who / 4 * 256, 256, 256) : BuildAlley.Px(who * 128, part == 1 ? 512 : 640, 128, 128);
        }

        static Rect Uv(Cell c)
        {
            var i = (int)c;
            return BuildAlley.Px(i % 8 * 128, 768 + i / 8 * 128, 128, 128);
        }

        internal static Bank Fresh() { return new Bank { Painted = true }; }

        /// <summary>店の中のマテリアル。strength は点いている店の明るさ、停電した店は 0.1 ほど</summary>
        internal static Material Mat(string path, Color strength)
        {
            var shader = Shader.Find("HalfAware/ShopInside");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                m.name = System.IO.Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Skin);
            if (tex == null) Debug.LogWarning("絵が無い。python tools/make-shop-inside.py を走らせる");
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", strength);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>灯りひとつ。at は部屋の座標、reach は半分の明るさになる距離</summary>
        struct Lamp
        {
            public Vector3 at;
            public Color hue;
            public float reach;
        }

        readonly Bank b;
        readonly System.Random rng;
        readonly List<Lamp> lamps = new List<Lamp>();
        /// <summary>自分で光る頂点の範囲。灯りを焼かない</summary>
        readonly List<Vector2Int> glows = new List<Vector2Int>();
        /// <summary>間口・床・天井・奥行き・窓の台の高さ。m</summary>
        readonly float s, f, c, d, sill;
        /// <summary>0 は歩いて近づく店、1 は離れて見る店</summary>
        readonly int far;
        Vector3 o;
        Quaternion q;
        Color ambient;

        ShopInside(Bank bank, Vector3 origin, Vector3 into, float span, float sill, float floor, float ceiling, float deep, int far, int seed)
        {
            b = bank;
            o = origin;
            q = Quaternion.LookRotation(into, Vector3.up);
            s = span;
            this.sill = sill;
            f = floor;
            c = ceiling;
            d = deep;
            this.far = far;
            rng = new System.Random(seed);
        }

        /// <summary>
        /// 店を 1 軒。origin は硝子の面の、見る人から左の端（高さ 0）、into は店の奥への向き、span は間口、sill は硝子の下の端、
        /// floor と ceiling は部屋の床と天井、deep は奥行き、kind は店の種類（<see cref="BuildAlley.ShopWall"/> と同じ 0〜7 と、<see cref="DiningRoom"/>・<see cref="TavernRoom"/>・<see cref="GrillRoom"/>）
        /// </summary>
        internal static void Draw(Bank bank, Vector3 origin, Vector3 into, float span, float sill, float floor, float ceiling, float deep, int kind, int far, int seed)
        {
            var from = bank.Mark;
            var shop = new ShopInside(bank, origin, into, span, sill, floor, ceiling, deep, far, seed);
            shop.bay = seed % 3;
            shop.Furnish(kind);
            shop.Light(from);
        }

        /// <summary>張り出した窓枠の内側の面。外の灯りが当たらず真っ黒に見えるので、店の灯りを受けた色で張る</summary>
        internal static void Reveal(Bank bank, Vector3 origin, Vector3 into, float span, float y0, float y1, float proud)
        {
            const float off = 0.012f;
            var w = new ShopInside(bank, origin, into, span, y0, y0, y1, proud, 0, 0);
            w.Colour(new Color(0.36f, 0.28f, 0.21f));
            w.Panel(new Vector3(off, y0, -proud), Vector3.forward * proud, Vector3.up * (y1 - y0), Cell.Plank);
            w.Panel(new Vector3(span - off, y0, 0f), Vector3.back * proud, Vector3.up * (y1 - y0), Cell.Plank);
            w.Panel(new Vector3(0f, y0 + off, -proud), Vector3.right * span, Vector3.forward * proud, Cell.Plank);
            w.Panel(new Vector3(0f, y1 - off, 0f), Vector3.right * span, Vector3.back * proud, Cell.Plank);
        }

        // ---- 灯り ------------------------------------------------------------------------

        static readonly Color Warm = new Color(1.00f, 0.80f, 0.56f);
        static readonly Color Cool = new Color(0.72f, 0.92f, 1.00f);

        /// <summary>灯りぜんたいの強さ。上げると暖色の店の壁が白く飛び、下げると奥の棚が沈む</summary>
        const float Strong = 1.45f;

        void Light(int from)
        {
            var world = new Vector3[lamps.Count];
            for (var i = 0; i < world.Length; i++) world[i] = o + q * lamps[i].at;
            var back = Quaternion.Inverse(q);
            var at = from - 1;
            b.Bake(from, (p, n, paint) =>
            {
                at++;
                foreach (var g in glows) if (at >= g.x && at < g.y) return paint;
                var local = back * (p - o);
                // 床の際と奥の隅へ向かって沈める
                var low = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((local.y - f) / 1.2f));
                var k = ambient * (0.75f + 0.25f * n.y) * low;
                for (var i = 0; i < world.Length; i++)
                {
                    var to = world[i] - p;
                    var far2 = to.sqrMagnitude / (lamps[i].reach * lamps[i].reach);
                    var face = Mathf.Clamp01(Vector3.Dot(n, to.normalized) * 0.7f + 0.3f);
                    k += lamps[i].hue * (Strong * face / (1f + far2) * Mathf.Lerp(0.75f, 1f, low));
                }
                return new Color(paint.r * k.r, paint.g * k.g, paint.b * k.b, paint.a);
            });
        }

        void Glow(System.Action draw)
        {
            var from = b.Mark;
            draw();
            glows.Add(new Vector2Int(from, b.Mark));
        }

        /// <summary>吊り灯り。紐と笠と、下を向いた明るい面</summary>
        void Pendant(float x, float z, float y, Color hue, float power, float reach)
        {
            Block(new Vector3(x, (y + c) * 0.5f, z), new Vector3(0.02f, c - y, 0.02f), Cell.Plain, Dark);
            Colour(new Color(0.16f, 0.13f, 0.12f));
            Turned(new Vector3(x, y - 0.10f, z), new[] { new Vector2(0.17f, 0f), new Vector2(0.05f, 0.15f) }, 7, Uv(Cell.Plain));
            Glow(() =>
            {
                b.Paint = hue * 1.5f;
                b.Paint.a = 1f;
                Turned(new Vector3(x, y - 0.16f, z), new[] { new Vector2(0.03f, 0f), new Vector2(0.075f, 0.05f), new Vector2(0.05f, 0.11f) }, 6, Uv(Cell.Plain));
            });
            lamps.Add(new Lamp { at = new Vector3(x, y - 0.20f, z), hue = hue * power, reach = reach });
        }

        /// <summary>天井の蛍光灯。間口に沿わせる</summary>
        void Tube(float x, float z, float wide, Color hue, float power, float reach)
        {
            Block(new Vector3(x, c - 0.04f, z), new Vector3(wide + 0.1f, 0.06f, 0.16f), Cell.Plain, new Color(0.5f, 0.5f, 0.5f));
            Glow(() =>
            {
                b.Paint = Color.Lerp(hue, Color.white, 0.5f) * 1.5f;
                b.Paint.a = 1f;
                Face4(new Vector3(x - wide * 0.5f, c - 0.13f, z - 0.05f), Vector3.right * wide, Vector3.up * 0.06f, Uv(Cell.Plain));
                Face4(new Vector3(x - wide * 0.5f, c - 0.13f, z + 0.05f), Vector3.right * wide, Vector3.back * 0.10f, Uv(Cell.Plain));
            });
            lamps.Add(new Lamp { at = new Vector3(x, c - 0.30f, z), hue = hue * power, reach = reach });
        }

        // ---- 形 --------------------------------------------------------------------------

        static readonly Color Dark = new Color(0.10f, 0.09f, 0.09f);
        static readonly Color Wood = new Color(0.62f, 0.42f, 0.28f);
        static readonly Color DeepWood = new Color(0.40f, 0.24f, 0.16f);
        static readonly Color Steel = new Color(0.55f, 0.58f, 0.60f);
        static readonly Color White = new Color(0.88f, 0.90f, 0.88f);
        static readonly Color BottleGreen = new Color(0.20f, 0.40f, 0.32f);
        static readonly Color Brass = new Color(0.78f, 0.58f, 0.26f);
        static readonly Color Copper = new Color(0.78f, 0.42f, 0.24f);

        /// <summary>色を決める。渡すのは見た目の色（sRGB）</summary>
        void Colour(Color hue)
        {
            var k = hue.linear;
            k.a = 1f;
            b.Paint = k;
        }

        Vector3 At(Vector3 p) { return o + q * p; }

        /// <summary>場所と向きを替えて描く。yaw は度、0 で +z（奥）が奥のまま</summary>
        void Within(Vector3 at, float yaw, System.Action draw)
        {
            var keepO = o;
            var keepQ = q;
            o = At(at);
            q = q * Quaternion.Euler(0f, yaw, 0f);
            draw();
            o = keepO;
            q = keepQ;
        }

        /// <summary>四角ひとつ。at は左下、right と up は辺。表は手前（-z）から見える向き</summary>
        void Face4(Vector3 at, Vector3 right, Vector3 up, Rect uv)
        {
            BuildAlley.Pane(b, At(at), At(at + right), At(at + right + up), At(at + up), uv);
        }

        /// <summary>升目に割った面。灯りの溜まりが頂点の間で読めるようにする</summary>
        void Panel(Vector3 at, Vector3 right, Vector3 up, Cell cell, float step = 0.8f)
        {
            if (far > 0) step *= 1.7f;
            var nx = Mathf.Max(1, Mathf.RoundToInt(right.magnitude / step));
            var ny = Mathf.Max(1, Mathf.RoundToInt(up.magnitude / step));
            for (var y = 0; y < ny; y++)
                for (var x = 0; x < nx; x++)
                    Face4(at + right * x / nx + up * y / ny, right / nx, up / ny, Uv(cell));
        }

        /// <summary>箱。手前・左右・上の 4 面だけ（奥と底は見えない）</summary>
        void Block(Vector3 centre, Vector3 size, Rect front, Rect side, Color hue)
        {
            Colour(hue);
            var h = size * 0.5f;
            var l = centre - h;
            Face4(l, Vector3.right * size.x, Vector3.up * size.y, front);
            Face4(l + Vector3.forward * size.z, Vector3.back * size.z, Vector3.up * size.y, side);
            Face4(l + Vector3.right * size.x, Vector3.forward * size.z, Vector3.up * size.y, side);
            Face4(l + Vector3.up * size.y, Vector3.right * size.x, Vector3.forward * size.z, side);
        }

        void Block(Vector3 centre, Vector3 size, Cell cell, Color hue)
        {
            var uv = Uv(cell);
            Block(centre, size, uv, uv, hue);
        }

        /// <summary>回した形。上の口は塞がない（<see cref="BuildAlley.Turned"/>）</summary>
        void Turned(Vector3 at, Vector2[] rings, int seg, Rect uv)
        {
            BuildAlley.Turned(b, At(at), q, rings, seg, uv);
        }

        float F(float a, float e) { return a + (float)rng.NextDouble() * (e - a); }

        Color Pick(Color[] from) { return from[rng.Next(from.Length)]; }

        /// <summary>品の絵を貼った箱。升の一部だけを切り出し、並びが揃わないようにする</summary>
        void Ware(Vector3 centre, Vector3 size, Cell cell, Color tint)
        {
            var uv = Uv(cell);
            var row = cell == Cell.Tins ? 0.25f : cell == Cell.Books || cell == Cell.Bowls || cell == Cell.Jars || cell == Cell.Fridge ? 0.333f : cell == Cell.Bottles ? 0.98f : 0.5f;
            // 離れて見る店は箱を大きく取って面を減らすので、絵の二段を一度に貼って品を小さく見せる
            if (far > 0 && row < 0.4f) row *= 2f;
            var high = uv.height * row;
            var wide = uv.width * Mathf.Clamp(size.x / Mathf.Max(0.05f, size.y) * row, 0.15f, 1f);
            var part = new Rect(uv.x + (uv.width - wide) * (float)rng.NextDouble(), uv.y + high * rng.Next(Mathf.Max(1, Mathf.FloorToInt(1f / row))), wide, high);
            var edge = new Rect(part.x, part.y, part.width * 0.12f, part.height);
            Block(centre, size, part, edge, tint);
        }

        /// <summary>
        /// 品の並んだ棚。at は手前の面の左下（床の高さ）、手前は -z。奥の板・横の板・棚板と、奥行きの違う品。
        /// bare は品を抜く割合
        /// </summary>
        void Rack(Vector3 at, float wide, float high, float deep, int rows, Color frame, Cell[] wares, Color[] tints, float bare = 0.12f)
        {
            Within(at, 0f, () =>
            {
                Colour(frame * 0.55f);
                Panel(new Vector3(0f, 0f, deep), Vector3.right * wide, Vector3.up * high, Cell.Plank, 1.1f);
                foreach (var x in new[] { 0.02f, wide - 0.02f }) Block(new Vector3(x, high * 0.5f, deep * 0.5f), new Vector3(0.04f, high, deep), Cell.Plank, frame);
                var step = (high - 0.10f) / rows;
                for (var r = 0; r < rows; r++)
                {
                    var y = 0.10f + r * step;
                    Block(new Vector3(wide * 0.5f, y - 0.02f, deep * 0.5f), new Vector3(wide - 0.06f, 0.035f, deep), Cell.Plank, frame);
                    for (var x = 0.06f; x < wide - 0.12f;)
                    {
                        var w = Mathf.Min(F(0.16f, 0.38f) * (far > 0 ? 1.9f : 1f), wide - 0.06f - x);
                        var h = step * F(0.50f, 0.84f);
                        if (rng.NextDouble() >= bare && w > 0.06f)
                            Ware(new Vector3(x + w * 0.5f, y + h * 0.5f, deep * 0.55f + F(-0.06f, 0.05f)), new Vector3(w, h, deep * 0.6f), wares[rng.Next(wares.Length)], Pick(tints));
                        x += w + F(0.01f, 0.06f);
                    }
                }
                Block(new Vector3(wide * 0.5f, high, deep * 0.5f), new Vector3(wide, 0.04f, deep), Cell.Plank, frame);
            });
        }

        /// <summary>瓶一本。胴と首の二段</summary>
        void Bottle(Vector3 at, float high, Color hue)
        {
            var uv = Uv(Cell.Plain);
            Block(at + Vector3.up * high * 0.33f, new Vector3(0.075f, high * 0.66f, 0.075f), uv, uv, hue);
            Block(at + Vector3.up * high * 0.83f, new Vector3(0.028f, high * 0.34f, 0.028f), uv, uv, hue * 0.8f);
        }

        /// <summary>台。腰の高さの箱と、少し張り出した天板</summary>
        void Counter(float x0, float x1, float z, float high, float deep, Cell cell, Color hue, Color top)
        {
            var n = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / (far > 0 ? 1.8f : 0.9f)));
            for (var i = 0; i < n; i++)
                Block(new Vector3(Mathf.Lerp(x0, x1, (i + 0.5f) / n), f + high * 0.5f, z), new Vector3((x1 - x0) / n, high, deep), cell, hue);
            for (var i = 0; i < n; i++)
                Block(new Vector3(Mathf.Lerp(x0, x1, (i + 0.5f) / n), f + high + 0.02f, z), new Vector3((x1 - x0) / n, 0.05f, deep + 0.12f), Cell.Plain, top);
        }

        /// <summary>台に沿って並ぶ丸椅子。立っている客（taken）の足元には置かない</summary>
        void Stools(float from, float to, float step, float z, params float[] taken)
        {
            for (var x = from; x < to; x += step)
                if (!System.Array.Exists(taken, t => Mathf.Abs(t - x) < 0.44f)) Stool(x, z);
        }

        void Stool(float x, float z)
        {
            Colour(new Color(0.42f, 0.17f, 0.13f));
            Turned(new Vector3(x, f + 0.59f, z), new[] { new Vector2(0.15f, 0f), new Vector2(0.17f, 0.03f), new Vector2(0.15f, 0.06f), new Vector2(0.005f, 0.065f) }, far > 0 ? 6 : 9, Uv(Cell.Plain));
            Block(new Vector3(x, f + 0.30f, z), new Vector3(0.06f, 0.60f, 0.06f), Cell.Plain, Steel * 0.6f);
            Block(new Vector3(x, f + 0.03f, z), new Vector3(0.30f, 0.04f, 0.30f), Cell.Plain, Steel * 0.5f);
        }

        /// <summary>服の掛かった竿。竿は間口に沿い、服は横を向けて重ねる</summary>
        void Rail(float x0, float x1, float z, float y)
        {
            Block(new Vector3((x0 + x1) * 0.5f, y, z), new Vector3(x1 - x0, 0.03f, 0.03f), Cell.Plain, Steel);
            foreach (var x in new[] { x0, x1 }) Block(new Vector3(x, (y + f) * 0.5f, z), new Vector3(0.04f, y - f, 0.04f), Cell.Plain, Steel * 0.8f);
            for (var x = x0 + 0.10f; x < x1 - 0.08f; x += F(0.10f, 0.17f) * (far > 0 ? 1.7f : 1f))
            {
                if (rng.NextDouble() < 0.08) continue;
                var hue = Pick(Clothes);
                var low = F(0.80f, 1.10f);
                var at = new Vector3(x, y - 0.06f, z);
                Within(at, F(-16f, 16f), () =>
                {
                    var uv = Uv(Cell.Cloth);
                    var body = new Rect(uv.x, uv.y, uv.width * 0.3f, uv.height);
                    // 肩から裾へ広がる。手前の細い面と、両脇の広い面
                    Colour(hue);
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var a = new Vector3(side * 0.045f, -low, side * -0.24f);
                        var e = new Vector3(side * 0.045f, -low, side * 0.24f);
                        BuildAlley.Pane(b, At(a), At(e), At(new Vector3(side * 0.03f, 0f, side * 0.19f)), At(new Vector3(side * 0.03f, 0f, side * -0.19f)), uv);
                    }
                    BuildAlley.Pane(b, At(new Vector3(-0.045f, -low, -0.24f)), At(new Vector3(0.045f, -low, -0.24f)), At(new Vector3(0.03f, 0f, -0.19f)), At(new Vector3(-0.03f, 0f, -0.19f)), body);
                });
            }
        }

        void Folded(Vector3 at, int high)
        {
            for (var i = 0; i < high; i++)
                Block(at + new Vector3(F(-0.02f, 0.02f), 0.035f + i * 0.07f, 0f), new Vector3(0.32f, 0.065f, 0.28f), Cell.Plain, Pick(Clothes));
        }

        static readonly Color[] Plain1 = { Color.white, new Color(0.92f, 0.90f, 0.86f), new Color(0.80f, 0.82f, 0.84f) };
        static readonly Color[] Boxes = { new Color(0.62f, 0.46f, 0.30f), new Color(0.40f, 0.44f, 0.50f), new Color(0.70f, 0.66f, 0.56f), new Color(0.52f, 0.26f, 0.20f), new Color(0.30f, 0.44f, 0.48f) };
        static readonly Color[] Glass = { new Color(0.20f, 0.42f, 0.28f), new Color(0.66f, 0.36f, 0.12f), new Color(0.50f, 0.14f, 0.12f), new Color(0.82f, 0.74f, 0.50f), new Color(0.26f, 0.38f, 0.50f) };
        static readonly Color[] Clothes =
        {
            new Color(0.34f, 0.26f, 0.22f), new Color(0.26f, 0.33f, 0.46f), new Color(0.60f, 0.50f, 0.36f), new Color(0.56f, 0.20f, 0.18f),
            new Color(0.30f, 0.40f, 0.29f), new Color(0.20f, 0.20f, 0.23f), new Color(0.74f, 0.70f, 0.60f), new Color(0.50f, 0.36f, 0.46f),
        };

        // ---- 人 --------------------------------------------------------------------------

        static readonly Dictionary<string, Mesh> loaded = new Dictionary<string, Mesh>();

        /// <summary>人を一人。yaw は 0 で奥を向く（見る人に背を向ける）、180 で通りを向く。pose は <see cref="Poses"/></summary>
        void Person(int who, int pose, float x, float z, float yaw)
        {
            var path = PeopleFolder + People[who] + "_" + Poses[pose] + ".asset";
            Mesh m;
            if (!loaded.TryGetValue(path, out m) || m == null) loaded[path] = m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m == null)
            {
                Debug.LogWarning("店の人の形が無い（HalfAware/Shops/Bake the shop people）: " + path);
                return;
            }
            var size = F(0.97f, 1.03f);
            Within(new Vector3(x, f, z), yaw, () => b.Shape(m.vertices, m.uv, m.triangles, p => At(p * size),
                p => new Color(0.95f, 0.95f, 0.95f, 1f - Mathf.Clamp01((p.y - 0.15f) / 1.6f) * 0.2f)));
        }

        /// <summary>一軒の中で重ならない人の番号</summary>
        int Who(int salt) { return (seedWho + salt * 3) % People.Length; }

        int seedWho;
        /// <summary>窓ごとに部屋を分けて描く店で、窓に何を置くかを決める番号。0〜2</summary>
        int bay;

        /// <summary>卓を並べた食事の店。平らな絵（ShopWall）には無く、ヤードの店だけが使う</summary>
        internal const int DiningRoom = 8;
        /// <summary>石の壁と長椅子と樽の居酒屋。ヤードのタヴァーンだけが使う</summary>
        internal const int TavernRoom = 9;
        /// <summary>緑のタイルと開いた厨房の店。ヤードのレストランだけが使う</summary>
        internal const int GrillRoom = 10;

        // ---- 店 --------------------------------------------------------------------------

        void Furnish(int kind)
        {
            seedWho = rng.Next(People.Length);
            var warm = kind == 0 || kind == 3 || kind == 4 || kind == 7 || kind >= DiningRoom;
            ambient = warm ? new Color(0.33f, 0.27f, 0.21f) : new Color(0.27f, 0.31f, 0.33f);
            Shell(kind, warm);
            switch (kind)
            {
                case 0: Noodles(); break;
                case 1: Repairs(); break;
                case 2: Pharmacy(); break;
                case 3: Clothing(); break;
                case 4: Bar(); break;
                case 5: Grocery(); break;
                case 6: Laundry(); break;
                case DiningRoom: Dining(); break;
                case TavernRoom: Tavern(); break;
                case GrillRoom: Grill(); break;
                default: Bookshop(); break;
            }
        }

        /// <summary>床・天井・壁。手前の壁は通りの側の裏なので、硝子の上と下だけ裏を張らずに置く</summary>
        void Shell(int kind, bool warm)
        {
            var wall = new[]
            {
                new Color(0.62f, 0.50f, 0.37f), new Color(0.42f, 0.46f, 0.50f), new Color(0.66f, 0.74f, 0.70f), new Color(0.66f, 0.50f, 0.42f),
                new Color(0.42f, 0.35f, 0.29f), new Color(0.70f, 0.74f, 0.70f), new Color(0.72f, 0.82f, 0.86f), new Color(0.44f, 0.32f, 0.24f),
                new Color(0.46f, 0.50f, 0.40f), new Color(0.46f, 0.42f, 0.36f), new Color(0.86f, 0.82f, 0.70f),
            }[kind];
            var clad = kind == 0 || kind == 4 || kind == 7 ? Cell.Plank : kind == 6 || kind == GrillRoom ? Cell.Tile : Cell.Plain;
            Colour(kind == TavernRoom ? wall * 0.35f : wall);
            var fine = kind == GrillRoom ? 0.5f : 0.8f;
            Panel(new Vector3(0f, f, d), Vector3.right * s, Vector3.up * (c - f), clad, fine);
            Panel(new Vector3(0f, f, 0f), Vector3.forward * d, Vector3.up * (c - f), clad, fine);
            Panel(new Vector3(s, f, d), Vector3.back * d, Vector3.up * (c - f), clad, fine);
            if (kind == TavernRoom)
            {
                Stones(new Vector3(0f, f, d), Vector3.right, s, c - f, wall);
                Stones(new Vector3(0f, f, 0f), Vector3.forward, d, c - f, wall);
                Stones(new Vector3(s, f, d), Vector3.back, d, c - f, wall);
            }
            if (kind == GrillRoom)
            {
                // 腰から下は看板と同じ深緑のタイル。境に真鍮の色の帯
                const float green = 1.35f;
                Colour(BottleGreen);
                Panel(new Vector3(0f, f, d - 0.012f), Vector3.right * s, Vector3.up * green, Cell.Tile, 0.5f);
                Panel(new Vector3(0.012f, f, 0f), Vector3.forward * d, Vector3.up * green, Cell.Tile, 0.5f);
                Panel(new Vector3(s - 0.012f, f, d), Vector3.back * d, Vector3.up * green, Cell.Tile, 0.5f);
                foreach (var x in new[] { 0.02f, s - 0.02f }) Block(new Vector3(x, f + green, d * 0.5f), new Vector3(0.04f, 0.05f, d), Cell.Plain, Brass);
                Block(new Vector3(s * 0.5f, f + green, d - 0.02f), new Vector3(s, 0.05f, 0.03f), Cell.Plain, Brass);
            }
            // 腰板と見切り。横の壁を一枚の色のまま残さない
            if (kind < 6 || kind == DiningRoom)
            {
                const float dado = 0.95f;
                Colour(wall * 0.55f);
                Panel(new Vector3(0.012f, f, 0f), Vector3.forward * d, Vector3.up * dado, Cell.Plank);
                Panel(new Vector3(s - 0.012f, f, d), Vector3.back * d, Vector3.up * dado, Cell.Plank);
                Block(new Vector3(0.02f, f + dado, d * 0.5f), new Vector3(0.04f, 0.05f, d), Cell.Plain, wall * 0.8f);
                Block(new Vector3(s - 0.02f, f + dado, d * 0.5f), new Vector3(0.04f, 0.05f, d), Cell.Plain, wall * 0.8f);
            }
            var boards = warm && kind != GrillRoom;
            Colour(boards ? new Color(0.50f, 0.36f, 0.26f) : new Color(0.62f, 0.64f, 0.62f));
            Panel(new Vector3(0f, f, 0f), Vector3.right * s, Vector3.forward * d, boards ? Cell.Plank : Cell.Tile);
            Colour(wall * 0.75f);
            Panel(new Vector3(0f, c, d), Vector3.right * s, Vector3.back * d, Cell.Plain);
            if (kind == 2 || kind == 5) Sides(kind == 2 ? new[] { Cell.Jars, Cell.Tins } : new[] { Cell.Tins, Cell.Jars, Cell.Tins });
            else if (kind != 7 && kind != TavernRoom) Pictures();
        }

        /// <summary>両脇の壁の浅い棚。床までは下ろさず、腰板の上に掛ける</summary>
        void Sides(Cell[] wares)
        {
            if (d < 1.5f || s < 1.5f) return;
            // 間口の狭い部屋では棚を浅くして、斜めから覗いた時に横の壁だけが見えないようにする
            var deep = s < 2.4f ? 0.14f : 0.20f;
            var front = s < 2.4f ? 0.12f : 0.55f;
            var long1 = d - 0.60f - front;
            var high = c - f - 1.35f;
            Within(new Vector3(deep + 0.02f, 0f, front), -90f, () => Rack(new Vector3(0f, f + 1.0f, 0f), long1, high, deep, far > 0 ? 2 : 3, White * 0.9f, wares, Plain1, 0.08f));
            Within(new Vector3(s - deep - 0.02f, 0f, front + long1), 90f, () => Rack(new Vector3(0f, f + 1.0f, 0f), long1, high, deep, far > 0 ? 2 : 3, White * 0.9f, wares, Plain1, 0.08f));
        }

        /// <summary>両脇の壁の額と貼り紙。広い壁を一色のまま残さない</summary>
        void Pictures()
        {
            for (var side = 0; side < 2; side++)
                for (var z = 0.55f; z < d - 0.8f; z += F(0.55f, 0.85f))
                {
                    var wide = F(0.28f, 0.46f);
                    var high = F(0.34f, 0.60f);
                    var y = F(f + 1.35f, f + 1.65f);
                    var hue = Pick(rng.Next(2) == 0 ? Clothes : Boxes);
                    Within(side == 0 ? new Vector3(0.03f, y, z) : new Vector3(s - 0.03f, y, z + wide), side == 0 ? -90f : 90f, () =>
                    {
                        Colour(Dark * 1.6f);
                        Face4(Vector3.zero, Vector3.right * wide, Vector3.up * high, Uv(Cell.Plain));
                        Colour(hue * 1.25f);
                        Face4(new Vector3(0.03f, 0.03f, -0.01f), Vector3.right * (wide - 0.06f), Vector3.up * (high - 0.06f), Uv(rng.Next(3) == 0 ? Cell.Menu : Cell.Plain));
                    });
                }
        }

        int Lamps() { return Mathf.Max(1, Mathf.RoundToInt(s / 1.9f)); }

        void Pendants(float z, float y, Color hue, float power, float reach)
        {
            var n = Lamps();
            for (var i = 0; i < n; i++) Pendant(s * (i + 0.5f) / n, z, y, hue, power, reach);
        }

        void Tubes(Color hue, float power)
        {
            var n = Mathf.Max(1, Mathf.RoundToInt(s / 2.4f));
            for (var i = 0; i < n; i++) Tube(s * (i + 0.5f) / n, d * 0.42f, Mathf.Min(1.2f, s / n * 0.7f), hue, power, 1.9f);
        }

        /// <summary>窓辺の低い台と品。奥の人と棚を隠さない高さに抑え、所どころ空ける</summary>
        void Window(Cell[] wares, Color[] tints, Color bench)
        {
            var y = sill - 0.02f;
            Block(new Vector3(s * 0.5f, (f + y) * 0.5f, 0.32f), new Vector3(s - 0.1f, y - f, 0.40f), Cell.Plank, bench);
            for (var x = 0.12f; x < s - 0.3f;)
            {
                var w = F(0.22f, 0.40f);
                var h = F(0.14f, 0.30f);
                if (rng.NextDouble() < 0.62) Within(new Vector3(x + w * 0.5f, y + h * 0.5f, 0.32f), F(-14f, 14f), () => Ware(Vector3.zero, new Vector3(w, h, 0.2f), wares[rng.Next(wares.Length)], Pick(tints)));
                x += w + F(0.05f, 0.30f);
            }
        }

        void Noodles()
        {
            var bar = d * 0.46f;
            Pendants(bar - 0.05f, c - 0.55f, Warm, 1.55f, 1.35f);
            Counter(0.05f, s - 0.55f, bar, 1.00f, 0.42f, Cell.Plank, Wood, new Color(0.74f, 0.52f, 0.34f));
            // 奥の流し台と鍋、その上の丼の棚
            Counter(0.05f, s - 0.05f, d - 0.26f, 0.88f, 0.44f, Cell.Plain, Steel * 0.8f, Steel);
            for (var x = 0.45f; x < s - 0.3f; x += F(0.7f, 1.0f))
            {
                Colour(Steel);
                Turned(new Vector3(x, f + 0.93f, d - 0.30f), new[] { new Vector2(0.17f, 0f), new Vector2(0.18f, 0.24f), new Vector2(0.02f, 0.29f) }, 8, Uv(Cell.Plain));
            }
            Rack(new Vector3(0.10f, f + 1.42f, d - 0.30f), s - 0.2f, 0.72f, 0.26f, 2, DeepWood, new[] { Cell.Bowls, Cell.Bowls, Cell.Jars }, Plain1);
            // 品書きの札。台の上へ吊るす
            for (var x = 0.35f; x < s - 0.4f; x += 0.34f)
            {
                var uv = Uv(Cell.Menu);
                Colour(Color.white);
                Face4(new Vector3(x, c - 0.62f, bar + 0.30f), Vector3.right * 0.22f, Vector3.up * 0.46f, new Rect(uv.x + uv.width * 0.25f * rng.Next(4), uv.y, uv.width * 0.25f, uv.height));
            }
            for (var x = 0.4f; x < s - 0.8f; x += F(0.45f, 0.8f))
            {
                Colour(Pick(Plain1));
                Turned(new Vector3(x, f + 1.05f, bar + F(-0.08f, 0.10f)), new[] { new Vector2(0.05f, 0f), new Vector2(0.10f, 0.08f) }, 7, Uv(Cell.Plain));
            }
            Person(Who(0), 0, s * 0.42f, bar + 0.50f, 180f + F(-14f, 14f));
            Stools(0.5f, s - 0.6f, 0.75f, bar - 0.48f, s > 2.4f ? s * 0.76f : -9f, s > 4.2f ? s * 0.16f : -9f);
            if (s > 2.4f) Person(Who(1), 1, s * 0.76f, bar - 0.50f, F(-24f, 6f));
            if (s > 4.2f) Person(Who(2), 0, s * 0.16f, bar - 0.50f, F(20f, 50f));
        }

        void Repairs()
        {
            Tubes(Cool, 1.15f);
            Rack(new Vector3(0.05f, f, d - 0.42f), s - 0.1f, c - f - 0.35f, 0.38f, far > 0 ? 3 : 5, Steel * 0.7f, new[] { Cell.Boards, Cell.Phones, Cell.Plain, Cell.Plain }, Boxes);
            var bench = d * 0.45f;
            Counter(0.35f, s - 0.6f, bench, 0.86f, 0.55f, Cell.Plank, new Color(0.46f, 0.40f, 0.34f), new Color(0.60f, 0.54f, 0.44f));
            var i = 0;
            for (var x = 0.75f; x < s - 0.8f; x += F(0.85f, 1.25f))
            {
                var at = new Vector3(x, f + 0.92f, bench + 0.04f);
                Within(at, F(-26f, 26f), () =>
                {
                    Block(new Vector3(0f, 0.19f, 0.06f), new Vector3(0.44f, 0.38f, 0.36f), Cell.Plain, new Color(0.30f, 0.31f, 0.34f));
                    Glow(() =>
                    {
                        b.Paint = i++ % 2 == 0 ? new Color(0.9f, 1.0f, 1.0f, 1f) : new Color(0.5f, 1.0f, 0.55f, 1f);
                        var uv = Uv(Cell.Crt);
                        Face4(new Vector3(-0.18f, 0.06f, -0.13f), Vector3.right * 0.36f, Vector3.up * 0.28f, new Rect(uv.x + uv.width * 0.1f, uv.y + uv.height * 0.26f, uv.width * 0.8f, uv.height * 0.64f));
                    });
                });
                lamps.Add(new Lamp { at = at + new Vector3(0f, 0.2f, -0.35f), hue = new Color(0.10f, 0.34f, 0.36f), reach = 0.5f });
            }
            // 天井から下がった線
            for (var x = 0.3f; x < s; x += F(0.5f, 0.9f))
                Block(new Vector3(x, c - 0.28f, d * F(0.55f, 0.75f)), new Vector3(0.05f, 0.56f, 0.05f), Cell.Plain, Pick(Boxes));
            Person(Who(0), 0, s * 0.60f, bench + 0.58f, 180f + F(-20f, 20f));
            if (s > 3.2f) Person(Who(1), 1, s * 0.22f, bench - 0.52f, F(10f, 50f));
            Window(new[] { Cell.Phones, Cell.Boards }, Plain1, new Color(0.34f, 0.35f, 0.38f));
        }

        void Pharmacy()
        {
            Tubes(new Color(0.84f, 1.0f, 0.92f), 1.20f);
            var bar = d * 0.50f;
            var low = Mathf.Min(1.0f, c - f - 1.3f);
            for (var x = 0.05f; x < s - 0.2f; x += 0.80f)
            {
                var w = Mathf.Min(0.80f, s - 0.05f - x);
                Block(new Vector3(x + w * 0.5f, f + low * 0.5f, d - 0.24f), new Vector3(w, low, 0.40f), Cell.Drawers, Color.white);
            }
            Rack(new Vector3(0.05f, f + low, d - 0.32f), s - 0.1f, c - f - low - 0.35f, 0.28f, far > 0 ? 2 : 3, White, new[] { Cell.Jars, Cell.Tins, Cell.Jars }, Plain1);
            Counter(0.05f, s - 0.65f, bar, 0.95f, 0.46f, Cell.Plain, new Color(0.62f, 0.70f, 0.66f), White);
            for (var x = 0.4f; x < s - 0.9f; x += F(0.35f, 0.8f)) Bottle(new Vector3(x, f + 0.99f, bar + F(-0.1f, 0.12f)), F(0.16f, 0.26f), Pick(Glass));
            // 緑の十字。奥の壁から浮かせる
            Glow(() =>
            {
                b.Paint = new Color(0.10f, 1.05f, 0.36f, 1f);
                Face4(new Vector3(0.38f, c - 0.42f, d - 0.40f), Vector3.right * 0.42f, Vector3.up * 0.14f, Uv(Cell.Plain));
                Face4(new Vector3(0.52f, c - 0.56f, d - 0.41f), Vector3.right * 0.14f, Vector3.up * 0.42f, Uv(Cell.Plain));
            });
            Person(Who(0) % 2 == 0 ? 0 : 7, 0, s * 0.55f, bar + 0.50f, 180f + F(-16f, 16f));
            if (s > 2.8f) Person(Who(2) == 0 || Who(2) == 7 ? 5 : Who(2), 1, s * 0.26f, bar - 0.50f, F(-6f, 34f));
            Window(new[] { Cell.Jars, Cell.Tins }, Plain1, White * 0.8f);
        }

        void Clothing()
        {
            Pendants(d * 0.42f, c - 0.40f, Warm, 1.45f, 1.6f);
            Rail(0.15f, s - 0.15f, d - 0.36f, f + 1.62f);
            // 上の棚の帽子と畳んだ服
            Block(new Vector3(s * 0.5f, f + 1.90f, d - 0.20f), new Vector3(s - 0.1f, 0.04f, 0.36f), Cell.Plank, Wood);
            for (var x = 0.3f; x < s - 0.2f; x += F(0.36f, 0.55f))
            {
                if (rng.Next(2) == 0) Folded(new Vector3(x, f + 1.92f, d - 0.20f), 2 + rng.Next(2));
                else
                {
                    Colour(Pick(Clothes));
                    Turned(new Vector3(x, f + 1.92f, d - 0.20f), new[] { new Vector2(0.17f, 0f), new Vector2(0.16f, 0.02f), new Vector2(0.10f, 0.03f), new Vector2(0.08f, 0.14f), new Vector2(0.01f, 0.15f) }, 8, Uv(Cell.Plain));
                }
            }
            // 横の竿。左の壁に沿わせる
            if (d > 1.9f) Within(new Vector3(0.36f, 0f, d - 0.75f), 90f, () => Rail(0f, d - 1.45f, 0f, f + 1.45f));
            // 真ん中の卓
            // 奥行きの浅い店では卓を手前へ寄せ、店の人が奥の服に重ならない隙間を残す
            var tz = Mathf.Min(d * 0.40f, d - 1.22f);
            Counter(s * 0.42f, s - 0.35f, tz, 0.72f, 0.60f, Cell.Plank, DeepWood, Wood);
            for (var x = s * 0.42f + 0.22f; x < s - 0.45f; x += 0.37f) Folded(new Vector3(x, f + 0.77f, tz + F(-0.1f, 0.1f)), 1 + rng.Next(4));
            Person(Who(0), 1, s * 0.34f, d * 0.52f, F(-30f, 30f));
            if (s > 3f) Person(Who(1), 0, s * 0.74f, Mathf.Min(tz + 0.62f, d - 0.76f), 180f + F(-20f, 20f));
        }

        void Bar()
        {
            var amber = new Color(1.0f, 0.75f, 0.48f);
            var bar = d * 0.52f;
            Pendants(bar - 0.10f, c - 0.62f, amber, 1.25f, 1.1f);
            // 裏から照らした瓶の棚
            var foot = f + 1.02f;
            Counter(0.05f, s - 0.05f, d - 0.22f, 0.98f, 0.38f, Cell.Plank, DeepWood, Wood * 0.8f);
            Glow(() =>
            {
                b.Paint = new Color(0.62f, 0.26f, 0.08f, 1f);
                Panel(new Vector3(0.12f, foot, d - 0.03f), Vector3.right * (s - 0.24f), Vector3.up * Mathf.Min(1.05f, c - foot - 0.15f), Cell.Plain);
            });
            for (var r = 0; r < 3; r++)
            {
                var y = foot + 0.02f + r * 0.36f;
                if (y > c - 0.35f) break;
                Block(new Vector3(s * 0.5f, y, d - 0.16f), new Vector3(s - 0.2f, 0.03f, 0.22f), Cell.Plank, Wood);
                if (far > 0)
                {
                    for (var x = 0.15f; x < s - 0.6f; x += 0.62f) Ware(new Vector3(x + 0.28f, y + 0.15f, d - 0.15f), new Vector3(0.56f, 0.28f, 0.1f), Cell.Bottles, Color.white);
                    continue;
                }
                for (var x = 0.18f; x < s - 0.15f; x += F(0.10f, 0.19f)) Bottle(new Vector3(x, y + 0.015f, d - 0.16f + F(-0.05f, 0.05f)), F(0.22f, 0.31f), Pick(Glass));
            }
            for (var x = 0.6f; x < s; x += 1.1f) lamps.Add(new Lamp { at = new Vector3(x, foot + 0.5f, d - 0.45f), hue = amber * 0.7f, reach = 0.6f });
            Counter(0.05f, s - 0.05f, bar, 1.05f, 0.40f, Cell.Plank, new Color(0.44f, 0.29f, 0.20f), new Color(0.60f, 0.42f, 0.28f));
            for (var x = 0.35f; x < s - 0.3f; x += F(0.4f, 0.9f))
            {
                Colour(new Color(0.86f, 0.62f, 0.26f));
                Turned(new Vector3(x, f + 1.10f, bar + F(-0.10f, 0.04f)), new[] { new Vector2(0.035f, 0f), new Vector2(0.045f, 0.14f), new Vector2(0.01f, 0.142f) }, 6, Uv(Cell.Plain));
            }
            // 店の人は背広の二人のどちらか。客は店ごとに替える
            var host = seedWho % 2 == 0 ? 1 : 4;
            var guest = (host + 1 + seedWho % 3) % People.Length;
            Person(host, 0, s * 0.50f, bar + 0.46f, 180f + F(-12f, 12f));
            Stools(0.45f, s - 0.2f, 0.85f, bar - 0.50f, s > 2.2f ? s * 0.18f : -9f, s > 3.4f ? s * 0.84f : -9f);
            if (s > 2.2f) Person(guest, 1, s * 0.18f, bar - 0.46f, F(4f, 30f));
            if (s > 3.4f) Person((guest + 3) % People.Length, 0, s * 0.84f, bar - 0.50f, F(-60f, -28f));
        }

        void Grocery()
        {
            Tubes(new Color(0.94f, 1.0f, 0.96f), 1.20f);
            var cold = Mathf.Min(1.3f, s * 0.36f);
            var many = new[] { Cell.Tins, Cell.Tins, Cell.Jars, Cell.Tins };
            Rack(new Vector3(0.05f, f, d - 0.40f), s - cold - 0.15f, c - f - 0.35f, 0.36f, far > 0 ? 3 : 5, White, many, Plain1, 0.05f);
            // 冷蔵の棚。中が光る
            var x0 = s - cold - 0.02f;
            Block(new Vector3(x0 + cold * 0.5f, f + 1.02f, d - 0.22f), new Vector3(cold, 2.04f, 0.42f), Cell.Plain, White);
            Glow(() =>
            {
                b.Paint = new Color(0.80f, 0.98f, 1.05f, 1f);
                for (var i = 0; i < 2; i++)
                    for (var r = 0; r < 2; r++)
                        Face4(new Vector3(x0 + 0.05f + i * cold * 0.5f, f + 0.18f + r * 0.88f, d - 0.44f), Vector3.right * (cold * 0.5f - 0.09f), Vector3.up * 0.86f, Uv(Cell.Fridge));
            });
            lamps.Add(new Lamp { at = new Vector3(x0 + cold * 0.5f, f + 1.1f, d - 0.9f), hue = new Color(0.36f, 0.50f, 0.56f), reach = 0.8f });
            // 真ん中の低い棚と、籠の野菜
            var gz = d * 0.44f;
            Rack(new Vector3(0.30f, f, gz), s * 0.42f, 1.02f, 0.40f, 3, White * 0.9f, many, Plain1, 0.05f);
            Counter(s * 0.68f, s - 0.12f, gz + 0.10f, 0.90f, 0.46f, Cell.Plain, new Color(0.40f, 0.52f, 0.44f), White);
            Block(new Vector3(s * 0.80f, f + 1.06f, gz + 0.10f), new Vector3(0.32f, 0.24f, 0.26f), Cell.Plain, new Color(0.22f, 0.23f, 0.26f));
            Person(Who(0), 0, s * 0.84f, gz + 0.58f, 180f + F(-10f, 26f));
            if (s > 2.6f) Person(Who(1), 1, s * 0.56f, gz + 0.35f, F(-50f, 10f));
            Window(new[] { Cell.Tins, Cell.Jars }, Plain1, White * 0.7f);
        }

        void Laundry()
        {
            Tubes(Cool, 1.25f);
            var n = Mathf.Max(2, Mathf.FloorToInt((s - 0.1f) / 0.66f));
            var w = (s - 0.1f) / n;
            for (var r = 0; r < 2; r++)
                for (var i = 0; i < n; i++)
                {
                    var at = new Vector3(0.05f + (i + 0.5f) * w, f + 0.40f + r * 0.80f, d - 0.32f);
                    Block(at, new Vector3(w - 0.03f, 0.78f, 0.60f), Uv(Cell.Washer), Uv(Cell.Plain), r == 0 ? Color.white : new Color(0.94f, 0.96f, 0.98f));
                }
            Glow(() =>
            {
                b.Paint = new Color(0.10f, 0.34f, 0.80f, 1f);
                Face4(new Vector3(0.2f, f + 1.72f, d - 0.50f), Vector3.right * (s - 0.4f), Vector3.up * 0.30f, Uv(Cell.Plain));
                b.Paint = new Color(1.0f, 1.1f, 1.2f, 1f);
                for (var x = 0.34f; x < s - 0.5f; x += 0.24f)
                    Face4(new Vector3(x, f + 1.80f, d - 0.51f), Vector3.right * F(0.08f, 0.18f), Vector3.up * 0.13f, Uv(Cell.Plain));
            });
            // 腰掛けと籠
            var bz = d * 0.42f;
            Block(new Vector3(s * 0.40f, f + 0.42f, bz), new Vector3(s * 0.55f, 0.06f, 0.36f), Cell.Plank, Wood);
            foreach (var x in new[] { s * 0.18f, s * 0.62f }) Block(new Vector3(x, f + 0.20f, bz), new Vector3(0.06f, 0.40f, 0.30f), Cell.Plain, Steel);
            for (var i = 0; i < 2; i++)
            {
                var x = s * (0.24f + i * 0.30f);
                Block(new Vector3(x, f + 0.58f, bz), new Vector3(0.44f, 0.26f, 0.32f), Cell.Plain, i == 0 ? new Color(0.28f, 0.46f, 0.66f) : new Color(0.78f, 0.74f, 0.62f));
                Folded(new Vector3(x + F(-0.05f, 0.05f), f + 0.70f, bz), 1 + rng.Next(2));
            }
            Person(Who(0), 1, s * 0.74f, d - 1.05f, F(-20f, 24f));
            if (s > 3.4f) Person(Who(1), 0, s * 0.20f, d - 1.15f, F(120f, 210f));
        }

        void Dining()
        {
            // 奥の壁に沿った低い棚と葡萄酒、黒板の品書き
            Counter(s * 0.30f, s - 0.05f, d - 0.22f, 0.92f, 0.36f, Cell.Plank, DeepWood, Wood);
            for (var x = s * 0.30f + 0.15f; x < s * 0.62f; x += F(0.11f, 0.18f)) Bottle(new Vector3(x, f + 0.96f, d - 0.22f + F(-0.05f, 0.05f)), F(0.26f, 0.32f), Pick(Glass));
            Rack(new Vector3(s * 0.64f, f + 0.96f, d - 0.32f), s * 0.34f, 1.05f, 0.24f, 3, DeepWood, new[] { Cell.Bowls, Cell.Bottles, Cell.Bowls }, Plain1);
            Block(new Vector3(s * 0.46f, f + 1.86f, d - 0.03f), new Vector3(s * 0.24f, 0.66f, 0.04f), Cell.Plain, new Color(0.10f, 0.13f, 0.12f));
            for (var i = 0; i < 4; i++)
                Block(new Vector3(s * 0.46f + F(-0.03f, 0.03f), f + 2.08f - i * 0.13f, d - 0.055f), new Vector3(s * F(0.12f, 0.19f), 0.03f, 0.01f), Cell.Plain, White);
            // 卓。白い布を掛け、向かい合わせに椅子を置く。卓ごとに灯りを吊るす
            var n = Mathf.Max(1, Mathf.RoundToInt(s / 2.1f));
            var tz = d * 0.36f;
            for (var i = 0; i < n; i++)
            {
                var x = s * (i + 0.5f) / n;
                Pendant(x, tz, c - 0.75f, Warm, 1.35f, 1.3f);
                Block(new Vector3(x, f + 0.60f, tz), new Vector3(0.78f, 0.32f, 0.70f), Cell.Plain, White);
                Block(new Vector3(x, f + 0.24f, tz), new Vector3(0.07f, 0.48f, 0.07f), Cell.Plain, Dark * 2f);
                foreach (var side in new[] { -1f, 1f })
                {
                    var cx = x + side * 0.66f;
                    Block(new Vector3(cx, f + 0.45f, tz), new Vector3(0.40f, 0.05f, 0.40f), Cell.Plank, Wood);
                    foreach (var leg in new[] { -0.17f, 0.17f })
                    {
                        Block(new Vector3(cx - 0.17f, f + 0.22f, tz + leg), new Vector3(0.04f, 0.44f, 0.04f), Cell.Plain, DeepWood);
                        Block(new Vector3(cx + 0.17f, f + 0.22f, tz + leg), new Vector3(0.04f, 0.44f, 0.04f), Cell.Plain, DeepWood);
                        Block(new Vector3(cx + side * 0.18f, f + 0.68f, tz + leg), new Vector3(0.04f, 0.46f, 0.04f), Cell.Plank, DeepWood);
                    }
                    foreach (var y in new[] { 0.66f, 0.84f }) Block(new Vector3(cx + side * 0.18f, f + y, tz), new Vector3(0.03f, 0.10f, 0.36f), Cell.Plank, Wood);
                    Colour(White);
                    Turned(new Vector3(x + side * 0.22f, f + 0.765f, tz), new[] { new Vector2(0.12f, 0f), new Vector2(0.13f, 0.012f), new Vector2(0.01f, 0.014f) }, 8, Uv(Cell.Plain));
                }
                Bottle(new Vector3(x + F(-0.06f, 0.06f), f + 0.76f, tz + 0.16f), 0.29f, Pick(Glass));
            }
            // 給仕は白いシャツの人。客は席を待って卓の間に立つ
            Person(0, 0, s * 0.36f, d - 0.66f, 180f + F(-16f, 16f));
            if (n > 1) Person(5, 1, s / n, tz + 0.10f, F(20f, 60f));
        }

        /// <summary>切り石を積んだ壁。目地は後ろの暗い面が見える。along は見る人の左から右への向き</summary>
        void Stones(Vector3 at, Vector3 along, float wide, float high, Color hue)
        {
            var off = Vector3.Cross(Vector3.up, along) * -0.012f;
            const float gap = 0.022f;
            for (var y = 0f; y < high - 0.05f;)
            {
                var tall = Mathf.Min(F(0.16f, 0.24f), high - y);
                for (var x = -F(0f, 0.3f); x < wide;)
                {
                    var next = x + F(0.22f, 0.46f);
                    var x0 = Mathf.Max(x, 0f);
                    var x1 = Mathf.Min(next, wide);
                    if (x1 - x0 > 0.06f)
                    {
                        Colour(Color.Lerp(hue, new Color(0.56f, 0.44f, 0.32f), F(0f, 0.45f)) * F(0.62f, 1.22f));
                        Face4(at - off + along * x0 + Vector3.up * y, along * (x1 - x0 - gap), Vector3.up * (tall - gap), Uv(Cell.Plain));
                    }
                    x = next;
                }
                y += tall;
            }
        }

        /// <summary>寝かせた樽。蓋をこちらへ向け、呑み口を付ける。at は蓋の真ん中</summary>
        void Cask(Vector3 at, float radius, float length)
        {
            const int seg = 10;
            System.Func<int, float, Vector3> rim = (i, r) => new Vector3(Mathf.Cos(i * Mathf.PI * 2f / seg) * r, Mathf.Sin(i * Mathf.PI * 2f / seg) * r, 0f);
            var uv = Uv(Cell.Plank);
            // 胴。手前の縁は鉄の箍
            for (var i = 0; i < seg; i++)
            {
                Colour(DeepWood * 1.25f);
                var a = at + rim(i, radius);
                var e = at + rim(i + 1, radius);
                BuildAlley.Pane(b, At(a), At(a + Vector3.forward * length), At(e + Vector3.forward * length), At(e), uv);
                Colour(Steel * 0.55f);
                BuildAlley.Pane(b, At(at + rim(i, radius * 0.86f) + Vector3.back * 0.01f), At(a + Vector3.back * 0.01f), At(e + Vector3.back * 0.01f), At(at + rim(i + 1, radius * 0.86f) + Vector3.back * 0.01f), Uv(Cell.Plain));
            }
            // 蓋。横の帯に分けて丸く張る
            Colour(Wood * F(0.85f, 1.1f));
            var r0 = radius * 0.87f;
            for (var k = 0; k < 5; k++)
            {
                float y0 = Mathf.Lerp(-r0, r0, k / 5f), y1 = Mathf.Lerp(-r0, r0, (k + 1) / 5f);
                float w0 = Mathf.Sqrt(Mathf.Max(0f, r0 * r0 - y0 * y0)), w1 = Mathf.Sqrt(Mathf.Max(0f, r0 * r0 - y1 * y1));
                BuildAlley.Pane(b, At(at + new Vector3(-w0, y0, 0f)), At(at + new Vector3(w0, y0, 0f)), At(at + new Vector3(w1, y1, 0f)), At(at + new Vector3(-w1, y1, 0f)),
                    new Rect(uv.x, uv.y + uv.height * k / 5f, uv.width, uv.height / 5f));
            }
            Block(at + new Vector3(0f, -radius * 0.55f, -0.07f), new Vector3(0.04f, 0.04f, 0.12f), Cell.Plain, Brass);
            Block(at + new Vector3(0f, -radius * 0.55f + 0.05f, -0.10f), new Vector3(0.10f, 0.025f, 0.025f), Cell.Plain, Brass);
        }

        void Tankard(float x, float y, float z)
        {
            Colour(new Color(0.62f, 0.62f, 0.60f));
            Turned(new Vector3(x, y, z), new[] { new Vector2(0.055f, 0f), new Vector2(0.045f, 0.13f), new Vector2(0.005f, 0.125f) }, 7, Uv(Cell.Plain));
        }

        /// <summary>
        /// タヴァーン。窓ごとに部屋を分けて描くので、奥の壁の物を窓で替える（樽の棚、火の入った暖炉、ジョッキの棚）。
        /// 手前はどの窓も長い卓と背の無い長椅子で、一続きの広間に見せる
        /// </summary>
        void Tavern()
        {
            var fire = new Color(1.0f, 0.58f, 0.26f);
            // 太い梁
            foreach (var z in new[] { 0.35f, d * 0.52f, d - 0.25f }) Block(new Vector3(s * 0.5f, c - 0.10f, z), new Vector3(s, 0.20f, 0.20f), Cell.Plank, DeepWood * 0.8f);
            Pendant(s * 0.5f, 0.80f, c - 0.72f, new Color(1.0f, 0.68f, 0.38f), 1.35f, 1.2f);
            if (bay == 0)
            {
                // 樽を三段。いちばん下は卓の陰になる。枕木の上に寝かせる
                var n = Mathf.Max(2, Mathf.FloorToInt(s / 0.74f));
                var pitch = s / n;
                for (var r = 0; r < 3; r++)
                {
                    var y = f + 0.46f + r * 0.78f;
                    Block(new Vector3(s * 0.5f, y - 0.40f, d - 0.34f), new Vector3(s, 0.10f, 0.52f), Cell.Plank, DeepWood);
                    for (var i = 0; i < n; i++) Cask(new Vector3(pitch * (i + 0.5f), y, d - 0.62f), 0.33f, 0.60f);
                }
                lamps.Add(new Lamp { at = new Vector3(s * 0.5f, f + 1.9f, d - 1.1f), hue = fire * 0.9f, reach = 0.9f });
            }
            else if (bay == 1)
            {
                // 暖炉。石の炉胸に暗い口を開け、薪の火を置く
                var stone = new Color(0.52f, 0.47f, 0.40f);
                foreach (var x in new[] { s * 0.5f - 0.56f, s * 0.5f + 0.56f }) Block(new Vector3(x, f + 0.70f, d - 0.24f), new Vector3(0.26f, 1.40f, 0.48f), Cell.Plain, stone);
                Block(new Vector3(s * 0.5f, f + 1.50f, d - 0.24f), new Vector3(1.38f, 0.22f, 0.48f), Cell.Plain, stone * 0.9f);
                Block(new Vector3(s * 0.5f, f + 1.66f, d - 0.30f), new Vector3(1.56f, 0.09f, 0.60f), Cell.Plank, DeepWood);
                Block(new Vector3(s * 0.5f, (f + 1.70f + c) * 0.5f, d - 0.16f), new Vector3(1.06f, c - f - 1.70f, 0.32f), Cell.Plain, stone * 0.8f);
                Block(new Vector3(s * 0.5f, f + 0.70f, d - 0.03f), new Vector3(0.90f, 1.40f, 0.04f), Cell.Plain, Dark * 0.6f);
                // 炉床は腰の高さの石の台。低いと手前の卓に火が隠れる
                Block(new Vector3(s * 0.5f, f + 0.28f, d - 0.26f), new Vector3(0.88f, 0.56f, 0.44f), Cell.Plain, stone * 0.85f);
                foreach (var y in new[] { 0.62f, 0.72f }) Block(new Vector3(s * 0.5f + (y - 0.67f) * 0.6f, f + y, d - 0.26f), new Vector3(0.60f, 0.10f, 0.12f), Cell.Plank, DeepWood * 0.6f);
                Glow(() =>
                {
                    // 奥に橙の大きな炎を三つ、手前に黄色い小さな芯を二つ。細かく分けると粗い画面で縦縞に見える
                    foreach (var q in new[] { new Vector4(-0.20f, 0.13f, 0.30f, 0f), new Vector4(0.01f, 0.17f, 0.52f, 0f), new Vector4(0.22f, 0.12f, 0.24f, 0f), new Vector4(-0.08f, 0.09f, 0.22f, 1f), new Vector4(0.10f, 0.08f, 0.16f, 1f) })
                    {
                        var z = d - 0.22f - q.w * 0.04f;
                        var foot = new Vector3(s * 0.5f + q.x, f + 0.74f, z);
                        b.Paint = q.w < 0.5f ? new Color(1.3f, 0.20f, 0.02f, 1f) : new Color(1.6f, 0.62f, 0.08f, 1f);
                        var waist = Vector3.up * q.z * 0.35f;
                        BuildAlley.Pane(b, At(foot + Vector3.left * q.y * 0.75f), At(foot + Vector3.right * q.y * 0.75f), At(foot + waist + Vector3.right * q.y), At(foot + waist + Vector3.left * q.y), Uv(Cell.Plain));
                        BuildAlley.Pane(b, At(foot + waist + Vector3.left * q.y), At(foot + waist + Vector3.right * q.y), At(foot + new Vector3(0.035f, q.z, 0f)), At(foot + new Vector3(0.005f, q.z, 0f)), Uv(Cell.Plain));
                    }
                });
                lamps.Add(new Lamp { at = new Vector3(s * 0.5f, f + 0.95f, d - 0.66f), hue = fire * 2.0f, reach = 0.9f });
                for (var x = s * 0.5f - 0.60f; x < s * 0.5f + 0.62f; x += 0.24f) if (rng.Next(3) > 0) Tankard(x, f + 1.705f, d - 0.40f);
                // 炉胸に掛けた赤い盾。看板の心臓と同じ色
                Block(new Vector3(s * 0.5f, f + 2.24f, d - 0.335f), new Vector3(0.40f, 0.46f, 0.03f), Cell.Plank, new Color(0.50f, 0.13f, 0.12f));
            }
            else
            {
                // 給仕台とジョッキの棚
                Counter(0.05f, s - 0.05f, d - 0.30f, 1.02f, 0.44f, Cell.Plank, DeepWood, Wood * 0.8f);
                for (var r = 0; r < 3; r++)
                {
                    var y = f + 1.36f + r * 0.36f;
                    Block(new Vector3(s * 0.5f, y, d - 0.14f), new Vector3(s - 0.2f, 0.04f, 0.24f), Cell.Plank, DeepWood * 1.2f);
                    for (var x = 0.22f; x < s - 0.18f; x += F(0.15f, 0.20f)) Tankard(x, y + 0.02f, d - 0.15f);
                }
                foreach (var x in new[] { s * 0.30f, s * 0.42f, s * 0.54f })
                {
                    Block(new Vector3(x, f + 1.20f, d - 0.36f), new Vector3(0.04f, 0.30f, 0.05f), Cell.Plain, Brass);
                    Block(new Vector3(x, f + 1.40f, d - 0.38f), new Vector3(0.045f, 0.16f, 0.045f), Cell.Plank, new Color(0.50f, 0.13f, 0.12f));
                }
                lamps.Add(new Lamp { at = new Vector3(s * 0.5f, f + 1.8f, d - 0.80f), hue = fire * 0.9f, reach = 0.8f });
            }
            // 長い卓と、背の無い長椅子
            const float tz = 0.86f;
            Block(new Vector3(s * 0.5f, f + 0.74f, tz), new Vector3(s - 0.24f, 0.07f, 0.52f), Cell.Plank, Wood);
            Block(new Vector3(s * 0.5f, f + 0.42f, tz - 0.42f), new Vector3(s - 0.34f, 0.06f, 0.24f), Cell.Plank, Wood * 0.85f);
            foreach (var x in new[] { 0.34f, s - 0.34f })
            {
                Block(new Vector3(x, f + 0.36f, tz), new Vector3(0.08f, 0.72f, 0.40f), Cell.Plank, DeepWood);
                Block(new Vector3(x, f + 0.20f, tz - 0.42f), new Vector3(0.07f, 0.40f, 0.20f), Cell.Plank, DeepWood);
            }
            for (var x = 0.36f; x < s - 0.3f; x += F(0.28f, 0.46f)) Tankard(x, f + 0.775f, tz + F(-0.14f, 0.12f));
            // 燭台
            Block(new Vector3(s * 0.52f, f + 0.85f, tz + 0.02f), new Vector3(0.045f, 0.15f, 0.045f), Cell.Plain, new Color(0.90f, 0.86f, 0.72f));
            Glow(() =>
            {
                b.Paint = new Color(1.8f, 1.1f, 0.4f, 1f);
                Turned(new Vector3(s * 0.52f, f + 0.925f, tz + 0.02f), new[] { new Vector2(0.018f, 0f), new Vector2(0.003f, 0.06f) }, 5, Uv(Cell.Plain));
            });
            if (bay == 0) Person(3, 1, s * 0.5f, d - 0.98f, 180f + F(16f, 30f)); // 樽の前では髪が樽の色に紛れるので、二列の間の石壁の前に立たせる
            else if (bay == 1) Person(6, 0, s * 0.20f, d - 0.92f, F(100f, 130f));
            else Person(7, 0, s * 0.62f, d - 0.72f, 180f + F(-14f, 14f));
        }

        /// <summary>背のある椅子。通りへ背を向けて台に付ける</summary>
        void HighChair(float x, float z, Color hue)
        {
            Block(new Vector3(x, f + 0.68f, z), new Vector3(0.40f, 0.08f, 0.38f), Cell.Plain, hue);
            Block(new Vector3(x, f + 1.00f, z - 0.19f), new Vector3(0.40f, 0.34f, 0.05f), Cell.Plain, hue);
            foreach (var e in new[] { -0.17f, 0.17f })
            {
                Block(new Vector3(x + e, f + 0.58f, z - 0.17f), new Vector3(0.035f, 1.16f, 0.035f), Cell.Plank, DeepWood);
                Block(new Vector3(x + e, f + 0.32f, z + 0.16f), new Vector3(0.035f, 0.64f, 0.035f), Cell.Plank, DeepWood);
            }
            Block(new Vector3(x, f + 0.26f, z - 0.17f), new Vector3(0.34f, 0.03f, 0.03f), Cell.Plain, Brass * 0.8f);
        }

        /// <summary>
        /// レストラン。深緑と生成りのタイルの壁に、奥の開いた厨房。鉄の焜炉と大きな換気の笠、吊るした銅の鍋。
        /// 手前は石の台に、背のある緑の椅子
        /// </summary>
        void Grill()
        {
            var light = new Color(1.0f, 0.90f, 0.74f);
            var bar = d * 0.46f;
            // 焜炉と流し。鍋の下に火
            Counter(0.05f, s - 0.05f, d - 0.28f, 0.90f, 0.46f, Cell.Plain, Steel * 0.75f, Steel);
            float h0 = s * 0.34f, h1 = s * 0.80f;
            for (var x = h0 + 0.25f; x < h1 - 0.1f; x += 0.46f)
            {
                Glow(() =>
                {
                    b.Paint = new Color(1.5f, 0.55f, 0.12f, 1f);
                    Face4(new Vector3(x - 0.14f, f + 0.955f, d - 0.46f), Vector3.right * 0.28f, Vector3.up * 0.05f, Uv(Cell.Plain));
                });
                Colour(rng.Next(2) == 0 ? Copper : Steel);
                var tall = F(0.10f, 0.24f);
                Turned(new Vector3(x, f + 1.00f, d - 0.30f), new[] { new Vector2(0.15f, 0f), new Vector2(0.16f, tall), new Vector2(0.02f, tall + 0.02f) }, 9, Uv(Cell.Plain));
                Block(new Vector3(x + 0.20f, f + 1.02f + tall * 0.7f, d - 0.36f), new Vector3(0.20f, 0.025f, 0.03f), Cell.Plain, Dark * 2f);
            }
            lamps.Add(new Lamp { at = new Vector3((h0 + h1) * 0.5f, f + 1.35f, d - 0.72f), hue = new Color(1.0f, 0.66f, 0.36f) * 0.9f, reach = 0.7f });
            // 換気の笠。下へ広がる台形
            var low = f + 1.86f;
            var top = Mathf.Min(low + 0.46f, c - 0.02f);
            Colour(Steel * 1.15f);
            BuildAlley.Pane(b, At(new Vector3(h0, low, d - 0.62f)), At(new Vector3(h1, low, d - 0.62f)), At(new Vector3(h1 - 0.45f, top, d - 0.24f)), At(new Vector3(h0 + 0.45f, top, d - 0.24f)), Uv(Cell.Plain));
            BuildAlley.Pane(b, At(new Vector3(h0, low, d)), At(new Vector3(h0, low, d - 0.62f)), At(new Vector3(h0 + 0.45f, top, d - 0.24f)), At(new Vector3(h0 + 0.45f, top, d)), Uv(Cell.Plain));
            BuildAlley.Pane(b, At(new Vector3(h1, low, d - 0.62f)), At(new Vector3(h1, low, d)), At(new Vector3(h1 - 0.45f, top, d)), At(new Vector3(h1 - 0.45f, top, d - 0.24f)), Uv(Cell.Plain));
            Block(new Vector3((h0 + h1) * 0.5f, low - 0.03f, d - 0.62f), new Vector3(h1 - h0, 0.08f, 0.04f), Cell.Plain, Brass);
            if (c - top > 0.05f) Block(new Vector3((h0 + h1) * 0.5f, (top + c) * 0.5f, d - 0.14f), new Vector3(0.40f, c - top, 0.24f), Cell.Plain, Steel);
            // 左の壁。真鍮の竿に吊るした銅の鍋
            Block(new Vector3(s * 0.17f, f + 1.98f, d - 0.10f), new Vector3(s * 0.28f, 0.03f, 0.03f), Cell.Plain, Brass);
            for (var x = s * 0.06f; x < s * 0.30f; x += 0.29f)
            {
                var size = F(0.10f, 0.14f);
                Block(new Vector3(x, f + 1.86f, d - 0.10f), new Vector3(0.03f, 0.24f, 0.02f), Cell.Plain, Dark * 2f);
                Within(new Vector3(x, f + 1.74f - size, d - 0.10f), 0f, () => Pan(size));
            }
            // 右の壁。白い皿の棚
            Rack(new Vector3(s * 0.83f, f + 1.02f, d - 0.30f), s * 0.16f, 1.10f, 0.24f, 3, Steel * 0.8f, new[] { Cell.Bowls }, Plain1, 0.04f);
            // 台。緑のタイルの腰に、明るい石の天板
            Counter(0.05f, s - 0.50f, bar, 1.02f, 0.46f, Cell.Tile, BottleGreen * 1.15f, new Color(0.86f, 0.84f, 0.78f));
            Block(new Vector3(s * 0.5f - 0.22f, f + 0.16f, bar - 0.34f), new Vector3(s - 0.6f, 0.04f, 0.04f), Cell.Plain, Brass);
            // 皿の料理を温める灯り。真鍮の釣鐘
            var n = Mathf.Max(2, Mathf.RoundToInt(s / 1.15f));
            for (var i = 0; i < n; i++)
            {
                var x = 0.05f + (s - 0.55f) * (i + 0.5f) / n;
                Block(new Vector3(x, (f + 2.02f + c) * 0.5f, bar), new Vector3(0.02f, c - f - 2.02f, 0.02f), Cell.Plain, Dark);
                Colour(Brass);
                Turned(new Vector3(x, f + 1.86f, bar), new[] { new Vector2(0.13f, 0f), new Vector2(0.11f, 0.08f), new Vector2(0.03f, 0.17f) }, 8, Uv(Cell.Plain));
                Glow(() =>
                {
                    b.Paint = light * 1.5f;
                    b.Paint.a = 1f;
                    Turned(new Vector3(x, f + 1.82f, bar), new[] { new Vector2(0.03f, 0f), new Vector2(0.08f, 0.05f) }, 6, Uv(Cell.Plain));
                });
                lamps.Add(new Lamp { at = new Vector3(x, f + 1.74f, bar - 0.05f), hue = light * 1.05f, reach = 1.15f });
                // 皿と、盛った料理
                Colour(White);
                Turned(new Vector3(x, f + 1.05f, bar - 0.04f), new[] { new Vector2(0.10f, 0f), new Vector2(0.15f, 0.02f), new Vector2(0.01f, 0.022f) }, 9, Uv(Cell.Plain));
                Colour(i % 2 == 0 ? new Color(0.56f, 0.28f, 0.14f) : new Color(0.44f, 0.52f, 0.22f));
                Turned(new Vector3(x, f + 1.07f, bar - 0.04f), new[] { new Vector2(0.08f, 0f), new Vector2(0.05f, 0.05f), new Vector2(0.005f, 0.06f) }, 6, Uv(Cell.Plain));
            }
            // 料理人は白いシャツの人。客は台の端に立つ
            Person(0, 0, s * 0.56f, bar + 0.52f, 180f + F(-14f, 14f));
            if (s > 2.4f) Person(5, 1, s * 0.20f, bar - 0.52f, F(-20f, 10f));
            for (var x = 0.45f; x < s - 0.6f; x += 0.68f)
                if (Mathf.Abs(x - s * 0.20f) > 0.48f) HighChair(x, bar - 0.50f, new Color(0.24f, 0.46f, 0.36f));
        }

        /// <summary>壁に掛けた鍋の底。丸を四枚の帯で張る</summary>
        void Pan(float radius)
        {
            Colour(Copper * F(0.85f, 1.15f));
            for (var k = 0; k < 4; k++)
            {
                float y0 = Mathf.Lerp(-radius, radius, k / 4f), y1 = Mathf.Lerp(-radius, radius, (k + 1) / 4f);
                float w0 = Mathf.Max(0.03f, Mathf.Sqrt(Mathf.Max(0f, radius * radius - y0 * y0))), w1 = Mathf.Max(0.03f, Mathf.Sqrt(Mathf.Max(0f, radius * radius - y1 * y1)));
                BuildAlley.Pane(b, At(new Vector3(-w0, y0, 0f)), At(new Vector3(w0, y0, 0f)), At(new Vector3(w1, y1, 0f)), At(new Vector3(-w1, y1, 0f)), Uv(Cell.Plain));
            }
        }

        void Bookshop()
        {
            var bar = d * 0.50f;
            Pendants(bar, c - 0.50f, Warm, 1.50f, 1.5f);
            var rows = far > 0 ? 4 : 6;
            Rack(new Vector3(0.05f, f, d - 0.32f), s - 0.1f, c - f - 0.08f, 0.28f, rows, DeepWood, new[] { Cell.Books }, Plain1, 0.03f);
            // 両脇の壁の棚
            if (d > 1.5f)
            {
                Within(new Vector3(0.30f, 0f, 0.55f), -90f, () => Rack(new Vector3(0f, f, 0f), d - 0.95f, c - f - 0.25f, 0.26f, rows, DeepWood, new[] { Cell.Books }, Plain1, 0.05f));
                Within(new Vector3(s - 0.30f, 0f, d - 0.40f), 90f, () => Rack(new Vector3(0f, f, 0f), d - 0.95f, c - f - 0.25f, 0.26f, rows, DeepWood, new[] { Cell.Books }, Plain1, 0.05f));
            }
            // 梯子
            if (s > 2.6f)
                for (var i = 0; i < 9; i++)
                {
                    var t = i / 8f;
                    var at = new Vector3(s * 0.72f, f + 0.15f + t * (c - f - 0.5f), Mathf.Lerp(d - 0.85f, d - 0.36f, t));
                    Block(at, new Vector3(0.38f, 0.035f, 0.05f), Cell.Plain, Wood);
                    foreach (var x in new[] { -0.19f, 0.19f }) Block(at + Vector3.right * x, new Vector3(0.04f, (c - f - 0.5f) / 8f + 0.02f, 0.05f), Cell.Plain, Wood);
                }
            Counter(0.40f, s * 0.60f, bar, 0.86f, 0.52f, Cell.Plank, new Color(0.46f, 0.30f, 0.20f), Wood);
            for (var x = 0.60f; x < s * 0.60f - 0.1f; x += 0.30f)
            {
                var high = 1 + rng.Next(6);
                for (var i = 0; i < high; i++)
                    Block(new Vector3(x + F(-0.03f, 0.03f), f + 0.93f + i * 0.045f, bar + F(-0.04f, 0.04f)), new Vector3(0.22f, 0.04f, 0.28f), Cell.Plain, Pick(Clothes));
            }
            Person(Who(0), 0, s * 0.40f, bar + 0.52f, 180f + F(-20f, 20f));
            if (s > 3f) Person(Who(1), 1, s * 0.80f, d * 0.50f, F(20f, 80f));
            Window(new[] { Cell.Books }, Plain1, DeepWood);
        }
    }
}
