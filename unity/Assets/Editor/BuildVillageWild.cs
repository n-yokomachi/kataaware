using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 村の野の草と木（2026-12-23）。道ばたの草むら・野花・生け垣の葉の外皮・塀のつたと苔・枝を張った大きな木・放牧地の羊。
    ///
    /// **道ばたを一色の芝にしない。** 路肩は低い草から垣の根元の丈の高い草と野花へ背を上げ、道の真ん中にも短い草の筋を立てる。
    /// 戸口・門・砂利の溜まり・電話ボックス・ベンチ・停めた車の所は空ける（<see cref="Mown"/>）。
    ///
    /// **生け垣と刈り込んだ木は箱のままにしない。** 箱は芯として残し、面に葉の札を重ねて輪郭を崩す（<see cref="Leafage"/>・<see cref="Shell"/>）。
    /// 葉の札は法線を面の外へ向けて貼るので、日の当たる側と陰の側が分かれて塊に見える。
    ///
    /// 絵は tools/make-meadow.py の VillageMeadow.png。札は <see cref="Banks.Leaf"/>（影なし）と <see cref="Banks.Canopy"/>（木。影あり）へ溜め、
    /// ほかの素材と一緒に焼く。描く回数は二回増えるだけ
    /// </summary>
    public static partial class BuildVillage
    {
        /// <summary>野の植物の種類。並びは tools/make-meadow.py の CELLS と同じ</summary>
        internal enum Wild
        {
            GrassTall, GrassTuft, GrassSeed, Parsley, Willowherb, Thistle, Meadowsweet,
            Daisies, Buttercups, Poppies, Harebells, Bracken, Nettle, Dock, Heather, Clover,
            IvySheet, OakSpray, RowanSpray, BirchSpray, YewFringe, ThornFringe, BeechFringe, PrivetFringe,
            Bramble, Fern, Rush, Moss,
            YewSpray, YewPanel, ThornPanel, BeechPanel, PrivetPanel,
        }

        /// <summary>升の (x, y, 幅, 高さ)。128 画素の升を横 8・縦 16。y は絵の上から数える</summary>
        static readonly int[,] WildCells =
        {
            { 0, 0, 2, 2 }, { 2, 0, 2, 1 }, { 2, 1, 2, 1 }, { 4, 0, 1, 2 }, { 5, 0, 1, 2 }, { 6, 0, 1, 2 }, { 7, 0, 1, 2 },
            { 0, 2, 2, 1 }, { 2, 2, 2, 1 }, { 4, 2, 2, 1 }, { 6, 2, 2, 1 }, { 0, 3, 2, 1 }, { 2, 3, 1, 1 }, { 3, 3, 1, 1 }, { 4, 3, 2, 1 }, { 6, 3, 2, 1 },
            { 0, 4, 2, 2 }, { 2, 4, 2, 2 }, { 4, 4, 2, 2 }, { 6, 4, 2, 2 }, { 0, 6, 2, 1 }, { 2, 6, 2, 1 }, { 4, 6, 2, 1 }, { 6, 6, 2, 1 },
            { 0, 7, 2, 1 }, { 2, 7, 1, 1 }, { 3, 7, 1, 1 }, { 4, 7, 2, 1 },
            { 0, 8, 2, 2 }, { 2, 8, 2, 1 }, { 4, 8, 2, 1 }, { 6, 8, 2, 1 }, { 2, 9, 2, 1 },
        };

        /// <summary>升の横と縦の比（幅 ÷ 高さ）</summary>
        internal static float WildShape(Wild k) { return WildCells[(int)k, 2] / (float)WildCells[(int)k, 3]; }

        internal static void WildUv(Wild k, out Vector2 min, out Vector2 max)
        {
            var i = (int)k;
            const float insetU = 1.5f / 1024f;
            const float insetV = 1.5f / 2048f;
            min = new Vector2(WildCells[i, 0] / 8f + insetU, 1f - (WildCells[i, 1] + WildCells[i, 3]) / 16f + insetV);
            max = new Vector2((WildCells[i, 0] + WildCells[i, 2]) / 8f - insetU, 1f - WildCells[i, 1] / 16f - insetV);
        }

        static float WildAspect(Wild k) { return WildCells[(int)k, 2] / (float)WildCells[(int)k, 3]; }

        /// <summary>
        /// 野の草と葉のマテリアル。花壇の花（<see cref="FloraMat"/>）と同じシェーダー。
        /// canopy は大きな木の枝先で、木漏れ日の抜けを広く取り、揺れを小さくする
        /// </summary>
        static Material MeadowMat(bool canopy)
        {
            var name = canopy ? "VillageCanopy" : "VillageMeadow";
            var path = Materials + name + ".mat";
            var shader = Shader.Find("HalfAware/Foliage");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.shader != shader) m.shader = shader;
            m.SetTexture("_BaseMap", Picture("VillageMeadow.png", true));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Wrap", 0.45f);
            m.SetFloat("_Glow", 0.28f);
            m.SetFloat("_Shade", canopy ? 0.55f : 0.5f);
            m.SetFloat("_SkyLift", 0.7f);
            m.SetFloat("_Sway", canopy ? 0.05f : 0.08f);
            m.SetFloat("_SwayRate", canopy ? 0.9f : 1.4f);
            m.SetFloat("_DappleScale", canopy ? 2.4f : 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- 札 -------------------------------------------------------------------------

        /// <summary>札の入れ物。根からの高さを uv1 に持ち、法線を上へ倒す</summary>
        static Bank WildBank() { return new Bank { Texel = 1f, Rooted = true, CardLift = 1.4f }; }

        static void WildCard(Bank f, Wild k, Vector3 root, Vector3 across, Vector3 up, bool flip = false)
        {
            Vector2 min, max;
            WildUv(k, out min, out max);
            if (flip)
            {
                var x = min.x;
                min.x = max.x;
                max.x = x;
            }
            f.AtlasCard(root, across, up, min, max);
        }

        /// <summary>株を一つ。背を渡し、幅は絵の縦横の比から取る。cards 枚の札を交差させる</summary>
        static void Tuft(Bank f, Wild k, Vector3 foot, float high, float yaw, int cards = 2, float widen = 1f)
        {
            f.RootFixed = null;
            f.RootY = foot.y;
            f.RootHigh = high;
            f.CardLift = 1.4f;
            var half = high * WildAspect(k) * 0.5f * widen;
            for (var c = 0; c < cards; c++)
            {
                var a = (yaw + 180f * c / cards) * Mathf.Deg2Rad;
                WildCard(f, k, foot + Vector3.down * 0.03f, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * half, Vector3.up * high, c % 2 == 1);
            }
        }

        // ---- 生け垣の葉 -----------------------------------------------------------------

        static Wild ShrubLeaf(Shrub s)
        {
            return s == Shrub.Yew ? Wild.YewFringe : s == Shrub.Beech ? Wild.BeechFringe : s == Shrub.Privet ? Wild.PrivetFringe : Wild.ThornFringe;
        }

        static Wild Panel(Wild fringe)
        {
            return fringe == Wild.YewFringe ? Wild.YewPanel : fringe == Wild.BeechFringe ? Wild.BeechPanel : fringe == Wild.PrivetFringe ? Wild.PrivetPanel : Wild.ThornPanel;
        }

        /// <summary>
        /// 生け垣の葉の外皮。両の面に、上端を少し外へ開いた葉の札を下から重ね、頭には刈り残しの枝先を二列立てる。
        /// high は箱の頭の高さ、tidy は刈り込みの強さ（1 なら枝先を短く、0 なら伸び放題）
        /// </summary>
        static void Leafage(Banks b, Wild k, Vector3 from, Vector3 to, float y0, float high, float thick, int seed, float tidy, float piece = 1.15f)
        {
            var run = to - from;
            run.y = 0f;
            var len = run.magnitude;
            if (len < 0.3f) return;
            var dir = run / len;
            var side = Vector3.Cross(Vector3.up, dir);
            var f = b.Leaf;
            f.CardLift = 0.35f;
            var n = Mathf.Max(1, Mathf.RoundToInt(len / piece));
            var step = len / n;
            var half = step * 0.62f;
            var rows = Mathf.Max(1, Mathf.RoundToInt((high - y0) / 0.62f));
            var tall = (high - y0) / rows;
            for (var i = 0; i < n; i++)
            {
                var at = from + dir * (step * (i + 0.5f));
                at.y = from.y;
                foreach (var s in new[] { -1f, 1f })
                    for (var r = 0; r < rows; r++)
                    {
                        var h = seed * 31 + i * 7 + r * 3 + (s > 0f ? 1 : 0);
                        var shift = dir * ((Hash(h, 1) - 0.5f) * step * 0.5f);
                        var root = at + shift + side * (s * (thick * 0.5f + 0.015f)) + Vector3.up * (y0 + r * tall - 0.04f);
                        var up = Vector3.up * (tall * (1.22f + Hash(h, 2) * 0.22f)) + side * (s * (0.05f + 0.10f * Hash(h, 3)));
                        // 根元の列ほど陰る
                        f.RootFixed = new Vector2(0.25f, Mathf.Lerp(0.42f, 1f, (r + 0.8f) / rows));
                        WildCard(f, Panel(k), root, dir * (-s * half * 1.12f), up, Hash(h, 4) > 0.5f);
                    }
                // 頭
                f.CardLift = 1.6f;
                foreach (var s in new[] { -1f, 1f })
                {
                    var h = seed * 37 + i * 5 + (s > 0f ? 2 : 0);
                    var tip = Mathf.Lerp(0.62f, 0.30f, tidy) * (0.75f + Hash(h, 5) * 0.5f);
                    var root = at + dir * ((Hash(h, 6) - 0.5f) * step) + side * (s * thick * 0.27f) + Vector3.up * (high - 0.10f);
                    f.RootFixed = new Vector2(0.4f, 1f);
                    WildCard(f, k, root, dir * half, Vector3.up * tip + side * (s * 0.07f), Hash(h, 7) > 0.5f);
                }
                f.CardLift = 0.35f;
            }
            f.RootFixed = null;
            f.CardLift = 1.4f;
        }

        /// <summary>野石の塀のつた・苔・根元の羊歯。塀の両の面に、間を不揃いに</summary>
        static void Creep(Banks b, Vector3 from, Vector3 to, float high, float thick)
        {
            var run = to - from;
            run.y = 0f;
            var len = run.magnitude;
            if (len < 1.5f) return;
            var dir = run / len;
            var side = Vector3.Cross(Vector3.up, dir);
            var f = b.Leaf;
            var seed = (int)(from.x * 13f + from.z * 7f);
            var n = Mathf.RoundToInt(len / 1.5f);
            for (var i = 0; i < n; i++)
                foreach (var s in new[] { -1f, 1f })
                {
                    var h = seed + i * 11 + (s > 0f ? 5 : 0);
                    var at = from + dir * (len * (i + Hash(h, 1)) / n) + side * (s * (thick * 0.5f + 0.08f));
                    var pick = Hash(h, 2);
                    f.CardLift = 0.3f;
                    f.RootFixed = new Vector2(0.05f, 0.85f);
                    if (pick < 0.22f)
                    {
                        var tall = high * (0.8f + Hash(h, 3) * 0.45f);
                        WildCard(f, Wild.IvySheet, at, dir * (-s * (0.5f + Hash(h, 4) * 0.35f)), Vector3.up * tall - side * (s * 0.07f), Hash(h, 5) > 0.5f);
                    }
                    else if (pick < 0.62f)
                        WildCard(f, Wild.Moss, at + Vector3.up * (high * (0.45f + Hash(h, 3) * 0.3f)) - side * (s * 0.045f), dir * (-s * (0.4f + Hash(h, 4) * 0.3f)), Vector3.up * 0.42f, Hash(h, 5) > 0.5f);
                    else if (pick < 0.8f)
                        Tuft(f, Wild.Fern, at + side * (s * 0.1f), 0.45f + Hash(h, 3) * 0.25f, Hash(h, 4) * 180f, 2);
                }
            f.RootFixed = null;
            f.CardLift = 1.4f;
        }

        // ---- 道ばた ---------------------------------------------------------------------

        /// <summary>草を生やさない所。(西, 東, 側（北 1・南 -1）, 奥行き（路肩の縁からここまで空ける。1.1 で路肩ぜんぶ）)</summary>
        static IEnumerable<Vector4> Mown()
        {
            foreach (var g in GravelPools) yield return new Vector4(g.x - g.z * 0.95f, g.x + g.z * 0.95f, g.y, 1.2f);
            yield return new Vector4(PhoneBoxAt.x - 0.75f, PhoneBoxAt.x + 0.75f, -1f, 1.2f);
            yield return new Vector4(PostBoxAt.x - 0.4f, PostBoxAt.x + 0.4f, -1f, 1.2f);
            yield return new Vector4(-59.1f, -57.9f, 1f, 0.9f);
            yield return new Vector4(GreenWest + 0.2f, GreenEast - 0.1f, -1f, 1.2f);
            yield return new Vector4(MeadowGateWest - 0.2f, MeadowGateEast + 0.2f, -1f, 1.2f);
            yield return new Vector4(-21.1f, -19.7f, 1f, 0.8f);
            yield return new Vector4(BenchAt.x - 1.1f, BenchAt.x + 1.1f, -1f, 0.75f);
            yield return new Vector4(FingerpostAt.x - 0.2f, FingerpostAt.x + 0.2f, 1f, 0.6f);
            yield return new Vector4(ParkedCarAt.x - 2.5f, ParkedCarAt.x + 2.5f, 1f, 0.7f);
            yield return new Vector4(DriveCarAt.x - 2.9f, DriveCarAt.x + 2.9f, 1f, 0.75f);
        }

        /// <summary>路肩の草むら。depth は路面の縁からの隔たり。空ける所なら置かない</summary>
        static bool Growable(List<Vector4> mown, float x, float side, float depth)
        {
            foreach (var m in mown)
                if (m.z == side && x > m.x && x < m.y && depth < m.w) return false;
            return true;
        }

        /// <summary>
        /// 道ばたの草むらと野花。路面の縁は短く、垣の根元は背を高く。村の外（<see cref="VillageWest"/> より西）は刈らないので一回り高く、
        /// 麦畑の縁にケシを混ぜる。花は種類ごとに数 m の群れにする（一株ずつ混ぜると点の雑音に見える）
        /// </summary>
        static void Verges(Banks b)
        {
            var f = b.Leaf;
            var mown = new List<Vector4>(Mown());
            foreach (var side in new[] { 1f, -1f })
            {
                var i = 0;
                var tag = side > 0f ? 700 : 730;
                for (var x = -120f; x < ChurchYardWest - 1.0f; x += 0.46f, i++)
                {
                    var wild = x < VillageWest ? 1f : x > PlotEast ? 0.7f : 0f;
                    var at = x + (Hash(tag, i) - 0.5f) * 0.3f;
                    // 路面の縁。短い草
                    var d = 0.10f + Hash(tag + 1, i) * 0.12f;
                    if (Growable(mown, at, side, d))
                        Tuft(f, Hash(tag + 2, i) < 0.72f ? Wild.GrassTuft : Wild.Clover, new Vector3(at, 0f, side * (RoadHalf + d)),
                            (0.15f + Hash(tag + 3, i) * 0.12f) * (1f + wild * 0.5f), Hash(tag + 4, i) * 60f - 30f, 2);
                    // 路肩の中ほど
                    d = 0.45f + Hash(tag + 5, i) * 0.2f;
                    if (i % 5 != 0 && Growable(mown, at, side, d))
                    {
                        var drift = Mathf.PerlinNoise(at * 0.21f + 5f, side * 3f + 11f);
                        var low = drift < 0.36f ? Wild.Daisies : drift < 0.44f ? Wild.Clover : drift < 0.60f ? Wild.GrassTuft : drift < 0.68f ? Wild.Buttercups : Wild.GrassSeed;
                        Tuft(f, low, new Vector3(at, 0f, side * (RoadHalf + d)), (0.24f + Hash(tag + 6, i) * 0.14f) * (1f + wild * 0.6f), Hash(tag + 7, i) * 180f, 2);
                    }
                    // 垣の根元。背の高い草と野花の群れ
                    d = 0.85f + Hash(tag + 8, i) * 0.18f;
                    if (!Growable(mown, at, side, d)) continue;
                    var foot = new Vector3(at, 0f, side * (RoadHalf + d));
                    var band = Mathf.PerlinNoise(at * 0.13f + 31f, side * 5f + 3f);
                    var odd = Hash(tag + 9, i);
                    var tall = 0.8f + Hash(tag + 10, i) * 0.4f;
                    var yaw = Hash(tag + 11, i) * 180f;
                    var kind = Wild.GrassTall;
                    var high = 0.62f;
                    if (wild > 0.9f && odd < 0.42f) { kind = Wild.Poppies; high = 0.55f; }
                    else if (band < 0.33f && odd < 0.6f) { kind = Wild.Willowherb; high = 1.15f; }
                    else if (band < 0.42f && odd < 0.5f) { kind = Wild.Bracken; high = 0.62f; }
                    else if (band < 0.52f && odd < 0.5f) { kind = Wild.Parsley; high = 0.95f; }
                    else if (band < 0.60f && odd < 0.5f) { kind = Wild.Nettle; high = 0.6f; }
                    else if (band < 0.70f && odd < 0.55f) { kind = Wild.Meadowsweet; high = 0.95f; }
                    else if (odd < 0.12f) { kind = Wild.Thistle; high = 0.9f; }
                    else if (odd < 0.22f) { kind = Wild.Dock; high = 0.45f; }
                    else if (odd < 0.34f) { kind = Wild.Harebells; high = 0.4f; }
                    Tuft(f, kind, foot, high * tall * (1f + wild * 0.2f), yaw, 2);
                    // 花の株の足元は草で埋める
                    if (kind != Wild.GrassTall && i % 2 == 0)
                        Tuft(f, Wild.GrassSeed, foot + new Vector3(0.2f, 0f, -side * 0.12f), 0.36f * tall, yaw + 40f, 2);
                }
            }

            // 道の真ん中の草の筋。車の腹に擦れて短い
            var j = 0;
            for (var x = -118f; x < LaneEast + 8f; x += 0.7f, j++)
            {
                if (Hash(761, j) < 0.22f) continue;
                Tuft(f, Hash(762, j) < 0.8f ? Wild.GrassTuft : Wild.Clover, new Vector3(x + Hash(763, j) * 0.3f, 0.01f, (Hash(764, j) - 0.5f) * 0.34f),
                    0.09f + Hash(765, j) * 0.07f, Hash(766, j) * 50f - 25f, 2);
            }

            // フットパス。両脇の生け垣の根に羊歯と草
            for (var k = 0; k < 44; k++)
            {
                var s = k % 2 == 0 ? 1f : -1f;
                var z = NorthEdge + 1.2f + k * 0.68f;
                var x = (PlotAEast + PlotBWest) * 0.5f + s * (0.42f + Hash(771, k) * 0.1f);
                var pick = Hash(772, k);
                Tuft(f, pick < 0.3f ? Wild.Fern : pick < 0.5f ? Wild.Nettle : Wild.GrassTuft, new Vector3(x, 0f, z), 0.26f + Hash(773, k) * 0.22f, Hash(774, k) * 180f);
            }
        }

        // ---- 放牧地 ---------------------------------------------------------------------

        /// <summary>放牧地の草の株と、草を食む羊、干し草の玉、水桶。路地の東の低い野石の塀の向こうに見える</summary>
        static void PastureLife(Banks b)
        {
            var f = b.Leaf;
            foreach (var r in new[] { new Vector4(PlotEast + 1.0f, 27f, NorthEdge + 1.3f, 40f), new Vector4(PlotDEast + 1.2f, 38f, -17f, -NorthEdge - 1.2f) })
            {
                var seed = r.z > 0f ? 801 : 821;
                var count = (int)((r.y - r.x) * (r.w - r.z) * 0.34f);
                for (var i = 0; i < count; i++)
                {
                    var at = new Vector3(Mathf.Lerp(r.x, r.y, Hash(seed, i)), 0f, Mathf.Lerp(r.z, r.w, Hash(seed + 1, i)));
                    var patch = Mathf.PerlinNoise(at.x * 0.16f + 7f, at.z * 0.16f + 19f);
                    var pick = Hash(seed + 2, i);
                    var k = patch < 0.35f ? (pick < 0.6f ? Wild.Rush : Wild.GrassTall) : patch > 0.62f ? (pick < 0.5f ? Wild.Buttercups : Wild.GrassSeed)
                        : pick < 0.07f ? Wild.Thistle : pick < 0.6f ? Wild.GrassTuft : Wild.GrassSeed;
                    Tuft(f, k, at, (k == Wild.Thistle ? 0.8f : k == Wild.GrassTall ? 0.5f : 0.28f) * (0.8f + Hash(seed + 3, i) * 0.5f), Hash(seed + 4, i) * 180f);
                }
            }
            var flock = new[]
            {
                // 塀（頭まで 1.05 m）越しに体まで見える隔たりに置く
                new Vector4(12.5f, 10.6f, 200f, 1f), new Vector4(14.6f, 13.0f, 150f, 1f), new Vector4(17.4f, 11.2f, 95f, 0f), new Vector4(20.2f, 14.8f, 240f, 1f),
                new Vector4(15.6f, 16.5f, 20f, 1f), new Vector4(22.5f, 11.0f, 310f, 1f), new Vector4(18.3f, 11.9f, 175f, 2f),
                new Vector4(6.6f, -12.4f, 60f, 1f), new Vector4(9.8f, -11.2f, 340f, 0f), new Vector4(12.4f, -14.6f, 130f, 1f), new Vector4(17.5f, -12.2f, 280f, 1f), new Vector4(10.6f, -12.0f, 20f, 2f),
                new Vector4(15.0f, -16.0f, 75f, 1f), new Vector4(21.6f, -14.4f, 200f, 1f),
            };
            for (var i = 0; i < flock.Length; i++) Sheep(b, new Vector3(flock[i].x, 0f, flock[i].y), flock[i].z, (int)flock[i].w, i);

            // 干し草の玉と水桶
            foreach (var h in new[] { new Vector3(23.5f, 17.5f, 25f), new Vector3(21.4f, 19.6f, 70f), new Vector3(24.8f, -12.6f, 110f), new Vector3(20.0f, -14.0f, 40f) })
            {
                var rot = Quaternion.Euler(0f, h.z, 0f) * Quaternion.Euler(90f, 0f, 0f);
                var c = new Vector3(h.x, 0.66f, h.y);
                TintPrism(b.Swatch, c - rot * Vector3.up * 0.6f, 0.7f, 1.2f, 12, rot, SwSeed);
                TintPrism(b.Swatch, c + rot * Vector3.up * 0.6f, 0.7f, 1.2f, 12, rot * Quaternion.Euler(180f, 0f, 0f), SwSeed);
            }
            foreach (var t in new[] { new Vector3(9.4f, 5.6f, 0f), new Vector3(1.4f, -5.4f, 0f) })
            {
                var c = new Vector3(t.x, 0f, t.y);
                foreach (var dz in new[] { -0.24f, 0.24f })
                    Tint(b.Swatch, c + new Vector3(0f, 0.26f, dz), new Vector3(1.5f, 0.52f, 0.05f), Quaternion.identity, SwGalv);
                foreach (var dx in new[] { -0.74f, 0.74f })
                    Tint(b.Swatch, c + new Vector3(dx, 0.26f, 0f), new Vector3(0.05f, 0.52f, 0.52f), Quaternion.identity, SwGalv);
                b.Water.FaceY(0.43f, c.x - 0.72f, c.x + 0.72f, c.z - 0.22f, c.z + 0.22f, 1);
            }
        }

        /// <summary>羊を一頭。毛の玉に黒い顔と脚。pose は 0 なら顔を上げ、1 なら草を食み、2 なら子羊（一回り小さく顔を上げる）</summary>
        static void Sheep(Banks b, Vector3 at, float yaw, int pose, int seed)
        {
            var s = pose == 2 ? 0.62f : 0.95f + Hash(841, seed) * 0.12f;
            var q = Quaternion.Euler(0f, yaw, 0f);
            System.Func<float, float, float, Vector3> P = (x, y, z) => at + q * new Vector3(x * s, y * s, z * s);
            Blob(b.Swatch, P(0f, 0.62f, 0f), new Vector3(0.31f, 0.30f, 0.52f) * s, q, SwWool);
            Blob(b.Swatch, P(0f, 0.72f, 0.36f), new Vector3(0.22f, 0.24f, 0.26f) * s, q, SwWool);
            var graze = pose == 1;
            var head = graze ? P(0f, 0.24f, 0.74f) : P(0f, 0.90f, 0.66f);
            var neck = P(0f, 0.72f, 0.5f);
            Blob(b.Swatch, Vector3.Lerp(neck, head, 0.45f), new Vector3(0.15f, 0.15f, 0.22f) * s, q * Quaternion.Euler(graze ? 58f : -42f, 0f, 0f), SwWool);
            var hq = q * Quaternion.Euler(graze ? 62f : 14f, (Hash(843, seed) - 0.5f) * 40f, 0f);
            Blob(b.Swatch, head, new Vector3(0.085f, 0.10f, 0.17f) * s, hq, SwBlack);
            foreach (var e in new[] { -1f, 1f })
                Tint(b.Swatch, head + hq * new Vector3(e * 0.13f, 0.05f, -0.09f) * s, new Vector3(0.12f, 0.025f, 0.06f) * s, hq * Quaternion.Euler(0f, 0f, e * -18f), SwBlack);
            foreach (var lx in new[] { -0.15f, 0.15f })
                foreach (var lz in new[] { -0.32f, 0.30f })
                    Tint(b.Swatch, P(lx, 0.19f, lz), new Vector3(0.07f, 0.40f, 0.07f) * s, q, SwBlack);
        }

        /// <summary>角の丸い塊。横 8・縦 5 の楕円体を色の升で塗る</summary>
        static void Blob(Bank b, Vector3 c, Vector3 r, Quaternion q, int swatch)
        {
            const int around = 8;
            const int up = 5;
            System.Func<int, int, Vector3> at = (i, j) =>
            {
                var a = Mathf.PI * 2f * i / around;
                var t = Mathf.PI * j / up;
                return new Vector3(Mathf.Cos(a) * Mathf.Sin(t) * r.x, -Mathf.Cos(t) * r.y, Mathf.Sin(a) * Mathf.Sin(t) * r.z);
            };
            for (var j = 0; j < up; j++)
                for (var i = 0; i < around; i++)
                {
                    Vector3 p0 = at(i, j), p1 = at(i + 1, j), p2 = at(i + 1, j + 1), p3 = at(i, j + 1);
                    TintFace(b, c + q * p0, c + q * p1, c + q * p2, c + q * p3, q * (p0 + p1 + p2 + p3), swatch);
                }
        }

        // ---- 大きな木 -------------------------------------------------------------------

        /// <summary>
        /// 枝を張った木を一本。先の細る幹から枝を出し、枝の先ごとに葉の塊を置く。塊の面に葉の札を外へ向けて貼り、
        /// 塊の下と内ほど暗くする（uv1 の割合を陰りに使う）。high は木の背、wide は樹冠の幅
        /// </summary>
        static void BroadTree(Banks b, Bank leaf, Vector3 at, float high, float wide, Wild spray, int seed, float bare = 0.26f)
        {
            var fork = at + new Vector3((Hash(seed, 1) - 0.5f) * 0.5f, high * (bare + 0.08f), (Hash(seed, 2) - 0.5f) * 0.5f);
            var girth = high * 0.036f;
            Limb(b.Bark, at + Vector3.down * 0.1f, fork, girth * 1.35f, girth * 0.8f, 7);
            // 根の張り出し
            for (var i = 0; i < 4; i++)
            {
                var a = Mathf.PI * 0.5f * i + Hash(seed, 3) * 2f;
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Limb(b.Bark, at + o * girth * 2.4f + Vector3.down * 0.05f, at + o * girth * 0.7f + Vector3.up * high * 0.07f, girth * 0.35f, girth * 0.5f, 5);
            }
            var middle = at + Vector3.up * (high * (bare + 1f) * 0.5f);
            var ry = high * (1f - bare) * 0.5f;
            const int clumps = 9;
            for (var i = 0; i < clumps; i++)
            {
                Vector3 c;
                float r;
                if (i == 0) { c = middle + Vector3.up * ry * 0.55f; r = wide * 0.27f; }
                else
                {
                    var a = Mathf.PI * 2f * (i - 1) / (clumps - 1) * 2f + Hash(seed + 5, i) * 0.7f;
                    var ring = i <= 4 ? 0.30f : 0.24f;
                    var y = i <= 4 ? -0.34f + Hash(seed + 6, i) * 0.26f : 0.12f + Hash(seed + 6, i) * 0.34f;
                    c = middle + new Vector3(Mathf.Cos(a) * wide * ring, ry * y, Mathf.Sin(a) * wide * ring);
                    r = wide * (0.20f + Hash(seed + 7, i) * 0.06f);
                }
                Limb(b.Bark, fork + Vector3.down * 0.1f, c, girth * 0.55f, girth * 0.16f, 5);
                Shell(leaf, c, new Vector3(r, r * 0.82f, r), spray, 13, r * 1.28f, seed * 17 + i, Mathf.InverseLerp(at.y + high * bare, at.y + high, c.y));
            }
        }

        /// <summary>
        /// 楕円体の面に葉の札を外へ向けて並べる。lift は樹冠の中の高さの割合（下の塊ほど暗く）。
        /// 札は面に接し、向きは球の面に均して散らす。法線は札の面（外）のまま
        /// </summary>
        static void Shell(Bank f, Vector3 c, Vector3 r, Wild k, int count, float size, int seed, float lift)
        {
            f.CardLift = 0.12f;
            var golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (var i = 0; i < count; i++)
            {
                var y = 1f - 2f * (i + 0.5f) / count;
                var a = golden * i + Hash(seed, 0) * 6.28f;
                var w = Mathf.Sqrt(1f - y * y);
                var n = new Vector3(Mathf.Cos(a) * w, y, Mathf.Sin(a) * w);
                var level = Mathf.Abs(n.y) > 0.92f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized;
                var up = Vector3.Cross(n, level).normalized;
                var roll = Quaternion.AngleAxis((Hash(seed + 1, i) - 0.5f) * 90f, n);
                // 面に貼り付けず、少し寝かせて縁を崩す
                var tilt = Quaternion.AngleAxis((Hash(seed + 2, i) - 0.5f) * 50f, level);
                var s = size * (0.8f + Hash(seed + 3, i) * 0.4f);
                var across = roll * tilt * level * (s * 0.5f * Mathf.Min(WildAspect(k), 1.4f));
                var rise = roll * tilt * up * s;
                f.RootFixed = new Vector2(0.6f, Mathf.Clamp01(0.30f + 0.38f * lift + 0.34f * (y * 0.5f + 0.5f)));
                WildCard(f, k, c + Vector3.Scale(n, r) * 0.8f - rise * 0.5f, across, rise, Hash(seed + 4, i) > 0.5f);
            }
            f.RootFixed = null;
            f.CardLift = 1.4f;
        }

        /// <summary>先の細る枝。a から c へ、半径を r0 から r1 へ</summary>
        static void Limb(Bank b, Vector3 a, Vector3 c, float r0, float r1, int sides)
        {
            var dir = (c - a).normalized;
            var x = Mathf.Abs(dir.y) > 0.9f ? Vector3.Cross(dir, Vector3.forward).normalized : Vector3.Cross(dir, Vector3.up).normalized;
            var y = Vector3.Cross(dir, x);
            for (var i = 0; i < sides; i++)
            {
                var a0 = Mathf.PI * 2f * i / sides;
                var a1 = Mathf.PI * 2f * (i + 1) / sides;
                var n0 = x * Mathf.Cos(a0) + y * Mathf.Sin(a0);
                var n1 = x * Mathf.Cos(a1) + y * Mathf.Sin(a1);
                Face(b, a + n0 * r0, a + n1 * r0, c + n1 * r1, c + n0 * r1, n0 + n1);
            }
        }

        /// <summary>
        /// 路地沿いの木。(x, z, 背, 樹冠の幅)。白いパラソルと似た日除けの見通し（<see cref="PeekGardens"/>）を塞がない所に立てる。
        /// 庭の北西の樺は、場面 10 で向き直る片割れの頭の真上（目から見て z 24）を避けて z 31.5 に立てる。
        /// 東の二本は低い朝日の側なので影を落とさない（落とすと庭ぜんたいが陰に入る）
        /// </summary>
        static void LaneTrees(Banks b)
        {
            BroadTree(b, b.Canopy, new Vector3(-65.6f, 0f, 8.0f), 9.4f, 8.2f, Wild.OakSpray, 901);
            BroadTree(b, b.Canopy, new Vector3(-59.6f, 0f, -8.6f), 6.8f, 5.2f, Wild.RowanSpray, 911);
            BroadTree(b, b.Canopy, new Vector3(-55.0f, 0f, 9.4f), 8.4f, 5.4f, Wild.BirchSpray, 921, 0.32f);
            BroadTree(b, b.Canopy, new Vector3(-22.0f, 0f, -11.8f), 8.6f, 7.4f, Wild.OakSpray, 931);
            BroadTree(b, b.Canopy, new Vector3(-33.0f, 0f, -17.2f), 8.0f, 6.6f, Wild.OakSpray, 941);
            BroadTree(b, b.Canopy, new Vector3(-28.6f, 0f, 31.5f), 7.6f, 5.2f, Wild.BirchSpray, 951, 0.3f);
            BroadTree(b, b.Leaf, new Vector3(22.5f, 0f, -7.4f), 8.4f, 7.4f, Wild.OakSpray, 961);
            BroadTree(b, b.Leaf, new Vector3(16.8f, -0.9f, 19.5f), 7.4f, 5.6f, Wild.RowanSpray, 971, 0.2f);
            BroadTree(b, b.Leaf, new Vector3(1.0f, 0f, -14.5f), 8.2f, 7.0f, Wild.OakSpray, 981);
        }

        // ---- 壁のつた ---------------------------------------------------------------------

        /// <summary>
        /// 家の妻壁を覆うつた。(壁の x, 芯の z, 半幅, 背, 壁の外の向き)。窓の抜けを避ける
        /// </summary>
        static void WallIvies(Banks b)
        {
            var f = b.Leaf;
            foreach (var w in new[]
            {
                new[] { -42.0f, 14.0f, 1.0f, 5.0f, -1f }, new[] { -42.0f, 7.4f, 0.75f, 3.4f, -1f },
                new[] { -22.2f, 7.0f, 0.75f, 2.7f, -1f }, new[] { -22.2f, 10.6f, 0.9f, 3.0f, -1f },
                new[] { -42.4f, -12.2f, 0.95f, 4.8f, 1f }, new[] { -42.4f, -8.4f, 0.8f, 3.2f, 1f },
                new[] { -16.6f, -7.3f, 0.65f, 2.6f, -1f }, new[] { -16.6f, -11.0f, 0.75f, 2.7f, -1f },
            })
            {
                f.CardLift = 0.25f;
                // 二枚を少しずらして重ね、縁を崩す
                for (var i = 0; i < 2; i++)
                {
                    f.RootFixed = new Vector2(0.06f, i == 0 ? 0.75f : 1f);
                    WildCard(f, Wild.IvySheet, new Vector3(w[0] + w[4] * (0.05f + i * 0.05f), -0.05f, w[1] + (i == 0 ? 0f : 0.3f * w[2])),
                        new Vector3(0f, 0f, -w[4] * w[2] * (i == 0 ? 1f : 0.7f)), Vector3.up * w[3] * (i == 0 ? 1f : 0.74f), i == 1);
                }
            }
            f.RootFixed = null;
            f.CardLift = 1.4f;
        }

        // ---- 道ばたの暮らしの物 -------------------------------------------------------------

        /// <summary>
        /// 家の前と道ばたの暮らしの物。戸口の長靴と牛乳瓶、壁ぎわの薪の山、雨水の樽、卵の無人の売り台、凍結防止の砂の箱
        /// </summary>
        static void LaneLife(Banks b)
        {
            // 戸口。長靴二足と牛乳瓶（家 A の翼・家 B・家 D）
            Boots(b, new Vector3(-33.1f, 0.1f, 7.9f), 190f, SwSage);
            Boots(b, new Vector3(-16.95f, 0.02f, 5.9f), 170f, SwNavy);
            Bottles(b, new Vector3(-18.3f, 0.02f, 5.85f), 3);
            Bottles(b, new Vector3(-9.95f, 0.1f, -6.2f), 2);
            Boots(b, new Vector3(-11.35f, 0.1f, -6.15f), 10f, SwBarrow);

            // 薪の山。家 D の正面の壁ぎわと、家 A の本体の東の壁
            LogStack(b, new Vector3(-13.9f, 0f, -6.38f), Vector3.right, 1.5f, 5, 851);
            LogStack(b, new Vector3(-35.1f, 0f, 7.5f), Vector3.forward, 1.3f, 6, 853);

            // 雨水の樽。竪樋の下
            foreach (var at in new[] { new Vector3(-21.75f, 0f, 5.75f), new Vector3(-6.05f, 0f, -6.2f) })
            {
                TintPrism(b.Swatch, at, 0.25f, 0.42f, 10, Quaternion.identity, SwBarrow, 0.29f, false);
                TintPrism(b.Swatch, at + Vector3.up * 0.42f, 0.29f, 0.42f, 10, Quaternion.identity, SwBarrow, 0.25f);
                foreach (var y in new[] { 0.14f, 0.40f, 0.68f })
                    TintPrism(b.Swatch, at + Vector3.up * y, 0.298f, 0.035f, 10, Quaternion.identity, SwBlack, -1f, false);
            }

            // 卵と瓶詰めの売り台。家 B の木戸の西の路肩に、生け垣へ寄せて置く。お金は缶へ入れる
            var stall = new Vector3(-20.4f, 0f, 3.12f);
            Tint(b.Swatch, stall + Vector3.up * 0.72f, new Vector3(1.05f, 0.05f, 0.46f), Quaternion.identity, SwSilver);
            foreach (var dx in new[] { -0.46f, 0.46f })
                foreach (var dz in new[] { -0.18f, 0.18f })
                    Tint(b.Swatch, stall + new Vector3(dx, 0.36f, dz), new Vector3(0.06f, 0.72f, 0.06f), Quaternion.identity, SwSilver);
            Tint(b.Swatch, stall + Vector3.up * 0.24f, new Vector3(0.95f, 0.04f, 0.38f), Quaternion.identity, SwSilver);
            foreach (var dx in new[] { -0.5f, 0.5f })
                Tint(b.Swatch, stall + new Vector3(dx, 1.02f, 0.2f), new Vector3(0.05f, 0.6f, 0.05f), Quaternion.identity, SwSilver);
            Awning(b, stall + new Vector3(0f, 1.32f, 0.22f), 1.2f, 0.44f);
            Tint(b.Swatch, stall + new Vector3(0f, 1.12f, 0.2f), new Vector3(0.74f, 0.2f, 0.025f), Quaternion.identity, SwCanvas);
            for (var i = 0; i < 3; i++)
                Tint(b.Swatch, stall + new Vector3(-0.32f + i * 0.02f, 0.785f + i * 0.07f, 0f), new Vector3(0.30f, 0.065f, 0.12f), Quaternion.Euler(0f, i * 9f, 0f), i == 1 ? SwPink : SwBlueGrey);
            for (var i = 0; i < 5; i++)
            {
                var at = stall + new Vector3(-0.02f + (i % 3) * 0.13f, 0.745f, i < 3 ? 0.06f : -0.08f);
                TintPrism(b.Swatch, at, 0.045f, 0.11f, 7, Quaternion.identity, i % 2 == 0 ? SwOxblood : SwOchre);
                TintPrism(b.Swatch, at + Vector3.up * 0.11f, 0.048f, 0.025f, 7, Quaternion.identity, SwWhite);
            }
            TintPrism(b.Swatch, stall + new Vector3(0.40f, 0.745f, -0.04f), 0.05f, 0.13f, 8, Quaternion.identity, SwRed);
            // 台の下の段。野菜の木箱
            Tint(b.Swatch, stall + new Vector3(-0.22f, 0.33f, 0f), new Vector3(0.42f, 0.14f, 0.3f), Quaternion.identity, SwLogEnd);
            for (var i = 0; i < 6; i++)
                Blob(b.Swatch, stall + new Vector3(-0.36f + (i % 3) * 0.14f, 0.42f, -0.07f + (i / 3) * 0.13f), Vector3.one * 0.065f, Quaternion.identity, i % 2 == 0 ? SwPlastic : SwToyRed);

            // 凍結防止の砂の箱。村の入り口の北の生け垣の前
            var grit = new Vector3(-58.5f, 0f, 3.02f);
            Tint(b.Swatch, grit + Vector3.up * 0.30f, new Vector3(0.95f, 0.60f, 0.55f), Quaternion.identity, SwBarrow);
            Tint(b.Swatch, grit + new Vector3(0f, 0.66f, 0f), new Vector3(1.02f, 0.10f, 0.64f), Quaternion.Euler(7f, 0f, 0f), SwBarrow);
            Tint(b.Swatch, grit + new Vector3(0f, 0.03f, 0f), new Vector3(0.99f, 0.06f, 0.59f), Quaternion.identity, SwBlack);
        }

        /// <summary>
        /// 売り台の縞の日除け。at は奥の縁の真ん中で、道（南）へ下がる。真ん中をたるませ、手前の縁に三角の垂れを並べる。
        /// 目の高さより低く、道から見下ろされるので、無地の一枚の板では赤い四角にしか見えない
        /// </summary>
        static void Awning(Banks b, Vector3 at, float wide, float deep)
        {
            const int stripes = 7;
            const int rows = 3;
            var step = wide / stripes;
            // 奥の縁から手前の縁までの高さ。まっすぐ下がる線から、真ん中を 5 cm 沈める
            System.Func<int, int, Vector3> p = (i, j) =>
            {
                var t = j / (float)rows;
                var side = Mathf.Abs(i / (float)stripes * 2f - 1f);
                var sag = 0.05f * Mathf.Sin(t * Mathf.PI) + 0.03f * t * (1f - side * side);
                return at + new Vector3(i * step - wide * 0.5f, -0.16f * t - sag, -deep * t);
            };
            for (var i = 0; i < stripes; i++)
            {
                var colour = i % 2 == 0 ? SwOxblood : SwCanvas;
                for (var j = 0; j < rows; j++)
                    foreach (var up in new[] { Vector3.up, Vector3.down })
                        TintFace(b.Swatch, p(i, j), p(i + 1, j), p(i + 1, j + 1), p(i, j + 1), up, colour);
                var l = p(i, rows);
                var r = p(i + 1, rows);
                var tip = (l + r) * 0.5f + Vector3.down * 0.13f;
                foreach (var way in new[] { Vector3.back, Vector3.forward })
                    TintFace(b.Swatch, l, r, tip, tip, way, colour);
            }
            // 手前の縁を支える細い棒と、奥の柱へ渡す腕
            foreach (var s in new[] { -1f, 1f })
                Beam(b.Boards, at + new Vector3(s * 0.5f, -0.30f, 0f), at + new Vector3(s * 0.5f, -0.20f, -deep + 0.03f), 0.035f, 0.035f);
        }

        static void Boots(Banks b, Vector3 at, float yaw, int colour)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            foreach (var s in new[] { -1f, 1f })
            {
                var t = q * Quaternion.Euler(0f, s * 7f, 0f);
                var foot = at + q * new Vector3(s * 0.075f, 0f, s * 0.02f);
                Tint(b.Swatch, foot + t * new Vector3(0f, 0.05f, 0.05f), new Vector3(0.105f, 0.10f, 0.27f), t, colour);
                Tint(b.Swatch, foot + t * new Vector3(0f, 0.20f, -0.03f), new Vector3(0.115f, 0.28f, 0.125f), t, colour);
                Tint(b.Swatch, foot + t * new Vector3(0f, 0.01f, 0.05f), new Vector3(0.115f, 0.025f, 0.285f), t, SwBlack);
            }
        }

        static void Bottles(Banks b, Vector3 at, int n)
        {
            for (var i = 0; i < n; i++)
            {
                var c = at + new Vector3(i * 0.12f, 0f, (i % 2) * 0.06f);
                TintPrism(b.Swatch, c, 0.042f, 0.15f, 7, Quaternion.identity, SwSheet, -1f, false);
                TintPrism(b.Swatch, c + Vector3.up * 0.15f, 0.042f, 0.06f, 7, Quaternion.identity, SwSheet, 0.022f);
                TintPrism(b.Swatch, c + Vector3.up * 0.21f, 0.026f, 0.015f, 7, Quaternion.identity, i % 2 == 0 ? SwChrome : SwRed);
            }
        }

        /// <summary>薪の山。at は底の中、along は並ぶ向き。丸太を互い違いに積み、木口を見せる</summary>
        static void LogStack(Banks b, Vector3 at, Vector3 along, float wide, int rows, int seed)
        {
            const float r = 0.085f;
            var into = Vector3.Cross(Vector3.up, along);
            var q = Quaternion.LookRotation(into, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            var n = Mathf.RoundToInt(wide / (r * 2f));
            for (var j = 0; j < rows; j++)
                for (var i = 0; i < n - j % 2; i++)
                {
                    var h = seed + j * 40 + i;
                    var c = at + along * ((i + 0.5f + (j % 2) * 0.5f) * r * 2f - wide * 0.5f) + Vector3.up * (r + j * r * 1.76f) + into * ((Hash(h, 1) - 0.5f) * 0.05f);
                    var fat = r * (0.86f + Hash(h, 2) * 0.16f);
                    foreach (var e in new[] { -1f, 1f })
                    {
                        // 側面は片方だけで足りるので、木口の円は両の端に張る
                        if (e > 0f) TintPrism(b.Swatch, c - q * Vector3.up * 0.18f, fat, 0.36f, 6, q, SwLog, -1f, false);
                        var end = c + q * Vector3.up * (e * 0.182f);
                        for (var k = 0; k < 6; k++)
                        {
                            var a0 = Mathf.PI * 2f * k / 6f;
                            var a1 = Mathf.PI * 2f * (k + 1) / 6f;
                            var p0 = end + q * new Vector3(Mathf.Cos(a0) * fat, 0f, Mathf.Sin(a0) * fat);
                            var p1 = end + q * new Vector3(Mathf.Cos(a1) * fat, 0f, Mathf.Sin(a1) * fat);
                            TintFace(b.Swatch, end, p0, p1, p1, q * Vector3.up * e, SwLogEnd);
                        }
                    }
                }
        }

        /// <summary>野の草と木を入れ物へ溜める。焼くのは Banks.Emit</summary>
        static void Wilds(Banks b)
        {
            Verges(b);
            PastureLife(b);
            Meadow(b);
            Green(b);
            WashingLine(b);
            LaneTrees(b);
            WallIvies(b);
            LaneLife(b);
        }
    }
}
