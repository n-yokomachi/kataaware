using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 外装の丸い物と小物。前後の灯り・番号板・蝶番・取っ手・鏡・腰の玉縁・屋根の荷台。
    ///
    /// 外板は平らな鉄板のまま、縁と金物だけを丸くする。平らな板と丸い縁の境で光が切れて、
    /// 遠くからでも板を曲げて継いだ車に見える
    /// </summary>
    public static partial class BuildDrive
    {
        /// <summary>
        /// 腰の玉縁。外板と窓の枠の継ぎ目に被せた鉄の帯。前後に一本で通す。
        /// 開くドアの分は扉と一緒に振れるように分ける
        /// </summary>
        static void BeltBead(Bank steel, float side, float from, float to)
        {
            var x = side * (BodyHalf + 0.002f);
            Turned(steel, new Vector3(x, BeltY + 0.010f, from), new Vector3(x, BeltY + 0.010f, to), 6, 0f, 0.015f, 0.015f, 0f);
        }

        /// <summary>ドアの金物。蝶番二枚・取っ手・鍵穴</summary>
        static void DoorIron(Bank steel, Bank gap, float side)
        {
            // 露わな蝶番。板と、軸の筒。この車は継ぎ目を隠さない
            foreach (var y in new[] { 0.80f, 1.20f })
            {
                steel.Box(new Vector3(side * (BodyHalf + 0.004f), y, 0.875f), new Vector3(0.016f, 0.072f, 0.100f));
                var pin = new Vector3(side * (BodyHalf + 0.014f), y, 0.938f);
                Turned(steel, pin + Vector3.down * 0.050f, pin + Vector3.up * 0.050f, 6, 0f, 0.015f, 0.015f, 0.015f, 0.015f, 0f);
                foreach (var z in new[] { 0.850f, 0.895f })
                {
                    var bolt = new Vector3(side * (BodyHalf + 0.010f), y, z);
                    Turned(steel, bolt, bolt + Vector3.right * side * 0.010f, 6, 0.011f, 0.009f, 0f);
                }
            }
            // 取っ手。楕円の座の窪みに、引く棒が渡してある
            gap.Box(new Vector3(side * (BodyHalf + 0.002f), 1.170f, 0.420f), new Vector3(0.008f, 0.056f, 0.150f));
            new Cushion
            {
                At = new Vector3(side * (BodyHalf + 0.030f), 1.176f, 0.420f), Size = new Vector3(0.190f, 0.020f, 0.030f),
                Turn = Quaternion.LookRotation(Vector3.up, Vector3.right * side), Round = 0.010f, Corner = 0.012f, Crown = 0f, Plain = steel.Texel
            }.Into(steel);
            foreach (var z in new[] { 0.345f, 0.495f })
                steel.Box(new Vector3(side * (BodyHalf + 0.012f), 1.176f, z), new Vector3(0.028f, 0.026f, 0.030f));
            var key = new Vector3(side * BodyHalf, 1.090f, 0.420f);
            Turned(steel, key, key + Vector3.right * side * 0.012f, 8, 0.018f, 0.016f, 0f);
        }

        /// <summary>扉の鏡の筐の真ん中。side は左が -1、右が 1</summary>
        static Vector3 WingAt(float side) { return new Vector3(side * 1.062f, 1.490f, 0.860f); }

        /// <summary>扉の鏡の向き。運転席の方へ振る</summary>
        static Quaternion WingTurn(float side) { return Quaternion.Euler(0f, side * 20f, 0f); }

        /// <summary>扉の鏡の、景色が映る所の幅と高さ。m</summary>
        static readonly Vector2 WingGlass = new Vector2(0.098f, 0.146f);

        /// <summary>
        /// 鏡。腕木と、角を丸めた殻と鏡面。**外へ出す量は塞ぐ箱（1.06）の内に収める。**
        /// 歩いていて頭が鏡を通り抜けると、車体をすり抜けたのと同じに見える
        /// </summary>
        static void SideMirror(Bank body, Bank steel, Bank glass, float side)
        {
            Turned(steel, new Vector3(side * 0.965f, 1.440f, 0.895f), new Vector3(side * 1.045f, 1.480f, 0.880f), 6, 0.011f, 0.011f);
            // 筐は前へ丸くふくらむ
            var turn = WingTurn(side);
            var at = WingAt(side);
            new Cushion
            {
                At = at, Size = new Vector3(0.122f, 0.074f, 0.172f),
                Turn = turn * Quaternion.LookRotation(Vector3.up, Vector3.forward), Round = 0.026f, Corner = 0.026f, Crown = 0.008f, Plain = body.Texel
            }.Into(body);
            Panel(glass, at + turn * new Vector3(0f, 0f, -0.0375f), 0.104f, 0.152f, turn);
            // 映っている後ろの道は WingViews が重ねる
            var on = new Face3 { At = at, R = turn * Vector3.right, U = Vector3.up };
            Frame(body, on, 0f, 0f, 0.120f, 0.170f, 0.024f, 0.010f, 0.044f);
        }

        /// <summary>前照灯ひとつ。鉄の縁と、膨らんだガラス。at は灯りの面の中心、way は照らす向き、radius はガラスの半径</summary>
        static void HeadLamp(Bank steel, Bank gap, Bank lens, Vector3 at, Vector3 way, float radius)
        {
            Sweep(steel, at, way, Run(steel,
                new Vector2(-0.030f, radius + 0.026f), new Vector2(0.014f, radius + 0.026f), new Vector2(0.030f, radius + 0.016f),
                new Vector2(0.030f, radius + 0.004f), new Vector2(0.018f, radius - 0.002f)), 16, 0f, 360f);
            Turned(lens, at + way * 0.016f, at + way * 0.044f, 16, radius, radius * 0.92f, radius * 0.70f, radius * 0.38f, 0f);
            // 灯りの座。輪の裏の暗がり
            Sweep(gap, at, way, Run(gap, new Vector2(-0.004f, radius + 0.040f), new Vector2(-0.004f, radius * 0.9f)), 16, 0f, 360f);
        }

        /// <summary>丸い小さな灯り。鉄の座と、膨らんだ蓋。way は光の向く側</summary>
        static void SmallLamp(Bank steel, Bank lens, Vector3 at, Vector3 way, float radius)
        {
            Turned(steel, at, at + way * 0.018f, 12, radius + 0.012f, radius + 0.010f, radius, 0f);
            Turned(lens, at + way * 0.016f, at + way * 0.040f, 12, radius, radius * 0.92f, radius * 0.62f, 0f);
        }

        /// <summary>緩衝器。角を丸めた鉄の角材。way は外の向き（前なら +z）</summary>
        static void Bumper(Bank steel, Bank gap, Vector3 at, Vector3 way, float tall, float deep)
        {
            new Cushion
            {
                At = at, Size = new Vector3(BodyHalf * 2f + 0.02f, deep, tall), Turn = Quaternion.LookRotation(Vector3.up, way),
                Round = 0.022f, Corner = 0.022f, Crown = 0.002f, Plain = steel.Texel
            }.Into(steel);
            foreach (var x in new[] { -0.80f, -0.24f, 0.24f, 0.80f })
            {
                var bolt = at + way * (deep * 0.5f - 0.002f) + Vector3.right * x;
                Turned(gap, bolt, bolt + way * 0.008f, 6, 0.016f, 0.014f, 0f);
            }
        }

        /// <summary>
        /// 番号板。淡い板に、点を並べた字を七つ。way は板の向く側。
        /// 字の並びは実在の番号の形式に合わせない
        /// </summary>
        static void NumberPlate(Bank lens, Bank gap, Vector3 at, Vector3 way, string text)
        {
            const float wide = 0.460f;
            const float tall = 0.110f;
            var turn = Quaternion.LookRotation(way, Vector3.up);
            lens.Box(at, new Vector3(wide, tall, 0.012f), turn);
            // 縁。板の外を細く囲う
            gap.Box(at - way * 0.004f, new Vector3(wide + 0.020f, tall + 0.020f, 0.010f), turn);
            var right = Vector3.Cross(Vector3.up, -way);
            const float cell = 0.0138f;
            var x = -wide * 0.5f + 0.030f;
            foreach (var letter in text)
            {
                if (letter == ' ') { x += cell * 2.2f; continue; }
                var rows = PlateFont(letter);
                for (var r = 0; r < 5; r++)
                    for (var c = 0; c < 3; c++)
                    {
                        if ((rows[r] >> (2 - c) & 1) == 0) continue;
                        // 横に続く点は一枚にまとめる
                        var len = 1;
                        while (c + len < 3 && (rows[r] >> (2 - c - len) & 1) == 1) len++;
                        var from = at + way * 0.0075f + right * (x + c * cell) + Vector3.up * (cell * (2.5f - r - 1f));
                        var over = right * (cell * len);
                        var up = Vector3.up * cell;
                        gap.Quad(from + over, from, from + up, from + over + up);
                        c += len - 1;
                    }
                x += cell * 3.9f;
            }
        }

        /// <summary>番号板の字。横 3 点を 1 行に、上から 5 行</summary>
        static int[] PlateFont(char letter)
        {
            switch (letter)
            {
                case 'L': return new[] { 4, 4, 4, 4, 7 };
                case 'H': return new[] { 5, 5, 7, 5, 5 };
                case '0': return new[] { 7, 5, 5, 5, 7 };
                case '1': return new[] { 2, 6, 2, 2, 7 };
                case '2': return new[] { 7, 1, 7, 4, 7 };
                case '4': return new[] { 5, 5, 7, 1, 1 };
                case '7': return new[] { 7, 1, 1, 2, 2 };
                case '8': return new[] { 7, 5, 7, 5, 7 };
                default: return new int[5];
            }
        }

        /// <summary>
        /// 屋根の荷台。鉄の管を二段に回し、桟を渡して、奥に巻いた布を革の帯で留める。
        /// 屋根は目の高さ（1.6）より上なので、近くでは管と巻いた布の下半分だけが見える
        /// </summary>
        static void RoofRack(Inside inside, Bank steel)
        {
            const float x = 0.760f;
            const float back = -2.02f;
            const float front = 0.36f;
            var low = ShellTop + 0.050f;
            var high = ShellTop + 0.140f;
            foreach (var y in new[] { low, high })
            {
                for (var s = 0; s < 2; s++)
                {
                    var side = s == 0 ? -x : x;
                    Turned(steel, new Vector3(side, y, back), new Vector3(side, y, front), 6, 0.013f, 0.013f);
                }
                foreach (var z in new[] { back, front })
                    Turned(steel, new Vector3(-x, y, z), new Vector3(x, y, z), 6, 0.013f, 0.013f);
            }
            // 脚。雨樋の上に立つ
            foreach (var z in new[] { back, -1.22f, -0.43f, front })
                for (var s = 0; s < 2; s++)
                {
                    var side = s == 0 ? -1f : 1f;
                    Turned(steel, new Vector3(side * x, high, z), new Vector3(side * x, low, z), 6, 0.011f, 0.011f);
                    Turned(steel, new Vector3(side * x, low, z), new Vector3(side * (x + 0.140f), ShellTop - 0.040f, z), 6, 0.012f, 0.012f);
                }
            // 桟。荷を載せる面
            for (var i = 1; i < 7; i++)
                steel.Box(new Vector3(0f, low + 0.008f, Mathf.Lerp(back, front, i / 7f)), new Vector3(x * 2f, 0.010f, 0.046f));

            // 巻いた布。端に巻きの渦が覗く
            var roll = new Vector3(0f, low + 0.118f, back + 0.240f);
            var canvas = inside.Canvas;
            Turned(canvas, roll + Vector3.left * 0.560f, roll + Vector3.right * 0.560f, 12,
                0f, 0.088f, 0.106f, 0.108f, 0.101f, 0.107f, 0.108f, 0.103f, 0.107f, 0.104f, 0.088f, 0f);
            foreach (var at in new[] { -0.300f, 0.290f })
                Sweep(inside.Pad, roll + Vector3.right * at, Vector3.right, Run(inside.Pad,
                    new Vector2(-0.018f, 0.108f), new Vector2(-0.018f, 0.113f), new Vector2(0.018f, 0.113f), new Vector2(0.018f, 0.108f)), 12, 0f, 360f);
        }

        /// <summary>
        /// 前の翼板の脇の物。空気の取り入れ口・方向の小灯・型の名の板。左右とも同じ
        /// </summary>
        static void WingFittings(Bank steel, Bank gap, Bank lens, float side)
        {
            var face = side * BodyHalf;
            gap.Box(new Vector3(face, 1.085f, 1.045f), new Vector3(0.008f, 0.150f, 0.135f));
            for (var k = 0; k < 5; k++)
                steel.Box(new Vector3(face + side * 0.004f, 1.025f + k * 0.030f, 1.045f), new Vector3(0.010f, 0.011f, 0.135f),
                    Quaternion.Euler(0f, 0f, side * 25f));
            SmallLamp(steel, lens, new Vector3(face, 1.080f, 2.290f), Vector3.right * side, 0.022f);
        }

        /// <summary>後ろの脇の物。燃料の口（運転席の側）と、泥除けの後ろのゴムの垂れ</summary>
        static void RearFittings(Bank steel, Bank gap)
        {
            var cap = new Vector3(BodyHalf, 1.100f, -1.930f);
            Turned(steel, cap, cap + Vector3.right * 0.012f, 12, 0.070f, 0.068f, 0f);
            Turned(steel, cap + Vector3.right * 0.010f, cap + Vector3.right * 0.034f, 10, 0.046f, 0.046f, 0.040f, 0f);
            for (var s = 0; s < 2; s++)
                foreach (var z in new[] { AxleFrontZ, AxleRearZ })
                    gap.Box(new Vector3((s == 0 ? -1f : 1f) * 0.870f, 0.420f, z - ArchR - 0.012f), new Vector3(0.235f, 0.330f, 0.012f),
                        Quaternion.Euler(4f, 0f, 0f));
        }
    }
}
