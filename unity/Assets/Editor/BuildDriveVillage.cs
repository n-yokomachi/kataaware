using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 8 の朝の道の終わりに見えてくる村の入口。畑の農家（Crofts）とは別に、停める目当てになる一組を区切り 1 つへ載せる。
    ///
    /// 教会の塔と身廊、階段状の妻の家、小さな家、道の両脇の石垣、村の名の札。どれも場面 9 で車を降りて見る物で、
    /// 塔の太さと頂きの形、札の大きさは場面 9 と同じにする。塔の高さだけは少し下げた（<see cref="TowerHigh"/>）。
    ///
    /// **背で見せる。** 霧の濃さ 0.0058 では 130 m 先の色が半分ほど靄に溶ける。白い屋根の色だけでは見つからないが、
    /// 畑から 20 m 立ち上がる塔の輪郭は残る。
    ///
    /// 道の左へ寄せて日の側（右）を向ける。日は右の真横から差すので、右に建てると道から見える面がどれも陰になる。
    /// 建屋を斜めに振って、近づいてくる目に日の当たる面と陰の面を並べて見せる
    /// </summary>
    public static partial class BuildDrive
    {
        /// <summary>村の入口をまとめて伏せる入れ物の名前。<see cref="LandmarkSlice"/> の区切りにだけ置く。出すのは <c>DriveDirector</c></summary>
        public const string LandmarkHolder = "Landmark";

        /// <summary>載せる区切り。すぐ手前と自分の区切りに農家が無く、近づくあいだ塔の前を塞がれない所</summary>
        public const int LandmarkSlice = 5;

        /// <summary>塔の高さ。m。場面 9 の塔（24 m）は奥の高い庭に建つので、畑から見える分に合わせて下げる</summary>
        const float TowerHigh = 21f;

        static void Landmark(Transform[] slices)
        {
            if (slices.Length <= LandmarkSlice) return;
            var c = new CroftBanks();
            // 名の札の白
            var white = new Bank { Texel = 0.3f };
            // 農家の白い屋根は靄と陰で灰色に沈む。目当ての屋根だけは素の色を明るくして、農家と見分ける
            var lime = new Bank { Texel = 0.3f };

            Church(c, lime);
            var rnd = new System.Random(20261224);
            House(c, lime, rnd, -17.5f, 3f, 34f, 7.4f, 8.6f, 4.3f, 3.7f, true);
            House(c, lime, rnd, 21f, 13f, 62f, 6.4f, 8.8f, 2.8f, 3.0f, false);
            House(c, lime, rnd, -26f, -5f, 58f, 5.4f, 7.2f, 2.6f, 2.4f, false);

            // 道の両脇の石垣。左は門の口を空ける
            Bound(c, rnd, -1f, 6.4f, 4f, 21f, false);
            Bound(c, rnd, 1f, 6.4f, 6f, 17f, false);
            Shelter(c, rnd, 12.5f, 16f, 1f);
            Shelter(c, rnd, 27f, 5f, -1f);
            Shelter(c, rnd, 43f, 8f, -1f);
            NameBoard(white, c.Dark);

            var holder = Child(slices[LandmarkSlice], LandmarkHolder);
            c.Wall.Emit(holder, "LandmarkWall", CityMat("LandmarkWall", new Color(0.420f, 0.390f, 0.330f), 0.05f), false, Generated);
            lime.Emit(holder, "LandmarkRoof", CityMat("LandmarkRoof", new Color(0.860f, 0.850f, 0.810f), 0.10f), false, Generated);
            c.Dark.Emit(holder, "LandmarkShade", CityMat("CroftShade", new Color(0.085f, 0.095f, 0.072f), 0.08f), false, Generated);
            c.Green.Emit(holder, "LandmarkGreen", BuildEndingLand.Greens(), false, Generated);
            white.Emit(holder, "LandmarkBoard", CityMat("LandmarkBoard", new Color(0.900f, 0.890f, 0.850f), 0.10f), false, Generated);
            holder.gameObject.SetActive(false);
        }

        /// <summary>教会。角の塔に低い四角錐の頂き、奥へ延びる白い屋根の身廊</summary>
        static void Church(CroftBanks c, Bank lime)
        {
            const float half = 3.4f;
            var rot = Quaternion.Euler(0f, 32f, 0f);
            var at = new Vector3(Lane(-33f), 0f, 9f);
            float low, high;
            Footing(at, rot, half, half, out low, out high);
            System.Func<float, float, float, Vector3> p = (x, y, z) => at + rot * new Vector3(x, y, z);
            var top = high + TowerHigh;
            c.Wall.Box(p(0f, (low - 0.7f + top) * 0.5f, 0f), new Vector3(half * 2f, top - low + 0.7f, half * 2f), rot);
            // 層の境の帯と、頂きの張り出し
            foreach (var y in new[] { high + 7.2f, high + 13.6f })
                c.Wall.Box(p(0f, y, 0f), new Vector3(half * 2f + 0.36f, 0.34f, half * 2f + 0.36f), rot);
            c.Dark.Box(p(0f, top - 0.18f, 0f), new Vector3(half * 2f + 0.50f, 0.20f, half * 2f + 0.50f), rot);
            c.Wall.Box(p(0f, top + 0.18f, 0f), new Vector3(half * 2f + 0.70f, 0.52f, half * 2f + 0.70f), rot);
            // 隅の控え壁
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                    c.Wall.Box(p(sx * half, (low - 0.7f + high + 11f) * 0.5f, sz * half), new Vector3(1.1f, high + 11f - low + 0.7f, 1.1f), rot);
            // 頂き
            var tip = p(0f, top + 3.4f, 0f);
            var e = half + 0.30f;
            var rim = top + 0.44f;
            var ring = new[] { p(e, rim, e), p(e, rim, -e), p(-e, rim, -e), p(-e, rim, e) };
            for (var i = 0; i < 4; i++) lime.Quad(ring[i], ring[(i + 1) % 4], tip, tip);
            c.Dark.Box(p(0f, top + 3.9f, 0f), new Vector3(0.14f, 1.3f, 0.14f), rot);
            // 鐘の口。四面に二つずつ。下の層に細い窓
            for (var i = 0; i < 4; i++)
            {
                var turn = rot * Quaternion.Euler(0f, 90f * i, 0f);
                System.Func<float, float, float, Vector3> q = (x, y, z) => at + turn * new Vector3(x, y, z);
                foreach (var z in new[] { -1.05f, 1.05f }) Sash(c.Dark, q, half + CroftProud, z, 1.05f, top - 5.4f, 3.6f);
                Sash(c.Dark, q, half + CroftProud, 0f, 0.80f, high + 8.6f, 2.6f);
            }
            // 身廊。塔の奥へ延ばす。区切りは車の 30 m 後ろで道の先へ戻るので、奥の端が車より前に残らない長さにする
            var back = at + rot * new Vector3(-0.6f, 0f, half + 7.4f);
            var spare = new CroftBanks();
            Roost(spare, new System.Random(3), back, rot, 8.4f, 15f, 5.4f, 4.6f, false);
            c.Wall.Absorb(spare.Wall, Vector2.zero);
            c.Dark.Absorb(spare.Dark, Vector2.zero);
            lime.Absorb(spare.Roof, Vector2.zero);
            for (var k = 0; k < 4; k++)
            {
                System.Func<float, float, float, Vector3> q = (x, y, z) => back + rot * new Vector3(x, y, z);
                Sash(c.Dark, q, 4.2f + CroftProud * 2f, -5.4f + k * 3.5f, 1.0f, high + 1.7f, 2.7f);
            }
        }

        /// <summary>
        /// 村の家 1 棟。形は農家（<see cref="Roost"/>）と同じで、屋根だけ明るい白へ焼く。
        /// x は道の中心からの位置で、左が負。stepped なら妻を階段状に立ち上げる（場面 9 の家 A）
        /// </summary>
        static void House(CroftBanks c, Bank lime, System.Random rnd, float x, float z, float yaw,
            float wide, float deep, float eave, float rise, bool stepped)
        {
            var at = new Vector3(Lane(x), 0f, z);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var spare = new CroftBanks();
            Roost(spare, rnd, at, rot, wide, deep, eave, rise, true);
            c.Wall.Absorb(spare.Wall, Vector2.zero);
            c.Dark.Absorb(spare.Dark, Vector2.zero);
            lime.Absorb(spare.Roof, Vector2.zero);
            if (!stepped) return;
            float low, high;
            Footing(at, rot, wide * 0.5f, deep * 0.5f, out low, out high);
            const int steps = 5;
            var run = (wide * 0.5f + 0.2f) / steps;
            for (var s = 0; s < 2; s++)
                for (var i = 0; i < steps; i++)
                    for (var m = 0; m < 2; m++)
                    {
                        var out0 = (i + 0.5f) * run;
                        var y = high + eave + rise * (1f - i / (float)steps);
                        c.Wall.Box(at + rot * new Vector3((m == 0 ? 1f : -1f) * out0, y - 0.35f, (s == 0 ? 1f : -1f) * (deep * 0.5f + 0.1f)),
                            new Vector3(run, 1.3f, 0.5f), rot);
                    }
        }

        /// <summary>村の名の札。右の路肩で、来る車へ向ける。字は一文字ずつの暗い棒に見える大きさなので、棒で並べる</summary>
        static void NameBoard(Bank white, Bank dark)
        {
            const float wide = 2.4f;
            const float tall = 0.62f;
            var at = new Vector3(Lane(5.5f), 0f, -1.5f);
            var rot = Quaternion.Euler(0f, 14f, 0f);
            var mid = at + Vector3.up * 1.95f;
            white.Box(mid, new Vector3(wide, tall, 0.05f), rot);
            foreach (var s in new[] { -1f, 1f })
            {
                white.Box(at + rot * new Vector3(s * 0.95f, 0.85f, 0.05f), new Vector3(0.09f, 2.1f, 0.09f), rot);
                dark.Box(mid + rot * new Vector3(0f, s * (tall * 0.5f), 0f), new Vector3(wide + 0.06f, 0.05f, 0.08f), rot);
                dark.Box(mid + rot * new Vector3(s * wide * 0.5f, 0f, 0f), new Vector3(0.05f, tall, 0.08f), rot);
            }
            for (var i = 0; i < 10; i++)
                dark.Box(mid + rot * new Vector3((i - 4.5f) * 0.205f, 0f, -0.03f), new Vector3(0.12f, 0.26f, 0.02f), rot);
        }
    }
}
