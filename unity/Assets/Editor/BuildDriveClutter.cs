using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 8 の市街の壁の凹凸・店の中・看板の字・歩道の荷と、ガレージの天井の配管・壁の物・隅の荷。
    /// 小物の形と絵は路地裏の物（<see cref="BuildAlley"/> の BuildAlleyClutter.cs）を借りる。
    /// 市街の物は区切りごとの溜め先（<see cref="CityBanks"/>）へ焼くので、レンダラーは区切りに 2 つしか増えない
    /// </summary>
    public static partial class BuildDrive
    {
        // ---- 市街 ------------------------------------------------------------------------

        /// <summary>道向きの壁に貼る面。見る人の左下・右下・右上・左上の順にして絵を裏返さない</summary>
        static void CityPicture(Bank b, float x, int look, float z0, float z1, float y0, float y1, Rect uv)
        {
            var left = look > 0 ? z0 : z1;
            var right = look > 0 ? z1 : z0;
            BuildAlley.Pane(b, new Vector3(x, y0, left), new Vector3(x, y0, right), new Vector3(x, y1, right), new Vector3(x, y1, left), uv);
        }

        static void RoomPane(CityBanks c, float x, int look, float z0, float z1, float y0, float y1, int kind)
        {
            CityPicture(c.Room, x, look, z0, z1, y0, y1, BuildAlley.ShopWindow(((kind % 8) + 8) % 8));
        }

        /// <summary>店先の硝子一枚。店の奥の絵を、硝子の縦横に合わせて切り出す</summary>
        static void ShopPane(CityBanks c, float x, int look, float z0, float z1, float y0, float y1, int kind, int part)
        {
            var uv = BuildAlley.ShopWall(kind);
            var share = Mathf.Clamp((z1 - z0) / (y1 - y0), 0.3f, 1f);
            var from = (1f - share) * (part * 0.5f);
            uv = Rect.MinMaxRect(uv.xMin + uv.width * from, uv.yMin, uv.xMin + uv.width * (from + share), uv.yMax);
            CityPicture(c.Room, x, look, z0, z1, y0, y1, uv);
        }

        /// <summary>看板の字。読ませずに、画の太さと隙間だけで字の並びに見せる</summary>
        static void Lettering(Bank b, System.Random rnd, float x, int look, float z0, float z1, float y0, float y1)
        {
            var run = Mathf.Min(z1 - z0, 3.2f + (float)rnd.NextDouble() * 2f);
            var z = (z0 + z1 - run) * 0.5f;
            var end = z + run;
            while (z < end - 0.3f)
            {
                var w = 0.18f + (float)rnd.NextDouble() * 0.14f;
                Glyph(rnd, (p0, p1, q0, q1) => b.FaceX(x, z + p0 * w, z + p1 * w, Mathf.Lerp(y0, y1, q0), Mathf.Lerp(y0, y1, q1), look));
                z += w + (rnd.NextDouble() < 0.2 ? 0.28f : 0.08f);
            }
        }

        /// <summary>字ひとつ。縦の画二本までと横の画三本までを抜き差しする。0..1 の升で返す</summary>
        static void Glyph(System.Random rnd, System.Action<float, float, float, float> stroke)
        {
            stroke(0f, 0.26f, 0f, 1f);
            if (rnd.NextDouble() < 0.6) stroke(0.74f, 1f, rnd.NextDouble() < 0.5 ? 0f : 0.45f, 1f);
            foreach (var q in new[] { 0f, 0.41f, 0.82f })
                if (rnd.NextDouble() < 0.6) stroke(0.26f, 1f, q, q + 0.18f);
        }

        /// <summary>手前の列の道向きの壁の凹凸。階ごとの蛇腹、窓の台とまぐさ、縦樋、室外機</summary>
        static void Relief(CityBanks c, System.Random rnd, Bank trim, float face, int look, float z0, float z1, float foot, float high, float pitch, float floor)
        {
            var cols = Mathf.FloorToInt((z1 - z0) / pitch);
            var rows = Mathf.FloorToInt((high - foot - CityCap) / floor);
            if (cols < 1 || rows < 1) return;
            var pad = ((z1 - z0) - cols * pitch) * 0.5f;
            var wide = pitch * 0.52f;
            var tall = floor * 0.52f;
            var mid = (z0 + z1) * 0.5f;
            trim.Box(new Vector3(face + look * 0.10f, foot - 0.10f, mid), new Vector3(0.36f, 0.26f, z1 - z0 - 0.04f));
            for (var r = 0; r < rows; r++)
            {
                var y0 = foot + r * floor + (floor - tall) * 0.5f;
                if (r > 0) trim.Box(new Vector3(face + look * 0.04f, foot + r * floor, mid), new Vector3(0.16f, 0.14f, z1 - z0 - 0.04f));
                for (var k = 0; k < cols; k++)
                {
                    var z = z0 + pad + (k + 0.5f) * pitch;
                    trim.Box(new Vector3(face + look * 0.08f, y0 - 0.07f, z), new Vector3(0.26f, 0.13f, wide + 0.26f));
                    trim.Box(new Vector3(face + look * 0.03f, y0 + tall + 0.08f, z), new Vector3(0.14f, 0.15f, wide + 0.20f));
                    if (rnd.NextDouble() < 0.13)
                        BuildAlley.Case(c.Junk, new Vector3(face + look * 0.27f, y0 - 0.42f, z), new Vector3(0.86f, 0.56f, 0.42f),
                            Quaternion.LookRotation(new Vector3(-look, 0f, 0f), Vector3.up), BuildAlley.Junk.Vent);
                }
            }
            // 隅の付柱と縦樋
            foreach (var z in new[] { z0 + 0.20f, z1 - 0.20f })
                trim.Box(new Vector3(face + look * 0.04f, (foot + high) * 0.5f, z), new Vector3(0.18f, high - foot, 0.36f));
            c.Deep.Box(new Vector3(face + look * 0.10f, high * 0.5f, z0 + 0.52f), new Vector3(0.13f, high, 0.13f));
        }

        /// <summary>看板の字と、歩道の壁際の荷。看板の置き場は <see cref="Outskirts"/> の並びと揃える</summary>
        static void CityDressing(CityBanks[] banks)
        {
            var rnd = new System.Random(20261223);
            for (var s = 0; s < 2; s++)
            {
                var side = s == 0 ? -1f : 1f;
                var look = side < 0f ? 1 : -1;
                var wall = Lane(CityFace * side);
                for (var k = 0; k < Mathf.RoundToInt(Span / 30f); k++)
                {
                    // 正面の板。縁取りと字を暗く抜く
                    Put(banks, k * 30f, (c, z) =>
                    {
                        var x = Lane((CityFace - 0.195f) * side);
                        for (var i = 0; i < 4; i++)
                        {
                            var at = z - 1.02f + i * 0.54f;
                            Glyph(rnd, (p0, p1, q0, q1) => c.Dark.FaceX(x, at + p0 * 0.40f, at + p1 * 0.40f, 2.90f + q0 * 0.62f, 2.90f + q1 * 0.62f, look));
                        }
                        foreach (var y in new[] { 2.73f, 3.63f }) c.Dark.FaceX(x, z - 1.22f, z + 1.22f, y, y + 0.05f, look);
                    });
                    // 袖の板。近づいてくる側にだけ
                    Put(banks, k * 30f + 15f, (c, z) =>
                    {
                        var x = Lane((CityFace - 0.40f) * side);
                        for (var i = 0; i < 2; i++)
                        {
                            var at = x - 0.31f + i * 0.34f;
                            Glyph(rnd, (p0, p1, q0, q1) => c.Dark.FaceZ(z - 0.056f, at + p0 * 0.27f, at + p1 * 0.27f, 4.12f + q0 * 0.56f, 4.12f + q1 * 0.56f, -1));
                        }
                    });
                }
                for (var ring = 3f; ring < Span - 1f; ring += 4.5f + (float)rnd.NextDouble() * 4f)
                    Put(banks, ring, (c, z) => BuildAlley.Lend(c.Junk, c.Room, () =>
                    {
                        var at = new Vector3(wall + look * 0.55f, WalkY, z);
                        var roll = rnd.NextDouble();
                        if (roll < 0.16) BuildAlley.Vending(at, look, rnd.Next(3));
                        else if (roll < 0.34) BuildAlley.Posters(new Vector3(wall + look * CityProud, 1.7f, z), new Vector3(look, 0f, 0f), 2.4f, rnd);
                        else
                        {
                            BuildAlley.Prop(at, look, rnd);
                            if (roll > 0.6) BuildAlley.Prop(at + new Vector3(0f, 0f, 0.75f), look, rnd);
                        }
                    }));
            }
        }

        // ---- ガレージ --------------------------------------------------------------------

        /// <summary>
        /// ガレージの天井と壁と隅。梁と配管と丸いダクト、壁の計器と貼り紙と落書き、
        /// 通路の両端の自動販売機とごみ箱、奥の作業台と棚の荷。歩く線（立ち位置から運転席）には何も置かない
        /// </summary>
        static void GarageClutter(Transform parent)
        {
            var beams = new Bank { Texel = 0.5f };
            foreach (var z in new[] { -13.6f, -11.7f, -7.7f, -5.5f, -3.3f, 0.7f, 2.6f })
                beams.Box(new Vector3(GarageAt.x, GarageHigh - 0.11f, z), new Vector3(GarageWide, 0.22f, 0.30f));
            beams.Emit(parent, "Beams", Mat("Concrete"), false, Generated);

            var junk = new Bank();
            var room = new Bank();
            BuildAlley.Lend(junk, room, () => GarageGoods(junk));
            junk.Emit(parent, "GarageJunk", BuildAlley.JunkMat(), false, Generated);
            room.Emit(parent, "GarageGlow", BuildAlley.ShopMat(), false, Generated);

            Bar(parent, "VendingBlock", new Vector3(-6.60f, 0.95f, -5.2f), new Vector3(0.70f, 1.9f, 1.0f));
            Bar(parent, "BinBlock", new Vector3(6.50f, 0.55f, -4.9f), new Vector3(0.75f, 1.1f, 1.5f));
        }

        /// <summary>見えない当たり。通路の端の大きな物に体が埋まらないように</summary>
        static void Bar(Transform parent, string name, Vector3 at, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var box = go.AddComponent<BoxCollider>();
            box.center = at;
            box.size = size;
        }

        static void GarageGoods(Bank b)
        {
            var rnd = new System.Random(812);
            const float fy = GarageFloorY;
            var west = GarageAt.x - GarageWide * 0.5f;
            var east = GarageAt.x + GarageWide * 0.5f;
            var back = GarageAt.z - GarageDeep * 0.5f;
            var front = GarageAt.z + GarageDeep * 0.5f;
            var along = Quaternion.Euler(90f, 0f, 0f);
            var grey = BuildAlley.Uv(BuildAlley.Junk.Rubber);
            var red = BuildAlley.Uv(BuildAlley.Junk.Gas);
            red = Rect.MinMaxRect(red.xMin, red.yMin + red.height * 0.15f, red.xMax, red.yMin + red.height * 0.35f);

            // 天井。消火の赤い管、水の管、四角いダクトと吹き出し口
            foreach (var p in new[] { new Vector4(-6.35f, 2.58f, 0.055f, 1f), new Vector4(-6.12f, 2.60f, 0.035f, 0f), new Vector4(-2.30f, 2.59f, 0.045f, 1f), new Vector4(6.30f, 2.59f, 0.045f, 0f), new Vector4(6.48f, 2.59f, 0.030f, 0f) })
                BuildAlley.Turned(b, new Vector3(p.x, p.y, GarageAt.z), along, new[] { new Vector2(p.z, -GarageDeep * 0.5f), new Vector2(p.z, GarageDeep * 0.5f) }, 7, p.w > 0.5f ? red : grey);
            foreach (var z in new[] { -12.4f, -8.6f, -4.4f, -0.2f, 3.4f })
            {
                // 散水の頭
                BuildAlley.Case(b, new Vector3(-2.30f, 2.52f, z), new Vector3(0.07f, 0.10f, 0.07f), Quaternion.identity, BuildAlley.Junk.Gas);
                BuildAlley.Case(b, new Vector3(-6.24f, 2.64f, z), new Vector3(0.42f, 0.04f, 0.05f), Quaternion.identity, BuildAlley.Junk.Rubber);
            }
            var duct = BuildAlley.Uv(BuildAlley.Junk.SlatsBlue);
            for (var z = back + 1.1f; z < front - 1f; z += 2.1f)
            {
                BuildAlley.Case(b, new Vector3(2.30f, 2.52f, z), new Vector3(0.56f, 0.28f, 2.06f), Quaternion.identity, grey, grey, grey);
                BuildAlley.Case(b, new Vector3(2.30f, 2.52f, z + 1.03f), new Vector3(0.62f, 0.33f, 0.06f), Quaternion.identity, duct, duct, duct);
                BuildAlley.Stuck(b, new Vector3(2.30f, 2.375f, z), Vector3.down, Vector3.forward, 0.40f, 0.62f, BuildAlley.Uv(BuildAlley.Junk.Vent));
            }

            // 左の壁。通路の突き当たりに自動販売機と袋、計器と貼り紙
            BuildAlley.Vending(new Vector3(west + 0.40f, fy, -5.2f), 1, 0);
            BuildAlley.Bags(new Vector3(west + 0.42f, fy, -4.25f), rnd, 3);
            BuildAlley.CrateStack(new Vector3(west + 0.36f, fy, -6.2f), -90f, rnd, 4);
            BuildAlley.Meters(new Vector3(west, 1.55f, -3.3f), Vector3.right, 0.75f);
            BuildAlley.Posters(new Vector3(west, 1.60f, -7.3f), Vector3.right, 1.5f, rnd);

            // 右の壁。脇の扉の両側
            BuildAlley.Wheelie(new Vector3(east - 0.44f, fy, -5.25f), 90f, rnd);
            BuildAlley.Wheelie(new Vector3(east - 0.44f, fy, -4.52f), 90f, rnd);
            BuildAlley.Meters(new Vector3(east, 1.60f, -3.4f), Vector3.left, 0.70f);
            BuildAlley.Turned(b, new Vector3(east - 0.12f, 0.92f, -6.18f), Quaternion.identity,
                new[] { new Vector2(0.085f, 0f), new Vector2(0.085f, 0.40f), new Vector2(0.03f, 0.47f), new Vector2(0.03f, 0.54f) }, 7, red);
            BuildAlley.Posters(new Vector3(east, 1.60f, -8.6f), Vector3.left, 1.4f, rnd);

            // 前の壁。シャッターの両脇
            BuildAlley.Stuck(b, new Vector3(-4.6f, 1.45f, front - 0.012f), Vector3.back, Vector3.up, 3.0f, 1.5f, BuildAlley.Uv(BuildAlley.Junk.Graffiti, 2));
            BuildAlley.Posters(new Vector3(4.7f, 1.62f, front), Vector3.back, 1.7f, rnd);
            BuildAlley.CartonStack(new Vector3(5.7f, fy, front - 0.42f), rnd, 3);
            BuildAlley.Cylinders(new Vector3(6.5f, fy, front - 0.45f), rnd);
            BuildAlley.Bags(new Vector3(-6.35f, fy, front - 0.45f), rnd, 4);

            // 奥の壁。棚の荷と作業台
            foreach (var y in new[] { 0.438f, 1.078f, 1.718f })
                for (var x = -4.45f; x < -1.05f;)
                {
                    var w = 0.24f + (float)rnd.NextDouble() * 0.26f;
                    var h = 0.20f + (float)rnd.NextDouble() * 0.28f;
                    if (rnd.NextDouble() < 0.86)
                    {
                        var side = BuildAlley.Uv(BuildAlley.Junk.Carton);
                        var face = new[] { BuildAlley.Junk.Carton, BuildAlley.Junk.CartonPrint, BuildAlley.Junk.Tins, BuildAlley.Junk.Jars, BuildAlley.Junk.Slats, BuildAlley.Junk.Coils }[rnd.Next(6)];
                        // 棚は奥の壁を背にするので、箱の正面（-z）を部屋の側（+z）へ返す
                        BuildAlley.Case(b, new Vector3(x + w * 0.5f, y + h * 0.5f, back + 0.52f), new Vector3(w, h, 0.36f),
                            Quaternion.Euler(0f, 180f + (float)(rnd.NextDouble() - 0.5) * 14f, 0f), side, BuildAlley.Uv(face), BuildAlley.Uv(BuildAlley.Junk.CartonTop));
                    }
                    x += w + 0.03f + (float)rnd.NextDouble() * 0.12f;
                }
            var bench = new Vector3(0.95f, fy, back + 0.42f);
            BuildAlley.Case(b, bench + Vector3.up * 0.87f, new Vector3(1.9f, 0.07f, 0.66f), Quaternion.identity, BuildAlley.Junk.Plank);
            BuildAlley.Case(b, bench + Vector3.up * 0.34f, new Vector3(1.7f, 0.05f, 0.56f), Quaternion.identity, BuildAlley.Junk.Plank);
            foreach (var x in new[] { -0.86f, 0.86f })
                foreach (var z in new[] { -0.26f, 0.26f })
                    BuildAlley.Case(b, bench + new Vector3(x, 0.42f, z), new Vector3(0.08f, 0.84f, 0.08f), Quaternion.identity, BuildAlley.Junk.Plank);
            BuildAlley.CartonStack(bench + new Vector3(-0.5f, 0.37f, 0f), rnd, 1);
            BuildAlley.CrateStack(bench + new Vector3(0.4f, 0.37f, 0f), 180f, rnd, 1);
            BuildAlley.Tray(bench + new Vector3(-0.55f, 0.97f, 0.02f), Quaternion.Euler(0f, 180f, 0f), BuildAlley.Junk.Boards, rnd);
            BuildAlley.Tray(bench + new Vector3(0.62f, 0.97f, 0.02f), Quaternion.Euler(0f, 180f, 0f), BuildAlley.Junk.Coils, rnd);
            BuildAlley.Stuck(b, new Vector3(0.55f, 1.62f, back + 0.02f), Vector3.forward, Vector3.up, 0.95f, 0.80f, BuildAlley.Uv(BuildAlley.Junk.HangCables));
            BuildAlley.Stuck(b, new Vector3(1.50f, 1.62f, back + 0.02f), Vector3.forward, Vector3.up, 0.80f, 0.80f, BuildAlley.Uv(BuildAlley.Junk.Ladles));
            BuildAlley.CartonStack(new Vector3(6.35f, fy, back + 0.5f), rnd, 4);
            BuildAlley.CrateStack(new Vector3(-5.6f, fy, back + 0.42f), 180f, rnd, 5);
        }
    }
}
