using System.Collections.Generic;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 自室の壁・天井・床の隙間を埋める物（2026-12-23）。家具だけでは東と南の壁、天井、廊下が裸のコンクリートのまま残り、
    /// 人の住む部屋に見えなかった。棚・ピンボード・工具板・天井の丸いダクトとケーブルの棚・廊下の掛け物を置く。
    ///
    /// 作りは家具と同じ（<see cref="FurnitureKit"/> と一枚のアトラス）なので、描く回数は増えない。
    /// 壁の物は背が z 0 で前が +z、天井の物は置き場の表が天井の高さを渡す。どれも当たりは付けない（歩ける所を変えない）
    /// </summary>
    public static partial class BuildFurniture
    {
        /// <summary>壁と床の隙間の物の置き場。<see cref="Layout"/> に加わる</summary>
        static readonly Place[] WallPlaces =
        {
            // モニターの上の長い棚（北の壁）
            new Place("WallShelf", 1.52f, 2.26f, 2.90f, 180f, 2.30f),
            // 南の壁。コート掛けと鉢植えの間にピンボード、その下の床に掃除機の充電台
            new Place("WallBoard", 1.68f, 1.56f, -1.40f, 0f),
            new Place("RoboVac", 1.68f, 0f, -1.40f, 0f),
            // 東の壁。右の卓の上に工具板
            new Place("WallTools", 2.90f, 1.62f, 1.12f, -90f),
            // 天井。南の壁沿いの換気の丸ダクトと、机の上のケーブルの棚
            new Place("CeilingDuct", 1.16f, RoomPlan.Ceiling, -1.18f, 0f, 3.40f),
            new Place("CableTray", 1.40f, RoomPlan.Ceiling, 2.76f, 0f, 2.90f),
            // 西の壁の台所の側。小さな棚と垂れる鉢、その上に時計
            new Place("WallShelfWest", -4.90f, 1.52f, -0.26f, 90f, 0.56f),
            new Place("WallClock", -4.90f, 2.16f, -0.26f, 90f),
            // 本棚の東の脇の床に積んだ本
            new Place("BookStack", -1.60f, 0f, 2.70f, 180f),
            // 廊下。敷物、玄関の脇の掛け物、分電盤と天井の配管
            new Place("HallRunner", 0f, 0f, -2.95f, 0f, 2.60f, 0.62f),
            new Place("HallHooks", -0.50f, 1.62f, -4.72f, 90f),
            new Place("HallMeter", 0.50f, 1.86f, -4.66f, -90f),
            new Place("HallPipes", 0f, RoomPlan.Ceiling, -3.30f, 0f, 3.40f),
        };

        static readonly string[] WallNames = System.Array.ConvertAll(WallPlaces, p => p.Name);

        /// <summary>名前から形を組む。<see cref="Shape"/> が最後に引く</summary>
        static bool WallShape(Place p, FurnitureKit kit)
        {
            switch (p.Name)
            {
                case "WallShelf": WallShelf(kit, p.Length); return true;
                case "WallShelfWest": WallShelfWest(kit, p.Length); return true;
                case "WallBoard": WallBoard(kit); return true;
                case "WallTools": WallTools(kit); return true;
                case "WallClock": WallClock(kit); return true;
                case "CeilingDuct": CeilingDuct(kit, p.Length); return true;
                case "CableTray": CableTray(kit, p.Length); return true;
                case "RoboVac": RoboVac(kit); return true;
                case "BookStack": BookStack(kit); return true;
                case "HallRunner": HallRunner(kit, p.Wide, p.Length); return true;
                case "HallHooks": HallHooks(kit); return true;
                case "HallMeter": HallMeter(kit); return true;
                case "HallPipes": HallPipes(kit, p.Length); return true;
            }
            return false;
        }

        // ---- 絵 --------------------------------------------------------------------------

        static readonly RectInt CorkArea = new RectInt(0, 188, 64, 46);
        static readonly RectInt ClockArea = new RectInt(64, 188, 24, 24);
        static readonly RectInt PosterArea = new RectInt(64, 214, 20, 28);
        static readonly RectInt PegArea = new RectInt(200, 188, 48, 32);
        static readonly RectInt MeterArea = new RectInt(200, 224, 20, 24);

        /// <summary>ピンボード・時計・貼り紙・工具板・分電盤の絵をアトラスの空きに描く</summary>
        static void PaintWalls(Canvas cv)
        {
            // ピンボード。コルクの地に、写真・メモ・切り抜き・地図
            var r = CorkArea;
            for (var y = r.y; y < r.yMax; y++)
                for (var x = r.x; x < r.xMax; x++)
                    cv.Put(x, y, new Color(0.34f, 0.235f, 0.14f) * (0.78f + 0.4f * Hash(x, y)), 0.06f);
            var paper = new Color(0.66f, 0.63f, 0.55f);
            var ink = new Color(0.12f, 0.11f, 0.12f);
            // 地図。大きな一枚、道の線と川
            Sheet(cv, r.x + 3, r.y + 18, 24, 24, new Color(0.50f, 0.53f, 0.46f));
            for (var i = 0; i < 24; i++)
            {
                cv.Put(r.x + 3 + i, r.y + 27 + Mathf.RoundToInt(Mathf.Sin(i * 0.35f) * 3f), new Color(0.22f, 0.34f, 0.46f), 0.1f);
                cv.Put(r.x + 3 + i, r.y + 28 + Mathf.RoundToInt(Mathf.Sin(i * 0.35f) * 3f), new Color(0.22f, 0.34f, 0.46f), 0.1f);
                cv.Put(r.x + 3 + i, r.y + 22 + i / 2, new Color(0.62f, 0.42f, 0.20f), 0.1f);
                if (i < 23) cv.Put(r.x + 14 + (i % 5 == 0 ? 1 : 0), r.y + 18 + i, new Color(0.70f, 0.66f, 0.56f), 0.1f);
            }
            cv.Fill(r.x + 17, r.y + 31, 2, 2, new Color(0.70f, 0.10f, 0.08f), 0.3f);
            // 写真。海・夕焼けの丘・二人・夜の街
            Photo(cv, r.x + 30, r.y + 30, new Color(0.30f, 0.44f, 0.56f), new Color(0.16f, 0.26f, 0.34f));
            Photo(cv, r.x + 43, r.y + 32, new Color(0.74f, 0.42f, 0.22f), new Color(0.20f, 0.24f, 0.12f));
            Photo(cv, r.x + 33, r.y + 16, new Color(0.62f, 0.62f, 0.56f), new Color(0.28f, 0.36f, 0.18f));
            Photo(cv, r.x + 5, r.y + 3, new Color(0.10f, 0.09f, 0.20f), new Color(0.42f, 0.20f, 0.42f));
            cv.Fill(r.x + 37, r.y + 20, 1, 4, new Color(0.70f, 0.66f, 0.58f), 0.1f);
            cv.Fill(r.x + 39, r.y + 20, 1, 4, new Color(0.24f, 0.28f, 0.16f), 0.1f);
            // メモと付箋と切符
            Sheet(cv, r.x + 47, r.y + 15, 12, 14, paper);
            for (var k = 0; k < 5; k++) cv.Scribble(r.x + 49, r.y + 18 + k * 2, 8, ink, 0.1f, k);
            Sheet(cv, r.x + 20, r.y + 3, 11, 12, paper * 0.92f);
            for (var k = 0; k < 4; k++) cv.Scribble(r.x + 22, r.y + 5 + k * 2, 7, ink, 0.1f, k + 9);
            Sheet(cv, r.x + 34, r.y + 4, 7, 7, new Color(0.72f, 0.58f, 0.16f));
            Sheet(cv, r.x + 43, r.y + 5, 7, 7, new Color(0.62f, 0.26f, 0.34f));
            Sheet(cv, r.x + 52, r.y + 3, 9, 5, new Color(0.30f, 0.48f, 0.46f));
            foreach (var pin in new[] { new Vector2Int(14, 41), new Vector2Int(35, 41), new Vector2Int(48, 43), new Vector2Int(38, 27), new Vector2Int(53, 28), new Vector2Int(10, 14), new Vector2Int(25, 14) })
                cv.Put(r.x + pin.x, r.y + pin.y, Hash(pin.x, pin.y) < 0.5f ? new Color(0.72f, 0.12f, 0.08f) : new Color(0.14f, 0.30f, 0.62f), 0.6f);

            // 時計の文字盤。針は 6 時台
            r = ClockArea;
            var mid = new Vector2(r.x + 12f, r.y + 12f);
            for (var y = r.y; y < r.yMax; y++)
                for (var x = r.x; x < r.xMax; x++)
                {
                    var d = new Vector2(x + 0.5f, y + 0.5f) - mid;
                    var a = Mathf.Repeat(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 30f);
                    var tick = d.magnitude > 8.4f && d.magnitude < 10.6f && (a < 5f || a > 25f);
                    cv.Put(x, y, tick ? ink : new Color(0.70f, 0.69f, 0.64f), 0.4f);
                }
            for (var i = 0; i < 7; i++) { cv.Put(r.x + 12, r.y + 12 - i, ink, 0.3f); if (i < 6) cv.Put(r.x + 11, r.y + 12 - i, ink, 0.3f); }
            for (var i = 0; i < 9; i++) cv.Put(r.x + 12 + i, r.y + 12 + i / 3, ink, 0.3f);
            cv.Fill(r.x + 11, r.y + 11, 2, 2, new Color(0.55f, 0.10f, 0.08f), 0.4f);

            // 貼り紙。暗い地に円と帯（古い催しの刷り物）
            r = PosterArea;
            for (var y = r.y; y < r.yMax; y++)
                for (var x = r.x; x < r.xMax; x++)
                {
                    var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r.x + 10f, r.y + 17f));
                    var c = d < 7f ? Color.Lerp(new Color(0.78f, 0.34f, 0.16f), new Color(0.70f, 0.52f, 0.30f), (y - r.y - 10f) / 14f) : new Color(0.10f, 0.13f, 0.20f);
                    if (d < 7f && (y - r.y) < 17 && (y - r.y) % 3 == 0) c = new Color(0.10f, 0.13f, 0.20f);
                    cv.Put(x, y, c * (0.92f + 0.12f * Hash(x, y)), 0.12f);
                }
            for (var k = 0; k < 3; k++) cv.Scribble(r.x + 3, r.y + 2 + k * 2, k == 2 ? 14 : 10, new Color(0.66f, 0.62f, 0.52f), 0.1f, k + 31);

            // 工具板。孔の並んだ鋼の板
            r = PegArea;
            for (var y = r.y; y < r.yMax; y++)
                for (var x = r.x; x < r.xMax; x++)
                {
                    var hole = (x - r.x) % 4 == 1 && (y - r.y) % 4 == 1;
                    cv.Put(x, y, hole ? new Color(0.02f, 0.02f, 0.022f) : new Color(0.165f, 0.170f, 0.180f) * (0.95f + 0.1f * Hash(x, y)), 0.34f);
                }

            // 分電盤。灰の箱の戸、並んだスイッチ、緑の灯り
            r = MeterArea;
            cv.Fill(r, new Color(0.40f, 0.40f, 0.385f), 0.35f);
            cv.Edge(r, new Color(0.22f, 0.22f, 0.22f), 0.35f);
            cv.Fill(r.x + 3, r.y + 10, 14, 10, new Color(0.10f, 0.10f, 0.11f), 0.7f);
            for (var k = 0; k < 6; k++) cv.Fill(r.x + 4 + k * 2, r.y + 12 + (k == 4 ? 0 : 3), 1, 3, new Color(0.62f, 0.61f, 0.58f), 0.4f);
            cv.Lit(r.x + 15, r.y + 7, new Color(0.35f, 1f, 0.5f), 0.9f);
            for (var k = 0; k < 3; k++) cv.Scribble(r.x + 3, r.y + 3 + k * 2, 9, new Color(0.16f, 0.16f, 0.16f), 0.3f, k + 41);
        }

        static void Sheet(Canvas cv, int x, int y, int w, int h, Color c)
        {
            for (var j = 0; j < h; j++)
                for (var i = 0; i < w; i++)
                    cv.Put(x + i, y + j, c * (0.94f + 0.1f * Hash(x + i, y + j)), 0.12f);
            // 下と右の縁の影で、板から浮いて見せる
            for (var i = 1; i <= w; i++) cv.Put(x + i, y - 1, new Color(0.14f, 0.095f, 0.055f), 0.05f);
        }

        static void Photo(Canvas cv, int x, int y, Color sky, Color land)
        {
            Sheet(cv, x, y, 11, 11, new Color(0.70f, 0.69f, 0.64f));
            for (var j = 0; j < 7; j++)
                for (var i = 0; i < 9; i++)
                    cv.Put(x + 1 + i, y + 3 + j, j < 3 + (Hash(x + i, y) > 0.6f ? 1 : 0) ? land * (0.8f + 0.5f * Hash(i, j + x)) : Color.Lerp(sky * 0.85f, sky * 1.12f, j / 7f), 0.5f);
        }

        // ---- 壁の棚 ----------------------------------------------------------------------

        /// <summary>
        /// モニターの上の長い棚。黒い鋼の腕木に胡桃の板、本・チップのケース・小さな置き物・垂れる鉢・使っていないヘッドホン
        /// </summary>
        static void WallShelf(FurnitureKit kit, float length)
        {
            const float D = 0.21f;
            kit.Box("WallShelfBoard", new Vector3(0f, 0f, D * 0.5f), Quaternion.identity, new Vector3(length, 0.028f, D), Walnut);
            foreach (var x in new[] { -length * 0.5f + 0.18f, 0f, length * 0.5f - 0.18f })
            {
                kit.Box("WallShelfBracket", new Vector3(x, -0.085f, 0.008f), new Vector3(0.03f, 0.17f, 0.016f), Sw(Hue.Black));
                kit.Box("WallShelfBracket", new Vector3(x, -0.022f, D * 0.45f), new Vector3(0.03f, 0.016f, D * 0.88f), Sw(Hue.Black));
                kit.Box("WallShelfBracket", new Vector3(x, -0.085f, 0.075f), R(45f, 0f, 0f), new Vector3(0.016f, 0.014f, 0.20f), Sw(Hue.Black));
            }
            const float top = 0.014f;
            // 前から見て左（+x）から右へ
            FillShelf(kit, top, 0.30f, length * 0.5f - 0.74f, length * 0.5f - 0.05f, D - 0.02f, 1);
            Trailing(kit, new Vector3(length * 0.5f - 0.88f, top, 0.10f), 4, 0.42f, 5);
            CaseRow(kit, new Vector3(0.02f, top, D - 0.07f), 14, 2);
            CaseRow(kit, new Vector3(-0.19f, top, D - 0.07f), 11, 5);
            Headphones(kit, new Vector3(-0.34f, top, 0.10f));
            // 小さな額と、古い携帯の受信機
            kit.Box("ShelfFrame", new Vector3(-0.55f, top + 0.085f, 0.06f), R(-10f, 8f, 0f), new Vector3(0.14f, 0.17f, 0.014f), Sw(Hue.FrameWood));
            kit.Decal("ShelfPhoto", new Vector3(-0.55f, top + 0.085f, 0.06f) + R(-10f, 8f, 0f) * new Vector3(0f, 0f, 0.0085f), R(-10f, 8f, 0f) * new Vector3(-0.055f, 0f, 0f), R(-10f, 8f, 0f) * new Vector3(0f, 0.07f, 0f),
                Uv(CorkArea, 43, 32, 11, 11));
            FillShelf(kit, top, 0.30f, -length * 0.5f + 0.05f, -length * 0.5f + 0.46f, D - 0.02f, 3);
        }

        /// <summary>台所の側の小さな棚。料理の本、豆の缶、垂れる鉢</summary>
        static void WallShelfWest(FurnitureKit kit, float length)
        {
            const float D = 0.18f;
            kit.Box("WestShelfBoard", new Vector3(0f, 0f, D * 0.5f), Quaternion.identity, new Vector3(length, 0.026f, D), Walnut);
            foreach (var x in new[] { -length * 0.36f, length * 0.36f })
                kit.Box("WestShelfBracket", new Vector3(x, -0.06f, 0.05f), R(45f, 0f, 0f), new Vector3(0.018f, 0.014f, 0.15f), Sw(Hue.Black));
            Trailing(kit, new Vector3(-length * 0.5f + 0.11f, 0.013f, 0.095f), 5, 0.62f, 17);
            FillShelf(kit, 0.013f, 0.28f, -0.08f, length * 0.5f - 0.03f, D - 0.015f, 2);
        }

        /// <summary>棚から垂れる鉢（ポトス）。丸い鉢から蔓を strands 本、長さ drop まで垂らし、葉を互い違いに付ける</summary>
        static void Trailing(FurnitureKit kit, Vector3 at, int strands, float drop, int seed)
        {
            kit.Lathe("TrailPot", at, Quaternion.identity, new[] { new Vector2(0.042f, 0f), new Vector2(0.062f, 0.10f), new Vector2(0.066f, 0.112f), new Vector2(0.056f, 0.108f) }, 9, Sw(Hue.Terracotta), true);
            var leaf = Whole(Uv(LeafArea));
            var mouth = at + Vector3.up * 0.112f;
            for (var k = 0; k < 9; k++)
            {
                var a = (k * 137.5f + seed) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a) * 0.8f, 0.55f + 0.3f * Hash(k, seed), Mathf.Abs(Mathf.Cos(a)) * 0.8f).normalized;
                Leaf(kit, mouth, dir, 0.13f + 0.03f * Hash(seed, k), 0.085f, 0.4f, leaf);
            }
            for (var s = 0; s < strands; s++)
            {
                var side = Mathf.Lerp(-1f, 1f, strands > 1 ? (float)s / (strands - 1) : 0.5f);
                var len = drop * (0.62f + 0.38f * Hash(s, seed + 3));
                var x = at.x + side * 0.10f;
                var front = at.z + 0.13f;
                var path = new[]
                {
                    mouth, new Vector3(Mathf.Lerp(mouth.x, x, 0.6f), mouth.y + 0.03f, at.z + 0.075f), new Vector3(x, mouth.y - 0.07f, front),
                    new Vector3(x + 0.02f * side, mouth.y - 0.07f - len * 0.5f, front - 0.01f), new Vector3(x + 0.035f * side, mouth.y - 0.07f - len, front + 0.005f),
                };
                kit.Tube("TrailStem", path, 0.0035f, 3, Sw(Hue.Stem));
                var n = Mathf.RoundToInt(len / 0.055f) + 2;
                for (var k = 0; k < n; k++)
                {
                    var f = 0.3f + 0.7f * k / (n - 1);
                    var turn = (k % 2 == 0 ? 1f : -1f) * (0.7f + 0.4f * Hash(k, s + seed));
                    var dir = new Vector3(turn, -0.35f, 0.55f).normalized;
                    Leaf(kit, Along(path, f), dir, 0.085f + 0.025f * Hash(s, k + seed), 0.062f, 0.35f, leaf);
                }
            }
        }

        /// <summary>立てて置いたヘッドホン。頭の弧と二つの耳当て</summary>
        static void Headphones(FurnitureKit kit, Vector3 at)
        {
            var arc = new List<Vector3>();
            for (var i = 0; i <= 8; i++)
            {
                var a = Mathf.PI * i / 8f;
                arc.Add(at + new Vector3(Mathf.Cos(a) * 0.075f, 0.09f + Mathf.Sin(a) * 0.095f, 0f));
            }
            kit.Tube("HeadphoneBand", arc, 0.009f, 5, Sw(Hue.PlasticDark), true);
            foreach (var s in new[] { -1f, 1f })
            {
                kit.Lathe("HeadphoneCup", at + new Vector3(s * 0.078f, 0.055f, 0f), R(0f, 0f, s * 90f), new[] { new Vector2(0.042f, -0.022f), new Vector2(0.046f, 0f), new Vector2(0.034f, 0.016f) }, 9, Sw(Hue.Black), true, true);
            }
        }

        // ---- ピンボードと貼り紙 -----------------------------------------------------------

        /// <summary>ピンボード（0.94 × 0.68 m）。細い木の縁、絵の紙に加えて反った紙を何枚か手前に。右に貼り紙一枚と、留めた毛糸</summary>
        static void WallBoard(FurnitureKit kit)
        {
            const float W = 0.94f, H = 0.68f;
            kit.Box("BoardPanel", new Vector3(0f, 0f, 0.010f), new Vector3(W, H, 0.02f), Sw(Hue.Cork), Open);
            kit.Decal("BoardFace", new Vector3(0f, 0f, 0.0212f), new Vector3(-W * 0.5f, 0f, 0f), new Vector3(0f, H * 0.5f, 0f), Uv(CorkArea));
            foreach (var s in new[] { -1f, 1f })
            {
                kit.Box("BoardFrame", new Vector3(0f, s * (H * 0.5f + 0.008f), 0.015f), new Vector3(W + 0.05f, 0.022f, 0.03f), Sw(Hue.FrameWood));
                kit.Box("BoardFrame", new Vector3(s * (W * 0.5f + 0.012f), 0f, 0.015f), new Vector3(0.024f, H, 0.03f), Sw(Hue.FrameWood));
            }
            // 端が反って浮いた紙
            Curl(kit, new Vector3(0.12f, 0.20f, 0.023f), 0.16f, 0.20f, 6f, Whole(Uv(MemoArea)));
            Curl(kit, new Vector3(-0.30f, -0.05f, 0.023f), 0.17f, 0.22f, -5f, Whole(Uv(MenuArea)));
            Curl(kit, new Vector3(0.33f, -0.10f, 0.023f), 0.15f, 0.15f, 9f, Whole(Uv(CorkArea, 30, 30, 11, 11)));
            Curl(kit, new Vector3(-0.02f, -0.12f, 0.023f), 0.13f, 0.13f, -8f, Whole(Uv(CorkArea, 33, 16, 11, 11)));
            // 地図の印から写真へ渡した赤い毛糸
            var from = new Vector3(0.21f, 0.13f, 0.034f);
            foreach (var to in new[] { new Vector3(-0.17f, 0.25f, 0.034f), new Vector3(-0.32f, 0.03f, 0.036f), new Vector3(0.33f, -0.05f, 0.036f) })
                kit.Tube("BoardYarn", new[] { from, Vector3.Lerp(from, to, 0.5f) + new Vector3(0f, -0.018f, 0.004f), to }, 0.0035f, 3, Sw(Hue.CableRed));
            // 板の下の小さな受け。鍵と封筒
            kit.Box("BoardTray", new Vector3(-0.22f, -H * 0.5f - 0.05f, 0.045f), new Vector3(0.34f, 0.012f, 0.08f), Sw(Hue.Black));
            kit.Box("BoardTray", new Vector3(-0.22f, -H * 0.5f - 0.03f, 0.084f), new Vector3(0.34f, 0.04f, 0.006f), Sw(Hue.Black));
            kit.Box("Envelope", new Vector3(-0.27f, -H * 0.5f + 0.012f, 0.05f), R(-12f, 4f, 3f), new Vector3(0.18f, 0.12f, 0.004f), Sw(Hue.Paper));
            kit.Box("Envelope", new Vector3(-0.20f, -H * 0.5f + 0.005f, 0.062f), R(-14f, -3f, -4f), new Vector3(0.17f, 0.11f, 0.004f), Sw(Hue.Cardboard));
        }

        /// <summary>上だけ留めた紙。下の端が手前へ反る</summary>
        static void Curl(FurnitureKit kit, Vector3 pin, float w, float h, float roll, Tile tile)
        {
            using (kit.At(pin, R(0f, 0f, roll)))
            {
                kit.Sheet("CurledPaper", (u, v) => new Vector3((0.5f - u) * w, (v - 0.94f) * h, 0.002f + 0.045f * (1f - v) * (1f - v)), 1, 4, tile, true);
                kit.Box("PinHead", new Vector3(0f, 0f, 0.008f), new Vector3(0.012f, 0.012f, 0.012f), Sw(roll > 0f ? Hue.MagnetRed : Hue.MagnetBlue));
            }
        }

        // ---- 工具板 ----------------------------------------------------------------------

        /// <summary>孔の空いた鋼の板（1.10 × 0.70 m）に、掛けた工具・巻いたケーブル・小物の箱・予備のケーブルの束</summary>
        static void WallTools(FurnitureKit kit)
        {
            const float W = 1.10f, H = 0.70f;
            kit.Box("PegPanel", new Vector3(0f, 0f, 0.012f), new Vector3(W, H, 0.024f), Sw(Hue.SteelDark), Open);
            kit.Decal("PegFace", new Vector3(0f, 0f, 0.0250f), new Vector3(-W * 0.5f, 0f, 0f), new Vector3(0f, H * 0.5f, 0f), Uv(PegArea));
            const float z = 0.045f;
            // 上の段。前から見て左から、巻いたケーブル三つ
            var hues = new[] { Hue.CableBlue, Hue.CableYellow, Hue.CableGrey };
            for (var i = 0; i < 3; i++) Coil(kit, new Vector3(0.42f - i * 0.17f, 0.16f, z), 0.060f + 0.008f * (i % 2), hues[i]);
            // ドライバー五本
            var grips = new[] { Hue.LidRed, Hue.MagnetYellow, Hue.LidRed, Hue.MagnetBlue, Hue.PlasticDark };
            for (var i = 0; i < 5; i++)
            {
                var x = -0.06f - i * 0.055f;
                kit.Box("DriverGrip", new Vector3(x, 0.23f, z), new Vector3(0.022f, 0.10f, 0.022f), Sw(grips[i]));
                kit.Box("DriverShaft", new Vector3(x, 0.12f - 0.01f * (i % 3), z), new Vector3(0.007f, 0.13f + 0.02f * (i % 3), 0.007f), Sw(Hue.Chrome));
            }
            kit.Box("DriverRail", new Vector3(-0.17f, 0.185f, 0.036f), new Vector3(0.30f, 0.018f, 0.03f), Sw(Hue.Black));
            // ペンチとはさみ
            Pliers(kit, new Vector3(-0.40f, 0.20f, z), Hue.LidRed, 0.8f);
            Pliers(kit, new Vector3(-0.49f, 0.20f, z), Hue.MagnetBlue, 1f);
            // 中の段。小さな引き出しの箱
            for (var i = 0; i < 4; i++)
                for (var j = 0; j < 2; j++)
                {
                    var at = new Vector3(0.41f - i * 0.105f, -0.07f - j * 0.075f, 0.065f);
                    kit.Box("PartsDrawer", at, new Vector3(0.098f, 0.068f, 0.08f), Sw((i + j * 3) % 4 == 0 ? Hue.CaseBlue : Hue.CaseSmoke), NoBack);
                    kit.Box("PartsPull", at + new Vector3(0f, -0.012f, 0.043f), new Vector3(0.03f, 0.01f, 0.008f), Sw(Hue.PlasticGrey), NoBack);
                    if ((i * 3 + j) % 2 == 0) kit.Box("PartsLabel", at + new Vector3(0f, 0.016f, 0.0405f), new Vector3(0.05f, 0.016f, 0.002f), Sw(Hue.LabelWhite), NoBack);
                }
            // はんだごてと、その巻いた線、テスター
            kit.Box("Tester", new Vector3(-0.10f, -0.06f, 0.052f), R(0f, 0f, 3f), new Vector3(0.09f, 0.16f, 0.036f), Sw(Hue.MagnetYellow));
            kit.Box("TesterFace", new Vector3(-0.10f, -0.03f, 0.0712f), R(0f, 0f, 3f), new Vector3(0.066f, 0.05f, 0.003f), Sw(Hue.GlassDark));
            kit.Lathe("TesterDial", new Vector3(-0.10f, -0.095f, 0.070f), R(90f, 0f, 0f), new[] { new Vector2(0.024f, 0f), new Vector2(0.020f, 0.010f) }, 8, Sw(Hue.Black), false, true);
            kit.Tube("TesterLead", new[] { new Vector3(-0.115f, -0.14f, 0.055f), new Vector3(-0.15f, -0.27f, 0.075f), new Vector3(-0.19f, -0.22f, 0.07f), new Vector3(-0.21f, -0.03f, 0.05f) }, 0.004f, 4, Sw(Hue.CableRed));
            kit.Tube("TesterLead", new[] { new Vector3(-0.085f, -0.14f, 0.055f), new Vector3(-0.13f, -0.30f, 0.07f), new Vector3(-0.20f, -0.26f, 0.07f), new Vector3(-0.23f, -0.03f, 0.05f) }, 0.004f, 4, Sw(Hue.Black));
            // テープの輪三つ
            for (var i = 0; i < 3; i++)
                kit.Lathe("TapeRoll", new Vector3(-0.33f - i * 0.085f, -0.05f - 0.012f * (i % 2), 0.030f), R(90f, 0f, 0f),
                    new[] { new Vector2(0.020f, 0f), new Vector2(0.040f, 0f), new Vector2(0.040f, 0.024f + 0.01f * i), new Vector2(0.020f, 0.024f + 0.01f * i) }, 10, Sw(i == 0 ? Hue.Black : i == 1 ? Hue.PlasticGrey : Hue.CableYellow));
            // 下の縁から垂れる予備のケーブル
            for (var i = 0; i < 6; i++)
            {
                var x = -0.30f - i * 0.036f;
                var len = 0.20f + 0.12f * Hash(i, 77);
                kit.Tube("SpareCable", new[] { new Vector3(x, -0.17f, 0.045f), new Vector3(x + 0.006f, -0.17f - len, 0.055f), new Vector3(x + 0.022f, -0.19f - len, 0.055f), new Vector3(x + 0.028f, -0.17f, 0.050f) },
                    0.0045f, 4, Sw(i % 3 == 0 ? Hue.CableBlack : i % 3 == 1 ? Hue.CableGrey : Hue.CableBlue));
            }
            kit.Box("SpareRail", new Vector3(-0.39f, -0.165f, 0.038f), new Vector3(0.26f, 0.014f, 0.03f), Sw(Hue.Black));
            // 上の縁に挟んだ細い作業灯（消えている）
            kit.Box("TaskLamp", new Vector3(0f, H * 0.5f + 0.03f, 0.10f), new Vector3(0.62f, 0.022f, 0.05f), Sw(Hue.Black));
            foreach (var x in new[] { -0.22f, 0.22f }) kit.Box("TaskLampArm", new Vector3(x, H * 0.5f + 0.02f, 0.05f), new Vector3(0.018f, 0.014f, 0.10f), Sw(Hue.SteelDark));
        }

        static void Coil(FurnitureKit kit, Vector3 at, float r, Hue hue)
        {
            for (var ring = 0; ring < 3; ring++)
            {
                var path = new List<Vector3>();
                for (var i = 0; i <= 12; i++)
                {
                    var a = Mathf.PI * 2f * i / 12f;
                    var k = r * (0.86f + 0.10f * ring);
                    path.Add(at + new Vector3(Mathf.Sin(a) * k, -r + Mathf.Cos(a) * k * 1.12f, (ring - 1) * 0.010f));
                }
                kit.Tube("CoilRing", path, 0.0060f, 4, Sw(hue));
            }
            kit.Box("CoilTie", at + new Vector3(0f, 0.012f, 0f), new Vector3(0.018f, 0.030f, 0.040f), Sw(Hue.Black));
        }

        static void Pliers(FurnitureKit kit, Vector3 at, Hue grip, float scale)
        {
            foreach (var s in new[] { -1f, 1f })
            {
                kit.Box("PliersGrip", at + new Vector3(s * 0.017f, -0.055f, 0f) * scale, R(0f, 0f, s * 9f), new Vector3(0.016f, 0.10f, 0.014f) * scale, Sw(grip));
                kit.Box("PliersJaw", at + new Vector3(s * 0.007f, 0.03f, 0f) * scale, R(0f, 0f, s * -6f), new Vector3(0.012f, 0.06f, 0.012f) * scale, Sw(Hue.Steel));
            }
        }

        // ---- 時計 ------------------------------------------------------------------------

        static void WallClock(FurnitureKit kit)
        {
            kit.Lathe("ClockCase", Vector3.zero, R(90f, 0f, 0f), new[] { new Vector2(0.158f, 0f), new Vector2(0.158f, 0.036f), new Vector2(0.142f, 0.040f), new Vector2(0.140f, 0.028f) }, 18, Sw(Hue.Black));
            // 文字盤は円に切る。四角い板を縁の内に収めると角が出る
            kit.Begin("ClockFace", 0f);
            var uv = Uv(ClockArea);
            var c = kit.V(new Vector3(0f, 0f, 0.029f), uv.center);
            var ids = new int[18];
            for (var i = 0; i < 18; i++)
            {
                var a = Mathf.PI * 2f * i / 18f;
                ids[i] = kit.V(new Vector3(-Mathf.Sin(a) * 0.141f, Mathf.Cos(a) * 0.141f, 0.029f), uv.center + new Vector2(Mathf.Sin(a) * uv.width, Mathf.Cos(a) * uv.height) * 0.49f);
            }
            for (var i = 0; i < 18; i++) kit.TFacing(FurnitureKit.Atlas, c, ids[i], ids[(i + 1) % 18], Vector3.forward);
            kit.End();
        }

        // ---- 天井 ------------------------------------------------------------------------

        /// <summary>
        /// 南の壁沿いの換気の丸ダクト。継ぎ目の輪と吊り金具、下向きの吹き出し。西の端は天井へ曲げ、東の端は壁へ入る
        /// </summary>
        static void CeilingDuct(FurnitureKit kit, float length)
        {
            const float r = 0.125f;
            var y = -0.21f;
            var h = length * 0.5f;
            kit.Tube("DuctPipe", new[]
            {
                new Vector3(-h, 0f, 0f), new Vector3(-h, y + 0.13f, 0f), new Vector3(-h + 0.04f, y + 0.04f, 0f), new Vector3(-h + 0.13f, y, 0f), new Vector3(h, y, 0f),
            }, r, 12, Sw(Hue.Steel));
            for (var i = 0; i < 6; i++)
            {
                var x = -h + 0.30f + i * (length - 0.42f) / 5f;
                kit.Tube("DuctSeam", new[] { new Vector3(x - 0.016f, y, 0f), new Vector3(x + 0.016f, y, 0f) }, r + 0.010f, 12, Sw(Hue.SteelDark), true);
                if (i % 2 == 0) continue;
                foreach (var s in new[] { -1f, 1f })
                    kit.Box("DuctHanger", new Vector3(x + 0.06f, y * 0.5f, s * (r + 0.012f)), new Vector3(0.018f, -y, 0.006f), Sw(Hue.SteelDark));
                kit.Tube("DuctStrap", new[] { new Vector3(x + 0.05f, y, 0f), new Vector3(x + 0.07f, y, 0f) }, r + 0.006f, 12, Sw(Hue.SteelDark), true);
            }
            foreach (var x in new[] { -h + 1.05f, h - 0.75f })
            {
                kit.Box("DuctVent", new Vector3(x, y - 0.02f, r + 0.004f), R(25f, 0f, 0f), new Vector3(0.36f, 0.12f, 0.03f), Sw(Hue.SteelDark));
                for (var k = 0; k < 4; k++)
                    kit.Box("DuctVane", new Vector3(x, y - 0.02f, r + 0.004f) + R(25f, 0f, 0f) * new Vector3(0f, -0.042f + k * 0.028f, 0.018f), R(-20f, 0f, 0f), new Vector3(0.32f, 0.006f, 0.022f), Sw(Hue.Steel));
            }
            // 並んで走る細い配管二本
            foreach (var z in new[] { 0.20f, 0.255f })
                kit.Tube("DuctConduit", new[] { new Vector3(-h, -0.035f, z), new Vector3(h, -0.035f, z) }, 0.014f, 5, Sw(z < 0.22f ? Hue.SteelDark : Hue.PlasticGrey));
        }

        /// <summary>
        /// 机の上の天井のケーブルの棚。鋼の梯子に束のケーブルを載せ、東の端で PC へ、西の端でサーバーラックへ壁沿いに下ろす。
        /// 置き場の真ん中が梯子の真ん中、+z が壁の側
        /// </summary>
        static void CableTray(FurnitureKit kit, float length)
        {
            var h = length * 0.5f;
            const float y = -0.20f;
            foreach (var z in new[] { -0.11f, 0.11f })
                kit.Box("TrayRail", new Vector3(0f, y, z), new Vector3(length, 0.045f, 0.012f), Sw(Hue.SteelDark));
            var n = Mathf.RoundToInt(length / 0.22f);
            for (var i = 0; i <= n; i++)
                kit.Box("TrayRung", new Vector3(-h + 0.02f + i * (length - 0.04f) / n, y - 0.012f, 0f), new Vector3(0.022f, 0.010f, 0.22f), Sw(Hue.SteelDark));
            foreach (var x in new[] { -h + 0.35f, 0f, h - 0.35f })
                foreach (var z in new[] { -0.125f, 0.125f })
                    kit.Box("TrayRod", new Vector3(x, y * 0.5f, z), new Vector3(0.010f, -y, 0.010f), Sw(Hue.Steel));
            var hues = new[] { Hue.CableBlack, Hue.CableGrey, Hue.CableBlue, Hue.CableBlack, Hue.CableYellow, Hue.CableBlack };
            for (var i = 0; i < hues.Length; i++)
            {
                var z = -0.075f + i * 0.030f;
                var path = new List<Vector3>();
                // 西の端。ラックの上へ下ろす
                path.Add(new Vector3(-h + 0.03f + i * 0.012f, -1.62f, 0.09f - i * 0.014f));
                path.Add(new Vector3(-h + 0.02f + i * 0.012f, y - 0.12f, 0.09f - i * 0.012f));
                path.Add(new Vector3(-h + 0.09f, y + 0.02f, z));
                for (var k = 1; k < 7; k++)
                    path.Add(new Vector3(Mathf.Lerp(-h + 0.09f, h - 0.09f, k / 7f), y + 0.012f + 0.008f * Hash(k, i + 60), z + 0.022f * (Hash(i, k + 50) - 0.5f)));
                path.Add(new Vector3(h - 0.09f, y + 0.02f, z));
                // 東の端。壁の角を PC の裏へ下ろす
                path.Add(new Vector3(h - 0.03f - i * 0.010f, y - 0.10f, 0.10f - i * 0.006f));
                path.Add(new Vector3(h - 0.05f - i * 0.014f, -2.52f, 0.10f - i * 0.006f));
                kit.Tube("TrayCable", path, i % 2 == 0 ? 0.011f : 0.008f, 4, Sw(hues[i]));
            }
        }

        // ---- 床 --------------------------------------------------------------------------

        /// <summary>充電台に収まった平たい掃除機</summary>
        static void RoboVac(FurnitureKit kit)
        {
            kit.Box("VacDock", new Vector3(0f, 0.055f, 0.03f), new Vector3(0.16f, 0.11f, 0.06f), Sw(Hue.PlasticDark));
            var at = new Vector3(0f, 0.012f, 0.215f);
            kit.Lathe("VacBody", at, Quaternion.identity, new[] { new Vector2(0.155f, 0f), new Vector2(0.165f, 0.012f), new Vector2(0.165f, 0.058f), new Vector2(0.155f, 0.070f), new Vector2(0f, 0.071f) }, 18, Sw(Hue.PianoBlack));
            kit.Lathe("VacTurret", at + new Vector3(0f, 0.070f, -0.05f), Quaternion.identity, new[] { new Vector2(0.040f, 0f), new Vector2(0.040f, 0.018f), new Vector2(0f, 0.019f) }, 10, Sw(Hue.PlasticDark));
            kit.Box("VacLed", at + new Vector3(0f, 0.0725f, 0.09f), new Vector3(0.030f, 0.002f, 0.006f), Sw(Hue.LedGreen));
        }

        /// <summary>床に積んだ本の山二つと、いちばん上に置きっぱなしのマグ</summary>
        static void BookStack(FurnitureKit kit)
        {
            var top = 0f;
            foreach (var pile in new[] { new Vector3(-0.13f, 9f, 11f), new Vector3(0.14f, 6f, 23f) })
            {
                var y = 0f;
                for (var k = 0; k < (int)pile.y; k++)
                {
                    var t = 0.022f + 0.022f * Hash(k, (int)pile.z);
                    var wide = 0.20f + 0.04f * Hash(k + 7, (int)pile.z);
                    Book(kit, new Vector3(pile.x + 0.012f * (Hash(k, 3) - 0.5f), y + t * 0.5f, 0.01f * Hash(k, 5)), R(0f, (Hash(k + 2, (int)pile.z) - 0.5f) * 26f, 90f), new Vector3(t, wide, 0.16f), k * 5 + (int)pile.z, FurnitureKit.Sides.All);
                    y += t;
                }
                top = y;
            }
            Mug(kit, new Vector3(0.14f, top, 0f), 40f);
        }

        // ---- 廊下 ------------------------------------------------------------------------

        /// <summary>廊下の細長い敷物。両の端に縞</summary>
        static void HallRunner(FurnitureKit kit, float wide, float length)
        {
            kit.Box("RunnerBody", new Vector3(0f, 0.006f, 0f), new Vector3(wide, 0.012f, length), Wool, NoBottom);
            foreach (var s in new[] { -1f, 1f })
                for (var k = 0; k < 3; k++)
                    kit.Box("RunnerStripe", new Vector3(0f, 0.0128f, s * (length * 0.5f - 0.10f - k * 0.07f)), new Vector3(wide - 0.02f, 0.0012f, k == 1 ? 0.035f : 0.018f), Sw(k == 1 ? Hue.UmbrellaNavy : Hue.Canvas), FurnitureKit.Sides.Top);
        }

        /// <summary>玄関の脇の掛け物の板。布の鞄・襟巻き・帽子・鍵</summary>
        static void HallHooks(FurnitureKit kit)
        {
            const float W = 0.62f;
            kit.Box("HookBoard", new Vector3(0f, 0f, 0.011f), new Vector3(W, 0.095f, 0.022f), Walnut);
            var xs = new[] { 0.24f, 0.08f, -0.08f, -0.24f };
            foreach (var x in xs)
                kit.Tube("Hook", new[] { new Vector3(x, 0f, 0.02f), new Vector3(x, -0.03f, 0.055f), new Vector3(x, -0.028f, 0.085f), new Vector3(x, 0.006f, 0.095f) }, 0.006f, 5, Sw(Hue.Black), true);
            // 布の鞄。口の縁と持ち手、底へ向けて膨らむ
            var bag = new Vector3(xs[0], -0.36f, 0.075f);
            kit.RoundBox("ToteBody", bag, R(0f, 0f, 2f), new Vector3(0.30f, 0.33f, 0.075f), 0.03f, Sw(Hue.Canvas), (p, c) => { p.z *= 0.45f + 0.55f * (0.5f - c.y * 0.5f); return p; }, 1, 0.12f);
            foreach (var dz in new[] { -0.012f, 0.014f })
                kit.Tube("ToteStrap", new[] { bag + new Vector3(-0.07f, 0.155f, dz), new Vector3(xs[0] - 0.012f, -0.022f, 0.075f), new Vector3(xs[0] + 0.012f, -0.022f, 0.075f), bag + new Vector3(0.07f, 0.155f, dz) }, 0.007f, 4, Sw(Hue.Canvas));
            // 襟巻き。鉤に掛けて二本に垂らす
            foreach (var s in new[] { -1f, 1f })
            {
                var len = s < 0f ? 0.62f : 0.48f;
                kit.Sheet("Scarf", (u, v) => new Vector3(xs[1] + s * 0.035f * (1f - v) + (0.5f - u) * Mathf.Lerp(0.115f, 0.05f, v), -0.02f - len * (1f - v), 0.072f + 0.018f * Mathf.Sin((u * 2f + s) * 3.1f)), 4, 4, Sw(s < 0f ? Hue.UmbrellaNavy : Hue.MugTeal), true);
            }
            // 帽子
            kit.Lathe("CapCrown", new Vector3(xs[2], -0.055f, 0.085f), R(68f, 0f, 0f), new[] { new Vector2(0.088f, 0f), new Vector2(0.086f, 0.05f), new Vector2(0.055f, 0.095f), new Vector2(0f, 0.105f) }, 10, Sw(Hue.HatFelt));
            kit.RoundBox("CapPeak", new Vector3(xs[2], -0.155f, 0.075f), R(80f, 0f, 0f), new Vector3(0.135f, 0.008f, 0.085f), 0.003f, Sw(Hue.HatFelt), (p, c) => { p.x *= 1f - 0.35f * Mathf.Max(0f, c.z); return p; }, 1, 0.04f);
            // 鍵の束
            kit.Tube("KeyRing", new[] { new Vector3(xs[3], -0.025f, 0.082f), new Vector3(xs[3] + 0.014f, -0.045f, 0.082f), new Vector3(xs[3], -0.065f, 0.082f), new Vector3(xs[3] - 0.014f, -0.045f, 0.082f), new Vector3(xs[3], -0.025f, 0.082f) }, 0.0025f, 3, Sw(Hue.Chrome));
            for (var i = 0; i < 3; i++)
                kit.Box("Key", new Vector3(xs[3] + (i - 1) * 0.013f, -0.095f - 0.006f * i, 0.082f + 0.003f * i), R(0f, 0f, (i - 1) * 14f), new Vector3(0.014f, 0.058f, 0.003f), Sw(i == 1 ? Hue.Brass : Hue.Chrome));
        }

        /// <summary>分電盤と、天井へ上がる配管、その下の貼り紙</summary>
        static void HallMeter(FurnitureKit kit)
        {
            const float W = 0.30f, H = 0.36f, D = 0.09f;
            kit.Box("MeterBox", new Vector3(0f, 0f, D * 0.5f), new Vector3(W, H, D), Sw(Hue.PlasticGrey), Open);
            kit.Decal("MeterFace", new Vector3(0f, 0f, D + 0.0012f), new Vector3(-W * 0.5f, 0f, 0f), new Vector3(0f, H * 0.5f, 0f), Uv(MeterArea));
            var rise = RoomPlan.Ceiling - 1.86f;
            foreach (var x in new[] { -0.07f, 0f, 0.07f })
                kit.Tube("MeterConduit", new[] { new Vector3(x, H * 0.5f - 0.01f, 0.035f), new Vector3(x, rise, 0.035f) }, 0.015f, 5, Sw(x == 0f ? Hue.PlasticGrey : Hue.SteelDark));
            foreach (var y in new[] { 0.40f, 0.85f })
                kit.Box("MeterClip", new Vector3(0f, y, 0.022f), new Vector3(0.20f, 0.022f, 0.044f), Sw(Hue.SteelDark), NoBack);
        }

        /// <summary>廊下の天井の配管三本と、火災の感知器</summary>
        static void HallPipes(FurnitureKit kit, float length)
        {
            var h = length * 0.5f;
            var pipes = new[] { new Vector4(0.44f, -0.055f, 0.034f, 0f), new Vector4(0.36f, -0.040f, 0.018f, 1f), new Vector4(-0.45f, -0.045f, 0.022f, 1f) };
            foreach (var p in pipes)
                kit.Tube("HallPipe", new[] { new Vector3(p.x, p.y, -h), new Vector3(p.x, p.y, h) }, p.z, 7, Sw(p.w < 0.5f ? Hue.Steel : Hue.SteelDark));
            for (var i = 0; i < 4; i++)
            {
                var z = -h + 0.35f + i * (length - 0.7f) / 3f;
                kit.Box("PipeClamp", new Vector3(0.405f, -0.05f, z), new Vector3(0.19f, 0.10f, 0.024f), Sw(Hue.SteelDark));
                kit.Box("PipeClamp", new Vector3(-0.45f, -0.035f, z), new Vector3(0.07f, 0.07f, 0.024f), Sw(Hue.SteelDark));
            }
            kit.Lathe("SmokeAlarm", new Vector3(-0.12f, 0f, 0.95f), R(180f, 0f, 0f), new[] { new Vector2(0.062f, 0f), new Vector2(0.060f, 0.022f), new Vector2(0.040f, 0.038f), new Vector2(0f, 0.040f) }, 10, Sw(Hue.PlasticWhite));
        }
    }
}
