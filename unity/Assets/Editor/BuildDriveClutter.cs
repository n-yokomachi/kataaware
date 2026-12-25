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

        /// <summary>手前（-z）を向いた壁の、中の見える窓</summary>
        static void RoomPaneZ(CityBanks c, float z, float x0, float x1, float y0, float y1, int kind)
        {
            BuildAlley.Pane(c.Room, new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), BuildAlley.ShopWindow(((kind % 8) + 8) % 8));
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

        /// <summary>この間口より狭い店は、中を作らず絵の板のままにする。m</summary>
        const float ShopNarrow = 4.6f;
        /// <summary>店の奥行き。m</summary>
        const float ShopDeep = 1.9f;

        /// <summary>
        /// 一階に店の入る棟の壁。硝子の三枚の所だけを抜き、奥を <see cref="ShopInside"/> の部屋にする。
        /// 硝子の割り付けは Raise の一階と同じ式
        /// </summary>
        static void HollowShell(CityBanks c, Bank wall, float side, float xIn, float xOut, float z0, float z1, float high, int kind)
        {
            const float top = 2.75f;
            var y0 = WalkY + 0.35f;
            var run = (z1 - z0 - 1.6f - 0.8f) / 3f;
            var cz = (z0 + z1) * 0.5f;
            // 店より上と、部屋の奥
            wall.Box(new Vector3((xIn + xOut) * 0.5f, (high + top) * 0.5f, cz), new Vector3(Mathf.Abs(xOut - xIn), high - top, z1 - z0));
            var xBack = xIn + side * ShopDeep;
            wall.Box(new Vector3((xBack + xOut) * 0.5f, (top + CitySink) * 0.5f, cz), new Vector3(Mathf.Abs(xOut - xBack), top - CitySink, z1 - z0));
            var mid = xIn + side * ShopDeep * 0.5f;
            foreach (var z in new[] { z0 + 0.4f, z1 - 0.4f }) wall.Box(new Vector3(mid, (top + CitySink) * 0.5f, z), new Vector3(ShopDeep, top - CitySink, 0.8f));
            wall.Box(new Vector3(xIn + side * 0.09f, (y0 + CitySink) * 0.5f, cz), new Vector3(0.18f, y0 - CitySink, z1 - z0));
            for (var p = 1; p < 3; p++)
                wall.Box(new Vector3(xIn + side * 0.09f, (y0 + top) * 0.5f, z0 + 0.8f + p * (run + 0.40f) - 0.20f), new Vector3(0.18f, top - y0, 0.40f));
            // 見る人から左の端。右手の列（side 1）は手前が右に来る
            // 柱の内側の面と箱の底に重ならないよう、部屋を四方で 2 cm 内へ控える
            const float clear = 0.02f;
            var left = side > 0f ? z1 - 0.8f - clear : z0 + 0.8f + clear;
            ShopInside.Draw(c.Inside, new Vector3(xIn + side * 0.02f, 0f, left), new Vector3(side, 0f, 0f), z1 - z0 - 1.6f - clear * 2f, y0, WalkY, top - clear, ShopDeep - 0.04f, kind, 1, (int)(z0 * 7f) + kind);
        }

        /// <summary>店の硝子の桟。抜けの上の縁と、真ん中に一本</summary>
        static void Mullion(CityBanks c, float xIn, float side, float z0, float z1, float y0, float y1)
        {
            var x = xIn - side * 0.02f;
            c.Dark.Box(new Vector3(x, y1 - 0.05f, (z0 + z1) * 0.5f), new Vector3(0.10f, 0.10f, z1 - z0));
            c.Dark.Box(new Vector3(x, y0 + 0.04f, (z0 + z1) * 0.5f), new Vector3(0.14f, 0.08f, z1 - z0));
            if (z1 - z0 > 1.2f) c.Dark.Box(new Vector3(x, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(0.08f, y1 - y0, 0.06f));
        }

        /// <summary>3×5 の升の字。上の段から順に、左・中・右を 4・2・1 で持つ</summary>
        static readonly System.Collections.Generic.Dictionary<char, int[]> Letters = new System.Collections.Generic.Dictionary<char, int[]>
        {
            { 'A', new[] { 2, 5, 7, 5, 5 } }, { 'B', new[] { 6, 5, 6, 5, 6 } }, { 'C', new[] { 7, 4, 4, 4, 7 } }, { 'D', new[] { 6, 5, 5, 5, 6 } },
            { 'E', new[] { 7, 4, 6, 4, 7 } }, { 'F', new[] { 7, 4, 6, 4, 4 } }, { 'G', new[] { 7, 4, 5, 5, 7 } }, { 'H', new[] { 5, 5, 7, 5, 5 } },
            { 'I', new[] { 7, 2, 2, 2, 7 } }, { 'K', new[] { 5, 5, 6, 5, 5 } }, { 'L', new[] { 4, 4, 4, 4, 7 } }, { 'N', new[] { 7, 5, 5, 5, 5 } },
            { 'O', new[] { 7, 5, 5, 5, 7 } }, { 'P', new[] { 7, 5, 7, 4, 4 } }, { 'R', new[] { 7, 5, 6, 5, 5 } }, { 'S', new[] { 7, 4, 7, 1, 7 } },
            { 'T', new[] { 7, 2, 2, 2, 2 } }, { 'U', new[] { 5, 5, 5, 5, 7 } }, { 'V', new[] { 5, 5, 5, 5, 2 } }, { 'X', new[] { 5, 5, 2, 5, 5 } },
            { 'M', new[] { 5, 7, 7, 5, 5 } }, { 'W', new[] { 5, 5, 7, 7, 5 } }, { 'Y', new[] { 5, 5, 2, 2, 2 } },
            { '2', new[] { 7, 1, 7, 4, 7 } }, { '4', new[] { 5, 5, 7, 1, 1 } }, { '7', new[] { 7, 1, 1, 2, 2 } },
        };

        /// <summary>閉まっている店の前のネオンの板の字</summary>
        static readonly string[] BoardWords = { "TAXI", "NEWS", "LOAN", "KEYS" };
        /// <summary>開いている店の前のネオンの板の字。並びは <see cref="ShopInside"/> の店の種類と同じ</summary>
        static readonly string[] NeonWords = { "CHEF", "TECH", "PILL", "COAT", "BEER", "DELI", "WASH", "BOOK", "CAFE" };
        /// <summary>店先の字。並びは <see cref="ShopInside"/> の店の種類と同じ</summary>
        static readonly string[] ShopWords = { "NIGHT CHEF", "RADIO REPAIR", "CHEMIST", "OLD COATS", "OPEN LATE", "CORNER SHOP", "LAUNDRY", "PAPER BOOKS", "TEA AND PIE" };

        /// <summary>
        /// 市街の店の並び。暖かい灯りの店の間に、緑がかった白（薬・食料）と青い白（洗濯・修理）を交互に挟む。
        /// 店は左右とも 9 軒なので、環を一周するまで同じ店は出ない
        /// </summary>
        static readonly int[] CityRow = { 0, 2, 3, 6, 7, 5, 4, 1, ShopInside.DiningRoom };
        static int cityShops;

        /// <summary>ネオンの板の半分の幅に、隣の字との隙間を加えた長さ。m</summary>
        const float NeonHalf = 1.45f;

        struct CityLot { public float side, ring, wide; public int kind; }
        static readonly System.Collections.Generic.List<CityLot> CityShops = new System.Collections.Generic.List<CityLot>();

        /// <summary>環の上のこの場所にある開いている店の種類。無ければ -1。near は店の端から外へ見る長さ</summary>
        static int CityShopAt(float side, float ring, float near = 0f)
        {
            foreach (var lot in CityShops)
                if (lot.side == side && Mathf.Repeat(ring - lot.ring + near, Span) <= lot.wide + near * 2f) return lot.kind;
            return -1;
        }

        /// <summary>次の店の種類。右の列は並びをずらし、道を挟んだ向かいにも同じ店を置かない</summary>
        static int CityShop(float side) { return CityRow[(cityShops++ + (side > 0f ? 4 : 0)) % CityRow.Length]; }

        static bool CityCold(int kind) { return kind == 1 || kind == 2 || kind == 5 || kind == 6; }

        /// <summary>平らな絵のある種類。食事の店の絵は無いので、麺の店で代える</summary>
        static int CityFlat(int kind) { return kind == ShopInside.DiningRoom ? 0 : kind; }
        static readonly string[] SideWords = { "24", "TV", "IN", "GO" };

        /// <summary>店先の看板の字。間口の真ん中に、見る人の左から並べる</summary>
        static void Lettering(Bank b, string word, float x, int look, float z0, float z1, float y0, float y1)
        {
            var step = Mathf.Min(0.42f, (z1 - z0) / word.Length);
            var run = step * word.Length;
            var left = (z0 + z1 - look * run) * 0.5f;
            Word(word, step, step * 0.72f, (u0, u1, q0, q1) =>
            {
                var a = left + look * u0;
                var e = left + look * u1;
                b.FaceX(x, Mathf.Min(a, e), Mathf.Max(a, e), Mathf.Lerp(y0, y1, q0), Mathf.Lerp(y0, y1, q1), look);
            });
        }

        /// <summary>字の並び。stroke へは左端からの長さ（m）と、下からの高さ（0..1）で渡す</summary>
        static void Word(string word, float step, float wide, System.Action<float, float, float, float> stroke)
        {
            for (var i = 0; i < word.Length; i++)
            {
                int[] rows;
                if (!Letters.TryGetValue(word[i], out rows)) continue;
                for (var r = 0; r < 5; r++)
                    for (var k = 0; k < 3; k++)
                    {
                        if ((rows[r] >> (2 - k) & 1) == 0) continue;
                        // 横に続く升は一枚にまとめる
                        var e = k;
                        while (e < 2 && (rows[r] >> (1 - e) & 1) == 1) e++;
                        stroke(i * step + k / 3f * wide, i * step + (e + 1) / 3f * wide, 1f - (r + 1) * 0.2f, 1f - r * 0.2f);
                        k = e;
                    }
            }
        }

        /// <summary>閉まっている店。桟の並ぶシャッターを下ろし、所々に落書きと貼り紙</summary>
        static void ShutPane(CityBanks c, System.Random rnd, float x, int look, float z0, float z1, float y0, float y1)
        {
            CityPicture(c.Junk, x, look, z0, z1, y0, y1, BuildAlley.Uv(BuildAlley.Junk.SlatsBlue));
            var roll = rnd.NextDouble();
            var mid = (z0 + z1) * 0.5f;
            var n = new Vector3(look, 0f, 0f);
            if (roll < 0.35)
            {
                var wide = Mathf.Min(z1 - z0 - 0.1f, 2.0f);
                BuildAlley.Stuck(c.Junk, new Vector3(x + look * 0.012f, y0 + 0.95f, mid), n, Vector3.up, wide, wide * 0.5f, BuildAlley.Tag(rnd.Next(4)));
            }
            else if (roll < 0.60)
                BuildAlley.Lend(c.Junk, c.Room, c.Leaks, () => BuildAlley.Posters(new Vector3(x, y0 + 1.1f, mid), n, Mathf.Min(z1 - z0, 1.8f), rnd));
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
            // 店の看板（壁から 0.195 m）より前へ出さない。出すと看板の字を横に切る
            trim.Box(new Vector3(face + look * 0.05f, foot - 0.10f, mid), new Vector3(0.18f, 0.26f, z1 - z0 - 0.04f));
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
                    var open = CityShopAt(side, k * 30f);
                    var word = open < 0 ? BoardWords[(k + s) % BoardWords.Length] : NeonWords[open];
                    // 正面の板。縁取りと字を暗く抜く
                    Put(banks, k * 30f, (c, z) =>
                    {
                        var x = Lane((CityFace - 0.195f) * side);
                        var left = z - look * 1.03f;
                        Word(word, 0.54f, 0.44f, (u0, u1, q0, q1) =>
                        {
                            var a = left + look * u0;
                            var e = left + look * u1;
                            c.Dark.FaceX(x, Mathf.Min(a, e), Mathf.Max(a, e), 2.88f + q0 * 0.66f, 2.88f + q1 * 0.66f, look);
                        });
                        foreach (var y in new[] { 2.73f, 3.63f }) c.Dark.FaceX(x, z - 1.22f, z + 1.22f, y, y + 0.05f, look);
                    });
                    // 袖の板。近づいてくる側にだけ
                    Put(banks, k * 30f + 15f, (c, z) =>
                    {
                        var x = Lane((CityFace - 0.40f) * side);
                        Word(SideWords[rnd.Next(SideWords.Length)], 0.34f, 0.27f, (u0, u1, q0, q1) =>
                            c.Dark.FaceZ(z - 0.056f, x - 0.31f + u0, x - 0.31f + u1, 4.12f + q0 * 0.56f, 4.12f + q1 * 0.56f, -1));
                    });
                }
                for (var ring = 3f; ring < Span - 1f; ring += 4.5f + (float)rnd.NextDouble() * 4f)
                {
                    // 開いている店の硝子に貼り紙を掛けない
                    var glazed = CityShopAt(side, ring, 1.0f) >= 0;
                    Put(banks, ring, (c, z) => BuildAlley.Lend(c.Junk, c.Room, c.Leaks, () =>
                    {
                        var at = new Vector3(wall + look * 0.55f, WalkY, z);
                        var roll = rnd.NextDouble();
                        if (roll < 0.16) BuildAlley.Vending(at, look, rnd.Next(3));
                        else if (roll < 0.34 && !glazed) BuildAlley.Posters(new Vector3(wall + look * CityProud, 1.7f, z), new Vector3(look, 0f, 0f), 2.4f, rnd);
                        else
                        {
                            BuildAlley.Prop(at, look, rnd);
                            if (roll > 0.6) BuildAlley.Prop(at + new Vector3(0f, 0f, 0.75f), look, rnd);
                        }
                    }));
                }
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
            var leaks = new System.Collections.Generic.List<BuildAlley.Leak>();
            BuildAlley.Lend(junk, room, leaks, () => GarageGoods(junk));
            // 通路の突き当たりの床と袋と木箱を照らす。天井の管は白いので、ここだけ色が付く
            for (var i = 0; i < leaks.Count; i++) BuildAlley.Shine(parent, "VendingLight" + i, leaks[i], 5.5f);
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
            BuildAlley.Stuck(b, new Vector3(-4.6f, 1.45f, front - 0.012f), Vector3.back, Vector3.up, 2.6f, 1.3f, BuildAlley.Tag(1));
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
