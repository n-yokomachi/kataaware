using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 8 の市街（帯 0）の、路肩に停めた車・街路樹・消えた窓の桟。<see cref="Street"/> と <see cref="City"/> から呼ぶ。
    ///
    /// どれも箱と平らな面で作っていた時は、窓から横を見ると、車は木箱、街路樹は宙に浮いた黒い箱、
    /// 消えた窓は壁に空いた穴に見えた。
    /// 絵は tools/make-drive-skins.py の CityMotor.png（車の色の升）と CityPlane.png（プラタナスの葉と樹皮）
    /// </summary>
    public static partial class BuildDrive
    {
        // ---- 停めた車 --------------------------------------------------------------------

        /// <summary>CityMotor.png の升。4 x 4 で、上の左から右へ並ぶ。初めの八つが塗り</summary>
        enum Hue
        {
            Silver, Bone, Navy, Burgundy,
            Bottle, Graphite, Sand, Sky,
            Black, Steel, Tyre, Glass,
            Lens, Red
        }

        const int HuePaints = 8;

        static Vector2 HueUv(Hue hue)
        {
            var i = (int)hue;
            return new Vector2((i % 4 + 0.5f) / 4f, 1f - (i / 4 + 0.5f) / 4f);
        }

        /// <summary>
        /// 停めてある車 1 台。形は <see cref="StreetCar"/> で、色を升から引いて一枚の mesh にまとめる。
        ///
        /// **道からの距離は道の側へしか振らない。** 外へ振ると縁石に乗り上げ、
        /// 内へ振りすぎると舗装へ出て CheckDrive.OnRoad が知らせる。
        /// <see cref="CityParkAt"/> から 0.10 m だけ道へ寄せる幅に留めてある。
        /// 鼻は走る向きへ揃え、たまに逆向きに停める。何台かに一台は、屋根の灯りを点けたタクシー
        /// </summary>
        static void Motorcar(StreetBanks c, System.Random rnd, float side, float z)
        {
            var away = CityParkAt - (float)rnd.NextDouble() * 0.10f;
            var at = new Vector3(Lane(away * side), CityGutterY, z);
            var yaw = side < 0f ? 0f : 180f;
            if (rnd.NextDouble() < 0.18) yaw += 180f;
            yaw += ((float)rnd.NextDouble() - 0.5f) * 2.4f;
            var kind = rnd.Next(StreetCars.Length);
            var hue = (Hue)rnd.Next(HuePaints);
            var cab = rnd.NextDouble() < 0.16;
            if (cab)
            {
                kind = 2;
                hue = Hue.Black;
            }

            var paint = new Bank();
            var steel = new Bank();
            var dark = new Bank();
            var glass = new Bank();
            var lens = new Bank();
            var red = new Bank();
            StreetCar(paint, steel, dark, glass, lens, red, at, yaw, kind, false);
            c.Shell.Absorb(paint, HueUv(hue));
            c.Shell.Absorb(steel, HueUv(Hue.Steel));
            c.Shell.Absorb(dark, HueUv(Hue.Tyre));
            c.Shell.Absorb(glass, HueUv(Hue.Glass));
            c.Shell.Absorb(lens, HueUv(Hue.Lens));
            c.Shell.Absorb(red, HueUv(Hue.Red));
            if (cab)
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                c.Lamp.Box(at + turn * new Vector3(0f, 1.49f, -0.05f), new Vector3(0.50f, 0.13f, 0.18f), turn);
            }
        }

        // ---- 街路樹 ----------------------------------------------------------------------

        /// <summary>葉の塊の数。真ん中の上に一つ、下の輪に四つ、上の輪に四つ</summary>
        const int PlaneClumps = 9;

        /// <summary>葉の塊が壁の側へ出てよい隔たり。m。塊の半径と札を加えて、壁のネオン（幹から 1.78 m）に届かない</summary>
        const float PlaneWallward = 0.30f;

        /// <summary>
        /// 街路樹。先の細るまだらの幹から枝を張り、枝先ごとに葉の塊を付けたプラタナス。
        ///
        /// **樹冠は道の側へ寄せる。** 建物の際の街路樹は明るい道の側へ伸びる。壁の側へ広げると、
        /// 壁のネオンを隠して、30 m ごとに流れる灯りが一つ抜ける。
        /// 下の塊の底は歩道から 3 m より上で、<see cref="CheckDrive"/> の見る高さ（2.10 m）には掛からない。
        /// 葉と幹は同じ一枚の絵なので、一つの mesh で済む。法線は木の芯から外へ向けて、塊ごとの切れ目を見せない
        /// </summary>
        static void Streettree(StreetBanks c, System.Random rnd, float z, int k)
        {
            System.Func<float, float, float> pick = (a, b) => Mathf.Lerp(a, b, (float)rnd.NextDouble());
            var side = LampSide(k);
            var foot = new Vector3(Lane(CityTreeAt * side), WalkY, z);
            TreePit(c, side, z);

            var tall = pick(3.3f, 3.9f);
            var bend = new Vector3(pick(-0.07f, 0.07f), tall * 0.45f, pick(-0.10f, 0.10f));
            var fork = foot + new Vector3(-side * 0.10f, tall, pick(-0.14f, 0.14f));
            Bough(c.Leaf, foot + Vector3.down * 0.03f, foot + Vector3.up * 0.28f, 0.30f, 0.205f, 9);
            Bough(c.Leaf, foot + Vector3.up * 0.28f, foot + bend, 0.205f, 0.170f, 9);
            Bough(c.Leaf, foot + bend, fork, 0.170f, 0.135f, 9);

            var heart = fork + new Vector3(-side * 0.55f, 1.75f, 0f);
            var turn = pick(0f, 360f);
            for (var i = 0; i < PlaneClumps; i++)
            {
                Vector3 at;
                float r;
                if (i == 0)
                {
                    at = heart + new Vector3(pick(-0.15f, 0.15f), 1.25f, pick(-0.2f, 0.2f));
                    r = pick(0.95f, 1.10f);
                }
                else
                {
                    var low = i <= 4;
                    var a = (turn + 90f * i + (low ? 0f : 45f) + pick(-14f, 14f)) * Mathf.Deg2Rad;
                    var ring = low ? 1.02f : 0.74f;
                    at = heart + new Vector3(Mathf.Cos(a) * ring, low ? pick(-0.72f, -0.40f) : pick(0.30f, 0.62f), Mathf.Sin(a) * ring * 1.28f);
                    r = low ? pick(0.88f, 1.02f) : pick(0.82f, 0.98f);
                }
                var wallward = (at.x - foot.x) * side;
                if (wallward > PlaneWallward) at.x = foot.x + side * PlaneWallward;
                Bough(c.Leaf, fork + Vector3.down * 0.08f, Vector3.Lerp(fork, at, 0.92f), 0.085f, 0.026f, 5);
                Sprays(c.Leaf, at, r, heart, rnd);
            }
        }

        /// <summary>
        /// 葉の塊ひとつ。球の面へ均して散らした札を、面からわずかに起こして貼る。
        /// heart は樹冠の芯で、法線はここから外へ向ける
        /// </summary>
        static void Sprays(Bank leaf, Vector3 at, float r, Vector3 heart, System.Random rnd)
        {
            const int cards = 13;
            var golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            var from = (float)rnd.NextDouble() * 6.28f;
            for (var i = 0; i < cards; i++)
            {
                var y = 1f - 2f * (i + 0.5f) / cards;
                var w = Mathf.Sqrt(1f - y * y);
                var a = golden * i + from;
                var n = new Vector3(Mathf.Cos(a) * w, y, Mathf.Sin(a) * w);
                var level = Mathf.Abs(n.y) > 0.92f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized;
                var tilt = Quaternion.AngleAxis(((float)rnd.NextDouble() - 0.5f) * 90f, n)
                    * Quaternion.AngleAxis(((float)rnd.NextDouble() - 0.5f) * 56f, level);
                var half = r * (0.60f + (float)rnd.NextDouble() * 0.16f);
                var across = tilt * level * half;
                var rise = tilt * Vector3.Cross(n, level).normalized * half;
                var mid = at + new Vector3(n.x, n.y * 0.84f, n.z) * (r * 0.70f);
                Vector2 min, max;
                LeafUv(rnd.Next(2), rnd.Next(2) == 0, out min, out max);
                System.Func<Vector3, Vector3> outward = p => ((p - heart).normalized + n * 0.5f).normalized;
                var p0 = mid - across - rise;
                var p1 = mid + across - rise;
                var p2 = mid + across + rise;
                var p3 = mid - across + rise;
                leaf.Skin(p0, p1, p2, p3, outward(p0), outward(p1), outward(p2), outward(p3), min, max);
            }
        }

        /// <summary>CityPlane.png の葉の升。上の段に二つ。隣の升がにじまないよう、縁を 1.5 画素だけ避ける</summary>
        static void LeafUv(int which, bool flip, out Vector2 min, out Vector2 max)
        {
            const float inset = 1.5f / 256f;
            min = new Vector2(which * 0.5f + inset, 0.5f + inset);
            max = new Vector2(which * 0.5f + 0.5f - inset, 1f - inset);
            if (!flip) return;
            var x = min.x;
            min.x = max.x;
            max.x = x;
        }

        /// <summary>先の細る幹か枝を一節。樹皮は下の段で、横 1 m・縦 1.6 m ぶん。細い枝は横の一部だけを使う</summary>
        static void Bough(Bank bark, Vector3 a, Vector3 c, float r0, float r1, int sides)
        {
            const float inset = 1.5f / 256f;
            var way = (c - a).normalized;
            var x = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            var y = Vector3.Cross(way, x);
            var span = Mathf.Clamp01(r0 * 2f * Mathf.PI) - inset * 2f;
            var high = inset + Mathf.Clamp01(Vector3.Distance(a, c) / 1.6f) * (0.5f - inset * 2f);
            for (var i = 0; i < sides; i++)
            {
                var t0 = i / (float)sides;
                var t1 = (i + 1) / (float)sides;
                var n0 = x * Mathf.Cos(t0 * Mathf.PI * 2f) + y * Mathf.Sin(t0 * Mathf.PI * 2f);
                var n1 = x * Mathf.Cos(t1 * Mathf.PI * 2f) + y * Mathf.Sin(t1 * Mathf.PI * 2f);
                bark.Skin(a + n0 * r0, a + n1 * r0, c + n1 * r1, c + n0 * r1, n0, n1, n1, n0,
                    new Vector2(inset + span * t0, inset), new Vector2(inset + span * t1, high));
            }
        }

        /// <summary>木の根元の土の枡。石の枠と、鉄の格子の蓋</summary>
        static void TreePit(StreetBanks c, float side, float z)
        {
            const float from = 5.82f;
            const float to = 6.78f;
            const float half = 0.60f;
            const float rim = 0.09f;
            var a = Lane(from * side);
            var b = Lane(to * side);
            var x0 = Mathf.Min(a, b);
            var x1 = Mathf.Max(a, b);
            c.Iron.FaceY(WalkY + 0.006f, x0, x1, z - half, z + half, 1);
            c.Kerb.FaceY(WalkY + 0.012f, x0, x1, z - half, z - half + rim, 1);
            c.Kerb.FaceY(WalkY + 0.012f, x0, x1, z + half - rim, z + half, 1);
            c.Kerb.FaceY(WalkY + 0.012f, x0, x0 + rim, z - half + rim, z + half - rim, 1);
            c.Kerb.FaceY(WalkY + 0.012f, x1 - rim, x1, z - half + rim, z + half - rim, 1);
        }

        /// <summary>葉と樹皮のマテリアル。α で抜き、札の裏も描く</summary>
        static Material PlaneMat()
        {
            var m = CityMat("CityLeaf", Color.white, 0.06f, "CityPlane");
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            return m;
        }

        // ---- 消えた窓 --------------------------------------------------------------------

        /// <summary>
        /// 灯りの消えた窓の、枠と桟と、下ろしかけの日除け。
        /// 黒い硝子だけでは壁に四角い穴が空いて見える。上げ下げ窓の桟が一本入ると窓に読める
        /// </summary>
        static void Sash(CityBanks c, float plane, int sign, float z0, float z1, float y0, float y1, int kind)
        {
            const float frame = 0.07f;
            var x = plane + sign * 0.014f;
            var mid = Mathf.Lerp(y0, y1, 0.52f);
            c.Deep.FaceX(x, z0, z0 + frame, y0, y1, sign);
            c.Deep.FaceX(x, z1 - frame, z1, y0, y1, sign);
            c.Deep.FaceX(x, z0 + frame, z1 - frame, mid - 0.045f, mid + 0.045f, sign);
            c.Deep.FaceX(x, (z0 + z1) * 0.5f - 0.03f, (z0 + z1) * 0.5f + 0.03f, y0, y1, sign);
            var drawn = Mathf.Abs(kind * 7 + 3) % 5;
            if (drawn > 2) return;
            c.Deep.FaceX(plane + sign * 0.007f, z0 + frame, z1 - frame, Mathf.Lerp(y1, y0, 0.18f + 0.20f * drawn), y1, sign);
        }
    }
}
