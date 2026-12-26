using System.Collections.Generic;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 運転席から見える内装。計器盤・計器の塊・扉の金物・天井・柱・日よけ・ハンドル・小物。
    ///
    /// 前は箱だけで組んでいて、扉の取っ手もハンドルの芯も吹き出し口も角ばった同じ灰色の塊に見えた。
    /// 樹脂の当ては縁を丸め、動かす金物は鍍金の丸い棒にし、板には継ぎ目を入れて部品ごとに分ける。
    ///
    /// 動かさない物: 目・計器の絵・計器盤の手前の縁（z 0.51）・天板の高さ（1.300）・座席・輪。
    /// 道の見える縁（<see cref="SightY"/>）より上へは出さない。計器盤の下の面は 0.98 より下げない（主人公の脛が 0.92 まで来る）
    /// </summary>
    public static partial class BuildDrive
    {
        // ---- 形を張る道具 ----------------------------------------------------

        /// <summary>物を取り付ける面。r は見る側の右、u は上。外の向きは r と u から決まる</summary>
        struct Face3
        {
            public Vector3 At, R, U;
            public Vector3 Out { get { return -Vector3.Cross(R, U); } }
            public Vector3 P(float x, float y, float lift = 0f) { return At + R * x + U * y + Out * lift; }
        }

        /// <summary>計器盤の、運転席を向いた面。x と y は車の座標のまま</summary>
        static readonly Face3 DashWall = new Face3 { At = new Vector3(0f, 0f, 0.5465f), R = Vector3.right, U = Vector3.up };

        /// <summary>扉の内張りの面。x には車の z に -side を掛けた値を渡す（<see cref="OnDoor"/>）</summary>
        static Face3 DoorWall(float side)
        {
            return new Face3 { At = new Vector3(side * 0.82f, 0f, 0f), R = new Vector3(0f, 0f, -side), U = Vector3.up };
        }

        /// <summary>扉の面の上の点。z と y は車の座標、lift は内へ出る量</summary>
        static Vector3 OnDoor(float side, float z, float y, float lift) { return new Vector3(side * (0.82f - lift), y, z); }

        /// <summary>
        /// 側面の輪郭 (z, y) を左右へ押し出した帯。下の面は奥から手前へ、面は下から上へ、天板は手前から奥へ並べる。
        /// 同じ点を二つ続けると、そこで角が立つ
        /// </summary>
        static void Loft(Bank bank, float x0, float x1, params Vector2[] line)
        {
            var points = new Vector3[line.Length * 2];
            var uvs = new Vector2[points.Length];
            var run = 0f;
            for (var i = 0; i < line.Length; i++)
            {
                if (i > 0) run += Vector2.Distance(line[i - 1], line[i]);
                points[i * 2] = new Vector3(x0, line[i].y, line[i].x);
                points[i * 2 + 1] = new Vector3(x1, line[i].y, line[i].x);
                uvs[i * 2] = new Vector2(x0 * bank.Texel, run * bank.Texel);
                uvs[i * 2 + 1] = new Vector2(x1 * bank.Texel, run * bank.Texel);
            }
            bank.Sheet(points, uvs, 2);
        }

        /// <summary>
        /// 道筋に沿う棒。deep は hint の向きの半径、wide はそれに直交する半径。
        /// square を 1 より小さくすると、断面が角の丸い四角に近づく。両端は塞ぐ
        /// </summary>
        static void Cable(Bank bank, IList<Vector3> way, Vector3 hint, float wide, float deep, int sides, float square = 1f)
        {
            var rows = way.Count + 2;
            var points = new Vector3[rows * (sides + 1)];
            var uvs = new Vector2[points.Length];
            var run = 0f;
            for (var r = 0; r < rows; r++)
            {
                var i = Mathf.Clamp(r - 1, 0, way.Count - 1);
                if (r > 1 && r < rows - 1) run += Vector3.Distance(way[i - 1], way[i]);
                var along = (way[Mathf.Min(i + 1, way.Count - 1)] - way[Mathf.Max(i - 1, 0)]).normalized;
                var x = Vector3.Cross(along, hint).normalized;
                var y = Vector3.Cross(x, along);
                var fill = r == 0 || r == rows - 1 ? 0f : 1f;
                for (var c = 0; c <= sides; c++)
                {
                    var a = Mathf.PI * 2f * ((c % sides) + 0.5f) / sides;
                    var cos = Mathf.Cos(a);
                    var sin = Mathf.Sin(a);
                    cos = Mathf.Sign(cos) * Mathf.Pow(Mathf.Abs(cos), square);
                    sin = Mathf.Sign(sin) * Mathf.Pow(Mathf.Abs(sin), square);
                    var k = r * (sides + 1) + c;
                    points[k] = way[i] + (x * (cos * wide) + y * (sin * deep)) * fill;
                    uvs[k] = new Vector2(c / (float)sides * (wide + deep) * 4f * bank.Texel, run * bank.Texel);
                }
            }
            bank.Sheet(points, uvs, sides + 1);
        }

        /// <summary>両端が面に刺さり、中ほどが lift だけ浮く取っ手の道筋</summary>
        static List<Vector3> Bow(Vector3 from, Vector3 to, Vector3 lift, int steps)
        {
            var way = new List<Vector3>();
            for (var i = 0; i <= steps; i++)
            {
                var a = Mathf.PI * i / steps;
                var c = -Mathf.Cos(a);
                var t = 0.5f + 0.5f * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.60f);
                way.Add(Vector3.Lerp(from, to, t) + lift * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.60f));
            }
            return way;
        }

        /// <summary>面に載せる、角と縁の丸い板。x と y は板の中心、thick は面からの厚み</summary>
        static void Plate(Bank bank, Face3 on, float x, float y, float wide, float high, float thick, float round, float corner, float crown = 0f)
        {
            new Cushion
            {
                At = on.P(x, y, thick * 0.5f), Size = new Vector3(wide, thick, high), Turn = Quaternion.LookRotation(on.U, on.Out),
                Round = Mathf.Min(round, thick * 0.98f), Corner = corner, Crown = crown, Plain = bank.Texel, Back = false
            }.Into(bank);
        }

        /// <summary>角の丸い枠。wide と high は外の寸法、rim は枠の幅、lift は面からの高さ</summary>
        static void Frame(Bank bank, Face3 on, float x, float y, float wide, float high, float corner, float rim, float lift)
        {
            const int bend = 3;
            var section = new[]
            {
                new Vector2(0f, 0f), new Vector2(0f, lift * 0.6f), new Vector2(rim * 0.30f, lift), new Vector2(rim * 0.70f, lift),
                new Vector2(rim, lift * 0.6f), new Vector2(rim, 0f)
            };
            const int across = 4 * (bend + 1) + 1;
            var points = new Vector3[section.Length * across];
            var uvs = new Vector2[points.Length];
            for (var r = 0; r < section.Length; r++)
                for (var c = 0; c < across; c++)
                {
                    var n = c % (across - 1);
                    var quarter = n / (bend + 1);
                    var a = (quarter + n % (bend + 1) / (float)bend) * Mathf.PI * 0.5f;
                    var sx = quarter == 0 || quarter == 3 ? 1f : -1f;
                    var sy = quarter < 2 ? 1f : -1f;
                    var arc = Mathf.Max(corner - section[r].x, 0.0005f);
                    var px = sx * (wide * 0.5f - section[r].x - arc) + Mathf.Cos(a) * arc;
                    var py = sy * (high * 0.5f - section[r].x - arc) + Mathf.Sin(a) * arc;
                    points[r * across + c] = on.P(x + px, y + py, section[r].y);
                    uvs[r * across + c] = new Vector2((px + py) * bank.Texel, r * rim * 0.3f * bank.Texel);
                }
            bank.Sheet(points, uvs, across);
        }

        /// <summary>鍍金の細い輪。面から lift だけ立つ</summary>
        static void Ring(Bank bank, Vector3 at, Vector3 way, float radius, float rim, float lift, int seg)
        {
            Sweep(bank, at, way, Run(bank, new Vector2(0f, radius), new Vector2(lift, radius - rim * 0.25f),
                new Vector2(lift, radius - rim * 0.75f), new Vector2(0f, radius - rim)), seg, 0f, 360f);
        }

        /// <summary>印刷物の絵（DriveCarDetail.png、512 × 256）の升。画素で書く。上が 0</summary>
        static readonly Rect PrintRadio = new Rect(0f, 0f, 256f, 80f), PrintHeater = new Rect(0f, 80f, 256f, 64f),
            PrintMap = new Rect(256f, 0f, 128f, 96f), PrintCover = new Rect(384f, 0f, 128f, 96f), PrintDisc = new Rect(256f, 96f, 64f, 64f),
            PrintGate = new Rect(320f, 96f, 64f, 64f), PrintHorn = new Rect(384f, 96f, 64f, 64f), PrintTape = new Rect(448f, 96f, 64f, 40f),
            PrintNote = new Rect(256f, 160f, 128f, 80f), PrintMirror = new Rect(384f, 160f, 64f, 96f);

        /// <summary>印刷物を一枚貼る。turn は面の中で回す角。度</summary>
        static void Print(Bank bank, Face3 on, float x, float y, float wide, float high, float lift, Rect cell, float turn = 0f)
        {
            var c = Mathf.Cos(turn * Mathf.Deg2Rad);
            var s = Mathf.Sin(turn * Mathf.Deg2Rad);
            System.Func<float, float, Vector3> at = (px, py) => on.P(x + px * c - py * s, y + px * s + py * c, lift);
            var w = wide * 0.5f;
            var h = high * 0.5f;
            // 隣の升の色が縁へ滲まないように、半画素だけ内へ寄せる
            float u0 = (cell.xMin + 0.5f) / 512f, u1 = (cell.xMax - 0.5f) / 512f;
            float v0 = 1f - (cell.yMax - 0.5f) / 256f, v1 = 1f - (cell.yMin + 0.5f) / 256f;
            bank.Patch(at(w, -h), at(-w, -h), at(-w, h), at(w, h),
                new Vector2(u1, v0), new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1));
        }

        /// <summary>丸い印刷物。升の真ん中の円だけを、扇の形で貼る。inset は升の縁から円までの画素</summary>
        static void Badge(Bank bank, Face3 on, float x, float y, float radius, float lift, Rect cell, float inset)
        {
            const int seg = 16;
            var mid = new Vector2(cell.center.x / 512f, 1f - cell.center.y / 256f);
            var reach = cell.width * 0.5f - inset;
            System.Func<int, Vector2> way = i => new Vector2(Mathf.Cos(i * Mathf.PI * 2f / seg), Mathf.Sin(i * Mathf.PI * 2f / seg));
            System.Func<int, Vector3> at = i => on.P(x + way(i).x * radius, y + way(i).y * radius, lift);
            System.Func<int, Vector2> uv = i => mid + new Vector2(way(i).x * reach / 512f, way(i).y * reach / 256f);
            for (var i = 0; i < seg; i += 2)
                bank.Patch(on.P(x, y, lift), at(i + 2), at(i + 1), at(i), mid, uv(i + 2), uv(i + 1), uv(i));
        }

        /// <summary>摘み。裾の広い胴と、少し膨らんだ頭</summary>
        static void Knob(Bank bank, Vector3 at, Vector3 way, float radius, float tall, int sides)
        {
            Turned(bank, at, at + way * tall, sides, radius, radius * 0.94f, radius * 0.84f, radius * 0.80f, radius * 0.66f, 0f);
        }

        /// <summary>丸い頭のねじ</summary>
        static void Screw(Bank bank, Vector3 at, Vector3 way) { Turned(bank, at, at + way * 0.005f, 6, 0.0085f, 0.006f, 0f); }

        // ---- 計器盤 ----------------------------------------------------------

        /// <summary>
        /// 計器盤。詰め物を包んだ天板が手前へ被さり、その下の面が 4 cm 奥へ引いている。
        /// 天板の手前の縁は z 0.508、煙草の箱の載る所（z 0.535〜0.60）は 1.300 で平ら
        /// </summary>
        static void Dash(Inside inside, Bank steel, Bank gap, Bank chrome, Bank print, Bank lamp, Bank tail)
        {
            var pad = inside.Pad;
            Loft(pad, -0.86f, 0.86f,
                new Vector2(0.950f, 0.985f), new Vector2(0.600f, 0.983f), new Vector2(0.550f, 0.988f), new Vector2(0.523f, 1.000f),
                new Vector2(0.516f, 1.018f), new Vector2(0.525f, 1.034f), new Vector2(0.547f, 1.040f), new Vector2(0.547f, 1.040f),
                new Vector2(0.547f, 1.236f), new Vector2(0.547f, 1.236f), new Vector2(0.522f, 1.238f), new Vector2(0.510f, 1.252f),
                new Vector2(0.508f, 1.272f), new Vector2(0.516f, 1.290f), new Vector2(0.535f, 1.300f), new Vector2(0.600f, 1.300f),
                new Vector2(0.632f, 1.292f), new Vector2(0.665f, 1.280f), new Vector2(0.970f, 1.280f));
            // 当ての縫い目。天板の縁に沿って一本
            gap.Box(new Vector3(0f, 1.2995f, 0.6055f), new Vector3(1.71f, 0.003f, 0.0035f));
            // 面の下の縁を走る鍍金の筋
            Cable(chrome, new[] { new Vector3(-0.82f, 1.044f, 0.543f), new Vector3(0.82f, 1.044f, 0.543f) }, Vector3.up, 0.005f, 0.005f, 6);
            // 天板と扉の内張りの境を埋める当て。奥へ下がった天板の脇に内張りの革が覗かないようにする
            foreach (var x in new[] { -0.822f, 0.822f })
                Cable(pad, new[] { new Vector3(x, 1.286f, 0.600f), new Vector3(x, 1.288f, 0.660f), new Vector3(x, 1.288f, 0.850f) }, Vector3.up, 0.016f, 0.020f, 8, 0.7f);
            // 計器盤の下の奥の壁。足元から前が抜けて見えないように塞ぐ
            inside.Mat.Box(new Vector3(0f, 0.840f, 0.935f), new Vector3(1.76f, 0.330f, 0.020f));

            Tray(inside, gap, print);
            Demister(pad, gap);

            // 助手席の掴まり手。両端が天板に刺さる革巻きの棒
            Cable(pad, Bow(new Vector3(-0.67f, 1.285f, 0.622f), new Vector3(-0.33f, 1.285f, 0.622f), new Vector3(0f, 0.066f, 0f), 10),
                Vector3.up, 0.014f, 0.012f, 8);
            foreach (var x in new[] { -0.662f, -0.338f })
                Ring(chrome, new Vector3(x, 1.290f, 0.622f), Vector3.up, 0.024f, 0.012f, 0.007f, 10);

            GloveBox(inside, gap, chrome);
            Console(inside, steel, gap, chrome, print, lamp, tail);
            DriverPanel(inside, steel, gap, chrome, lamp, tail);
            foreach (var x in new[] { -0.695f, 0.695f }) Vent(pad, gap, chrome, x, 1.146f, 0.190f, 0.130f);
        }

        /// <summary>天板の物置き。助手席の前。折った地図とカセットとペンが載っている</summary>
        static void Tray(Inside inside, Bank gap, Bank print)
        {
            var top = new Face3 { At = new Vector3(0f, 1.280f, 0f), R = Vector3.right, U = Vector3.forward };
            Plate(gap, top, -0.47f, 0.745f, 0.56f, 0.150f, 0.003f, 0.002f, 0.02f);
            Frame(inside.Pad, top, -0.47f, 0.745f, 0.610f, 0.200f, 0.045f, 0.026f, 0.020f);
            // 地図帳。畳んだ地図が一枚、下から覗く
            Print(print, top, -0.585f, 0.752f, 0.165f, 0.120f, 0.0060f, PrintMap, -14f);
            var book = Quaternion.AngleAxis(-7f, Vector3.up);
            var at = new Vector3(-0.560f, 1.294f, 0.745f);
            inside.Pad.Box(at, new Vector3(0.176f, 0.012f, 0.128f), book);
            Print(print, new Face3 { At = at, R = book * Vector3.right, U = book * Vector3.forward }, 0f, 0f, 0.180f, 0.132f, 0.0068f, PrintCover);
            // カセット二本。一本は裏返しで札が見えない
            for (var i = 0; i < 2; i++)
            {
                var turn = Quaternion.AngleAxis(i == 0 ? 16f : -24f, Vector3.up);
                var tape = new Vector3(i == 0 ? -0.375f : -0.262f, 1.290f, i == 0 ? 0.735f : 0.758f);
                gap.Box(tape, new Vector3(0.102f, 0.012f, 0.064f), turn);
                if (i == 0) Print(print, new Face3 { At = tape, R = turn * Vector3.right, U = turn * Vector3.forward }, 0f, 0f, 0.088f, 0.052f, 0.0068f, PrintTape);
            }
        }

        /// <summary>曇り止めの吹き出し。ガラスの下の縁に沿って二列</summary>
        static void Demister(Bank pad, Bank gap)
        {
            var top = new Face3 { At = new Vector3(0f, 1.280f, 0f), R = Vector3.right, U = Vector3.forward };
            foreach (var x in new[] { -0.50f, 0.26f })
            {
                Plate(gap, top, x, 0.892f, 0.43f, 0.048f, 0.003f, 0.002f, 0.02f);
                Frame(pad, top, x, 0.892f, 0.46f, 0.074f, 0.030f, 0.014f, 0.009f);
                for (var k = 0; k < 9; k++)
                    pad.Box(new Vector3(x - 0.176f + k * 0.044f, 1.284f, 0.892f), new Vector3(0.010f, 0.010f, 0.050f));
            }
        }

        /// <summary>物入れの蓋。胡桃の板に、押し下げる取っ手と鍵穴</summary>
        static void GloveBox(Inside inside, Bank gap, Bank chrome)
        {
            const float x = -0.385f;
            const float y = 1.140f;
            Plate(gap, DashWall, x, y, 0.408f, 0.186f, 0.002f, 0.001f, 0.016f);
            Plate(inside.Wood, DashWall, x, y, 0.396f, 0.174f, 0.016f, 0.007f, 0.014f);
            Frame(chrome, DashWall, x, y + 0.052f, 0.104f, 0.036f, 0.016f, 0.006f, 0.021f);
            Plate(gap, DashWall, x, y + 0.052f, 0.094f, 0.026f, 0.0175f, 0.001f, 0.012f);
            Cable(chrome, new[] { DashWall.P(x - 0.036f, y + 0.052f, 0.024f), DashWall.P(x + 0.036f, y + 0.052f, 0.024f) }, Vector3.up,
                0.005f, 0.008f, 8);
            Knob(chrome, DashWall.P(x, y + 0.016f, 0.015f), Vector3.back, 0.010f, 0.006f, 10);
            gap.Box(DashWall.P(x, y + 0.016f, 0.021f), new Vector3(0.0025f, 0.009f, 0.002f));
        }

        /// <summary>
        /// 中央の操作盤。上からラジオ、暖房の滑り摘み、押しボタン。判定点 (-0.02, 1.19, 0.70) はラジオの奥にある。
        /// ラジオの目盛りの上に、消えかけの灯りを細く一本置く。車内で光る物は計器とこれだけ
        /// </summary>
        static void Console(Inside inside, Bank steel, Bank gap, Bank chrome, Bank print, Bank lamp, Bank tail)
        {
            const float x = -0.010f;
            Plate(inside.Wood, DashWall, x, 1.139f, 0.320f, 0.190f, 0.020f, 0.008f, 0.014f);
            // ラジオ
            const float ry = 1.190f;
            const float face = 0.026f;
            Plate(gap, DashWall, x, ry, 0.222f, 0.074f, face, 0.002f, 0.008f);
            Print(print, DashWall, x, ry, 0.216f, 0.0675f, face + 0.0008f, PrintRadio);
            Frame(chrome, DashWall, x, ry, 0.232f, 0.084f, 0.012f, 0.006f, 0.030f);
            // 目盛りの灯りと、雑音しか拾わない所で止めた針
            lamp.Box(DashWall.P(x, ry + 0.0265f, face + 0.0018f), new Vector3(0.176f, 0.0022f, 0.0014f));
            tail.Box(DashWall.P(x + 0.047f, ry + 0.0145f, face + 0.0022f), new Vector3(0.0034f, 0.024f, 0.0020f));
            foreach (var side in new[] { -1f, 1f })
            {
                var at = DashWall.P(x + side * 0.137f, ry, 0.018f);
                Ring(gap, at, Vector3.back, 0.0205f, 0.008f, 0.004f, 12);
                Knob(chrome, at, Vector3.back, 0.0165f, 0.026f, 12);
            }
            // 暖房
            const float hy = 1.118f;
            Plate(gap, DashWall, x, hy, 0.222f, 0.052f, 0.0225f, 0.002f, 0.006f);
            Print(print, DashWall, x, hy, 0.216f, 0.048f, 0.0232f, PrintHeater);
            var slots = new[] { 0.42f, 0.72f, 0.25f };
            for (var i = 0; i < 3; i++)
            {
                // 溝は絵の x 58〜228、y 92・111・130 画素にある
                var px = Mathf.Lerp(58f, 228f, slots[i]) / 256f - 0.5f;
                var py = 0.5f - (12f + 19f * i) / 64f;
                Plate(chrome, new Face3 { At = DashWall.P(0f, 0f, 0.022f), R = Vector3.right, U = Vector3.up },
                    x + px * 0.216f, hy + py * 0.048f, 0.011f, 0.013f, 0.012f, 0.004f, 0.003f);
            }
            // 押しボタン
            for (var k = 0; k < 5; k++)
                Plate(k == 4 ? tail : steel, new Face3 { At = DashWall.P(0f, 0f, 0.018f), R = Vector3.right, U = Vector3.up },
                    x + (k - 2) * 0.046f, 1.068f, 0.038f, 0.020f, k == 1 ? 0.007f : 0.012f, 0.005f, 0.005f);
        }

        /// <summary>運転席の前の板。跳ね上げ式のスイッチ、警告灯、差したままの鍵</summary>
        static void DriverPanel(Inside inside, Bank steel, Bank gap, Bank chrome, Bank lamp, Bank tail)
        {
            Plate(gap, DashWall, 0.375f, 1.139f, 0.424f, 0.192f, 0.002f, 0.001f, 0.016f);
            Plate(inside.Wood, DashWall, 0.375f, 1.139f, 0.412f, 0.180f, 0.012f, 0.006f, 0.014f);
            for (var k = 0; k < 3; k++)
            {
                var at = DashWall.P(0.205f + k * 0.042f, 1.186f, 0.012f);
                Ring(chrome, at, Vector3.back, 0.012f, 0.005f, 0.005f, 10);
                var tip = at + new Vector3(0f, k == 1 ? 0.016f : -0.016f, -0.022f);
                Turned(chrome, at, tip, 6, 0.0035f, 0.0045f, 0.0060f, 0.0045f, 0f);
            }
            foreach (var spot in new[] { 0.500f, 0.545f })
            {
                var at = DashWall.P(spot, 1.186f, 0.012f);
                Ring(chrome, at, Vector3.back, 0.012f, 0.004f, 0.005f, 10);
                Turned(spot < 0.52f ? tail : steel, at, at + Vector3.back * 0.006f, 8, 0.008f, 0.0065f, 0f);
            }
            // 鍵。柱の右。輪に小さい札が下がっている
            var hole = DashWall.P(0.515f, 1.112f, 0.012f);
            Knob(chrome, hole, Vector3.back, 0.017f, 0.010f, 12);
            chrome.Box(hole + new Vector3(0f, 0f, -0.024f), new Vector3(0.005f, 0.022f, 0.030f));
            Cable(steel, new[] { hole + new Vector3(0f, -0.008f, -0.034f), hole + new Vector3(0.003f, -0.030f, -0.036f) }, Vector3.right, 0.0022f, 0.0022f, 4);
            inside.Pad.Box(hole + new Vector3(0.004f, -0.050f, -0.036f), new Vector3(0.024f, 0.042f, 0.006f), Quaternion.Euler(0f, 24f, 6f));
        }

        /// <summary>吹き出し口ひとつ。暗い奥、丸い枠、下を向いた細い羽根、向きを変える摘み</summary>
        static void Vent(Bank pad, Bank gap, Bank chrome, float x, float y, float wide, float high)
        {
            Plate(gap, DashWall, x, y, wide - 0.010f, high - 0.010f, 0.002f, 0.001f, 0.016f);
            Frame(pad, DashWall, x, y, wide, high, 0.024f, 0.017f, 0.024f);
            Frame(chrome, new Face3 { At = DashWall.P(0f, 0f, 0.0215f), R = Vector3.right, U = Vector3.up }, x, y, wide - 0.012f, high - 0.012f,
                0.018f, 0.004f, 0.0045f);
            const int slats = 6;
            var room = high - 0.040f;
            for (var k = 0; k < slats; k++)
                pad.Box(DashWall.P(x, y - room * 0.5f + room * (k + 0.5f) / slats, 0.012f), new Vector3(wide - 0.036f, 0.0035f, 0.016f),
                    Quaternion.Euler(-24f, 0f, 0f));
            Cable(chrome, new[] { DashWall.P(x, y - 0.014f, 0.023f), DashWall.P(x, y + 0.014f, 0.023f) }, Vector3.back, 0.005f, 0.005f, 6);
        }

        /// <summary>
        /// メーターの塊。**夜の車内で自分から光っているのはここと、ラジオの細い一本だけ。**
        ///
        /// 灯りを足さずに、Unlit の絵一枚でそれを出す。傾きも高さも、道の見える縁（<see cref="SightY"/>）と、
        /// 調べる対象の印が埋まらない隙間の二つで挟まれている。動かす時は両方を測り直すこと。
        /// 計器の上に庇は付けない。手前へ突き出した板が運転席から見えて邪魔になる
        /// </summary>
        static void Binnacle(Bank pad, Bank dials, Bank chrome)
        {
            var outward = PodLean * Vector3.back;
            new Cushion
            {
                At = PodAt, Size = new Vector3(0.560f, 0.160f, 0.140f), Turn = Quaternion.LookRotation(PodLean * Vector3.up, outward),
                Round = 0.0095f, Corner = 0.028f, Crown = 0f, Plain = pad.Texel, Back = false
            }.Into(pad);
            Panel(dials, PodFace, DialWide, DialHigh, PodLean);
            // 盤を囲む枠と、計器ごとの鍍金の輪。中心と半径は絵（tools/make-drive.py の dials）と同じ画素。燃料計の輪は FuelDial が持つ
            var on = new Face3 { At = PodFace, R = PodLean * Vector3.right, U = PodLean * Vector3.up };
            Frame(pad, on, 0f, 0f, 0.504f, 0.1395f, 0.022f, 0.012f, 0.009f);
            foreach (var dial in new[] { new Vector2(74f, 52f), new Vector2(190f, 52f), new Vector2(292f, 34f) })
            {
                var radius = dial.y / 512f * DialWide;
                Ring(chrome, on.P((dial.x / 512f - 0.5f) * DialWide, 0f, 0.0005f), on.Out, radius + 0.0045f, 0.004f, 0.005f, dial.y > 40f ? 28 : 20);
            }
        }

        // ---- 扉 --------------------------------------------------------------

        /// <summary>
        /// 扉の内張りに付く金物と物入れ。side は -1 が助手席側、1 が運転席側。内へは x 0.779 より出さない
        /// </summary>
        static void DoorFittings(Bank trim, Bank pad, Bank gap, Bank chrome, Bank print, float side)
        {
            var on = DoorWall(side);
            var inward = on.Out;
            System.Func<float, float> at = z => -side * z;
            // 引き手。革巻きの棒の両端を鍍金の座が受ける
            Cable(pad, Bow(OnDoor(side, 0.155f, 1.205f, 0f), OnDoor(side, 0.365f, 1.205f, 0f), inward * 0.034f, 10), Vector3.up, 0.007f, 0.012f, 8);
            foreach (var z in new[] { 0.158f, 0.362f }) Plate(chrome, on, at(z), 1.205f, 0.030f, 0.046f, 0.010f, 0.005f, 0.012f);
            // 扉を開けるレバー。窪んだ皿の中
            Plate(gap, on, at(0.455f), 1.212f, 0.096f, 0.046f, 0.003f, 0.001f, 0.016f);
            Frame(chrome, on, at(0.455f), 1.212f, 0.104f, 0.054f, 0.018f, 0.007f, 0.007f);
            Cable(chrome, new[] { OnDoor(side, 0.482f, 1.212f, 0.006f), OnDoor(side, 0.470f, 1.212f, 0.015f), OnDoor(side, 0.418f, 1.209f, 0.017f) },
                Vector3.up, 0.004f, 0.009f, 6);
            // 声の出る所。丸い網
            var cone = OnDoor(side, 0.420f, 0.930f, 0f);
            Turned(gap, cone, cone + inward * 0.004f, 16, 0.070f, 0.068f, 0f);
            Ring(pad, cone, inward, 0.078f, 0.014f, 0.012f, 18);
            foreach (var r in new[] { 0.050f, 0.034f, 0.018f }) Ring(pad, cone + inward * 0.003f, inward, r, 0.005f, 0.004f, 14);
            // 膨らんだ物入れ。口の上に暗がりを置き、地図の頭を覗かせる
            Plate(trim, on, at(-0.02f), 0.868f, 0.640f, 0.150f, 0.036f, 0.018f, 0.030f, 0.004f);
            Plate(gap, on, at(-0.02f), 0.950f, 0.600f, 0.018f, 0.018f, 0.004f, 0.006f);
            Cable(pad, new[] { OnDoor(side, -0.332f, 0.945f, 0.030f), OnDoor(side, 0.292f, 0.945f, 0.030f) }, Vector3.up, 0.008f, 0.008f, 6);
            if (print != null)
            {
                Print(print, on, at(0.110f), 0.972f, 0.150f, 0.112f, 0.012f, PrintCover, 7f);
                Print(print, on, at(-0.090f), 0.965f, 0.120f, 0.080f, 0.010f, PrintNote, -5f);
            }
            // 窓の縁の施錠の摘み
            var pin = new Vector3(side * 0.850f, 1.350f, -0.440f);
            Turned(chrome, pin, pin + Vector3.up * 0.034f, 8, 0.0045f, 0.0045f, 0.0085f, 0.0075f, 0f);
            // 内張りの止めねじ
            foreach (var z in new[] { -0.420f, 0.540f })
                foreach (var y in new[] { 0.775f, 1.262f }) Screw(chrome, OnDoor(side, z, y, 0f), inward);
        }

        /// <summary>
        /// 窓の回し把手。暗い座に鍍金の腕を載せる。夜でも形が読めるように、把手の後ろは暗くしておく。
        /// hub と knob は (z, y)
        /// </summary>
        static void Crank(Bank pad, Bank gap, Bank chrome, float side, Vector2 hub, Vector2 knob)
        {
            var inward = new Vector3(-side, 0f, 0f);
            var root = OnDoor(side, hub.x, hub.y, 0.017f);
            Turned(gap, root - inward * 0.014f, root + inward * 0.002f, 16, 0.052f, 0.052f, 0.048f, 0f);
            Turned(chrome, root, root + inward * 0.013f, 12, 0.024f, 0.022f, 0.014f, 0f);
            var mid = Vector2.Lerp(hub, knob, 0.5f);
            Cable(chrome, new[] { root + inward * 0.007f, OnDoor(side, mid.x, mid.y, 0.025f), OnDoor(side, knob.x, knob.y, 0.025f) }, inward, 0.0085f, 0.0050f, 8);
            var grip = OnDoor(side, knob.x, knob.y, 0.021f);
            Turned(pad, grip, grip + inward * 0.020f, 10, 0.010f, 0.013f, 0.0145f, 0.012f, 0f);
        }

        // ---- 天井と柱 --------------------------------------------------------

        /// <summary>
        /// 柱と窓の上枠。布で巻いた、角の丸い棒。
        /// 前の柱はガラスの間口（|x| 0.83）の外に立てるので、正面の道は削らない
        /// </summary>
        static void Pillars(Bank cloth)
        {
            var rise = Quaternion.Euler(-10f, 0f, 0f) * Vector3.up;
            foreach (var side in new[] { -1f, 1f })
            {
                var front = new Vector3(side * 0.865f, 1.585f, 0.905f);
                Cable(cloth, new[] { front - rise * 0.32f, front, front + rise * 0.32f }, Vector3.right, 0.0425f, 0.0425f, 12, 0.5f);
                Cable(cloth, new[] { new Vector3(side * 0.865f, 1.280f, -0.615f), new Vector3(side * 0.865f, 1.900f, -0.615f) }, Vector3.right, 0.070f, 0.0425f, 12, 0.45f);
                Cable(cloth, new[] { new Vector3(side * 0.865f, 1.850f, -0.570f), new Vector3(side * 0.865f, 1.850f, 0.830f) }, Vector3.right, 0.0375f, 0.0425f, 12, 0.5f);
            }
            // 風防の上の縁
            Cable(cloth, new[] { new Vector3(-0.83f, 1.878f, 0.862f), new Vector3(0.83f, 1.878f, 0.862f) }, Vector3.up, 0.020f, 0.016f, 10, 0.7f);
        }

        /// <summary>
        /// 天井の布。骨のあいだで布が 1.4 cm 垂れ、骨の所で縫い目が立つ。
        /// 一枚の平らな板だった時は、見上げると画面の上半分が模様の付いた壁に見えた
        /// </summary>
        static void Headliner(Bank cloth, Bank pad)
        {
            var bows = new[] { 0.860f, 0.480f, 0.100f, -0.280f, -0.690f };
            const float roof = 1.8785f;
            for (var b = 0; b + 1 < bows.Length; b++)
            {
                var line = new Vector2[7];
                for (var i = 0; i < line.Length; i++)
                {
                    var t = i / (float)(line.Length - 1);
                    line[i] = new Vector2(Mathf.Lerp(bows[b], bows[b + 1], t), roof - 0.014f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * t)), 0.6f));
                }
                Loft(cloth, -0.850f, 0.850f, line);
                if (b > 0) pad.Box(new Vector3(0f, roof, bows[b]), new Vector3(1.70f, 0.006f, 0.005f));
            }
        }

        /// <summary>
        /// 日よけ二枚。跳ね上げて天井に沿わせてある。真ん中（|x| 0.16 の内）は鏡の印があるので空ける。
        /// 運転席の裏には書き付け、助手席の裏には畳んだ地図を挟んである
        /// </summary>
        static void Visors(Bank pad, Bank cloth, Bank chrome, Bank print)
        {
            foreach (var side in new[] { -1f, 1f })
            {
                var x = side * 0.425f;
                Cable(chrome, new[] { new Vector3(x - 0.235f, 1.852f, 0.800f), new Vector3(x + 0.235f, 1.852f, 0.800f) }, Vector3.up, 0.005f, 0.005f, 6);
                var turn = Quaternion.Euler(-4f, 0f, 0f);
                // 下から見上げる面。見る側の右が +x、上が車の後ろ
                var under = new Face3 { At = new Vector3(0f, 1.862f, 0.718f), R = Vector3.right, U = turn * Vector3.back };
                Plate(cloth, under, x, 0f, 0.450f, 0.158f, 0.020f, 0.009f, 0.030f, 0.002f);
                // 縁の玉縁と、物を挟む帯
                Print(print, under, x + side * 0.055f, -0.004f, side > 0f ? 0.125f : 0.150f, side > 0f ? 0.082f : 0.112f, 0.0212f,
                    side > 0f ? PrintNote : PrintMap, side > 0f ? 4f : -6f);
                pad.Box(under.P(x, 0.030f, 0.0215f), new Vector3(0.446f, 0.0025f, 0.016f), turn);
                foreach (var end in new[] { -0.215f, 0.215f })
                    Turned(chrome, new Vector3(x + end, 1.880f, 0.800f), new Vector3(x + end, 1.846f, 0.800f), 8, 0.013f, 0.011f, 0.008f, 0f);
            }
        }

        /// <summary>天井の灯りの笠。点けない。鍍金の縁と乳白の蓋</summary>
        static void DomeLamp(Bank chrome, Bank lens, Vector3 at)
        {
            Ring(chrome, at, Vector3.down, 0.062f, 0.012f, 0.014f, 18);
            Turned(lens, at, at + Vector3.down * 0.024f, 16, 0.052f, 0.052f, 0.044f, 0.026f, 0f);
        }

        /// <summary>天井の横の吊り手。革巻きで、両端を鍍金の座が受ける</summary>
        static void GrabHandle(Bank pad, Bank chrome, float side, float z)
        {
            var from = new Vector3(side * 0.822f, 1.848f, z - 0.125f);
            var to = new Vector3(side * 0.822f, 1.848f, z + 0.125f);
            Cable(pad, Bow(from, to, new Vector3(-side * 0.030f, -0.034f, 0f), 10), Vector3.up, 0.011f, 0.010f, 8);
            foreach (var end in new[] { from, to })
                Turned(chrome, end + new Vector3(side * 0.006f, 0f, 0f), end + new Vector3(-side * 0.012f, 0f, 0f), 10, 0.022f, 0.021f, 0.014f, 0f);
        }

        /// <summary>座席の帯。中柱の上の金具から床へ垂れ、途中に留め金が下がる</summary>
        static void Belt(Bank pad, Bank chrome, float side)
        {
            var x = side * 0.812f;
            Ribbon(pad, new List<Vector3>
            {
                new Vector3(x + side * 0.008f, 1.735f, -0.600f), new Vector3(x - side * 0.004f, 1.690f, -0.597f), new Vector3(x - side * 0.006f, 1.400f, -0.585f),
                new Vector3(x - side * 0.010f, 1.160f, -0.575f), new Vector3(x - side * 0.004f, 0.940f, -0.582f), new Vector3(x, 0.700f, -0.590f)
            }, new Vector3(0f, 0f, side * 0.023f));
            var post = new Face3 { At = new Vector3(side * 0.8225f, 0f, 0f), R = new Vector3(0f, 0f, -side), U = Vector3.up };
            Plate(chrome, post, side * 0.600f, 1.745f, 0.064f, 0.034f, 0.016f, 0.006f, 0.014f);
            Plate(chrome, post, side * 0.583f, 1.270f, 0.054f, 0.062f, 0.022f, 0.004f, 0.012f);
            Plate(pad, post, side * 0.583f, 1.276f, 0.036f, 0.012f, 0.0235f, 0.002f, 0.004f);
        }

        /// <summary>
        /// ルームミラー。判定点 (0, 1.66, 0.66)。角の丸い筐に、式で描く鏡面（<see cref="RearView"/>）を嵌める。
        ///
        /// 面を 16 度下へ向けてある。文面の「角度が悪くて、自分の顔は映らない」がそれで、目より高い所の鏡が下を向いていれば、
        /// 映るのは座面と後ろの窓だけになる。筐の手前の端は印（0, 1.83, 0.66）の 4 cm 奥にある
        /// </summary>
        static void RearMirror(Transform car, Bank pad, Bank gap, Bank chrome)
        {
            var lean = Quaternion.Euler(-16f, 0f, 0f);
            var at = new Vector3(0f, 1.828f, 0.745f);
            var on = new Face3 { At = at, R = lean * Vector3.right, U = lean * Vector3.up };
            new Cushion
            {
                At = at, Size = new Vector3(0.318f, 0.105f, 0.046f), Turn = lean,
                Round = 0.012f, Corner = 0.010f, Crown = 0f, Plain = pad.Texel
            }.Into(pad);
            var face = at + lean * new Vector3(0f, 0f, -0.0255f);
            gap.Box(face, new Vector3(0.286f, 0.082f, 0.008f), lean);
            RearView(car, face + lean * new Vector3(0f, 0f, -0.0055f), lean, new Vector2(0.286f, 0.082f));
            var front = on;
            front.At = on.P(0f, 0f, 0.020f);
            Frame(pad, front, 0f, 0f, 0.312f, 0.106f, 0.022f, 0.014f, 0.016f);
            Frame(chrome, front, 0f, 0f, 0.290f, 0.086f, 0.012f, 0.004f, 0.0145f);
            // 夜の眩しさを切り替える爪
            pad.Box(on.P(0f, -0.057f, 0.016f), new Vector3(0.026f, 0.014f, 0.010f), lean);
            // 風防の上の縁から下りる腕と座
            Cable(chrome, new[] { new Vector3(0f, 1.884f, 0.846f), new Vector3(0f, 1.862f, 0.806f), new Vector3(0f, 1.834f, 0.764f) }, Vector3.right, 0.007f, 0.007f, 6);
            Turned(chrome, new Vector3(0f, 1.890f, 0.850f), new Vector3(0f, 1.868f, 0.842f), 10, 0.026f, 0.024f, 0.012f, 0f);
        }

        // ---- ハンドルと小物 --------------------------------------------------

        /// <summary>
        /// 柱の覆いと、方向指示とワイパーのレバー。柱は回らないので車体の側に入れる。
        /// レバーは輪の 5 cm 奥、輪の芯から 12 cm までに収めて、輪を握る指に当てない
        /// </summary>
        static void Column(Bank pad, Bank chrome)
        {
            var tilt = Quaternion.Euler(WheelLean, 0f, 0f);
            Cable(pad, new[]
            {
                WheelAt + tilt * new Vector3(0f, 0f, 0.024f), WheelAt + tilt * new Vector3(0f, -0.002f, 0.034f),
                WheelAt + tilt * new Vector3(0f, -0.004f, 0.090f), WheelAt + tilt * new Vector3(0f, -0.006f, WheelColumn + 0.020f)
            }, tilt * Vector3.up, 0.044f, 0.036f, 14, 0.7f);
            foreach (var side in new[] { -1f, 1f })
            {
                var root = WheelAt + tilt * new Vector3(side * 0.036f, 0.006f, 0.052f);
                var tip = WheelAt + tilt * new Vector3(side * 0.118f, 0.022f, 0.050f);
                Turned(chrome, root, tip, 6, 0.0040f, 0.0040f);
                Turned(pad, Vector3.Lerp(root, tip, 0.62f), tip, 8, 0.0055f, 0.0080f, 0.0085f, 0.0075f, 0f);
            }
        }

        /// <summary>フロントガラスの隅の車検の札と、変速機の横の紙コップ</summary>
        static void Clutter(Bank paper, Bank gap, Bank pad, Bank print)
        {
            // 札はガラスの内側、助手席側の下の隅。道の見える縁より下の、天板の際に置く
            var glass = new Face3 { At = GlassAt + GlassLean * new Vector3(0f, 0f, -0.0125f), R = Vector3.right, U = GlassLean * Vector3.up };
            Badge(print, glass, -0.755f, -0.235f, 0.036f, 0f, PrintDisc, 1.5f);
            // 変速機の覆い（天板 0.935）に載せた受けと、飲みかけの紙コップ
            var foot = new Vector3(-0.035f, 0.934f, 0.385f);
            Ring(pad, foot, Vector3.up, 0.050f, 0.012f, 0.022f, 14);
            Sweep(paper, foot, Vector3.up, Run(paper, new Vector2(0.002f, 0.029f), new Vector2(0.088f, 0.039f), new Vector2(0.091f, 0.0405f),
                new Vector2(0.092f, 0.038f), new Vector2(0.070f, 0.0355f)), 14, 0f, 360f);
            Turned(gap, foot + Vector3.up * 0.068f, foot + Vector3.up * 0.0705f, 12, 0.036f, 0.030f, 0f);
        }
    }
}
