using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 帯 3・5・7 の沿道に、道の先まで目を送る物を加える。元の帯（<c>BuildEndingFarm</c>、<c>BuildEndingDusk</c>）からは一行ずつ呼ぶ。
    /// 面は区切りの入れ物（<see cref="Slice"/>）へ溜めるので、描く回数は増えない（帯 3 だけ、石垣の面のある区切りで一つ増える）。
    ///
    /// - 帯 3 荒野: 道に沿う電柱と電線、雪の杭、風に傾いた木、石塚、崩れた石垣、石の農家、奥の高い丘
    /// - 帯 5 羊の丘: 近い斜面の草花、丘を登る石垣、道の近くの羊、石垣の脇の木、石の小屋
    /// - 帯 7 夜の湖: 向こう岸の集落の灯りと水に伸びる筋、島と古い塔、桟橋と舟、浅い所の杭
    /// </summary>
    public static partial class BuildEndingLand
    {
        // ---- 帯 3 昼の荒野 ----------------------------------------------------------------

        /// <summary>電柱の立つ所（左）と丈。40 m おき（偶数の区切りの真ん中）</summary>
        const float PoleAt = -5.6f, PoleHigh = 6.4f;

        static void MoorMarks(Slice s)
        {
            Wires(s);
            // 雪の日に道の端を示す杭。両側に 20 m おき
            for (var side = -1; side <= 1; side += 2)
            {
                var foot = new Vector3(side * 2.75f, VergeY - 0.1f, side < 0 ? 5f : 15f);
                s.paint.Box(foot + Vector3.up * 0.8f, new Vector3(0.12f, 1.6f, 0.12f), 0f, Swatch.Wood, Swatch.Wood);
                s.paint.Box(foot + Vector3.up * 1.75f, new Vector3(0.13f, 0.32f, 0.13f), 0f, Swatch.Line, Swatch.Line);
            }
            // 風に傾いた木。左は道の近く、右は谷の肩
            if (s.index % 3 == 1) WindTree(s, -s.Range(8f, 13f), s.Range(4f, 16f), s.Range(0.6f, 0.8f));
            if (s.index % 4 == 2) WindTree(s, s.Range(9f, 14f), s.Range(4f, 16f), s.Range(0.55f, 0.72f));
            // ハリエニシダの黄色い茂み
            for (var i = 0; i < 5; i++)
            {
                var side = s.Next() < 0.6f ? -1 : 1;
                var d = s.Range(4.6f, 16f);
                var z = s.Next() * TileLength;
                Plant(s.farm, F.Gorse, new Vector3(side * d, MoorHeight(s, side, d, s.Offset + z), z), s.Range(1.0f, 1.5f), s.Next() * 180f, Vector3.zero);
            }
            // 地面から出た岩
            for (var i = 0; i < 4; i++)
            {
                var side = s.Next() < 0.5f ? -1 : 1;
                var d = s.Range(5f, 22f);
                var z = s.Next() * TileLength;
                var r = s.Range(0.4f, 1.0f);
                s.paint.Prism(new Vector3(side * d, MoorHeight(s, side, d, s.Offset + z) - 0.2f, z), r, r * 0.65f, r * 1.1f, 6, s.Next() * 60f,
                    Swatch.Gritstone, Swatch.Gritstone, s.rnd, 0.4f);
            }
            // 道の縁で草を食む羊
            if (s.index % 2 == 1)
                for (var i = 0; i < 3; i++)
                    Sheep(s, new Vector3(-s.Range(2.9f, 4.3f), VergeY, 3f + i * 5.5f + s.Range(0f, 3f)), s.Next() * 360f, Swatch.Face);
            if (s.index == 2 || s.index == 9) Cairn(s, new Vector3(s.index == 2 ? -7.6f : 7.2f, VergeY - 0.15f, 12f));
            // 所々で切れた古い石垣
            if (s.index >= 4 && s.index <= 7)
            {
                var from = s.index == 4 ? 7f : 0f;
                var to = s.index == 7 ? 12f : s.index == 5 ? 13f : TileLength;
                DryWall(s, new Vector3(-9.5f, 0f, from), new Vector3(-9.5f, 0f, to), z => MoorHeight(s, -1, 9.5f, s.Offset + z), false);
                if (s.index == 5) s.paint.Prism(new Vector3(-9.4f, MoorHeight(s, -1, 9.5f, s.Offset + 14f) - 0.1f, 14f), 1.1f, 0.5f, 0.5f, 7, 20f, Swatch.Stone, Swatch.Stone, s.rnd, 0.6f);
            }
            if (s.index == 6) Croft(s, -1, 18f, 10f);
            if (s.index == 11) Croft(s, 1, 17f, 9f);
        }

        /// <summary>道に沿う電柱と二本の電線。電線は柱の間で 0.7 m たるみ、区切りの継ぎ目でも高さがつながる。
        /// 太さは実物より太い 10 cm。実物の太さでは 1 画素を切って点線に見えた</summary>
        static void Wires(Slice s)
        {
            var even = s.index % 2 == 0;
            if (even)
            {
                var foot = new Vector3(PoleAt, VergeY - 0.2f, 10f);
                s.paint.Prism(foot, 0.15f, 0.11f, PoleHigh + 0.4f, 6, 0f, Swatch.Wood, Swatch.Wood);
                s.paint.Box(foot + Vector3.up * (PoleHigh + 0.05f), new Vector3(1.5f, 0.12f, 0.12f), 0f, Swatch.Wood, Swatch.Wood);
            }
            const int parts = 4;
            for (var k = 0; k < parts; k++)
            {
                var z0 = TileLength * k / parts;
                var z1 = TileLength * (k + 1) / parts;
                for (var w = -1; w <= 1; w += 2)
                    s.paint.Log(new Vector3(PoleAt + w * 0.65f, Sag(z0, even), z0), new Vector3(PoleAt + w * 0.65f, Sag(z1, even), z1), 0.05f, 3, Swatch.Face, Swatch.Face);
            }
        }

        static float Sag(float z, bool even)
        {
            // 柱（z = 10）からの隔たり 0〜20 m。奇数の区切りは柱と柱の真ん中
            var t = (even ? Mathf.Abs(z - 10f) : 20f - Mathf.Abs(z - 10f)) / 20f;
            return VergeY + PoleHigh - 0.7f * (1f - (1f - t) * (1f - t));
        }

        /// <summary>西風で東へ傾いて育った低い木。幹と、同じ向きへ傾けた樹冠</summary>
        static void WindTree(Slice s, float x, float z, float crown)
        {
            var side = x < 0f ? -1 : 1;
            var foot = new Vector3(x, MoorHeight(s, side, Mathf.Abs(x), s.Offset + z) - 0.1f, z);
            var lean = new Vector3(0.75f, 0f, 0.2f);
            var high = 6f * crown * 0.45f;
            s.paint.Prism(foot, 0.24f, 0.13f, high, 6, s.Next() * 60f, Swatch.Bark, null, null, 0f, lean);
            s.paint.Log(foot + Vector3.up * high * 0.6f + lean * 0.6f, foot + new Vector3(-0.5f, high * 1.1f, 0.6f), 0.07f, 5, Swatch.Bark, Swatch.Bark);
            Plant(s.farm, s.Next() < 0.5f ? F.Ash : F.Oak, foot + lean * 0.7f + Vector3.up * high * 0.55f, crown, s.Next() * 180f, new Vector3(0.28f, 0f, 0.06f));
        }

        /// <summary>道行く人が積んだ石塚。高さ 1.9 m ほど</summary>
        static void Cairn(Slice s, Vector3 foot)
        {
            float[] rs = { 1.15f, 0.95f, 0.74f, 0.52f, 0.3f };
            for (var k = 0; k < rs.Length; k++)
                s.paint.Prism(foot + Vector3.up * (k * 0.4f), rs[k], rs[k] * 0.82f, 0.46f, 8, s.Next() * 45f, k % 2 == 0 ? Swatch.Gritstone : Swatch.Stone, Swatch.Gritstone, s.rnd, 0.3f);
        }

        /// <summary>石の平屋。煙突、窓と戸、前庭の石垣、風除けの木。side の側の、道から d m</summary>
        static void Croft(Slice s, int side, float d, float z)
        {
            var y = MoorHeight(s, side, d, s.Offset + z);
            var foot = new Vector3(side * d, y, z);
            HouseFace(s, foot, side, 10f, 5.4f, 2.7f, 5.0f, Swatch.Wall, Swatch.Slate);
            WindTree(s, side * (d + 4.5f), z + 6.5f, 0.85f);
            WindTree(s, side * (d + 3.5f), z - 7.5f, 0.75f);
            var x = side * (d - 6f);
            DryWall(s, new Vector3(x, 0f, z - 8f), new Vector3(x, 0f, z - 1.2f), q => MoorHeight(s, side, d - 6f, s.Offset + q), true);
            DryWall(s, new Vector3(x, 0f, z + 1.2f), new Vector3(x, 0f, z + 8f), q => MoorHeight(s, side, d - 6f, s.Offset + q), true);
        }

        /// <summary>道の側に戸と窓の並ぶ石の家。棟は道と平行。両端に煙突</summary>
        static void HouseFace(Slice s, Vector3 foot, int side, float len, float wide, float eaves, float ridge, Swatch wall, Swatch roof)
        {
            Gable(s.paint, foot, len, wide, eaves, ridge, 0f, wall, roof);
            for (var end = -1; end <= 1; end += 2)
            {
                s.paint.Box(foot + new Vector3(0f, ridge + 0.35f, end * (len * 0.5f - 0.5f)), new Vector3(0.7f, 1.3f, 0.7f), 0f, wall, wall);
                s.paint.Box(foot + new Vector3(0f, ridge + 1.12f, end * (len * 0.5f - 0.5f)), new Vector3(0.3f, 0.3f, 0.3f), 0f, Swatch.Litter, Swatch.Litter);
            }
            var x = -side * (wide * 0.5f + 0.02f);
            s.paint.Box(foot + new Vector3(x, 1.0f, 0f), new Vector3(0.1f, 2.0f, 1.0f), 0f, Swatch.Gate, Swatch.Gate);
            for (var k = -1; k <= 1; k += 2)
            {
                var at = foot + new Vector3(x, 1.5f, k * len * 0.28f);
                s.paint.Box(at, new Vector3(0.08f, 1.15f, 1.25f), 0f, Swatch.Line, Swatch.Line);
                s.paint.Box(at, new Vector3(0.14f, 0.9f, 1.0f), 0f, Swatch.Face, Swatch.Face);
            }
        }

        /// <summary>荒野の奥の高い丘。地平の霞の中に、道の先を挟んで二つ重ねる</summary>
        static void MoorFells(Paint p, System.Random rnd)
        {
            Ridge(p, rnd, 394f, -78f, 14f, 44f, 78f, Swatch.HillFar, -20f, false, 24f);
            Ridge(p, rnd, 393f, 2f, 92f, 46f, 70f, Swatch.HillFar, -20f, false, 22f);
        }

        // ---- 帯 5 羊の丘 ------------------------------------------------------------------

        static void WoldMarks(Slice s)
        {
            for (var side = -1; side <= 1; side += 2)
            {
                // 牧草の中の花。群れごとに種類を揃え、遠い株ほど大きくして色の粒を残す
                var drifts = side < 0 ? 11 : 8;
                for (var g = 0; g < drifts; g++)
                {
                    var cd = 4.6f + Mathf.Pow(s.Next(), 1.5f) * 34f;
                    var cz = s.Next() * TileLength;
                    var pick = s.Next();
                    var kind = pick < 0.3f ? F.Mayweed : pick < 0.5f ? F.Ragwort : pick < 0.68f ? F.Knapweed : pick < 0.8f ? F.Poppy : F.Grass;
                    for (var i = 0; i < 9; i++)
                    {
                        var d = Mathf.Max(4.2f, cd + s.Range(-2.6f, 2.6f));
                        var z = Mathf.Clamp(cz + s.Range(-3.2f, 3.2f), 0f, TileLength);
                        Plant(s.farm, kind, new Vector3(side * d, WoldHeight(s, side, d, s.Offset + z), z), s.Range(0.8f, 1.1f) * (1f + Mathf.Max(0f, d - 8f) * 0.025f),
                            s.Next() * 180f, Vector3.zero);
                    }
                }
                // 草の濃い株
                for (var i = 0; i < 26; i++)
                {
                    var d = s.Range(4.4f, 30f);
                    var z = s.Next() * TileLength;
                    Plant(s.farm, F.Tuft, new Vector3(side * d, WoldHeight(s, side, d, s.Offset + z), z), s.Range(0.9f, 1.4f), s.Next() * 180f, Vector3.zero);
                }
                // 石垣のすぐ向こうの羊
                var flock = side < 0 ? 4 : 2;
                for (var i = 0; i < flock; i++)
                {
                    // 右は窓のすぐ外に来ると石垣から胴だけが覗くので、離して立たせる
                    var d = side < 0 ? s.Range(6.5f, 19f) : s.Range(11f, 20f);
                    var z = (i + s.Range(0.1f, 0.9f)) * TileLength / flock;
                    Sheep(s, new Vector3(side * d, WoldHeight(s, side, d, s.Offset + z), z), s.Next() * 360f, Swatch.StoneDark);
                }
            }
            // 丘を登る石垣を間に一本ずつ。畑の境が斜面の上で見える
            if (s.index % 4 == 3)
                DryWall(s, new Vector3(-3.65f, 0f, 9f), new Vector3(-100f, 0f, 9f), x => WoldHeight(s, -1, Mathf.Abs(x), s.Offset + 9f), false);
            if (s.index % 2 == 0)
                DryWall(s, new Vector3(-24f, 0f, 0f), new Vector3(-24f, 0f, TileLength), z => WoldHeight(s, -1, 24f, s.Offset + z), false);
            // 石垣の脇の木。左右で間を替える
            if (s.index % 3 == 0) RoadTree(s, -1, s.Range(5.4f, 8f), s.Range(3f, 7f), s.index % 2 == 0 ? F.Oak : F.Ash, s.Range(0.85f, 1.05f));
            if (s.index % 4 == 1) RoadTree(s, 1, s.Range(8f, 12f), s.Range(4f, 16f), F.Ash, s.Range(0.9f, 1.1f));
            // 生け垣の茂み
            if (s.index % 3 == 2)
                for (var z = 1f; z < TileLength; z += 1.7f)
                    Plant(s.farm, s.Next() < 0.5f ? F.HedgeA : F.HedgeB, new Vector3(-s.Range(4.4f, 5.0f), VergeY, z), s.Range(1.0f, 1.3f), 90f + s.Range(-14f, 14f), Vector3.zero);
            // 道しるべ
            if (s.index == 1)
            {
                var foot = new Vector3(-2.75f, VergeY - 0.1f, 14f);
                s.paint.Box(foot + Vector3.up * 1.2f, new Vector3(0.13f, 2.4f, 0.13f), 0f, Swatch.Line, Swatch.Line);
                s.paint.Box(foot + new Vector3(0.1f, 2.15f, 0f), new Vector3(1.1f, 0.24f, 0.06f), 14f, Swatch.Line, Swatch.Line);
                s.paint.Box(foot + new Vector3(-0.1f, 1.82f, 0f), new Vector3(1.0f, 0.24f, 0.06f), -30f, Swatch.Line, Swatch.Line);
            }
            if (s.index == 5)
            {
                const float d = 19f;
                HouseFace(s, new Vector3(-d, WoldHeight(s, -1, d, s.Offset + 10f), 10f), -1, 11f, 6f, 3.8f, 7f, Swatch.Honey, Swatch.StoneSlate);
                RoadTree(s, -1, 23.5f, 17f, F.Oak, 1.15f);
                RoadTree(s, -1, 21f, 1.5f, F.Ash, 1.05f);
            }
        }

        static void RoadTree(Slice s, int side, float d, float z, F kind, float crown)
        {
            HedgeTree(s, new Vector3(side * d, WoldHeight(s, side, d, s.Offset + z), z), kind, crown);
        }

        // ---- 帯 7 夜の湖 ------------------------------------------------------------------

        static void LakeMarks(Slice s)
        {
            if (s.index == 1 || s.index == 9) Jetty(s, 11f);
            // 浅い所に並ぶ舫い杭。明るい水の上に影で立つ
            if (s.index % 3 == 0)
                for (var k = 0; k < 5; k++)
                {
                    var at = new Vector3(Shore + 2.8f + k * 1.5f, LakeY - 0.6f, 5f + k * 0.5f);
                    s.paint.Prism(at, 0.11f, 0.09f, s.Range(1.3f, 1.7f), 5, s.Next() * 70f, Swatch.Wood, Swatch.Line);
                }
            // 沖に浮かぶ小舟
            if (s.index % 5 == 2)
            {
                var at = new Vector3(s.Range(14f, 24f), LakeY + 0.18f, s.Range(4f, 16f));
                var yaw = s.Range(-30f, 30f);
                s.paint.Box(at, new Vector3(1.3f, 0.5f, 4.2f), yaw, Swatch.Line, Swatch.GraniteDark);
                s.paint.Prism(at, 0.05f, 0.04f, 3.4f, 4, 0f, Swatch.Wood, null);
            }
        }

        /// <summary>
        /// 向こう岸の集落と、島の古い塔。灯りは 246 m 先で 1〜2 画素になる大きさ（1 画素はおよそ 1.9 m）にし、水に映る筋は目へ向けて手前まで伸ばす
        /// （奥の短い筋は、低い目からは厚みが無くなって見えない）
        /// </summary>
        static void LakeShoreLights(Paint p, Paint glow, System.Random rnd)
        {
            float[] towns = { 8f, 46f, 72f };
            for (var c = 0; c < towns.Length; c++)
            {
                var count = c == 1 ? 7 : 5;
                for (var i = 0; i < count; i++)
                {
                    var deg = towns[c] + (i - count * 0.5f) * 1.25f + (float)rnd.NextDouble() * 0.7f;
                    var dir = Bearing(deg);
                    var foot = dir * 247f + Vector3.up * (LakeY + 0.3f);
                    var high = 5f + (float)rnd.NextDouble() * 3f;
                    Gable(p, foot, 8f, 6f, high, high + 3.5f, deg + 90f, Swatch.HillNight, Swatch.HillNight);
                    Face(glow, dir * 242f + Vector3.up * (2.2f + (float)rnd.NextDouble() * 2.6f), 2.9f, 2.6f, Swatch.Lamp);
                    if (i % 2 == 0) Streak(glow, rnd, deg, 235f, 30f, 0.0115f);
                }
            }
            // 島。水際から低く盛り上がる岩、その上に崩れかけた四角い塔。月は塔の後ろの側にあって手前の面に光が届かないので、
            // 灯りを受けない側（glow）に暗い青で描き、月の側の縁だけ明るくする
            Ridge(glow, rnd, 150f, 52f, 67f, 1.6f, 4.2f, Swatch.HillNight, LakeY - 0.4f, false, 4f);
            var tower = Bearing(TowerAt) * 151f;
            var turn = Quaternion.Euler(0f, TowerAt, 0f);
            glow.Box(tower + Vector3.up * 6f, new Vector3(6f, 14f, 6f), TowerAt, Swatch.HillNight2, Swatch.HillNight2);
            glow.Box(tower + turn * new Vector3(-2.2f, 6f, -0.2f), new Vector3(1.9f, 14.1f, 6f), TowerAt, Swatch.HillNight3, Swatch.HillNight3);
            for (var k = -1; k <= 1; k += 2)
                glow.Box(tower + turn * new Vector3(k * 2.2f, 13.6f, 0f), new Vector3(1.6f, 1.8f, 6f), TowerAt, Swatch.HillNight3, k < 0 ? Swatch.HillNight3 : Swatch.HillNight2);
            Face(glow, Bearing(TowerAt) * 146f + Vector3.up * 7.5f, 1.4f, 2.2f, Swatch.Lamp);
            Streak(glow, rnd, TowerAt, 140f, 30f, 0.0115f);
        }

        /// <summary>島の塔の方位</summary>
        const float TowerAt = 59f;

        static Vector3 Bearing(float deg)
        {
            var a = deg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        /// <summary>水に映る灯りの筋。from から to（m、手前）へ、所々で切れ、幅は隔たりに比例（画面の上で同じ幅）</summary>
        static void Streak(Paint glow, System.Random rnd, float deg, float from, float to, float width)
        {
            var dir = Bearing(deg);
            var side = new Vector3(dir.z, 0f, -dir.x);
            var far = from;
            while (far > to)
            {
                var near = Mathf.Max(to, far * Mathf.Lerp(0.8f, 0.9f, (float)rnd.NextDouble()));
                var sway = side * (far * width * ((float)rnd.NextDouble() - 0.5f));
                var y = Vector3.up * (LakeY + 0.06f + far * 0.0006f);
                Face4(glow, dir * far + y + sway - side * far * width * 0.5f, dir * far + y + sway + side * far * width * 0.5f,
                    dir * near + y + sway + side * near * width * 0.5f, dir * near + y + sway - side * near * width * 0.5f, Vector3.up, Swatch.LampDim);
                far = near * Mathf.Lerp(0.9f, 0.96f, (float)rnd.NextDouble());
            }
        }
    }
}
