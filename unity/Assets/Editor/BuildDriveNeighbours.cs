using System.Collections.Generic;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 共用のガレージに停まっている、自分以外の車の形。
    ///
    /// 平らな板と箱で組んでいた時は、雨だれの筋の付いた塗りと合わさって、すぐ隣の車が木の箱に見えた。
    /// 脇腹の膨らみ・肩の丸み・寝かせた窓・円い泥除けの抜きを持つ皮を張り、寸法（<see cref="Motor"/>）だけで車種を変える
    /// </summary>
    public static partial class BuildDrive
    {
        /// <summary>脇腹と肩の境の丸み。m</summary>
        const float NeighbourRound = 0.075f;

        /// <summary>
        /// 車 1 台。座標は車の中心を原点、鼻を +z に取り、<see cref="MotorSkin.At"/> で区画へ置く。
        ///
        /// **当たりは mesh ではなく箱で持たせる。** 塗りの入れ物は何台ぶんも一つの mesh に
        /// まとまっているので、MeshCollider を貼ると台ごとに切れない。車体を包む箱を
        /// 1 台に 1 つ置けば足りるし、非凸の MeshCollider より軽い。
        /// 箱は Garage の下にあるので、乗り込んだ瞬間に当たりごと消える
        /// </summary>
        static void Park(Transform group, Bank[] paints, Bank steel, Bank dark, Bank glass,
            Bank tyre, Bank lens, Bank tail, Motor m, int which)
        {
            var body = paints[m.paint];
            // 鼻先を止め線の 0.2 手前に置く。区画の奥行きは車より長いので、尻に余りが出る
            var h = new MotorSkin(m, new Vector3(m.bayX, 0f, m.rowZ + m.face * (BayDeep * 0.5f - 0.20f) - m.face * m.nose));
            Skin(body, h);
            Glazing(body, glass, dark, steel, h);
            Muzzle(steel, dark, lens, h, which);
            Rump(steel, dark, lens, tail, h, which);
            Wheels(tyre, steel, dark, h);
            // 車台の暗がり。無いと脇から車の下が見通せて、車体が浮く
            h.Box(dark, new Vector3(0f, m.sill - 0.085f, (m.tail + m.nose) * 0.5f), new Vector3(m.half * 2f - 0.40f, 0.230f, m.nose - m.tail - 0.40f));
            if (m.near) CloseUp(steel, dark, h);

            // 当たり。車体を包む箱ひとつ
            var stop = new GameObject("Block" + (which + 1));
            stop.transform.SetParent(group, false);
            var box = stop.AddComponent<BoxCollider>();
            box.center = h.At(0f, (GarageFloorY + m.roof) * 0.5f, (m.tail + m.nose) * 0.5f);
            box.size = new Vector3(m.half * 2f + 0.14f, m.roof - GarageFloorY, m.nose - m.tail + 0.26f);
        }

        /// <summary>車輪四つと、抜きの奥の暗がり</summary>
        static void Wheels(Bank tyre, Bank steel, Bank dark, MotorSkin h)
        {
            var m = h.M;
            foreach (var z in new[] { m.axleF, m.axleR })
                for (var s = 0; s < 2; s++)
                {
                    var side = s == 0 ? -1f : 1f;
                    var axis = h.Way(Vector3.right * side);
                    var at = h.At(side * (m.half - 0.105f), h.HubY, z);
                    if (m.far)
                    {
                        // 遠い車輪。踏み面と側面だけの輪に、鉄の皿を一枚
                        const float half = 0.095f;
                        Sweep(tyre, at, axis, new[]
                        {
                            new Vector3(-half, m.tyre, 0f), new Vector3(half, m.tyre, 0.50f),
                            new Vector3(half, m.tyre, 0.50f), new Vector3(half * 0.8f, m.tyre * 0.66f, 1f)
                        }, 10, 0f, 360f);
                        Sweep(steel, at, axis, Run(steel, new Vector2(half * 0.8f, m.tyre * 0.68f), new Vector2(half * 0.3f, m.tyre * 0.45f), new Vector2(half * 0.7f, 0f)), 8, 0f, 360f);
                        Sweep(dark, h.At(side * (m.half - 0.230f), h.HubY, z), axis, Run(dark, new Vector2(0f, h.Arch), new Vector2(0f, 0f)), 8, -90f, 180f);
                        continue;
                    }
                    // 止めねじと抜き穴は、すぐ隣の車だけに付ける
                    Tyre(tyre, at, axis, m.tyre, 0.195f, m.near ? 18 : 12);
                    RoadWheel(steel, dark, at, axis, m.tyre, 0.195f, m.near ? 14 : 8, m.near);
                    // 抜きの奥の暗がり
                    var rim = h.At(side * (m.half - 0.030f), h.HubY, z);
                    Sweep(dark, rim, axis, Run(dark, new Vector2(0f, h.Arch), new Vector2(-0.280f, h.Arch)), m.near ? 12 : 8, -90f, 180f);
                    Sweep(dark, rim - axis * 0.280f, axis, Run(dark, new Vector2(0f, h.Arch), new Vector2(0f, 0f)), 8, -90f, 180f);
                }
        }

        /// <summary>隣の車 1 台の寸法から決まる曲面と、区画への置き方</summary>
        sealed class MotorSkin
        {
            public readonly Motor M;
            public readonly float HubY, Arch;
            /// <summary>窓の下の縁と上の縁の前後の端。下は腰の線、上は屋根の縁</summary>
            public readonly float LowFront, LowBack, TopFront, TopBack;
            /// <summary>屋根の縁の高さ。ここから上が屋根の丸み</summary>
            public readonly float Eaves;
            readonly Vector3 origin;
            readonly Quaternion turn;

            /// <param name="origin">車の中心を置く所。地面の高さは 0</param>
            public MotorSkin(Motor m, Vector3 origin) : this(m, origin, Quaternion.Euler(0f, m.face > 0f ? 0f : 180f, 0f)) { }

            /// <param name="turn">鼻の向き。回さなければ +z</param>
            public MotorSkin(Motor m, Vector3 origin, Quaternion turn)
            {
                M = m;
                HubY = GarageFloorY + m.tyre;
                Arch = m.tyre + 0.065f;
                this.origin = origin;
                this.turn = turn;
                Eaves = m.roof - 0.055f;
                // 窓の倒れ。背の高い車と四輪駆動は立ち、背の低い車は寝る
                var tall = Eaves - m.belt;
                var upright = m.roof > 1.7f;
                LowFront = m.cabNose + (upright ? 0.02f : 0.10f);
                TopFront = LowFront - tall * (upright ? 0.28f : 0.72f);
                LowBack = m.box ? m.tail + 0.020f : m.cabBack - (upright ? 0f : 0.14f);
                TopBack = m.box ? m.tail + 0.075f : LowBack + tall * (upright ? 0.08f : 0.66f);
            }

            public Vector3 At(float x, float y, float z) { return origin + turn * new Vector3(x, y, z); }
            public Vector3 At(Vector3 p) { return origin + turn * p; }
            public Vector3 Way(Vector3 d) { return turn * d; }
            public Quaternion Turn(Vector3 forward, Vector3 up) { return Quaternion.LookRotation(turn * forward, turn * up); }
            public void Box(Bank bank, Vector3 centre, Vector3 size) { bank.Box(At(centre), size, turn); }

            /// <summary>外板の幅の半分。脇腹がいちばん張り、敷居と腰の線へ向けてすぼむ。鼻と尻でも少し絞る</summary>
            public float Side(float y, float z)
            {
                var t = Mathf.InverseLerp(M.sill, M.belt, y) - 0.52f;
                var ends = Mathf.Max(Mathf.InverseLerp(M.nose - 0.75f, M.nose, z), Mathf.InverseLerp(M.tail + 0.60f, M.tail, z));
                return M.half - 0.150f * t * t - 0.070f * ends * ends;
            }

            /// <summary>脇腹の上の縁。客室の横では腰の線、ボンネットと荷室の横では天板の肩の下</summary>
            public float Top(float z)
            {
                var low = M.hood - NeighbourRound;
                var front = Mathf.InverseLerp(LowFront - 0.10f, LowFront + 0.12f, z);
                var back = M.box ? 0f : Mathf.InverseLerp(LowBack + 0.10f, LowBack - 0.12f, z);
                return Mathf.Lerp(M.belt, low, Mathf.SmoothStep(0f, 1f, Mathf.Max(front, back)));
            }

            /// <summary>窓の面の上の点。side は左右、t は後ろ 0 から前 1、up は腰の線 0 から屋根の縁 1。外へ out だけ浮かせる</summary>
            public Vector3 Pane(float side, float t, float up, float outward = 0f)
            {
                var low = Side(M.belt, 0f) - 0.012f;
                var x = Mathf.Lerp(low, low - (M.roof > 1.7f ? 0.050f : 0.115f), up) + outward;
                var back = Mathf.Lerp(LowBack, TopBack, up);
                var front = Mathf.Lerp(LowFront, TopFront, up);
                return new Vector3(side * x, Mathf.Lerp(M.belt, Eaves, up), Mathf.Lerp(back, front, t));
            }

            /// <summary>窓の面の上で、前後の位置 z に当たる t</summary>
            public float PaneT(float z, float up)
            {
                return Mathf.InverseLerp(Mathf.Lerp(LowBack, TopBack, up), Mathf.Lerp(LowFront, TopFront, up), z);
            }
        }

        /// <summary>通りに停める車の種。0 と 1 は小さなハッチバック、2 は箱型のセダン、3 は長いエステート</summary>
        static readonly Motor[] StreetCars =
        {
            new Motor { half = 0.80f, nose = 1.92f, tail = -1.92f, sill = 0.32f, belt = 0.98f, roof = 1.44f, hood = 0.93f,
                cabBack = -1.12f, cabNose = 0.56f, axleF = 1.22f, axleR = -1.20f, tyre = 0.29f, box = true },
            new Motor { half = 0.82f, nose = 1.98f, tail = -1.94f, sill = 0.33f, belt = 0.95f, roof = 1.40f, hood = 0.89f,
                cabBack = -1.12f, cabNose = 0.50f, axleF = 1.27f, axleR = -1.23f, tyre = 0.30f, box = true },
            new Motor { half = 0.85f, nose = 2.18f, tail = -2.18f, sill = 0.34f, belt = 1.00f, roof = 1.43f, hood = 0.95f,
                cabBack = -0.88f, cabNose = 0.70f, axleF = 1.34f, axleR = -1.30f, tyre = 0.30f, box = false },
            new Motor { half = 0.85f, nose = 2.16f, tail = -2.18f, sill = 0.34f, belt = 1.00f, roof = 1.45f, hood = 0.95f,
                cabBack = -0.62f, cabNose = 0.72f, axleF = 1.33f, axleR = -1.30f, tyre = 0.30f, box = true }
        };

        /// <summary>
        /// 通りや敷地に停めてある車を 1 台置く。ほかの場面の組み立てからも呼ぶ。
        ///
        /// at は車の真ん中の地面、yaw は鼻の向き（0 が +z、東回り）、kind は車の種（<see cref="StreetCars"/> を巡る）。
        /// far なら遠くから見る粗い形で、1 台が 1,000 ポリゴンほど。
        /// 入れ物は塗り・鉄・黒（ゴムと奥の暗がり）・ガラス・淡い灯り・赤い灯りの順で、同じ物を渡せば混ざる
        /// </summary>
        public static void StreetCar(Bank paint, Bank steel, Bank dark, Bank glass, Bank lens, Bank red, Vector3 at, float yaw, int kind, bool far)
        {
            var m = StreetCars[(kind % StreetCars.Length + StreetCars.Length) % StreetCars.Length];
            m.far = far;
            m.face = 1f;
            // 高さは車庫の床（GarageFloorY）から測ってあるので、そのぶん下げて地面へ着ける
            var h = new MotorSkin(m, at + Vector3.down * GarageFloorY, Quaternion.Euler(0f, yaw, 0f));
            Skin(paint, h);
            Glazing(paint, glass, dark, steel, h);
            Muzzle(steel, dark, lens, h, -1);
            Rump(steel, dark, lens, red, h, -1);
            Wheels(dark, steel, dark, h);
            h.Box(dark, new Vector3(0f, m.sill - 0.085f, (m.tail + m.nose) * 0.5f), new Vector3(m.half * 2f - 0.40f, 0.230f, m.nose - m.tail - 0.40f));
            // 番号板。遠い車は、白い板に字の並びの帯を一本
            var front = new Vector3(0f, m.sill + 0.165f, m.nose + 0.012f);
            var back = new Vector3(0f, m.sill + 0.200f, m.tail - 0.012f);
            if (far)
            {
                foreach (var plate in new[] { front, back })
                {
                    h.Box(lens, plate, new Vector3(0.460f, 0.110f, 0.014f));
                    h.Box(dark, plate, new Vector3(0.380f, 0.050f, 0.020f));
                }
                return;
            }
            var text = StreetPlate(at, kind);
            NumberPlate(lens, dark, h.At(front), h.Way(Vector3.forward), text);
            NumberPlate(lens, dark, h.At(back), h.Way(Vector3.back), text);
        }

        /// <summary>停めた所と種から番号を決める。組み直しても同じ車は同じ番号になる</summary>
        static string StreetPlate(Vector3 at, int kind)
        {
            const string digits = "124780";                // PlateFont が持っている数字
            var seed = Mathf.Abs(Mathf.RoundToInt(at.x * 37f) * 131 + Mathf.RoundToInt(at.z * 29f) * 17 + kind * 53);
            var text = seed % 2 == 0 ? "HL " : "LH ";
            for (var i = 0; i < 5; i++)
            {
                text += digits[seed % (i == 0 ? 5 : 6)];
                seed = seed / 3 + 7 * i + 11;
            }
            return text;
        }

        // ---- 外板 --------------------------------------------------------------------------

        /// <summary>塗りの絵は縦 1.6 m で一巡し、下の端に泥の撥ねがある。脇腹は床からの高さで貼る</summary>
        static Vector2 PaintUv(float along, float y) { return new Vector2(along * 0.62f, y / 1.6f); }

        /// <summary>脇腹・ボンネット・鼻・尻・屋根の皮</summary>
        static void Skin(Bank body, MotorSkin h)
        {
            var m = h.M;
            var crown = h.HubY + h.Arch;
            var back = m.tail + NeighbourRound;
            var front = m.nose - NeighbourRound;
            for (var s = 0; s < 2; s++)
            {
                var side = s == 0 ? -1f : 1f;
                // 抜きの頂きから上は、前後に一枚で通す。下の帯とは縦の割りが違うので、6 mm 重ねて隙を見せない
                Flank(body, h, side, Stations(back, front, 0.24f), new[] { 0f, 0.35f, 0.72f, 1f }, z => crown - 0.006f, h.Top);
                // 下の帯。抜きのあいだ
                Flank(body, h, side, Stations(back, m.axleR - h.Arch, 0.30f), new[] { 0f, 0.5f, 1f }, z => m.sill, z => crown);
                Flank(body, h, side, Stations(m.axleR + h.Arch, m.axleF - h.Arch, 0.45f), new[] { 0f, 0.5f, 1f }, z => m.sill, z => crown);
                Flank(body, h, side, Stations(m.axleF + h.Arch, front, 0.30f), new[] { 0f, 0.5f, 1f }, z => m.sill, z => crown);
                foreach (var z in new[] { m.axleF, m.axleR }) ArchFill(body, h, side, z);
            }

            // ボンネットから鼻先を回って敷居まで
            var nose = new List<Vector2>
            {
                new Vector2(h.LowFront - 0.06f, m.hood + 0.004f), new Vector2(h.LowFront + 0.20f, m.hood),
                new Vector2(Mathf.Lerp(h.LowFront, m.nose, 0.60f), m.hood - 0.012f), new Vector2(m.nose - 0.130f, m.hood - 0.034f),
                new Vector2(m.nose - 0.040f, m.hood - 0.062f), new Vector2(m.nose - 0.004f, m.hood - 0.110f),
                new Vector2(m.nose, Mathf.Lerp(m.sill, m.hood, 0.55f)), new Vector2(m.nose - 0.030f, m.sill)
            };
            Deck(body, h, nose, 1f);
            var rump = m.box
                ? new List<Vector2> { new Vector2(m.tail + 0.030f, m.belt), new Vector2(m.tail, m.belt - 0.060f) }
                : new List<Vector2>
                {
                    new Vector2(h.LowBack + 0.06f, m.hood + 0.004f), new Vector2(h.LowBack - 0.16f, m.hood),
                    new Vector2(m.tail + 0.130f, m.hood - 0.014f), new Vector2(m.tail + 0.036f, m.hood - 0.034f), new Vector2(m.tail, m.hood - 0.090f)
                };
            rump.Add(new Vector2(m.tail + 0.004f, Mathf.Lerp(m.sill, m.hood, 0.45f)));
            rump.Add(new Vector2(m.tail + 0.030f, m.sill));
            Deck(body, h, rump, -1f);
            Roof(body, h);
        }

        static List<float> Stations(float from, float to, float step)
        {
            var list = new List<float>();
            if (to - from < 0.02f) return list;
            var n = Mathf.Max(1, Mathf.CeilToInt((to - from) / step));
            for (var i = 0; i <= n; i++) list.Add(Mathf.Lerp(from, to, i / (float)n));
            return list;
        }

        /// <summary>脇腹の一区切り。levels は下の縁から上の縁までの割合</summary>
        static void Flank(Bank body, MotorSkin h, float side, List<float> stations, float[] levels,
            System.Func<float, float> low, System.Func<float, float> high)
        {
            if (stations.Count < 2) return;
            var points = new Vector3[stations.Count * levels.Length];
            var uvs = new Vector2[points.Length];
            for (var r = 0; r < levels.Length; r++)
                for (var c = 0; c < stations.Count; c++)
                {
                    // 上から下を見た並びが右と左で逆になる
                    var z = side > 0f ? stations[c] : stations[stations.Count - 1 - c];
                    var y = Mathf.Lerp(low(z), high(z), levels[r]);
                    points[r * stations.Count + c] = h.At(side * h.Side(y, z), y, z);
                    uvs[r * stations.Count + c] = PaintUv(z, y);
                }
            body.Sheet(points, uvs, stations.Count);
        }

        /// <summary>泥除けの抜き。四角く空いた所を円い縁まで埋め、縁を少し立てる</summary>
        static void ArchFill(Bank body, MotorSkin h, float side, float axle)
        {
            const int step = 12;
            var points = new Vector3[(step + 1) * 3];
            var uvs = new Vector2[points.Length];
            for (var i = 0; i <= step; i++)
            {
                var t = side > 0f ? i / (float)step : 1f - i / (float)step;
                var a = Mathf.PI * (1f - t);
                var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var far = h.Arch / Mathf.Max(Mathf.Abs(way.x), Mathf.Abs(way.y));
                for (var k = 0; k < 3; k++)
                {
                    // 折り返した縁・円い縁・四角の縁
                    var p = way * (k == 2 ? far : h.Arch);
                    var y = Mathf.Max(h.HubY + p.y, h.M.sill);
                    var z = axle + p.x;
                    points[k * (step + 1) + i] = h.At(side * (h.Side(y, z) - (k == 0 ? 0.040f : 0f)), y, z);
                    uvs[k * (step + 1) + i] = PaintUv(z, y);
                }
            }
            body.Sheet(points, uvs, step + 1);
        }

        /// <summary>
        /// 天板と、その先の立ち面をひと続きに張る。path は (z, y) で、客室の側から外の端を回って敷居まで。
        /// 左右の縁は <see cref="NeighbourRound"/> だけ丸く落ちて、脇腹の上の縁と端に重なる。way は前なら 1、後ろなら -1
        /// </summary>
        static void Deck(Bank body, MotorSkin h, List<Vector2> path, float way)
        {
            const float r = NeighbourRound;
            const int wide = 9;
            var points = new Vector3[path.Count * wide];
            var uvs = new Vector2[points.Length];
            var run = 0f;
            for (var i = 0; i < path.Count; i++)
            {
                var a = path[Mathf.Max(0, i - 1)];
                var b = path[Mathf.Min(path.Count - 1, i + 1)];
                var d = (b - a).normalized;
                var n = new Vector2(-d.y, d.x) * way;
                if (i > 0) run += Vector2.Distance(path[i - 1], path[i]);
                var upright = Mathf.Abs(d.y);
                for (var c = 0; c < wide; c++)
                {
                    float inset, drop, frac;
                    EdgeAt(c, out inset, out drop, out frac);
                    var p = path[i] - n * (drop * r);
                    var half = h.Side(Mathf.Clamp(p.y, h.M.sill, h.M.belt), p.x);
                    var x = frac * (half - inset * r);
                    // 真ん中が少し高い
                    p += n * (0.018f * (1f - frac * frac) * (inset > 0.9f ? 1f : 0f));
                    points[i * wide + c] = h.At(x * way, p.y, p.x);
                    uvs[i * wide + c] = Vector2.Lerp(new Vector2(x * 0.62f, 0.55f + run * 0.30f), PaintUv(x, p.y), upright);
                }
            }
            body.Sheet(points, uvs, wide);
        }

        /// <summary>天板の横の並び。縁の丸みの 3 列と、中の 3 列。inset は縁から内へ、drop は下がる量（丸みの半径が 1）</summary>
        static void EdgeAt(int c, out float inset, out float drop, out float frac)
        {
            var k = c < 5 ? c : 8 - c;
            var sign = c < 4 ? -1f : 1f;
            inset = k == 0 ? 0f : k == 1 ? 0.293f : 1f;
            drop = k == 0 ? 1f : k == 1 ? 0.293f : 0f;
            frac = k <= 2 ? sign : k == 3 ? sign * 0.5f : 0f;
        }

        /// <summary>屋根。縁を丸めた一枚の板で、窓の上に載る</summary>
        static void Roof(Bank body, MotorSkin h)
        {
            const int wide = 9;
            const float r = 0.052f;
            var front = h.TopFront + 0.030f;
            var back = h.TopBack - 0.030f;
            var rows = new[]
            {
                new Vector2(back, 1f), new Vector2(back + r * 0.293f, 0.293f), new Vector2(back + r, 0f),
                new Vector2(Mathf.Lerp(back, front, 0.5f), -0.35f),
                new Vector2(front - r, 0f), new Vector2(front - r * 0.293f, 0.293f), new Vector2(front, 1f)
            };
            var points = new Vector3[rows.Length * wide];
            var uvs = new Vector2[points.Length];
            for (var i = 0; i < rows.Length; i++)
                for (var c = 0; c < wide; c++)
                {
                    float inset, drop, frac;
                    EdgeAt(c, out inset, out drop, out frac);
                    var half = h.Pane(1f, 0f, 1f).x + 0.022f;
                    var y = h.M.roof - 0.010f - r * Mathf.Min(1f, Mathf.Max(0f, drop) + rows[i].y) + 0.018f * (1f - frac * frac);
                    var x = frac * (half - inset * r);
                    points[i * wide + c] = h.At(x, y, rows[i].x);
                    uvs[i * wide + c] = new Vector2(x * 0.62f, 0.42f + (rows[i].x - back) * 0.18f);
                }
            body.Sheet(points, uvs, wide);
            // 屋根の裏。窓から覗いた時に向こうが抜けない
            var low = h.Eaves + 0.004f;
            var w = h.Pane(1f, 0f, 1f).x;
            body.Quad(h.At(-w, low, back + 0.02f), h.At(w, low, back + 0.02f), h.At(w, low, front - 0.02f), h.At(-w, low, front - 0.02f));
        }

        // ---- 窓 ----------------------------------------------------------------------------

        /// <summary>ガラスと柱と、窓の向こう。ガラスは外を向いた面 1 枚ずつ</summary>
        static void Glazing(Bank body, Bank glass, Bank dark, Bank steel, MotorSkin h)
        {
            var m = h.M;
            for (var s = 0; s < 2; s++)
            {
                var side = s == 0 ? -1f : 1f;
                Leaf4(glass, h, side, 0f, 1f, 0f, 1f, 0f);
                // 柱。前・扉のあいだ・後ろ。後ろの柱は、段のある車では屋根から荷室へ流れて太い
                Leaf4(body, h, side, 1f - 0.055f / (h.LowFront - h.LowBack), 1f, 0f, 1f, 0.006f);
                var mid = 0.02f;
                PillarAt(body, h, side, mid - 0.040f, mid + 0.040f);
                var last = m.box ? 0.085f : 0.200f;
                Leaf4(body, h, side, 0f, last / (h.LowFront - h.LowBack), 0f, 1f, 0.006f);
                if (m.box) PillarAt(body, h, side, m.tail + 1.02f, m.tail + 1.10f);
                // 窓の下と上の桟。腰の線と屋根の縁に明るい一本ずつ。古い英国の車の顔付きはこれで決まる
                Trim(steel, h, side, 0.020f, 0.012f);
                Trim(steel, h, side, 0.975f, 0.010f);
            }
            // 風防と後ろのガラス。真ん中がわずかに前へ膨らむ
            Screen(glass, h, true, 0f, 0f);
            Screen(glass, h, false, 0f, 0f);
            foreach (var front in new[] { true, false })
            {
                ScreenPost(body, h, front, -1f);
                ScreenPost(body, h, front, 1f);
                // 窓の下のゴム
                var t = front ? 1f : 0f;
                var a = h.Pane(-1f, t, 0.02f);
                var b = h.Pane(1f, t, 0.02f);
                var fwd = Vector3.forward * (front ? 0.020f : -0.020f);
                Turned(dark, h.At(a + fwd), h.At(b + fwd), 5, 0.012f, 0.012f);
            }

            // 客室の床。これより下は見えない
            var w = h.Side(m.belt, 0f) - 0.05f;
            dark.Quad(h.At(-w, m.belt - 0.03f, h.LowFront), h.At(w, m.belt - 0.03f, h.LowFront), h.At(w, m.belt - 0.03f, h.LowBack), h.At(-w, m.belt - 0.03f, h.LowBack));
            if (!m.near)
            {
                // 遠い車は、客室に暗い塊を一つ置く。ガラスが素通しの穴に見えない
                var top = h.Pane(1f, 0f, 1f).x - 0.06f;
                var z0 = h.TopBack + 0.10f;
                var z1 = h.TopFront - 0.06f;
                h.Box(dark, new Vector3(0f, (m.belt + h.Eaves) * 0.5f, (z0 + z1) * 0.5f), new Vector3(top * 2f, h.Eaves - m.belt - 0.02f, z1 - z0));
                return;
            }
            // すぐ隣の車は中が見える。座席と枕と、後ろの長い座席の影
            foreach (var x in new[] { -0.36f, 0.36f })
            {
                Bolster(dark, h, new Vector3(x, m.belt + 0.050f, 0.02f), new Vector3(0.46f, 0.110f, 0.40f), 8f);
                Bolster(dark, h, new Vector3(x, m.belt + 0.305f, -0.030f), new Vector3(0.24f, 0.080f, 0.13f), 8f);
            }
            Bolster(dark, h, new Vector3(0f, m.belt + 0.020f, -0.92f), new Vector3(1.24f, 0.120f, 0.34f), 10f);
            // ハンドルの上の縁と、計器盤
            h.Box(dark, new Vector3(0f, m.belt - 0.02f, h.LowFront - 0.16f), new Vector3(w * 2f - 0.10f, 0.070f, 0.30f));
            Sweep(dark, h.At(0.36f, m.belt + 0.010f, h.LowFront - 0.42f), h.Way(Quaternion.Euler(24f, 0f, 0f) * Vector3.forward), Run(dark,
                new Vector2(0f, 0.176f), new Vector2(-0.011f, 0.187f), new Vector2(0f, 0.198f), new Vector2(0.011f, 0.187f), new Vector2(0f, 0.176f)), 16, 0f, 360f);
        }

        /// <summary>窓の面に沿った四角。t は後ろ 0 から前 1、up は下 0 から上 1</summary>
        static void Leaf4(Bank bank, MotorSkin h, float side, float t0, float t1, float up0, float up1, float lift)
        {
            var a = h.At(h.Pane(side, side > 0f ? t1 : t0, up0, lift));
            var b = h.At(h.Pane(side, side > 0f ? t0 : t1, up0, lift));
            var c = h.At(h.Pane(side, side > 0f ? t0 : t1, up1, lift));
            var d = h.At(h.Pane(side, side > 0f ? t1 : t0, up1, lift));
            bank.Quad(a, b, c, d, 0f, 0.5f);
        }

        /// <summary>立った柱。前後の位置を、下と上で同じ z に取る</summary>
        static void PillarAt(Bank bank, MotorSkin h, float side, float z0, float z1)
        {
            System.Func<float, float, Vector3> at = (z, up) => h.At(h.Pane(side, h.PaneT(z, up), up, 0.006f));
            var from = side > 0f ? z1 : z0;
            var to = side > 0f ? z0 : z1;
            bank.Quad(at(from, 0f), at(to, 0f), at(to, 1f), at(from, 1f), 0f, 0.5f);
        }

        /// <summary>窓の縁の細い桟</summary>
        static void Trim(Bank steel, MotorSkin h, float side, float up, float radius)
        {
            Turned(steel, h.At(h.Pane(side, 0f, up, 0.004f)), h.At(h.Pane(side, 1f, up, 0.004f)), 5, radius, radius);
        }

        /// <summary>風防か後ろのガラス。横に 6 つに割って、真ん中を膨らませる</summary>
        static void Screen(Bank glass, MotorSkin h, bool front, float edge, float lift)
        {
            const int wide = 7;
            var points = new Vector3[wide * 2];
            var uvs = new Vector2[points.Length];
            for (var r = 0; r < 2; r++)
                for (var c = 0; c < wide; c++)
                {
                    var t = c / (wide - 1f) * 2f - 1f;
                    var x = front ? -t : t;
                    var p = h.Pane(1f, front ? 1f : 0f, r);
                    p.x *= x;
                    p.z += (front ? 1f : -1f) * 0.055f * (1f - t * t);
                    points[r * wide + c] = h.At(p);
                    uvs[r * wide + c] = new Vector2(t, r);
                }
            glass.Sheet(points, uvs, wide);
        }

        /// <summary>風防の脇の柱。ガラスの縁を車体の塗りで隠す</summary>
        static void ScreenPost(Bank body, MotorSkin h, bool front, float side)
        {
            var t = front ? 1f : 0f;
            Turned(body, h.At(h.Pane(side, t, -0.05f, -0.012f)), h.At(h.Pane(side, t, 1.02f, -0.012f)), 6, 0.026f, 0.024f);
        }

        /// <summary>座席の背もたれや枕の影。x 幅、y 厚み、z 高さ。lean だけ後ろへ倒す</summary>
        static void Bolster(Bank dark, MotorSkin h, Vector3 at, Vector3 size, float lean)
        {
            var back = Quaternion.Euler(-lean, 0f, 0f);
            new Cushion
            {
                At = h.At(at), Size = size, Turn = h.Turn(back * Vector3.up, back * Vector3.forward),
                Round = 0.035f, Corner = 0.07f, Crown = 0.01f, Plain = 1f
            }.Into(dark);
        }

        // ---- 顔と尻 ------------------------------------------------------------------------

        static readonly string[] NeighbourPlates = { "HL 20714", "LH 11870", "", "", "HL 70481", "LH 87104" };

        /// <summary>格子・前照灯・番号板・緩衝器。台によって、丸い灯りと四角い灯りを分ける</summary>
        static void Muzzle(Bank steel, Bank dark, Bank lens, MotorSkin h, int which)
        {
            var m = h.M;
            var fwd = h.Way(Vector3.forward);
            var y = m.hood - 0.205f;
            var face = m.nose + 0.018f;
            var lamp = h.Side(y, m.nose) - 0.185f;
            // 格子の窪みと桟
            Panel3(dark, h, new Vector3(0f, y, face - 0.012f), new Vector3((lamp - 0.125f) * 2f, 0.030f, 0.165f), 1f, 0.020f);
            for (var k = 0; k < (m.near ? 5 : m.far ? 0 : 3); k++)
            {
                var step = 0.130f / (m.near ? 4f : 2f);
                h.Box(steel, new Vector3(0f, y - 0.065f + k * step, face + 0.004f), new Vector3((lamp - 0.140f) * 2f, 0.010f, 0.014f));
            }
            for (var s = 0; s < 2; s++)
            {
                var side = s == 0 ? -1f : 1f;
                if (which % 2 == 1 && !m.far)
                    HeadLamp(steel, dark, lens, h.At(side * lamp, y, face - 0.014f), fwd, 0.088f);
                else
                {
                    Panel3(steel, h, new Vector3(side * lamp, y, face - 0.012f), new Vector3(0.250f, 0.036f, 0.165f), 1f, 0.018f);
                    Panel3(lens, h, new Vector3(side * lamp, y, face), new Vector3(0.222f, 0.036f, 0.137f), 1f, 0.016f);
                }
                // 緩衝器の下の小さな灯り
                if (!m.far) SmallLamp(steel, lens, h.At(side * (lamp + 0.02f), m.sill + 0.150f, m.nose - 0.004f), fwd, 0.026f);
            }
            if (which >= 0 && NeighbourPlates[which].Length > 0)
                NumberPlate(lens, dark, h.At(0f, m.sill + 0.165f, m.nose + 0.012f), fwd, NeighbourPlates[which]);
            Guard(steel, h, 1f);
        }

        /// <summary>
        /// 緩衝器。前か後ろの棒と、角を回って車輪の手前まで続く左右の端。way は前なら 1、後ろなら -1。
        /// 車体は角へ向けて細くなるので、棒だけだと端が車体から離れて宙に浮く。左右の端は車体の中まで厚みを取って、角の隙間を埋める
        /// </summary>
        static void Guard(Bank steel, MotorSkin h, float way)
        {
            var m = h.M;
            var end = way > 0f ? m.nose : m.tail;
            var y = m.sill + 0.020f;
            Panel3(steel, h, new Vector3(0f, y, end + way * 0.030f), new Vector3(m.half * 2f - 0.02f, 0.120f, 0.125f), way, 0.030f);
            // 車輪の抜きには掛けない
            var room = Mathf.Abs(end - (way > 0f ? m.axleF : m.axleR)) - h.Arch;
            var front = end + way * 0.075f;
            var back = end - way * Mathf.Min(0.34f, room - 0.04f);
            var size = new Vector3(0.130f, 0.121f, Mathf.Abs(front - back));
            for (var s = 0; s < 2; s++)
            {
                var side = s == 0 ? -1f : 1f;
                var at = new Vector3(side * (m.half - 0.004f - size.x * 0.5f), y, (front + back) * 0.5f);
                if (!m.near) { h.Box(steel, at, size); continue; }
                new Cushion
                {
                    At = h.At(at), Size = new Vector3(size.z, size.x, size.y), Turn = h.Turn(Vector3.up, Vector3.right * side),
                    Round = 0.030f, Corner = 0.030f, Crown = 0.002f, Plain = steel.Texel, Back = false
                }.Into(steel);
            }
        }

        /// <summary>尾灯・番号板・緩衝器・荷室の蓋の継ぎ目</summary>
        static void Rump(Bank steel, Bank dark, Bank lens, Bank tail, MotorSkin h, int which)
        {
            var m = h.M;
            var aft = h.Way(Vector3.back);
            var y = Mathf.Lerp(m.sill, m.hood, 0.62f);
            var lamp = h.Side(y, m.tail) - 0.155f;
            for (var s = 0; s < 2; s++)
            {
                var side = s == 0 ? -1f : 1f;
                var up = m.box;
                var size = up ? new Vector3(0.115f, 0.040f, 0.250f) : new Vector3(0.235f, 0.040f, 0.130f);
                Panel3(steel, h, new Vector3(side * lamp, y, m.tail - 0.004f), size + new Vector3(0.024f, 0f, 0.024f), -1f, 0.016f);
                Panel3(tail, h, new Vector3(side * lamp, y, m.tail - 0.014f), size, -1f, 0.016f);
            }
            if (which >= 0 && NeighbourPlates[which].Length > 0)
                NumberPlate(lens, dark, h.At(0f, m.sill + 0.200f, m.tail - 0.012f), aft, NeighbourPlates[which]);
            Guard(steel, h, -1f);
        }

        /// <summary>前か後ろを向いた、縁の丸い板。size は x 幅、y 出、z 高さ</summary>
        static void Panel3(Bank bank, MotorSkin h, Vector3 at, Vector3 size, float way, float round)
        {
            if (h.M.far)
            {
                h.Box(bank, at, new Vector3(size.x, size.z, size.y));
                return;
            }
            new Cushion
            {
                At = h.At(at), Size = size, Turn = h.Turn(Vector3.up, Vector3.forward * way),
                Round = Mathf.Min(round, size.y * 0.9f), Corner = round, Crown = 0.002f, Plain = bank.Texel, Back = false
            }.Into(bank);
        }

        /// <summary>
        /// すぐ隣に停まっている一台の仕上げ。扉の継ぎ目・取っ手・鍵穴・鏡・ワイパー・給油口・排気の先・無線の針金。
        ///
        /// 置く場所はどれも <see cref="Motor"/> の寸法から出す。数を直に書かないのは、
        /// 近くに停める車が別の寸法へ変わってもそのまま付いてくるようにするため
        /// </summary>
        static void CloseUp(Bank steel, Bank dark, MotorSkin h)
        {
            var m = h.M;
            for (var s = 0; s < 2; s++)
            {
                var side = s == 0 ? -1f : 1f;
                // 扉の継ぎ目。前の扉の前縁・扉と扉のあいだ・後ろの扉の後縁。脇腹の膨らみに沿わせる
                foreach (var z in new[] { m.cabNose - 0.05f, 0.02f, m.tail + 1.06f })
                {
                    var way = new List<Vector3>();
                    var low = Mathf.Abs(z - m.axleR) < h.Arch ? h.HubY + Mathf.Sqrt(h.Arch * h.Arch - (z - m.axleR) * (z - m.axleR)) : m.sill;
                    for (var i = 0; i <= 5; i++)
                    {
                        var y = Mathf.Lerp(low, m.belt, i / 5f);
                        way.Add(h.At(side * (h.Side(y, z) + 0.0025f), y, z));
                    }
                    Ribbon(dark, way, h.Way(Vector3.forward * side * 0.0065f));
                }
                // 腰の玉縁の下に、一本の飾り筋
                var line = new List<Vector3>();
                foreach (var z in Stations(m.tail + 0.12f, m.nose - 0.16f, 0.35f))
                    line.Add(h.At(side * (h.Side(m.belt - 0.180f, z) + 0.004f), m.belt - 0.180f, z));
                if (side < 0f) line.Reverse();
                Ribbon(steel, line, Vector3.down * 0.010f);
                // 取っ手と鍵穴。扉ごとに一つ
                foreach (var z in new[] { 0.140f, -0.900f })
                {
                    var x = side * (h.Side(m.belt - 0.105f, z) + 0.016f);
                    new Cushion
                    {
                        At = h.At(x, m.belt - 0.105f, z), Size = new Vector3(0.150f, 0.034f, 0.026f),
                        Turn = h.Turn(Vector3.up, Vector3.right * side), Round = 0.010f, Corner = 0.012f, Crown = 0f, Plain = steel.Texel, Back = false
                    }.Into(steel);
                }
                var key = h.At(side * (h.Side(m.belt - 0.150f, 0.09f) - 0.002f), m.belt - 0.150f, 0.090f);
                Turned(steel, key, key + h.Way(Vector3.right * side) * 0.010f, 8, 0.013f, 0.012f, 0f);
                // 鏡
                var foot = h.Pane(side, 0.93f, 0.06f);
                var head = foot + new Vector3(side * 0.095f, 0.060f, 0.020f);
                Turned(steel, h.At(foot), h.At(head), 6, 0.010f, 0.009f);
                new Cushion
                {
                    At = h.At(head + new Vector3(side * 0.030f, 0.020f, 0f)), Size = new Vector3(0.150f, 0.050f, 0.095f),
                    Turn = h.Turn(Vector3.up, Vector3.forward), Round = 0.020f, Corner = 0.024f, Crown = 0.004f, Plain = steel.Texel
                }.Into(steel);
                // ワイパー。風防の下に二本寝かせる
                var wx = side > 0f ? 0.16f : -0.42f;
                var low2 = h.Pane(1f, 1f, 0.05f);
                Turned(dark, h.At(wx, low2.y, low2.z + 0.066f), h.At(wx + 0.46f, low2.y + 0.050f, low2.z + 0.036f), 5, 0.007f, 0.006f);
            }
            // 給油口。左の後ろの翼板に一つだけ
            var cap = h.At(-(h.Side(m.belt - 0.20f, m.axleR - 0.50f) - 0.002f), m.belt - 0.26f, m.axleR - 0.50f);
            Turned(steel, cap, cap + h.Way(Vector3.left) * 0.014f, 12, 0.058f, 0.056f, 0.044f, 0f);
            // 排気の先。緩衝器の下をくぐらせる
            Turned(steel, h.At(-0.55f, m.sill - 0.10f, m.tail + 0.30f), h.At(-0.55f, m.sill - 0.11f, m.tail - 0.12f), 8, 0.026f, 0.026f);
            // 無線の針金。前の翼板から斜め後ろへ
            var wing = h.At(-(m.half - 0.13f), m.hood - 0.010f, h.LowFront + 0.22f);
            Turned(steel, wing, wing + h.Way(new Vector3(-0.02f, 0.62f, -0.16f)), 4, 0.005f, 0.003f);
        }
    }
}
