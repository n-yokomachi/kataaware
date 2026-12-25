using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 冒頭の回想の舞台。昼の大通りと、逃げ込む路地。
    /// 大通りは人々の歩く向き（+z）へ伸び、路地はその脇道で、口の先に大通りの向かいの建物が見える。
    /// 停電の前と後は、形を替えずに窓と看板の板だけを出し入れする
    /// </summary>
    public static partial class BuildPrologue
    {
        /// <summary>舞台の部品。カットごとに出す物を選ぶ</summary>
        sealed class Stage
        {
            public GameObject street, powerOn, powerOff, adOn, adOff, adBlank, signs;
            public GameObject alley, alleyDusk, alleyNight;
            public Transform vehicles;
        }

        /// <summary>大通りの、道の真ん中から建物の壁まで。m</summary>
        const float Half = 7.5f;
        const float WalkIn = 5.2f;
        const float StreetFrom = -8f, StreetTo = 78f;
        /// <summary>路地の幅の半分と、口と奥</summary>
        const float AlleyHalf = 2.4f, AlleyMouth = 11f, AlleyEnd = -30f;

        /// <summary>石畳の細かさ。1 m あたりの絵の数。石一つが 18 cm になる</summary>
        const float SettsTexel = 0.7f;

        static readonly Vector3 AdAt = new Vector3(-0.2f, 8f, 30f);

        static Stage Street(Transform root)
        {
            var s = new Stage();
            var street = Child(root, "Street");
            s.street = street.gameObject;
            s.powerOn = Child(root, "PowerOn").gameObject;
            s.powerOff = Child(root, "PowerOff").gameObject;
            s.signs = Child(root, "ShopSigns").gameObject;
            var rng = new System.Random(2160);
            System.Func<float> r = () => (float)rng.NextDouble();

            var walls = new[] { new Bank { Texel = 0.3f }, new Bank { Texel = 0.3f }, new Bank { Texel = 0.3f } };
            var trim = new Bank();
            var front = new Bank();
            var glass = new Bank();
            var lit = new Bank();
            var inside = ShopInside.Fresh();
            var signs = new Bank();
            for (var side = -1; side <= 1; side += 2)
            {
                var z = StreetFrom;
                var n = 0;
                while (z < StreetTo)
                {
                    var w = 7f + r() * 5f;
                    House(walls[(n * 2 + (side > 0 ? 1 : 0)) % 3], trim, front, glass, lit, inside, signs, side, z, w, 12f + r() * 7f, r);
                    z += w;
                    n++;
                }
            }
            walls[0].Emit(street, "StreetBrick", Lit("Brick", Hex(0xc98f78), 0.08f, "CityBrickWall"), false, Generated);
            walls[1].Emit(street, "StreetBuff", Lit("BrickBuff", Hex(0xe0c9a2), 0.08f, "CityBrickWall"), false, Generated);
            walls[2].Emit(street, "StreetStucco", Lit("Stucco", Hex(0xe6dccb), 0.08f, "CityStuccoWall"), false, Generated);
            trim.Emit(street, "StreetTrim", Lit("Trim", Hex(0xcfc6b4), 0.1f), false, Generated);
            front.Emit(street, "StreetFront", Lit("Shopfront", Hex(0x25302f), 0.25f), false, Generated);
            var pane = Lit("PaneGlass", Hex(0x55626e), 0.6f, "AlleyShops");
            glass.Emit(street, "StreetGlass", pane, false, Generated);
            lit.Emit(s.powerOn.transform, "StreetLit", Bright("PaneLit", Hex(0xffe9c8), "AlleyShops"), false, Generated);
            inside.Emit(s.powerOn.transform, "StreetShops", InsideOn(), false, Generated);
            Twin(s.powerOn.transform, s.powerOff.transform, "StreetLit", Lit("PaneDead", Hex(0x232a33), 0.6f, "AlleyShops"));
            Twin(s.powerOn.transform, s.powerOff.transform, "StreetShops", InsideOff());
            signs.Emit(s.signs.transform, "StreetSigns", Lit("ShopSigns", Color.white, 0.2f, "Prologue/Signs"), false, Generated);

            Road(street);
            Posts(street, s.powerOn.transform);
            Board(root, s);
            s.vehicles = Child(root, "Vehicles");
            Alley(root, s, r);
            foreach (var t in new[] { s.street, s.powerOn, s.powerOff, s.signs, s.alley, s.alleyDusk, s.alleyNight }) Still(t);
            return s;
        }

        /// <summary>同じ形を、別のマテリアルで to の下へも置く</summary>
        static void Twin(Transform from, Transform to, string name, Material mat)
        {
            var src = from.Find(name).gameObject;
            var go = Object.Instantiate(src, to);
            go.name = name;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static void Still(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
        }

        /// <summary>店の奥行き。m</summary>
        const float ShopDeep = 1.7f;

        /// <summary>点いている店の中と、停電した店の中と、雨の夜の路地の店の中</summary>
        static Material InsideOn() { return ShopInside.Mat(Materials + "ShopInsideOn.mat", new Color(0.85f, 0.82f, 0.76f)); }
        static Material InsideOff() { return ShopInside.Mat(Materials + "ShopInsideOff.mat", new Color(0.055f, 0.065f, 0.085f)); }
        static Material InsideNight() { return ShopInside.Mat(Materials + "ShopInsideNight.mat", new Color(0.62f, 0.58f, 0.54f)); }

        /// <summary>
        /// x が一定の表を持つ建物の箱。店の硝子の所だけ表を抜く。抜けは (z0, z1, y0, y1)。
        /// 奥（道と反対）の面と底は見えないので張らない
        /// </summary>
        static void Hollow(Bank b, int side, float x, float deep, float z0, float z1, float y0, float y1, List<Vector4> holes, bool ends = true)
        {
            var a = Mathf.Min(x, x + side * deep);
            var e = Mathf.Max(x, x + side * deep);
            b.FaceXHoles(x, z0, z1, y0, y1, -side, holes);
            if (ends)
            {
                b.FaceZ(z1, a, e, y0, y1, 1);
                b.FaceZ(z0, a, e, y0, y1, -1);
            }
            b.FaceY(y1, a, e, z0, z1, 1);
        }

        /// <summary>x が一定の表の、硝子の奥の部屋</summary>
        static void Interior(Bank inside, int side, float x, float z0, float z1, float y0, float y1, int kind)
        {
            // 道から見て左の端
            ShopInside.Draw(inside, new Vector3(x, 0f, side > 0 ? z1 : z0), new Vector3(side, 0f, 0f), z1 - z0, y0, 0.12f, y1 + 0.2f, ShopDeep, kind, 1, (int)(z0 * 17f) + kind);
        }

        /// <summary>AlleyShops のうち、店の中の升（上の 2 段の 8 つ）</summary>
        static void Shop(int i, out Vector2 min, out Vector2 max)
        {
            min = new Vector2((i % 4) * 0.25f + 0.006f, 0.75f - (i / 4 % 2) * 0.25f + 0.006f);
            max = min + new Vector2(0.238f, 0.238f);
        }

        /// <summary>AlleyShops のうち、住まいの窓の升（いちばん下の段の 8 つ）</summary>
        static void Window(int i, out Vector2 min, out Vector2 max)
        {
            min = new Vector2((i % 8) * 0.125f + 0.004f, 0.004f);
            max = min + new Vector2(0.117f, 0.113f);
        }

        /// <summary>x が一定の壁に貼る板。表は道の側（-side）</summary>
        static void PaneX(Bank b, float x, int side, float z0, float z1, float y0, float y1, Vector2 min, Vector2 max)
        {
            // 道から見て左の縁が u の小さい側
            var left = side > 0 ? z1 : z0;
            var right = side > 0 ? z0 : z1;
            b.Patch(new Vector3(x, y0, left), new Vector3(x, y1, left), new Vector3(x, y1, right), new Vector3(x, y0, right),
                min, new Vector2(min.x, max.y), max, new Vector2(max.x, min.y));
        }

        /// <summary>z が一定の壁に貼る板。表は -z</summary>
        static void PaneZ(Bank b, float z, float x0, float x1, float y0, float y1, Vector2 min, Vector2 max)
        {
            b.Patch(new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y0, z),
                min, new Vector2(min.x, max.y), max, new Vector2(max.x, min.y));
        }

        /// <summary>z が一定の壁に貼る板。表は +z</summary>
        static void PaneBack(Bank b, float z, float x0, float x1, float y0, float y1, Vector2 min, Vector2 max)
        {
            b.Patch(new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), new Vector3(x0, y0, z),
                min, new Vector2(min.x, max.y), max, new Vector2(max.x, min.y));
        }

        static void House(Bank wall, Bank trim, Bank front, Bank glass, Bank lit, Bank inside, Bank signs, int side, float z, float w, float h, System.Func<float> r)
        {
            const float floor = 3.6f;
            var x = side * Half;
            var deep = 7f;
            var mid = side * (Half + deep * 0.5f);
            wall.Box(new Vector3(mid, (floor + h) * 0.5f, z + w * 0.5f), new Vector3(deep, h - floor, w));
            // 店の階は濃い色の木の枠
            var holes = new List<Vector4>();
            trim.Box(new Vector3(x - side * 0.12f, floor + 0.06f, z + w * 0.5f), new Vector3(0.5f, 0.22f, w));
            trim.Box(new Vector3(x - side * 0.12f, h - 0.2f, z + w * 0.5f), new Vector3(0.7f, 0.4f, w));
            // 階ごとの窓
            var cols = Mathf.Max(2, Mathf.RoundToInt(w / 2.5f));
            var pitch = w / cols;
            Vector2 min, max;
            for (var y = floor + 1.0f; y + 1.9f < h - 0.5f; y += 3.1f)
                for (var i = 0; i < cols; i++)
                {
                    var c = z + (i + 0.5f) * pitch;
                    trim.Box(new Vector3(x - side * 0.04f, y + 0.9f, c), new Vector3(0.1f, 2.05f, 1.42f));
                    trim.Box(new Vector3(x - side * 0.12f, y - 0.14f, c), new Vector3(0.26f, 0.12f, 1.6f));
                    Window((int)(r() * 7.99f), out min, out max);
                    PaneX(r() < 0.3f ? lit : glass, x - side * 0.1f, side, c - 0.58f, c + 0.58f, y, y + 1.8f, min, max);
                }
            // 煙突
            if (r() < 0.7f) wall.Box(new Vector3(x + side * 2f, h + 0.7f, z + w * r()), new Vector3(0.8f, 1.6f, 1.6f));
            // 店
            var doors = Mathf.Max(1, Mathf.RoundToInt(w / 4.4f));
            var shop = w / doors;
            for (var i = 0; i < doors; i++)
            {
                var z0 = z + i * shop + 0.3f;
                var z1 = z + (i + 1) * shop - 0.3f;
                holes.Add(new Vector4(z0, z1, 0.55f, 2.75f));
                Interior(inside, side, x, z0, z1, 0.55f, 2.75f, (int)(r() * 7.99f));
                front.Box(new Vector3(x - side * 0.02f, 0.57f, (z0 + z1) * 0.5f), new Vector3(0.14f, 0.10f, z1 - z0));
                for (var k = 1; k < 3; k++) front.Box(new Vector3(x - side * 0.02f, 1.65f, Mathf.Lerp(z0, z1, k / 3f)), new Vector3(0.08f, 2.2f, 0.07f));
                var row = (int)(r() * 7.99f);
                front.Box(new Vector3(x - side * 0.1f, 3.12f, (z0 + z1) * 0.5f), new Vector3(0.22f, 0.62f, z1 - z0 + 0.3f));
                var wide = Mathf.Min(z1 - z0, 4.2f) * 0.5f;
                var c = (z0 + z1) * 0.5f;
                PaneX(signs, x - side * 0.23f, side, c - wide, c + wide, 2.86f, 3.38f, new Vector2(0f, 1f - (row + 1) / 8f + 0.004f), new Vector2(1f, 1f - row / 8f - 0.004f));
            }
            Hollow(front, side, x, deep, z, z + w, 0f, floor, holes);
            // 雨樋
            trim.Box(new Vector3(x - side * 0.08f, h * 0.5f, z + 0.12f), new Vector3(0.12f, h, 0.12f));
        }

        static void Road(Transform street)
        {
            var road = new Bank { Texel = 0.35f };
            road.FaceY(0f, -WalkIn, WalkIn, StreetFrom, StreetTo, 1);
            road.Emit(street, "StreetRoad", Lit("Road", new Color(0.62f, 0.6f, 0.58f) * 2.6f, 0.2f, "AlleyAsphalt"), false, Generated);
            var walk = new Bank { Texel = 0.5f };
            var kerb = new Bank();
            for (var side = -1; side <= 1; side += 2)
            {
                walk.FaceY(0.12f, Mathf.Min(side * WalkIn, side * Half), Mathf.Max(side * WalkIn, side * Half), StreetFrom, StreetTo, 1);
                kerb.Box(new Vector3(side * WalkIn, 0.06f, (StreetFrom + StreetTo) * 0.5f), new Vector3(0.22f, 0.13f, StreetTo - StreetFrom));
                // 敷石の目地
                for (var z = StreetFrom; z < 40f; z += 1.2f)
                    kerb.FaceY(0.124f, Mathf.Min(side * (WalkIn + 0.1f), side * Half), Mathf.Max(side * (WalkIn + 0.1f), side * Half), z, z + 0.03f, 1);
            }
            walk.Emit(street, "StreetWalk", Lit("Walk", Hex(0x9a958c), 0.12f), false, Generated);
            kerb.Emit(street, "StreetKerb", Lit("Kerb", Hex(0x77736c), 0.12f), false, Generated);
            var paint = new Bank();
            foreach (var z in new[] { 8f, 40f })
                for (var i = -4; i <= 4; i++) paint.FaceY(0.008f, i * 1.1f - 0.29f, i * 1.1f + 0.29f, z - 1.6f, z + 1.6f, 1);
            for (var z = 13f; z < 70f; z += 4f) if (Mathf.Abs(z - 40f) > 4f) paint.FaceY(0.008f, -0.06f, 0.06f, z, z + 1.8f, 1);
            for (var side = -1; side <= 1; side += 2)
                for (var i = 0; i < 2; i++) paint.FaceY(0.008f, side * (WalkIn - 0.3f - i * 0.22f) - 0.04f, side * (WalkIn - 0.3f - i * 0.22f) + 0.04f, StreetFrom, StreetTo, 1);
            paint.Emit(street, "StreetPaint", Lit("RoadPaint", Hex(0xd8d4c8), 0.1f), false, Generated);
        }

        /// <summary>街灯・郵便ポスト・電話ボックス</summary>
        static void Posts(Transform street, Transform power)
        {
            var iron = new Bank();
            var red = new Bank();
            var dark = new Bank();
            for (var i = 0; i < 6; i++)
                for (var side = -1; side <= 1; side += 2)
                {
                    var at = new Vector3(side * (WalkIn + 0.45f), 0f, 5f + i * 12f + (side > 0 ? 5f : 0f));
                    iron.Box(at + Vector3.up * 0.4f, new Vector3(0.24f, 0.8f, 0.24f));
                    iron.Box(at + Vector3.up * 2.5f, new Vector3(0.1f, 3.6f, 0.1f));
                    iron.Box(at + Vector3.up * 4.4f, new Vector3(0.34f, 0.5f, 0.34f));
                    iron.Box(at + Vector3.up * 4.75f, new Vector3(0.44f, 0.12f, 0.44f));
                }
            foreach (var at in new[] { new Vector3(6.3f, 0.12f, 12.5f), new Vector3(-6.4f, 0.12f, 20f) })
            {
                red.Box(at + Vector3.up * 1.2f, new Vector3(0.9f, 2.4f, 0.9f));
                dark.Box(at + Vector3.up * 1.25f, new Vector3(0.62f, 1.7f, 0.94f));
                dark.Box(at + Vector3.up * 1.25f, new Vector3(0.94f, 1.7f, 0.62f));
                for (var k = 0; k < 5; k++)
                {
                    red.Box(at + Vector3.up * (0.55f + k * 0.36f), new Vector3(0.66f, 0.05f, 0.97f));
                    red.Box(at + Vector3.up * (0.55f + k * 0.36f), new Vector3(0.97f, 0.05f, 0.66f));
                }
            }
            red.Box(new Vector3(-5.7f, 0.85f, 9.5f), new Vector3(0.46f, 1.5f, 0.46f));
            iron.Emit(street, "StreetIron", Lit("Iron", Hex(0x23262a), 0.3f), false, Generated);
            red.Emit(street, "StreetRed", Lit("PostRed", Hex(0xb01e1c), 0.4f), false, Generated);
            dark.Emit(street, "StreetBooth", Lit("BoothGlass", Hex(0x5d6a70), 0.6f), false, Generated);
        }

        /// <summary>道をまたぐ街頭広告。点いた物・壊れた物・字の消えた物を同じ所に置く</summary>
        static void Board(Transform root, Stage s)
        {
            const float wide = 13f, high = 6.5f;
            var frame = new Bank();
            frame.Box(AdAt + new Vector3(0f, 0f, 0.3f), new Vector3(wide + 0.5f, high + 0.5f, 0.4f));
            for (var side = -1; side <= 1; side += 2)
                frame.Box(new Vector3(side * 6.6f, AdAt.y * 0.5f, AdAt.z + 0.4f), new Vector3(0.35f, AdAt.y, 0.35f));
            frame.Emit(s.street.transform, "AdFrame", Lit("AdFrame", Hex(0x22262c), 0.3f), false, Generated);
            System.Func<string, string, Color, Color, GameObject> make = (name, tex, colour, halo) =>
            {
                var t = Child(root, name);
                Plate(t, "Face", Bright(name, colour, "Prologue/" + tex), AdAt, Vector3.back, wide, high);
                if (halo.maxColorComponent > 0f) Plate(t, "Halo", Glow(name + "Halo", halo), AdAt + Vector3.back * 0.6f, Vector3.back, wide * 1.8f, high * 2.4f);
                return t.gameObject;
            };
            s.adOn = make("AdOn", "AdOn", Color.white * 1.25f, Hex(0x3fc8ff) * 0.3f);
            s.adOff = make("AdOff", "AdOff", Color.white * 1.2f, Hex(0xff5a1a) * 0.42f);
            s.adBlank = make("AdBlank", "AdBlank", Color.white * 0.9f, Color.black);
        }

        // ---- 車 ------------------------------------------------------------------------

        /// <summary>横から見た輪郭（x = 前後、y = 高さ。凸。左回り）を左右へ押し出す</summary>
        static void Extrude(Bank b, Vector2[] p, float half)
        {
            for (var i = 0; i < p.Length; i++)
            {
                var a = p[i];
                var c = p[(i + 1) % p.Length];
                b.Quad(new Vector3(-half, a.y, a.x), new Vector3(half, a.y, a.x), new Vector3(half, c.y, c.x), new Vector3(-half, c.y, c.x));
            }
            for (var i = 1; i + 1 < p.Length; i += 2)
            {
                var j = Mathf.Min(i + 2, p.Length - 1);
                Vector2 o = p[0], u = p[i], v = p[i + 1], w = p[j];
                b.Quad(new Vector3(-half, o.y, o.x), new Vector3(-half, u.y, u.x), new Vector3(-half, v.y, v.x), new Vector3(-half, w.y, w.x));
                b.Quad(new Vector3(half, o.y, o.x), new Vector3(half, w.y, w.x), new Vector3(half, v.y, v.x), new Vector3(half, u.y, u.x));
            }
        }

        static void Wheel(Bank b, float x, float z, float radius)
        {
            const int n = 10;
            var ring = new Vector2[n];
            for (var i = 0; i < n; i++)
            {
                var a = i * Mathf.PI * 2f / n;
                ring[i] = new Vector2(z + Mathf.Cos(a) * radius, radius + Mathf.Sin(a) * radius);
            }
            var part = new Bank();
            Extrude(part, ring, 0.11f);
            part.CopyTo(b, new Vector3(x, 0f, 0f));
        }

        /// <summary>車。灯りの点いた板と消えた板を持つ。返す根の +z が前</summary>
        static Transform Vehicle(Transform parent, string name, string shape, Material paint, bool on)
        {
            var root = Child(parent, name);
            var b = new Bank();
            var steel = new Bank();
            var glass = new Bank();
            var dark = new Bank();
            var lamps = new Bank();
            var tail = new Bank();
            if (shape == "Bus")
            {
                b.Box(new Vector3(0f, 0.62f, 0f), new Vector3(2.5f, 0.6f, 9f));
                b.Box(new Vector3(0f, 1.05f, 0f), new Vector3(2.5f, 0.45f, 9f));
                b.Box(new Vector3(0f, 2.62f, 0f), new Vector3(2.52f, 0.72f, 9.02f));
                b.Box(new Vector3(0f, 4.22f, 0f), new Vector3(2.44f, 0.4f, 8.9f));
                glass.Box(new Vector3(0f, 1.76f, 0f), new Vector3(2.46f, 1.0f, 8.94f));
                glass.Box(new Vector3(0f, 3.5f, 0f), new Vector3(2.46f, 1.06f, 8.94f));
                for (var i = -4; i <= 4; i++)
                    foreach (var y in new[] { 1.76f, 3.5f }) b.Box(new Vector3(0f, y, i * 1.11f), new Vector3(2.5f, 1.06f, 0.12f));
                foreach (var e in new[] { -4.49f, 4.49f })
                    foreach (var x in new[] { -1.2f, 0f, 1.2f }) b.Box(new Vector3(x, 2.6f, e), new Vector3(0.1f, 3f, 0.06f));
                foreach (var x in new[] { -1.15f, 1.15f })
                    foreach (var z in new[] { -2.9f, 2.9f }) Wheel(dark, x, z, 0.5f);
                dark.Box(new Vector3(0f, 0.3f, 0f), new Vector3(2.2f, 0.4f, 8.4f));
                foreach (var x in new[] { -0.95f, 0.95f })
                {
                    lamps.Box(new Vector3(x, 0.75f, 4.5f), new Vector3(0.32f, 0.22f, 0.06f));
                    tail.Box(new Vector3(x, 0.8f, -4.5f), new Vector3(0.18f, 0.36f, 0.06f));
                }
            }
            else
            {
                // 場面 4 と 8 の街の車と同じ形。タクシーは箱型のセダンの屋根に灯りを載せる
                BuildDrive.StreetCar(b, steel, dark, glass, lamps, tail, Vector3.zero, 0f, shape == "Cab" ? 2 : shape == "Estate" ? 3 : 1, false);
                if (shape == "Cab") lamps.Box(new Vector3(0f, 1.49f, -0.05f), new Vector3(0.5f, 0.14f, 0.2f));
            }
            b.Emit(root, shape + "Paint", paint, false, Generated);
            glass.Emit(root, shape + "Glass", on && shape == "Bus" ? Bright("BusLit", Hex(0xffdca0)) : Lit("CarGlass", Hex(0x2a333c), 0.75f), false, Generated);
            dark.Emit(root, shape + "Dark", Lit("Tyre", Hex(0x101011), 0.2f), false, Generated);
            lamps.Emit(root, shape + "Lamps", on ? Bright("LampOn", Hex(0xfff0c4) * 1.3f) : Lit("LampOff", Hex(0x8a8c8c), 0.6f), false, Generated);
            if (shape != "Bus") steel.Emit(root, shape + "Steel", Lit("CarSteel", Hex(0x7c8084), 0.55f), false, Generated);
            tail.Emit(root, shape + "Tail", on ? Bright("TailOn", Hex(0xff2a20)) : Lit("TailOff", Hex(0x5a1414), 0.5f), false, Generated);
            if (shape == "Bus")
            {
                var sign = on ? Bright("BusSign", Color.white, "Prologue/BusFront") : Lit("BusSignOff", Color.white * 0.3f, 0.3f, "Prologue/BusFront");
                Plate(root, "Front", sign, new Vector3(0f, 2.62f, 4.53f), Vector3.forward, 1.7f, 0.44f);
                Plate(root, "Back", sign, new Vector3(0f, 2.62f, -4.53f), Vector3.back, 1.7f, 0.44f);
            }
            return root;
        }

        static Material Paint(string name, int rgb) { return Lit("Car" + name, Hex(rgb), 0.55f); }

        /// <summary>路地の口の両脇の、大通りに向いた店の硝子。(x0, x1, y0, y1)</summary>
        static List<Vector4> Mouths(int side)
        {
            var c = side * (AlleyHalf + 4f);
            return new List<Vector4> { new Vector4(c - 3.5f, c - 0.3f, 0.5f, 2.7f), new Vector4(c + 0.3f, c + 3.5f, 0.5f, 2.7f) };
        }

        // ---- 路地 ----------------------------------------------------------------------

        static void Alley(Transform root, Stage s, System.Func<float> r)
        {
            var alley = Child(root, "Alley");
            s.alley = alley.gameObject;
            s.alleyDusk = Child(root, "AlleyDusk").gameObject;
            s.alleyNight = Child(root, "AlleyNight").gameObject;
            var brick = new Bank { Texel = 0.3f };
            var buff = new Bank { Texel = 0.3f };
            var trim = new Bank();
            var iron = new Bank();
            var door = new Bank();
            var glass = new Bank();
            var lit = new Bank();
            var shops = new Bank();
            var inside = ShopInside.Fresh();
            var junk = new Bank();
            Vector2 min, max;
            for (var side = -1; side <= 1; side += 2)
            {
                var z = AlleyEnd;
                var n = 0;
                while (z < AlleyMouth - 0.1f)
                {
                    var w = Mathf.Min(6f + r() * 3f, AlleyMouth - z);
                    if (AlleyMouth - z - w < 3f) w = AlleyMouth - z;
                    var h = 9f + r() * 3.5f;
                    var x = side * AlleyHalf;
                    var wall = n++ % 2 == 0 ? brick : buff;
                    var holes = new List<Vector4>();
                    var last = z + w > AlleyMouth - 0.1f;
                    trim.Box(new Vector3(x, h - 0.15f, z + w * 0.5f), new Vector3(0.3f, 0.3f, w));
                    trim.Box(new Vector3(x, 3.3f, z + w * 0.5f), new Vector3(0.12f, 0.14f, w));
                    // 縦の管と、壁に付いた箱
                    iron.Box(new Vector3(x - side * 0.08f, h * 0.5f, z + 0.3f), new Vector3(0.12f, h, 0.12f));
                    if (r() < 0.7f) iron.Box(new Vector3(x - side * 0.2f, 2.5f + r(), z + w * 0.7f), new Vector3(0.4f, 0.55f, 0.8f));
                    for (var k = 0; k < 2; k++)
                    {
                        var c = z + w * (0.3f + k * 0.42f);
                        for (var y = 4.1f; y + 1.6f < h - 0.4f; y += 2.9f)
                        {
                            trim.Box(new Vector3(x - side * 0.02f, y + 0.75f, c), new Vector3(0.1f, 1.75f, 1.2f));
                            Window((int)(r() * 7.99f), out min, out max);
                            PaneX(r() < 0.3f ? lit : glass, x - side * 0.08f, side, c - 0.5f, c + 0.5f, y, y + 1.5f, min, max);
                        }
                        if (r() < 0.5f)
                        {
                            door.Box(new Vector3(x - side * 0.02f, 1.08f, c), new Vector3(0.12f, 2.16f, 1.05f));
                            trim.Box(new Vector3(x - side * 0.05f, 2.24f, c), new Vector3(0.2f, 0.14f, 1.3f));
                        }
                        else
                        {
                            var kind = (int)(r() * 7.99f);
                            // 口の際の窓は、大通りに向いた店の部屋とぶつかるので閉めておく
                            if (last && k == 1) door.Box(new Vector3(x, 1.6f, c), new Vector3(0.12f, 1.9f, 2.0f));
                            else
                            {
                                foreach (var e in new[] { -0.95f, 0.95f }) door.Box(new Vector3(x, 1.6f, c + e), new Vector3(0.12f, 1.9f, 0.1f));
                                foreach (var y in new[] { 0.70f, 2.50f }) door.Box(new Vector3(x, y, c), new Vector3(0.12f, 0.1f, 2.0f));
                                door.Box(new Vector3(x, 1.6f, c), new Vector3(0.08f, 1.7f, 0.06f));
                                holes.Add(new Vector4(c - 0.9f, c + 0.9f, 0.75f, 2.45f));
                                Interior(inside, side, x, c - 0.9f, c + 0.9f, 0.75f, 2.45f, kind);
                                Shop(kind, out min, out max);
                                PaneX(shops, x - side * 0.07f, -side, c - 0.9f, c + 0.9f, 0.75f, 2.45f, min, max);
                            }
                        }
                    }
                    Hollow(wall, side, x, 8f, z, z + w, 0f, h, holes, !last);
                    if (last)
                        wall.FaceZHoles(z + w, side > 0 ? x : x - 8f, side > 0 ? x + 8f : x, 0f, h, 1, Mouths(side));
                    z += w;
                }
            }
            // 大通りに向いた表。逃げ込む時に、店の並びの切れ目が路地の口に見える
            for (var side = -1; side <= 1; side += 2)
            {
                var c = side * (AlleyHalf + 4f);
                door.FaceZHoles(AlleyMouth + 0.08f, c - 3.85f, c + 3.85f, 0f, 3.5f, 1, Mouths(side));
                trim.Box(new Vector3(c, 3.62f, AlleyMouth + 0.12f), new Vector3(8f, 0.24f, 0.4f));
                for (var i = -1; i <= 1; i += 2)
                {
                    var kind = (int)(r() * 7.99f);
                    var x0 = c + i * 1.9f - 1.6f;
                    ShopInside.Draw(inside, new Vector3(x0 + 3.2f, 0f, AlleyMouth + 0.08f), Vector3.back, 3.2f, 0.5f, 0.12f, 2.9f, ShopDeep, kind, 1, i * 7 + side * 3 + 40);
                    for (var k = 1; k < 3; k++) door.Box(new Vector3(x0 + k * 3.2f / 3f, 1.6f, AlleyMouth + 0.1f), new Vector3(0.07f, 2.2f, 0.08f));
                }
                for (var y = 4.6f; y < 9f; y += 3f)
                    for (var i = -1; i <= 1; i++)
                    {
                        trim.Box(new Vector3(c + i * 2.5f, y + 0.85f, AlleyMouth + 0.02f), new Vector3(1.4f, 1.95f, 0.12f));
                        Window((int)(r() * 7.99f), out min, out max);
                        PaneBack(glass, AlleyMouth + 0.1f, c + i * 2.5f - 0.58f, c + i * 2.5f + 0.58f, y, y + 1.7f, min, max);
                    }
            }
            brick.FaceZ(AlleyEnd, -AlleyHalf, AlleyHalf, 0f, 9f, 1);
            // ごみ箱と木箱と段ボール。倒れた目の高さで、口までの奥行きが読める。物は路地裏（場面 2）と同じで、場面 1 の前に見ても同じ街だと分かる
            BuildAlley.Lend(junk, new Bank(), new List<BuildAlley.Leak>(), () => Litter(junk));

            brick.Emit(alley, "AlleyBrick", Lit("AlleyBrick", Hex(0xa08478), 0.12f, "CityBrickWall"), false, Generated);
            buff.Emit(alley, "AlleyBuff", Lit("AlleyBuff", Hex(0x9a8f80), 0.12f, "CityBrickWall"), false, Generated);
            trim.Emit(alley, "AlleyTrim", Lit("AlleyTrim", Hex(0x8d877c), 0.12f), false, Generated);
            iron.Emit(alley, "AlleyIron", Lit("AlleyIron", Hex(0x3a4044), 0.35f), false, Generated);
            door.Emit(alley, "AlleyDoor", Lit("AlleyDoor", Hex(0x2c3a3c), 0.3f), false, Generated);
            glass.Emit(alley, "AlleyGlass", Lit("PaneDead", Hex(0x232a33), 0.6f, "AlleyShops"), false, Generated);
            junk.Emit(alley, "AlleyJunk", BuildAlley.JunkMat(), false, Generated);

            // 口の先の大通りと、向かいの建物
            var road = new Bank { Texel = 0.35f };
            road.FaceY(0f, -30f, 30f, AlleyEnd, 26f, 1);
            road.Emit(alley, "AlleyRoad", Lit("AlleyRoad", new Color(0.55f, 0.54f, 0.56f) * 2.2f, 0.45f, "AlleyAsphalt"), false, Generated);
            // 路地の中は石畳。倒れた目の高さでは、目の無い舗装が屋内の床に見える
            var setts = new Bank { Texel = SettsTexel };
            setts.FaceY(0.003f, -AlleyHalf, AlleyHalf, AlleyEnd, AlleyMouth, 1);
            setts.Emit(alley, "AlleySetts", Lit("AlleySetts", new Color(0.86f, 0.87f, 0.92f), 0.22f, "AlleyCobble"), false, Generated);
            var far = new Bank { Texel = 0.3f };
            var frontage = new Bank();
            const float back = 24f;
            far.FaceZ(back, -26f, 26f, 3.5f, 15f, -1);
            var fronts = new List<Vector4>();
            for (var i = -9; i <= 9; i++)
            {
                for (var y = 4.6f; y < 13f; y += 3.1f)
                {
                    Window((int)(r() * 7.99f), out min, out max);
                    PaneZ(r() < 0.35f ? lit : glass, back - 0.05f, i * 2.6f - 0.6f, i * 2.6f + 0.6f, y, y + 1.8f, min, max);
                }
                var across = (int)(r() * 7.99f);
                Shop(across, out min, out max);
                if (i % 2 != 0) continue;
                var x0 = i * 2.6f - 2.2f;
                PaneBack(shops, back - 0.05f, x0, x0 + 4.4f, 0.5f, 2.8f, min, max);
                fronts.Add(new Vector4(x0, x0 + 4.4f, 0.5f, 2.8f));
                ShopInside.Draw(inside, new Vector3(x0, 0f, back), Vector3.forward, 4.4f, 0.5f, 0.12f, 3.0f, ShopDeep, across, 1, i + 60);
                for (var k = 1; k < 3; k++) frontage.Box(new Vector3(x0 + k * 4.4f / 3f, 1.65f, back - 0.02f), new Vector3(0.09f, 2.3f, 0.08f));
            }
            frontage.FaceZHoles(back, -26f, 26f, 0f, 3.5f, -1, fronts);
            far.Emit(alley, "AlleyAcross", Lit("AlleyAcross", Hex(0xb08e7c), 0.1f, "CityBrickWall"), false, Generated);
            frontage.Emit(alley, "AlleyFrontage", Lit("Shopfront", Hex(0x25302f), 0.25f), false, Generated);
            lit.Emit(s.alleyNight.transform, "AlleyLit", Bright("PaneNight", Hex(0xb89a70), "AlleyShops"), false, Generated);
            // 奥を向けた板。路地からは見えず、水たまりの映り込み（Wet）だけが拾う
            shops.Emit(s.alleyNight.transform, "AlleyShopsLit", Bright("ShopNight", Hex(0x9a8c80), "AlleyShops"), false, Generated);
            Twin(s.alleyNight.transform, s.alleyDusk.transform, "AlleyLit", Lit("PaneDead", Hex(0x232a33), 0.6f, "AlleyShops"));
            inside.Emit(s.alleyNight.transform, "AlleyInside", InsideNight(), false, Generated);
            Twin(s.alleyNight.transform, s.alleyDusk.transform, "AlleyInside", InsideOff());

            // 夜のネオン。6 年のあいだに付いた物なので、逃げ込んだ時には無い
            var night = s.alleyNight.transform;
            // NERVE TERMINAL は路地をまたいで大きく掛ける。初めは看板そのものが見え、目が両手へ下がると、手の間の水たまりに逆さの字が映る
            var nerve = new Vector3(-0.40f, 3.35f, 7.6f);
            Neon(night, "NeonNerve", nerve, 3f, 1.5f, new Color(1.00f, 0.18f, 0.66f));
            var hanger = new Bank();
            hanger.Box(new Vector3(0f, nerve.y + 0.95f, nerve.z + 0.06f), new Vector3(AlleyHalf * 2f, 0.07f, 0.07f));
            foreach (var x in new[] { -1.2f, 1.2f })
                hanger.Box(nerve + new Vector3(x, 0.83f, 0.06f), new Vector3(0.05f, 0.20f, 0.05f));
            hanger.Emit(night, "NightHanger", Lit("AlleyIron", Hex(0x3a4044), 0.35f), false, Generated);
            Neon(night, "NeonBar", new Vector3(-1.85f, 2.5f, 5.6f), 0.8f, 1.6f, new Color(0.45f, 0.6f, 1.00f));
            Neon(night, "NeonHotel", new Vector3(1.9f, 2.5f, 5.6f), 0.85f, 1.7f, new Color(1.00f, 0.24f, 0.24f), 4f);
            Lamp(night, "Street", new Vector3(0f, 5f, 16f), Hex(0x9fb4ff), 26f, 20f);
            Wet(night);
            Lamp(s.alleyDusk.transform, "Mouth", new Vector3(0f, 5f, 16.5f), Hex(0xffb48a), 20f, 14f);
        }

        /// <summary>路地の壁際の荷。真ん中の 2.6 m は、走り込む道と倒れた目からの見通しのために空ける</summary>
        static void Litter(Bank junk)
        {
            var rng = new System.Random(27);
            const float wall = AlleyHalf - 0.45f;
            // x は左右、y は置く z
            foreach (var p in new[] { new Vector2(-1f, 2.6f), new Vector2(-1f, 3.45f), new Vector2(1f, 6.4f), new Vector2(-1f, 8.6f), new Vector2(1f, -3f), new Vector2(-1f, -7.5f), new Vector2(-1f, -8.4f) })
                BuildAlley.Wheelie(new Vector3(p.x * wall, 0f, p.y), 90f * p.x, rng);
            BuildAlley.CrateStack(new Vector3(wall, 0f, 3.4f), 90f, rng, 2);
            BuildAlley.CrateStack(new Vector3(-wall, 0f, 5.4f), -90f, rng, 3);
            BuildAlley.CrateStack(new Vector3(wall, 0f, -6f), 90f, rng, 4);
            BuildAlley.CartonStack(new Vector3(wall, 0f, 4.15f), rng, 2);
            BuildAlley.CartonStack(new Vector3(-wall, 0f, -1.4f), rng, 3);
            BuildAlley.CartonStack(new Vector3(-wall, 0f, 9.5f), rng, 3);
            BuildAlley.Bags(new Vector3(-wall, 0f, 4.3f), rng, 3);
            BuildAlley.Bags(new Vector3(wall, 0f, 7.3f), rng, 4);
            BuildAlley.Bags(new Vector3(wall, 0f, -4f), rng, 3);
            BuildAlley.Cylinders(new Vector3(wall + 0.15f, 0f, 1.2f), rng);
            BuildAlley.Cylinders(new Vector3(-wall - 0.15f, 0f, 7.2f), rng);
        }

        static void Neon(Transform parent, string tex, Vector3 at, float wide, float high, Color c, float power = 7f)
        {
            var side = at.x < 0f ? -1f : 1f;
            // 壁から出た看板は通りの真ん中へ少し向け、路地をまたぐ看板は正面を向ける
            var face = new Vector3(Mathf.Abs(at.x) > 1f ? -side * 0.4f : 0f, 0f, -1f).normalized;
            Plate(parent, tex, BuildAlley.NeonMat(tex, Tex("Assets/Textures/" + tex + ".png")), at, face, wide, high);
            Plate(parent, tex + "Halo", Glow("Prologue" + tex + "Halo", c * 0.3f), at + Vector3.back * 0.1f, face, wide * 2.4f, high * 2.4f);
            Lamp(parent, tex + "Lamp", new Vector3(at.x * 0.6f, at.y, at.z - 0.8f), c, power, 8f);
        }

        static Light Lamp(Transform parent, string name, Vector3 at, Color c, float power, float reach)
        {
            var l = Child(parent, name).gameObject.AddComponent<Light>();
            UnityEngine.Rendering.Universal.LightExtensions.GetUniversalAdditionalLightData(l);
            l.transform.localPosition = at;
            l.type = LightType.Point;
            l.color = c;
            l.intensity = power;
            l.range = reach;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
