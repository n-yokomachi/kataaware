using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 路地裏の密度を作る物。店の中（奥の壁・窓辺の品）、通りに出した荷とごみ、壁の貼り紙と計器、
    /// 自動販売機、露店の品と棚と前垂れ、ヤードに渡した洗濯物。
    ///
    /// 灯りを受ける物は AlleyClutter.png、自分で光る面は AlleyShops.png に絵をまとめ、
    /// それぞれ 1 枚のメッシュへ焼く（<see cref="junk"/>・<see cref="shops"/>）。絵は tools/make-alley-clutter.py で描く。
    /// どれも当たりを持たない。人の置き場は <see cref="Occupy"/> で避けさせる
    /// </summary>
    public static partial class BuildAlley
    {
        const string JunkSkin = "AlleyClutter";
        const string ShopSkin = "AlleyShops";

        static Bank junk = new Bank();
        static Bank shops = new Bank();
        /// <summary>捨てる面の溜め先。乱数の進みを変えずに、前の作りの形だけを出さないために使う</summary>
        static Bank spare = new Bank();
        /// <summary>壁際に置いた大きな物。x・z・半径。ごみはここを避ける</summary>
        static readonly List<Vector3> Claims = new List<Vector3>();
        /// <summary>店の窓と自動販売機から外へこぼれる光の置き場。灯りは <see cref="Shine"/> が付ける</summary>
        static List<Leak> leaks = new List<Leak>();
        /// <summary>壁の貼り紙とシャッターの字。看板の場所が決まった後の <see cref="Dress"/> で、看板に掛からない物だけを貼る。null の間はその場で貼る</summary>
        static List<Paper> papers;
        static int shopSeen;
        static int shutterSeen;

        static void BeginClutter()
        {
            junk = new Bank();
            shops = new Bank();
            spare = new Bank();
            Claims.Clear();
            leaks = new List<Leak>();
            papers = new List<Paper>();
            shopSeen = 0;
            shutterSeen = 0;
        }

        /// <summary>壁の物を焼く。人を置く前に呼ぶ</summary>
        static void Dress(Transform parent)
        {
            Clear(parent);
            LaneWalls();
            YardWalls();
            YardLines();
            Paste(parent.parent.Find("Boards"));
            // 荷は壁に寄せてあるので、人を遠ざける半径は荷の半分でよい。広く取ると通りの人が減る
            foreach (var c in Claims) Occupy(c.x, c.y, c.z * 0.5f);
            junk.Emit(parent, "Junk", JunkMat(), false, Generated);
            shops.Emit(parent, "Shops", ShopMat(), false, Generated);
            for (var i = 0; i < leaks.Count; i++) Shine(parent, LeakName + i, leaks[i], leaks[i].tall ? 5f : 50f);
        }

        /// <summary>灯りを受ける小物のマテリアル。場面 8 の市街とガレージも同じ物を使う</summary>
        internal static Material JunkMat() { return Tinted("AlleyJunk", new Color(0.80f, 0.80f, 0.82f), JunkSkin); }

        /// <summary>自分で光る面のマテリアル</summary>
        internal static Material ShopMat()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/" + ShopSkin + ".png");
            if (tex == null) Debug.LogWarning("絵が無い。python tools/make-alley-clutter.py を走らせる");
            return BoardMat(ShopSkin, tex);
        }

        /// <summary>ほかの場面の組み立てから小物を借りる。draw の間だけ、小物とこぼれる光の溜め先を差し替える</summary>
        internal static void Lend(Bank lit, Bank glowing, List<Leak> spilt, System.Action draw)
        {
            var keep = junk;
            var keepShops = shops;
            var keepLeaks = leaks;
            var keepPapers = papers;
            junk = lit;
            shops = glowing;
            leaks = spilt;
            papers = null;
            try { draw(); }
            finally
            {
                junk = keep;
                shops = keepShops;
                leaks = keepLeaks;
                papers = keepPapers;
                Claims.Clear();
            }
        }

        // ---- こぼれる光 ------------------------------------------------------------------

        /// <summary>
        /// 光る面から外へこぼれる光ひとつ。at は光の出る所、n は外の向き、tall は自動販売機。
        /// panes は店の窓の硝子（x・y は at から測った z の端、z・w は高さの端）
        /// </summary>
        internal struct Leak
        {
            public Vector3 at;
            public Vector3 n;
            public Color hue;
            public bool tall;
            public Vector4[] panes;
        }

        /// <summary>灯りの名の頭。<see cref="Lighting"/> と路面の映り込み（<see cref="BuildAlleyWet"/>）が名で拾う</summary>
        internal const string LeakName = "Leak";

        /// <summary>光る箱の面の大きさ</summary>
        internal const float VendWide = 0.88f;
        internal const float VendHigh = 1.78f;
        /// <summary>自動販売機の光の届く距離。店の光はこれより遠くへ届く</summary>
        internal const float VendReach = 3.6f;

        /// <summary>
        /// 店の窓からこぼれる光。灯りは窓より奥の、部屋の中の高い所に置く。壁の面は裏から照らされるので明るくならず、
        /// 窓の前の路面・荷・通る人だけに店の色が乗る。wall は壁の面の、間口の真ん中の足元。
        /// panes は硝子の抜け（x・y は z の端、z・w は高さの端）で、路面に落ちる光の形になる（<see cref="PaneCookie"/>）
        /// </summary>
        internal static Leak ShopLeak(Vector3 wall, int inward, int kind, List<Vector4> panes)
        {
            var open = new Vector4[panes.Count];
            for (var i = 0; i < open.Length; i++) open[i] = panes[i] - new Vector4(wall.z, wall.z, 0f, 0f);
            return new Leak
            {
                at = wall + new Vector3(-inward * PaneDeep, PaneLampY, 0f), n = new Vector3(inward, 0f, 0f), hue = Hue(ShopWall(kind)), panes = open,
            };
        }

        /// <summary>灯りの向き。外と、下</summary>
        static Quaternion Aim(Leak leak) { return Quaternion.LookRotation(leak.n + Vector3.down * (leak.tall ? 0.45f : 0.60f), Vector3.up); }

        /// <summary>
        /// こぼれる光の灯り。外と下へ向けた影の無いスポットライト。
        /// 面が自分で光るだけでは、すぐ前の路面と荷が暗いままで、光って見えるのに何も照らさない板になる
        /// </summary>
        internal static Light Shine(Transform parent, string name, Leak leak, float power)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = leak.at;
            t.localRotation = Aim(leak);
            var l = t.gameObject.AddComponent<Light>();
            l.GetUniversalAdditionalLightData();
            l.type = LightType.Spot;
            l.color = leak.hue;
            l.intensity = power;
            l.range = leak.tall ? VendReach : 9f;
            l.spotAngle = leak.tall ? 150f : PaneSpread;
            // 店の光の形は窓の絵が決めるので、開きの端までは弱めない
            l.innerSpotAngle = leak.tall ? 60f : PaneSpread - 6f;
            if (!leak.tall) l.cookie = PaneCookie(leak);
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>升の絵の平均の色。いちばん強い色を 1 に揃え、白を二割混ぜる。混ぜないと暖色の店の前が赤一色に染まる</summary>
        static Color Hue(Rect uv)
        {
            var path = "Assets/Textures/" + ShopSkin + ".png";
            if (!System.IO.File.Exists(path)) return Color.white;
            var read = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            read.LoadImage(System.IO.File.ReadAllBytes(path));
            var sum = Vector3.zero;
            foreach (var c in read.GetPixels((int)(uv.xMin * read.width), (int)(uv.yMin * read.height), (int)(uv.width * read.width), (int)(uv.height * read.height)))
            {
                var k = c.linear;
                sum += new Vector3(k.r, k.g, k.b);
            }
            Object.DestroyImmediate(read);
            sum /= Mathf.Max(0.001f, Mathf.Max(sum.x, Mathf.Max(sum.y, sum.z)));
            sum = Vector3.Lerp(sum, Vector3.one, 0.2f);
            return new Color(sum.x, sum.y, sum.z).gamma;
        }

        // ---- 絵の升 ----------------------------------------------------------------------

        /// <summary>AlleyClutter の升。左上から数える（tools/make-alley-clutter.py の並びと揃える）</summary>
        internal enum Junk
        {
            CrateRed, CrateBlue, CrateGreen, CrateTop, Carton, CartonPrint, CartonTop, Slats,
            BagBlack, BagBlue, BinFront, BinSide, Vent, Meter, Gas, Rubber,
            Oranges, Greens, Tomatoes, Aubergines, Fish, Spices, Mushrooms, Buns,
            Boards, Coils, Phones, Tins, Books, Jars, Parts, Ladles,
            ClothRed, ClothRed2, ClothBlue, ClothBlue2, ClothGreen, ClothGreen2, ClothPatch, ClothPatch2,
            ShelfBox, ShelfBox2, ShelfBottle, ShelfBottle2, ShelfRadio, ShelfRadio2, Graffiti, Graffiti2,
            Poster0, Poster1, Poster2, Poster3, Poster4, Poster5, Poster6, Poster7,
            HangBags, HangCables, HangMeat, AwningRed, AwningGreen, Leaves, Plank, SlatsBlue,
        }

        const float Sheet1 = 1024f;

        /// <summary>絵の左上から画素で測った四角を uv にする。隣の升がにじまないよう 1.5 画素だけ内へ寄せる</summary>
        internal static Rect Px(float x, float y, float w, float h)
        {
            const float inset = 1.5f;
            return Rect.MinMaxRect((x + inset) / Sheet1, 1f - (y + h - inset) / Sheet1, (x + w - inset) / Sheet1, 1f - (y + inset) / Sheet1);
        }

        internal static Rect Uv(Junk k, int wide = 1)
        {
            var i = (int)k;
            return Px(i % 8 * 128, i / 8 * 128, 128 * wide, 128);
        }

        /// <summary>吹いた字。Graffiti の升 2 つを 128×64 の四つに割ってある</summary>
        internal static Rect Tag(int i) { return Px((int)Junk.Graffiti % 8 * 128 + i % 2 * 128, (int)Junk.Graffiti / 8 * 128 + i / 2 % 2 * 64, 128, 64); }
        internal static Rect ShopWall(int kind) { return Px(kind % 4 * 256, kind / 4 * 256, 256, 256); }
        internal static Rect ShopTall(int i) { return Px(i * 128, 512, 128, 256); }
        internal static Rect ShopGoods(int i) { return Px(i * 128, 768, 128, 128); }
        /// <summary>場面 8 の市街の上の階の窓</summary>
        internal static Rect ShopWindow(int i) { return Px(i * 128, 896, 128, 128); }

        internal static Rect Flip(Rect r) { return new Rect(r.xMax, r.y, -r.width, r.height); }

        // ---- 形 --------------------------------------------------------------------------

        /// <summary>四隅で面を 1 枚。見る人から見た左下・右下・右上・左上の順に渡す</summary>
        internal static void Pane(Bank b, Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Rect uv)
        {
            b.Patch(br, bl, tl, tr, new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMin, uv.yMin),
                new Vector2(uv.xMin, uv.yMax), new Vector2(uv.xMax, uv.yMax));
        }

        /// <summary>壁に貼る面。n は表の向き、up は絵の上</summary>
        internal static void Stuck(Bank b, Vector3 centre, Vector3 n, Vector3 up, float wide, float high, Rect uv, float roll = 0f)
        {
            up = Quaternion.AngleAxis(roll, n) * up;
            var right = Vector3.Cross(n, up) * (wide * 0.5f);
            up *= high * 0.5f;
            Pane(b, centre - right - up, centre + right - up, centre + right + up, centre - right + up, uv);
        }

        /// <summary>面ごとに絵を貼る箱。front は -z、back は +z。taper は下の細り。底は張らない</summary>
        internal static void Case(Bank b, Vector3 centre, Vector3 size, Quaternion rot, Rect side, Rect front, Rect top, float taper = 1f)
        {
            var h = size * 0.5f;
            System.Func<Vector3, Vector3> at = p =>
            {
                var k = p.y < 0f ? taper : 1f;
                return centre + rot * new Vector3(p.x * h.x * k, p.y * h.y, p.z * h.z * k);
            };
            for (var i = 0; i < 4; i++)
            {
                var n = i == 0 ? Vector3.back : i == 1 ? Vector3.right : i == 2 ? Vector3.forward : Vector3.left;
                var r = Vector3.Cross(n, Vector3.up);
                Pane(b, at(n - r + Vector3.down), at(n + r + Vector3.down), at(n + r + Vector3.up), at(n - r + Vector3.up),
                    i % 2 == 0 ? front : side);
            }
            Pane(b, at(new Vector3(-1f, 1f, -1f)), at(new Vector3(1f, 1f, -1f)), at(new Vector3(1f, 1f, 1f)), at(new Vector3(-1f, 1f, 1f)), top);
        }

        internal static void Case(Bank b, Vector3 centre, Vector3 size, Quaternion rot, Junk k)
        {
            var uv = Uv(k);
            Case(b, centre, size, rot, uv, uv, uv);
        }

        /// <summary>
        /// 回した形。rings は (半径, 高さ) を下から。lumpy を渡すと半径を面ごとに崩す（ごみ袋・葉の茂み）
        /// </summary>
        internal static void Turned(Bank b, Vector3 at, Quaternion rot, Vector2[] rings, int seg, Rect uv, float lumpy = 0f, int seed = 0)
        {
            System.Func<int, int, Vector3> p = (r, s) =>
            {
                var a = Mathf.PI * 2f * (s % seg) / seg;
                var k = 1f + (Scramble(seed + r * 31, s % seg) - 0.5f) * 2f * lumpy;
                return at + rot * new Vector3(Mathf.Cos(a) * rings[r].x * k, rings[r].y, Mathf.Sin(a) * rings[r].x * k);
            };
            var low = rings[0].y;
            var span = Mathf.Max(0.001f, rings[rings.Length - 1].y - low);
            for (var r = 0; r + 1 < rings.Length; r++)
                for (var s = 0; s < seg; s++)
                {
                    var part = Rect.MinMaxRect(Mathf.Lerp(uv.xMin, uv.xMax, (float)s / seg), Mathf.Lerp(uv.yMin, uv.yMax, (rings[r].y - low) / span),
                        Mathf.Lerp(uv.xMin, uv.xMax, (s + 1f) / seg), Mathf.Lerp(uv.yMin, uv.yMax, (rings[r + 1].y - low) / span));
                    Pane(b, p(r, s), p(r, s + 1), p(r + 1, s + 1), p(r + 1, s), part);
                }
        }

        static float Scramble(int seed, int i)
        {
            var v = Mathf.Sin(seed * 12.9898f + i * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        static float F(System.Random rng, float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        /// <summary>置く所から決まる乱数。前の作りの乱数の進みに触れない</summary>
        static System.Random Local(Vector3 at) { return new System.Random((int)(at.x * 311f) * 7919 ^ (int)(at.z * 173f)); }

        static void Claim(Vector3 at, float r) { Claims.Add(new Vector3(at.x, at.z, r)); }

        static bool Claimed(Vector3 at, float r)
        {
            foreach (var c in Claims)
                if (new Vector2(at.x - c.x, at.z - c.y).magnitude < r + c.z) return true;
            return false;
        }

        // ---- 店の中 ----------------------------------------------------------------------

        /// <summary>
        /// 硝子の内側に部屋を作る。奥の壁に店の絵を立て、横と床と天井を張り、窓辺に品を並べる。
        /// axis は 0 なら面が x 一定、2 なら z 一定。towards は見る人の居る側。
        /// deep が 0 なら奥行きを作らず、面のすぐ手前に絵だけを立てて桟を渡す（ヤードの三軒）
        /// </summary>
        static void ShopRoom(int axis, float plane, int towards, float a0, float a1, float y0, float y1, float deep, int kind)
        {
            var n = axis == 0 ? new Vector3(towards, 0f, 0f) : new Vector3(0f, 0f, towards);
            var right = Vector3.Cross(n, Vector3.up);
            var along = axis == 0 ? right.z : right.x;
            // 見る人の左の端から右へ測る
            var left = along > 0f ? a0 : a1;
            var span = a1 - a0;
            System.Func<float, float, float, Vector3> p = (a, y, d) =>
            {
                var s = left + along * a;
                var q = plane - towards * d;
                return axis == 0 ? new Vector3(q, y, s) : new Vector3(s, y, q);
            };
            var wall = deep > 0f ? deep - 0.03f : -0.03f;
            var count = Mathf.Max(1, Mathf.RoundToInt(span / 2.5f));
            for (var i = 0; i < count; i++)
            {
                var x0 = span * i / count;
                var x1 = span * (i + 1) / count;
                var uv = ShopWall(kind);
                // 細い窓は絵の真ん中だけを見せる。押し縮めると人が細る
                var want = Mathf.Clamp01((x1 - x0) / (y1 - y0));
                var cut = uv.width * (1f - want) * 0.5f;
                uv = Rect.MinMaxRect(uv.xMin + cut, uv.yMin, uv.xMax - cut, uv.yMax);
                Pane(shops, p(x0, y0, wall), p(x1, y0, wall), p(x1, y1, wall), p(x0, y1, wall), i % 2 == 0 ? uv : Flip(uv));
            }
            if (deep <= 0f)
            {
                var rail = Uv(Junk.Rubber);
                var turn = Quaternion.LookRotation(-n, Vector3.up);
                for (var a = 1.1f; a < span - 0.3f; a += 1.1f)
                    Case(junk, p(a, (y0 + y1) * 0.5f, -0.05f), new Vector3(0.07f, y1 - y0, 0.06f), turn, rail, rail, rail);
                Case(junk, p(span * 0.5f, y0 + (y1 - y0) * 0.72f, -0.05f), new Vector3(span, 0.06f, 0.06f), turn, rail, rail, rail);
                return;
            }
            var warm = kind == 0 || kind == 3 || kind == 4 || kind == 7;
            var side = ShopTall(warm ? 4 : 5);
            Pane(shops, p(0.005f, y0, 0.13f), p(0.005f, y0, wall), p(0.005f, y1, wall), p(0.005f, y1, 0.13f), Flip(side));
            Pane(shops, p(span - 0.005f, y0, wall), p(span - 0.005f, y0, 0.13f), p(span - 0.005f, y1, 0.13f), p(span - 0.005f, y1, wall), side);
            var floor = Rect.MinMaxRect(side.xMin, side.yMin, side.xMin + side.width * 0.6f, side.yMin + side.height * 0.10f);
            var ceiling = Rect.MinMaxRect(side.xMin, side.yMax - side.height * 0.10f, side.xMin + side.width * 0.6f, side.yMax);
            Pane(shops, p(0f, y0 + 0.004f, 0.13f), p(span, y0 + 0.004f, 0.13f), p(span, y0 + 0.004f, wall), p(0f, y0 + 0.004f, wall), floor);
            Pane(shops, p(0f, y1 - 0.004f, wall), p(span, y1 - 0.004f, wall), p(span, y1 - 0.004f, 0.13f), p(0f, y1 - 0.004f, 0.13f), ceiling);

            // 窓辺の品。段を付けて並べ、所どころ空ける
            var rng = new System.Random(kind * 97 + (int)(a0 * 13f));
            var spin = Quaternion.LookRotation(-n, Vector3.up);
            var goods = new[] { new[] { 2, 6 }, new[] { 1, 5 }, new[] { 6, 0 }, new[] { 3, 4 }, new[] { 6, 2 }, new[] { 7, 0 }, new[] { 0, 1 }, new[] { 4, 4 } }[kind];
            for (var a = 0.25f; a < span - 0.2f;)
            {
                var w = F(rng, 0.24f, 0.46f);
                var h = F(rng, 0.16f, 0.42f);
                if (rng.NextDouble() < 0.82)
                {
                    var uv = ShopGoods(goods[rng.Next(2)]);
                    // 絵の一部だけを切って貼る。升のまま貼ると品が細かすぎて砂になる
                    var cw = uv.width * 0.5f;
                    var ch = uv.height * 0.5f;
                    uv = new Rect(uv.x + (rng.Next(2) == 0 ? 0f : cw), uv.y + (rng.Next(2) == 0 ? 0f : ch), cw, ch);
                    Case(shops, p(a + w * 0.5f, y0 + h * 0.5f, F(rng, 0.26f, 0.42f)), new Vector3(w, h, 0.18f), spin * Quaternion.Euler(0f, F(rng, -14f, 14f), 0f), uv, uv, uv);
                }
                a += w + F(rng, 0.03f, 0.22f);
            }
        }

        /// <summary>上の階の点いた窓。灯りの面は映り込みが拾うので残し、すぐ手前に中の見える絵を重ねる</summary>
        static void UpperRoom(int axis, float plane, int towards, Vector4 o)
        {
            var n = axis == 0 ? new Vector3(towards, 0f, 0f) : new Vector3(0f, 0f, towards);
            var a = (o.x + o.y) * 0.5f;
            var y = (o.z + o.w) * 0.5f;
            var at = axis == 0 ? new Vector3(plane + towards * 0.02f, y, a) : new Vector3(a, y, plane + towards * 0.02f);
            var pick = (int)(Scramble((int)(plane * 10f) + (int)(y * 3f), (int)(a * 5f)) * 8f) % 8;
            Stuck(shops, at, n, Vector3.up, o.y - o.x, o.w - o.z, ShopWindow(pick));
        }

        /// <summary>通りの店先。部屋の奥行きと、日除けの布と、店によって表へ出した台</summary>
        static void ShopStreet(float wx, float z0, float z1, float gz0, float gz1, float y0, float y1, int inward, float deep)
        {
            var kind = (shopSeen * 3 + (inward > 0 ? 1 : 5)) % 8;
            shopSeen++;
            ShopRoom(0, wx, inward, gz0, gz1, y0, y1, deep, kind);
            leaks.Add(ShopLeak(new Vector3(wx, 0f, (gz0 + gz1) * 0.5f), inward, kind, Glazed(gz0, gz1, y0 + 0.06f, y1, 1.2f)));

            // 日除けの布。鉄の庇の下から張り、縁を垂らす
            if (kind != 1 && kind != 6)
            {
                var uv = Uv(kind % 2 == 0 ? Junk.AwningRed : Junk.AwningGreen);
                var body = Rect.MinMaxRect(uv.xMin, uv.yMin + uv.height * 0.24f, uv.xMax, uv.yMax);
                var drop = Rect.MinMaxRect(uv.xMin, uv.yMin, uv.xMax, uv.yMin + uv.height * 0.20f);
                var za = z0 + 0.15f;
                var zb = z1 - 0.15f;
                var n = Mathf.Max(1, Mathf.RoundToInt((zb - za) / 1.3f));
                for (var i = 0; i < n; i++)
                {
                    // 見る人の左から右へ
                    var s0 = inward > 0 ? Mathf.Lerp(za, zb, (float)i / n) : Mathf.Lerp(zb, za, (float)i / n);
                    var s1 = inward > 0 ? Mathf.Lerp(za, zb, (i + 1f) / n) : Mathf.Lerp(zb, za, (i + 1f) / n);
                    var hi = wx + inward * 0.06f;
                    var lo = wx + inward * 1.02f;
                    var top = y1 + 0.38f;
                    var low = y1 - 0.14f;
                    Pane(junk, new Vector3(lo, low, s0), new Vector3(lo, low, s1), new Vector3(hi, top, s1), new Vector3(hi, top, s0), body);
                    Pane(junk, new Vector3(hi, top, s0), new Vector3(hi, top, s1), new Vector3(lo, low, s1), new Vector3(lo, low, s0), body);
                    Pane(junk, new Vector3(lo, low - 0.20f, s0), new Vector3(lo, low - 0.20f, s1), new Vector3(lo, low, s1), new Vector3(lo, low, s0), drop);
                }
            }

            // 表へ出した台。食料と麺と古本と薬
            var rng = new System.Random(kind * 31 + (int)(z0 * 7f));
            var stand = new Vector3(wx + inward * 0.46f, KerbRise, (gz0 + gz1) * 0.5f);
            if (kind == 5 || kind == 0 || kind == 7) Trays(stand, inward, Mathf.Min(gz1 - gz0 - 0.4f, 2.4f), kind == 7 ? 3 : kind == 0 ? 1 : 0, rng);
            else if (kind == 3 || kind == 4) Planters(stand, gz1 - gz0, rng);
        }

        internal static readonly Junk[][] Wares =
        {
            new[] { Junk.Oranges, Junk.Greens, Junk.Tomatoes, Junk.Aubergines, Junk.Mushrooms, Junk.Greens },
            new[] { Junk.Fish, Junk.Spices, Junk.Buns, Junk.Mushrooms, Junk.Fish, Junk.Spices },
            new[] { Junk.Boards, Junk.Coils, Junk.Phones, Junk.Parts, Junk.Coils, Junk.Phones },
            new[] { Junk.Books, Junk.Tins, Junk.Jars, Junk.Books, Junk.Tins, Junk.Jars },
        };

        /// <summary>店の表の台。木箱を並べた上に、客の側へ傾けた浅い箱を二段</summary>
        static void Trays(Vector3 at, int inward, float wide, int ware, System.Random rng)
        {
            var spin = Quaternion.LookRotation(new Vector3(-inward, 0f, 0f), Vector3.up);
            var n = Mathf.Max(2, Mathf.FloorToInt(wide / 0.46f));
            for (var i = 0; i < n; i++)
            {
                var x = (i - (n - 1) * 0.5f) * 0.46f;
                Case(junk, at + spin * new Vector3(x, 0.17f, -0.16f), new Vector3(0.42f, 0.34f, 0.32f), spin, Uv(Junk.Slats), Uv(Junk.Slats), Uv(Junk.Slats));
                Case(junk, at + spin * new Vector3(x, 0.27f, 0.17f), new Vector3(0.42f, 0.54f, 0.32f), spin, Uv(Junk.Slats), Uv(Junk.Slats), Uv(Junk.Slats));
                for (var row = 0; row < 2; row++)
                    Tray(at + spin * new Vector3(x, row == 0 ? 0.41f : 0.61f, row == 0 ? -0.18f : 0.16f), spin, Wares[ware][rng.Next(6)], rng);
            }
            Claim(at, wide * 0.5f + 0.2f);
        }

        /// <summary>品を盛った浅い箱ひとつ。手前（-z）へ傾ける</summary>
        internal static void Tray(Vector3 at, Quaternion spin, Junk ware, System.Random rng)
        {
            var side = Uv(rng.Next(3) == 0 ? Junk.SlatsBlue : Junk.Slats);
            side = Rect.MinMaxRect(side.xMin, side.yMin, side.xMax, side.yMin + side.height * 0.26f);
            var tilt = spin * Quaternion.Euler(-16f, F(rng, -3f, 3f), 0f);
            Case(junk, at, new Vector3(0.42f, 0.10f, 0.34f), tilt, side, side, Uv(Junk.Rubber));
            // 盛り上がり。真ん中を高くした四枚
            var uv = Uv(ware);
            var peak = at + tilt * new Vector3(0f, 0.115f, 0.02f);
            var mid = uv.center;
            var c = new Vector3[4];
            for (var i = 0; i < 4; i++) c[i] = at + tilt * new Vector3(i == 0 || i == 3 ? -0.20f : 0.20f, 0.053f, i < 2 ? -0.16f : 0.16f);
            var t = new[] { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax) };
            for (var i = 0; i < 4; i++)
            {
                var j = (i + 1) % 4;
                junk.Patch(c[j], c[i], peak, peak, t[j], t[i], mid, mid);
            }
        }

        static void Planters(Vector3 at, float wide, System.Random rng)
        {
            foreach (var s in new[] { -1f, 1f })
            {
                var p = at + new Vector3(0f, 0f, s * (wide * 0.5f + 0.1f));
                Case(junk, p + Vector3.up * 0.22f, new Vector3(0.42f, 0.44f, 0.42f), Quaternion.identity, Junk.Plank);
                Bush(p + Vector3.up * 0.40f, F(rng, 0.26f, 0.34f), F(rng, 0.5f, 0.9f), rng.Next(999));
                Claim(p, 0.4f);
            }
        }

        internal static void Bush(Vector3 at, float r, float high, int seed)
        {
            Turned(junk, at, Quaternion.identity, new[] { new Vector2(r * 0.6f, 0f), new Vector2(r * 1.05f, high * 0.30f), new Vector2(r * 0.9f, high * 0.65f), new Vector2(0.02f, high) },
                8, Uv(Junk.Leaves), 0.22f, seed);
        }

        // ---- 壁 --------------------------------------------------------------------------

        /// <summary>下ろしたシャッターに吹いた字。鉄の波板の面に薄く重ねる</summary>
        static void ShutterArt(float wx, float z0, float z1, int inward)
        {
            var rng = new System.Random((int)(z0 * 19f) + inward);
            var n = new Vector3(inward, 0f, 0f);
            var wide = Mathf.Min(z1 - z0 - 0.7f, 3.4f);
            // 字は四種。隣のシャッターと同じ物を続けない
            var cell = shutterSeen++;
            if (cell % 3 == 2) Posters(new Vector3(wx + inward * 0.18f, 1.5f, (z0 + z1) * 0.5f), n, wide, rng);
            else
            {
                var art = new Paper
                {
                    at = new Vector3(wx + inward * 0.192f, F(rng, 1.15f, 1.45f), (z0 + z1) * 0.5f + F(rng, -0.4f, 0.4f)),
                    n = n, wide = wide, high = wide * 0.5f, uv = Tag(cell - cell / 3), shrinks = true,
                };
                if (papers == null) art.Draw(junk); else papers.Add(art);
            }
            PropRun(wx, z0 + 0.6f, inward, rng);
        }

        /// <summary>戸口だけの面。貼り紙と計器と、所どころに自動販売機</summary>
        static void BlankFront(float wx, float z0, float z1, int inward)
        {
            var rng = new System.Random((int)(z0 * 23f) + inward * 3);
            var mid = (z0 + z1) * 0.5f;
            var n = new Vector3(inward, 0f, 0f);
            foreach (var s in new[] { -1f, 1f })
            {
                var from = s < 0f ? z0 + 0.25f : mid + 0.85f;
                var to = s < 0f ? mid - 0.85f : z1 - 0.25f;
                if (to - from < 1f) continue;
                var c = (from + to) * 0.5f;
                if (s > 0f == rng.NextDouble() < 0.6) Vending(new Vector3(wx + inward * 0.40f, KerbRise, c), inward, rng.Next(3));
                else
                {
                    Posters(new Vector3(wx, 1.62f, c), n, to - from, rng);
                    PropRun(wx, c, inward, rng);
                }
            }
            Stuck(junk, new Vector3(wx + inward * 0.012f, 2.86f, mid), n, Vector3.up, 0.9f, 0.62f, Uv(Junk.Vent));
        }

        /// <summary>貼り重ねた紙。大きさと傾きを少しずつ変え、手前の物ほど壁から離す</summary>
        internal static void Posters(Vector3 at, Vector3 n, float wide, System.Random rng)
        {
            var along = Vector3.Cross(n, Vector3.up);
            var lift = 0.012f;
            for (var a = -wide * 0.5f + 0.25f; a < wide * 0.5f - 0.2f; a += F(rng, 0.42f, 0.70f))
                for (var row = 0; row < 2; row++)
                {
                    if (rng.NextDouble() < 0.28) continue;
                    var high = F(rng, 0.52f, 0.78f);
                    var paper = new Paper
                    {
                        at = at + along * a + Vector3.up * ((row - 0.5f) * 0.74f + F(rng, -0.07f, 0.07f)) + n * lift,
                        n = n, wide = high * 0.74f, high = high, uv = Uv(Junk.Poster0 + rng.Next(8)), roll = F(rng, -4f, 4f),
                    };
                    if (papers == null) paper.Draw(junk); else papers.Add(paper);
                    lift += 0.0015f;
                }
        }

        /// <summary>貼り紙かシャッターの字 1 枚。at は真ん中、n は表の向き。shrinks なら、看板に掛かる時は外さずに小さくする</summary>
        struct Paper
        {
            public Vector3 at;
            public Vector3 n;
            public float wide;
            public float high;
            public Rect uv;
            public float roll;
            public bool shrinks;

            public void Draw(Bank b) { Stuck(b, at, n, Vector3.up, wide, high, uv, roll); }

            /// <summary>下の縁の真ん中を動かさずに k 倍にした物</summary>
            public Paper Scaled(float k)
            {
                var small = this;
                small.wide = wide * k;
                small.high = high * k;
                small.at = at + Vector3.up * ((small.high - high) * 0.5f);
                return small;
            }

            /// <summary>紙の隅が板の厚みの中に入るか。見直し（CheckAlley の Buried）より少し厚く取る</summary>
            public bool Bites(Transform board)
            {
                var up = Quaternion.AngleAxis(roll, n) * Vector3.up;
                var right = Vector3.Cross(n, up) * (wide * 0.5f);
                up *= high * 0.5f;
                foreach (var corner in new[] { at - right - up, at + right - up, at + right + up, at - right + up })
                {
                    var p = board.InverseTransformPoint(corner);
                    if (Mathf.Abs(p.x) <= 0.5f && Mathf.Abs(p.y) <= 0.5f && Mathf.Abs(p.z * board.localScale.z) <= 0.08f) return true;
                }
                return false;
            }
        }

        /// <summary>溜めた貼り紙とシャッターの字を貼る。看板に食い込む紙は貼らず、字は食い込まなくなるまで小さくする</summary>
        static void Paste(Transform boards)
        {
            foreach (var paper in papers)
                for (var k = 1f; k > 0.5f; k -= 0.05f)
                {
                    var fit = paper.Scaled(k);
                    if (!Bitten(boards, fit)) { fit.Draw(junk); break; }
                    if (!paper.shrinks) break;
                }
            papers = null;
        }

        static bool Bitten(Transform boards, Paper paper)
        {
            if (boards == null) return false;
            foreach (Transform board in boards)
                if (board.GetComponent<MeshRenderer>() != null && paper.Bites(board)) return true;
            return false;
        }

        internal static void Vending(Vector3 at, int inward, int which)
        {
            var spin = Quaternion.LookRotation(new Vector3(-inward, 0f, 0f), Vector3.up);
            var side = Uv(Junk.Rubber);
            Case(junk, at + Vector3.up * 0.93f, new Vector3(0.92f, 1.86f, 0.66f), spin, side, side, side);
            Stuck(shops, at + spin * new Vector3(0f, 0.95f, -0.336f), spin * Vector3.back, Vector3.up, VendWide, VendHigh, ShopTall(which));
            leaks.Add(new Leak { at = at + spin * new Vector3(0f, 1.25f, -0.40f), n = spin * Vector3.back, hue = Hue(ShopTall(which)), tall = true });
            Claim(at, 0.6f);
        }

        /// <summary>壁の計器と配管</summary>
        internal static void Meters(Vector3 at, Vector3 n, float rise)
        {
            var spin = Quaternion.LookRotation(-n, Vector3.up);
            Case(junk, at + n * 0.09f, new Vector3(0.52f, 0.58f, 0.18f), spin, Uv(Junk.Rubber), Uv(Junk.Meter), Uv(Junk.Rubber));
            foreach (var x in new[] { -0.14f, 0.02f, 0.17f })
                Case(junk, at + spin * new Vector3(x, 0.29f + rise * 0.5f, -0.05f), new Vector3(0.05f, rise, 0.05f), spin, Junk.Rubber);
        }

        static void LaneWalls()
        {
            var rng = new System.Random(5151);
            foreach (var s in new[] { -1, 1 })
            {
                var z = LaneZ + s * LaneHalf;
                var n = new Vector3(0f, 0f, -s);
                Posters(new Vector3(-7.2f, 1.62f, z), n, 2.6f, rng);
                Posters(new Vector3(s < 0 ? -13.4f : -12.2f, 1.62f, z), n, 2.2f, rng);
                Meters(new Vector3(s < 0 ? -10.4f : -9.6f, 1.55f, z), n, 2.4f);
                Stuck(junk, new Vector3(s < 0 ? -11.4f : -14.6f, 2.5f, z - s * 0.012f), n, Vector3.up, 0.9f, 0.7f, Uv(Junk.Vent));
                // 腰の高さを通る配管二本
                foreach (var y in new[] { 3.30f, 3.44f })
                    Case(junk, new Vector3((LaneWest - StreetHalf) * 0.5f, y, z - s * 0.06f), new Vector3(-StreetHalf - LaneWest - 0.2f, 0.07f, 0.07f), Quaternion.identity, Junk.Rubber);
                CartonStack(new Vector3(-14.4f, 0.02f, z - s * 0.28f), rng, 2);
                Bags(new Vector3(-8.6f, 0.02f, z - s * 0.26f), rng, 2);
                CrateStack(new Vector3(-6.0f, 0.02f, z - s * 0.27f), s < 0 ? 0f : 180f, rng, 3);
            }
        }

        static void YardWalls()
        {
            var rng = new System.Random(5252);
            // 東の壁の小路の口の両脇
            foreach (var s in new[] { -1, 1 })
            {
                var z = LaneZ + s * 3.6f;
                Posters(new Vector3(LaneWest, 1.62f, z), Vector3.left, 2.4f, rng);
                CrateStack(new Vector3(LaneWest - 0.34f, 0.02f, z - s * 1.2f), 90f, rng, 4);
                Meters(new Vector3(LaneWest, 1.6f, z + s * 2.0f), Vector3.left, 2.2f);
                Wheelie(new Vector3(LaneWest - 0.44f, 0.02f, z + s * 3.0f), 90f, rng);
            }
        }

        /// <summary>ヤードの上に渡した綱と洗濯物。見上げた空の低い所を埋める</summary>
        static void YardLines()
        {
            var rng = new System.Random(5353);
            var washing = new[] { Junk.ClothRed, Junk.ClothBlue, Junk.ClothGreen, Junk.ClothPatch, Junk.AwningGreen, Junk.BagBlue };
            foreach (var x in new[] { -18.6f, -23.4f, -27.8f })
            {
                var y = F(rng, 6.2f, 7.4f);
                var a = YardSouth + 0.3f;
                var b = YardNorth - 0.3f;
                System.Func<float, float> sag = z => y - 0.7f * (1f - Mathf.Pow(2f * (z - a) / (b - a) - 1f, 2f));
                const int parts = 8;
                for (var i = 0; i < parts; i++)
                {
                    var p0 = new Vector3(x, sag(Mathf.Lerp(a, b, (float)i / parts)), Mathf.Lerp(a, b, (float)i / parts));
                    var p1 = new Vector3(x, sag(Mathf.Lerp(a, b, (i + 1f) / parts)), Mathf.Lerp(a, b, (i + 1f) / parts));
                    Case(junk, (p0 + p1) * 0.5f, new Vector3(0.035f, 0.035f, Vector3.Distance(p0, p1)), Quaternion.LookRotation(p1 - p0, Vector3.up), Junk.Rubber);
                }
                for (var z = a + 1.4f; z < b - 1.4f; z += F(rng, 0.7f, 1.7f))
                {
                    var wide = F(rng, 0.45f, 0.95f);
                    var high = F(rng, 0.6f, 1.15f);
                    Case(junk, new Vector3(x, sag(z) - high * 0.5f, z), new Vector3(0.03f, high, wide), Quaternion.Euler(0f, 0f, F(rng, -5f, 5f)), washing[rng.Next(washing.Length)]);
                }
            }
        }

        // ---- 通りの荷 --------------------------------------------------------------------

        /// <summary>壁際に荷をひとまとまり。z の前後にずらして二種を並べる</summary>
        static void PropRun(float wx, float z, int inward, System.Random rng)
        {
            var at = new Vector3(wx + inward * 0.42f, KerbRise, z);
            Prop(at, inward, rng);
            Prop(at + new Vector3(F(rng, -0.06f, 0.06f), 0f, 0.72f), inward, rng);
            Claim(at + Vector3.forward * 0.36f, 0.8f);
        }

        internal static void Prop(Vector3 at, int inward, System.Random rng)
        {
            var yaw = inward > 0 ? -90f : 90f;
            var roll = rng.NextDouble();
            if (roll < 0.24) CrateStack(at, yaw, rng, 2 + rng.Next(3));
            else if (roll < 0.46) CartonStack(at, rng, 2 + rng.Next(3));
            else if (roll < 0.64) Bags(at, rng, 3 + rng.Next(2));
            else if (roll < 0.80) Wheelie(at, yaw, rng);
            else if (roll < 0.91) Cylinders(at, rng);
            else
            {
                Case(junk, at + Vector3.up * 0.2f, new Vector3(0.46f, 0.40f, 0.46f), Quaternion.identity, Junk.Plank);
                Bush(at + Vector3.up * 0.36f, 0.30f, F(rng, 0.5f, 0.8f), rng.Next(999));
            }
        }

        internal static void CrateStack(Vector3 at, float yaw, System.Random rng, int n)
        {
            var y = 0f;
            for (var i = 0; i < n; i++)
            {
                var side = Uv(Junk.CrateRed + rng.Next(3));
                var spin = Quaternion.Euler(0f, yaw + F(rng, -9f, 9f), 0f);
                Case(junk, at + new Vector3(F(rng, -0.03f, 0.03f), y + 0.15f, F(rng, -0.03f, 0.03f)), new Vector3(0.50f, 0.30f, 0.36f), spin, side, side, Uv(Junk.CrateTop), 0.96f);
                y += 0.30f;
            }
        }

        internal static void CartonStack(Vector3 at, System.Random rng, int n)
        {
            var y = 0f;
            var w = F(rng, 0.50f, 0.62f);
            for (var i = 0; i < n; i++)
            {
                var h = F(rng, 0.26f, 0.42f);
                // 目の高さの看板へ届く前に止める
                if (y + h > 1.45f) break;
                Case(junk, at + new Vector3(F(rng, -0.05f, 0.05f), y + h * 0.5f, F(rng, -0.05f, 0.05f)), new Vector3(w, h, w * F(rng, 0.72f, 0.95f)),
                    Quaternion.Euler(0f, F(rng, -14f, 14f) + rng.Next(2) * 90f, 0f), Uv(Junk.Carton), Uv(rng.Next(2) == 0 ? Junk.CartonPrint : Junk.Carton), Uv(Junk.CartonTop));
                y += h;
                w *= F(rng, 0.78f, 0.98f);
            }
        }

        /// <summary>口を縛ったごみ袋。下が広く、上でつまんで首が立つ</summary>
        internal static void Bags(Vector3 at, System.Random rng, int n)
        {
            for (var i = 0; i < n; i++)
            {
                var r = F(rng, 0.22f, 0.31f);
                var h = r * F(rng, 1.7f, 2.2f);
                var a = Mathf.PI * 2f * i / n + F(rng, -0.4f, 0.4f);
                var off = n == 1 ? 0f : 0.26f;
                var up = i == n - 1 && n > 2 ? 0.30f : 0f;
                if (up > 0f) off = 0f;
                Turned(junk, at + new Vector3(Mathf.Cos(a) * off * 0.8f, up, Mathf.Sin(a) * off * 1.3f), Quaternion.Euler(F(rng, -9f, 9f), F(rng, 0f, 360f), F(rng, -9f, 9f)),
                    new[] { new Vector2(r * 0.86f, 0f), new Vector2(r * 1.06f, h * 0.24f), new Vector2(r * 0.92f, h * 0.56f), new Vector2(r * 0.42f, h * 0.82f), new Vector2(r * 0.12f, h * 0.90f), new Vector2(r * 0.28f, h * 1.06f) },
                    8, Uv(rng.Next(4) == 0 ? Junk.BagBlue : Junk.BagBlack), 0.13f, rng.Next(999));
            }
        }

        /// <summary>車輪の付いたごみ箱。下が細く、蓋が前へ張り出す</summary>
        internal static void Wheelie(Vector3 at, float yaw, System.Random rng)
        {
            // 背（+z）を壁へ向ける
            var spin = Quaternion.Euler(0f, yaw + F(rng, -8f, 8f), 0f);
            Case(junk, at + Vector3.up * 0.53f, new Vector3(0.58f, 0.92f, 0.62f), spin, Uv(Junk.BinSide), Uv(Junk.BinFront), Uv(Junk.Rubber), 0.80f);
            var open = rng.NextDouble() < 0.3;
            Case(junk, at + spin * new Vector3(0f, open ? 1.14f : 1.03f, open ? 0.10f : -0.02f), new Vector3(0.63f, 0.07f, 0.70f), spin * Quaternion.Euler(open ? -24f : 3f, 0f, 0f), Junk.BinSide);
            Case(junk, at + spin * new Vector3(0f, 0.96f, 0.37f), new Vector3(0.50f, 0.05f, 0.06f), spin, Junk.Rubber);
            foreach (var x in new[] { -0.25f, 0.25f })
                Case(junk, at + spin * new Vector3(x, 0.10f, 0.25f), new Vector3(0.06f, 0.20f, 0.20f), spin, Junk.Rubber);
            if (open) Bags(at + Vector3.up * 0.78f, rng, 1);
        }

        internal static void Cylinders(Vector3 at, System.Random rng)
        {
            var n = 2 + rng.Next(2);
            for (var i = 0; i < n; i++)
            {
                var h = F(rng, 0.95f, 1.25f);
                var p = at + new Vector3(F(rng, -0.04f, 0.04f), 0f, (i - (n - 1) * 0.5f) * 0.30f);
                Turned(junk, p, Quaternion.Euler(0f, F(rng, 0f, 360f), 0f), new[] { new Vector2(0.14f, 0f), new Vector2(0.14f, h * 0.80f), new Vector2(0.10f, h * 0.90f), new Vector2(0.035f, h * 0.93f), new Vector2(0.035f, h) }, 8, Uv(Junk.Gas));
                Case(junk, p + Vector3.up * h, new Vector3(0.10f, 0.05f, 0.05f), Quaternion.Euler(0f, F(rng, 0f, 90f), 0f), Junk.Rubber);
            }
        }

        // ---- 散らかりの差し替え。前の形は spare へ捨て、同じ所に絵の付いた物を置く --------

        static void LitterSacks(Vector3 at, System.Random rng)
        {
            Sacks(spare, at, rng);
            if (!Claimed(at, 0.3f)) { var own = Local(at); Bags(at, own, 2 + own.Next(3)); }
        }

        static void LitterCartons(Vector3 at, int side, System.Random rng)
        {
            Carton(spare, at, side, rng);
            if (Claimed(at, 0.2f)) return;
            var own = Local(at);
            // 畳んで立て掛けた箱と、その前の一山
            for (var i = 0; i < 3; i++)
                Case(junk, at + new Vector3(-side * 0.07f * i + side * 0.12f, 0.40f, F(own, -0.2f, 0.2f)), new Vector3(0.03f, F(own, 0.7f, 0.9f), F(own, 0.6f, 0.9f)),
                    Quaternion.Euler(0f, F(own, -6f, 6f), side * -F(own, 9f, 14f)), own.Next(2) == 0 ? Junk.Carton : Junk.CartonPrint);
            CartonStack(at - new Vector3(side * 0.30f, 0f, 0.2f), own, 1 + own.Next(2));
        }

        static void LitterPallets(Vector3 at, System.Random rng)
        {
            Pallets(spare, at, rng);
            if (Claimed(at, 0.2f)) return;
            var own = Local(at);
            var y = 0f;
            var n = 1 + own.Next(4);
            for (var i = 0; i < n; i++)
            {
                var h = F(own, 0.26f, 0.38f);
                Case(junk, at + new Vector3(F(own, -0.05f, 0.05f), y + h * 0.5f, F(own, -0.05f, 0.05f)), new Vector3(0.54f, h, 0.44f), Quaternion.Euler(0f, F(own, -18f, 18f), 0f),
                    own.Next(4) == 0 ? Junk.SlatsBlue : Junk.Slats);
                y += h;
            }
            if (own.Next(2) == 0) Tray(at + Vector3.up * (y + 0.06f), Quaternion.Euler(0f, at.x > 0f ? 90f : -90f, 0f), Wares[own.Next(2)][own.Next(6)], own);
        }

        static void LitterBin(Vector3 at, System.Random rng)
        {
            Bin(spare, spare, at, rng);
            if (Claimed(at, 0.2f)) return;
            var own = Local(at);
            Wheelie(at, at.x > 0f ? 90f : -90f, own);
            if (own.Next(2) == 0) Wheelie(at + Vector3.forward * 0.72f, at.x > 0f ? 90f : -90f, own);
            else Bags(at + Vector3.forward * 0.68f, own, 3);
        }

        // ---- 露店 ------------------------------------------------------------------------

        /// <summary>
        /// 露店ひとつの中身。前垂れの布、客の側へ傾けた箱を二列、後ろの棚、吊るした束、屋根の縁の垂れ。
        /// 寸法は組み上がった露店の柱と卓から読む。正面は -z
        /// </summary>
        static void StallWares(Transform body, int index)
        {
            var pole = body.Find("Pole0");
            var table = body.Find("Table");
            if (pole == null || table == null) return;
            var rng = new System.Random(4400 + index * 17);
            var spin = Quaternion.Euler(0f, body.localEulerAngles.y, 0f);
            var at = body.localPosition;
            System.Func<float, float, float, Vector3> p = (x, y, z) => at + spin * new Vector3(x, y, z);
            var w = Mathf.Abs(pole.localPosition.x) * 2f;
            var d = Mathf.Abs(pole.localPosition.z) * 2f;
            var high = pole.localScale.y;
            var top = table.localPosition.y + 0.03f;
            var wide = table.localScale.x;
            var deep = table.localScale.z;
            var mid = table.localPosition.z;
            var front = mid - deep * 0.5f - 0.07f;
            var ware = index % 4;
            var cloth = Uv(Junk.ClothRed + (index * 3 + 1) % 4 * 2, 2);

            // 前垂れ。正面と両脇
            Stuck(junk, p(0f, top * 0.5f, front), spin * Vector3.back, Vector3.up, wide + 0.10f, top, cloth);
            foreach (var s in new[] { -1f, 1f })
                Stuck(junk, p(s * (wide * 0.5f + 0.05f), top * 0.5f, mid - 0.03f), spin * new Vector3(s, 0f, 0f), Vector3.up, deep + 0.08f, top, Rect.MinMaxRect(cloth.xMin, cloth.yMin, cloth.center.x, cloth.yMax));

            // 箱を並べる。奥の列を一段上げる
            var n = Mathf.Max(2, Mathf.FloorToInt(wide / 0.45f));
            var rows = deep > 0.62f ? 2 : 1;
            for (var i = 0; i < n; i++)
                for (var row = 0; row < rows; row++)
                {
                    var z = mid - deep * 0.5f + 0.19f + row * 0.36f;
                    var y = top + 0.08f + row * 0.13f;
                    var x = (i - (n - 1) * 0.5f) * (wide / n);
                    if (row > 0) Case(junk, p(x, top + 0.06f, z), new Vector3(0.40f, 0.12f, 0.32f), spin, Junk.Plank);
                    Tray(p(x, y, z), spin, Wares[ware][rng.Next(6)], rng);
                }

            // 後ろの棚。売り手の背に立てる
            var shelf = Uv(new[] { Junk.ShelfBox, Junk.ShelfBottle, Junk.ShelfRadio, Junk.ShelfBox }[ware], 2);
            var side = Uv(Junk.Plank);
            Case(junk, p(0f, 0.84f, d * 0.5f + 0.13f), new Vector3(w * 0.92f, 1.60f, 0.24f), spin, side, shelf, side);
            for (var i = 0; i < 3; i++)
            {
                var bx = F(rng, -0.40f, 0.40f) * w;
                var bh = F(rng, 0.18f, 0.32f);
                Case(junk, p(bx, 1.64f + bh * 0.5f, d * 0.5f + 0.13f), new Vector3(F(rng, 0.28f, 0.44f), bh, 0.24f), spin * Quaternion.Euler(0f, F(rng, -8f, 8f), 0f), Uv(Junk.Carton), Uv(Junk.CartonPrint), Uv(Junk.CartonTop));
            }

            // 屋根の縁の垂れ。丈を交互に変えて縁を波打たせる
            var band = Rect.MinMaxRect(cloth.xMin, cloth.yMin, cloth.xMax, cloth.yMin + cloth.height * 0.34f);
            var rw = w * 0.5f + 0.16f;
            var rd = d * 0.5f + 0.16f;
            Valance(p(-rw, high, -rd), p(rw, high, -rd), band);
            Valance(p(rw, high, -rd), p(rw, high, rd), band);
            Valance(p(-rw, high, rd), p(-rw, high, -rd), band);

            // 屋根の前の縁から吊るした品
            var hung = ware == 2 ? 1 : ware == 3 ? 0 : 2;
            for (var x = -w * 0.5f + 0.18f; x < w * 0.5f - 0.1f; x += F(rng, 0.17f, 0.30f))
            {
                // 真ん中は空ける。売り手の顔が隠れる
                if (Mathf.Abs(x) < 0.42f) continue;
                var col = rng.Next(5);
                var cell = (int)Junk.HangBags + hung;
                var ox = cell % 8 * 128 + 2 + col * 25;
                var oy = cell / 8 * 128;
                var uv = hung == 0 ? Px(ox - 1, oy + 36, 25, 50) : hung == 1 ? Px(ox - 1, oy + 5, 21, 84) : Px(ox + 1, oy + 8, 20, 108);
                var size = hung == 0 ? new Vector3(0.21f, 0.34f, 0.08f) : hung == 1 ? new Vector3(0.13f, F(rng, 0.40f, 0.62f), 0.04f) : new Vector3(0.10f, F(rng, 0.34f, 0.52f), 0.09f);
                var drop = F(rng, 0.24f, 0.34f);
                Case(junk, p(x, high - drop * 0.5f, -d * 0.5f + 0.05f), new Vector3(0.014f, drop, 0.014f), spin, Junk.Rubber);
                Case(junk, p(x, high - drop - size.y * 0.5f, -d * 0.5f + 0.05f), size, spin * Quaternion.Euler(0f, F(rng, -25f, 25f), F(rng, -4f, 4f)), uv, uv, Uv(Junk.Rubber));
            }

            // 卓の下と柱の脇の荷
            if (w < 2.3f)
            {
                var s = rng.Next(2) == 0 ? -1f : 1f;
                var foot = p(s * (w * 0.5f + 0.30f), 0.02f, -d * 0.10f);
                if (rng.Next(2) == 0) CrateStack(foot, body.localEulerAngles.y, rng, 2 + rng.Next(3));
                else CartonStack(foot, rng, 3);
            }
        }

        /// <summary>布の垂れ。a から b へ、外から見て左から右。裏からも見えるよう両面に張る</summary>
        static void Valance(Vector3 a, Vector3 b, Rect uv)
        {
            var n = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(a, b) / 0.24f));
            for (var i = 0; i < n; i++)
            {
                var p0 = Vector3.Lerp(a, b, (float)i / n);
                var p1 = Vector3.Lerp(a, b, (i + 1f) / n);
                var d0 = Vector3.down * (i % 2 == 0 ? 0.13f : 0.21f);
                var d1 = Vector3.down * (i % 2 == 0 ? 0.21f : 0.13f);
                var part = Rect.MinMaxRect(Mathf.Lerp(uv.xMin, uv.xMax, (float)i / n), uv.yMin, Mathf.Lerp(uv.xMin, uv.xMax, (i + 1f) / n), uv.yMax);
                Pane(junk, p0 + d0, p1 + d1, p1, p0, part);
                Pane(junk, p1 + d1, p0 + d0, p0, p1, Flip(part));
            }
        }
    }
}
