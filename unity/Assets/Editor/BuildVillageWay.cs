using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 村の名の札から家並みまでの道の節目。歩くにつれて、左右に違う物が開ける。
    /// <list type="number">
    /// <item><description>札を過ぎた右（南）に牧場。低い塀と五本桟の門越しに、羊・池・白い屋根の石の納屋（<see cref="Meadow"/>）</description></item>
    /// <item><description>村に入った左（北）に、生け垣を窪ませた小さな広場。石段の上に村の十字、脇に湧き水の石の水桶（<see cref="Green"/>）</description></item>
    /// <item><description>最初の家（家 C）の脇の庭に、綱に干した洗濯物（<see cref="WashingLine"/>）</description></item>
    /// </list>
    /// 前は同じ高さの生け垣が両側に 20 m 続き、看板から家並みまで景色が変わらなかった
    /// </summary>
    public static partial class BuildVillage
    {
        /// <summary>北の広場の口（x）と奥の生け垣（z）</summary>
        const float GreenWest = -58.2f;
        const float GreenEast = -51.8f;
        const float GreenBack = NorthEdge + 3.9f;

        /// <summary>南の牧場の西の縁・奥の縁・門の口。東の縁は家 C の敷地</summary>
        const float MeadowWest = -70.4f;
        const float MeadowBack = -27f;
        const float MeadowGateWest = -64.4f;
        const float MeadowGateEast = -61.2f;

        /// <summary>牧場の池の芯と、x と z の半径</summary>
        static readonly Vector3 PondAt = new Vector3(-62.6f, 0f, -13.4f);
        static readonly Vector2 PondHalf = new Vector2(4.4f, 2.7f);

        // ---- 牧場 -----------------------------------------------------------------------

        static void Meadow(Banks b)
        {
            // 西と、家 C の敷地の奥の境。北の塀と門は LaneFronts、南の生け垣は Hedgerows
            FieldWallBare(b, new Vector3(MeadowWest, 0f, -NorthEdge - 0.6f), new Vector3(MeadowWest, 0f, MeadowBack), 1.0f);
            FieldWallBare(b, new Vector3(PlotCWest, 0f, SouthHedge), new Vector3(PlotCWest, 0f, MeadowBack), 1.0f);

            Pond(b);
            Byre(b, new Vector3(-67.0f, 0f, -21.4f));

            var f = b.Leaf;
            for (var i = 0; i < 150; i++)
            {
                var at = new Vector3(Mathf.Lerp(MeadowWest + 0.6f, PlotCWest - 0.8f, Hash(1101, i)), 0f, Mathf.Lerp(MeadowBack + 1f, -NorthEdge - 0.9f, Hash(1102, i)));
                if (OnPond(at, 1.15f)) continue;
                var patch = Mathf.PerlinNoise(at.x * 0.19f + 3f, at.z * 0.19f + 43f);
                var pick = Hash(1103, i);
                var k = patch < 0.36f ? (pick < 0.5f ? Wild.Rush : Wild.GrassTall) : patch > 0.6f ? (pick < 0.6f ? Wild.Buttercups : Wild.Daisies)
                    : pick < 0.08f ? Wild.Thistle : pick < 0.55f ? Wild.GrassTuft : Wild.GrassSeed;
                Tuft(f, k, at, (k == Wild.Thistle ? 0.8f : k == Wild.GrassTall ? 0.5f : 0.28f) * (0.8f + Hash(1104, i) * 0.5f), Hash(1105, i) * 180f);
            }

            // 動かない羊。草を食んでは頭を上げる三頭は BuildVillageAlive が置く
            var flock = new[]
            {
                new Vector4(-67.6f, -11.8f, 40f, 1f), new Vector4(-68.6f, -15.6f, 110f, 0f), new Vector4(-58.4f, -17.6f, 250f, 1f),
                new Vector4(-63.8f, -19.8f, 300f, 1f), new Vector4(-57.8f, -12.0f, 200f, 0f), new Vector4(-60.4f, -21.8f, 80f, 1f),
                new Vector4(-68.2f, -10.6f, 100f, 2f), new Vector4(-57.6f, -13.1f, 170f, 2f),
            };
            for (var i = 0; i < flock.Length; i++) Sheep(b, new Vector3(flock[i].x, 0f, flock[i].y), flock[i].z, (int)flock[i].w, 60 + i);

            // 門の前の、踏まれて出た土
            b.Soil.FaceY(0.004f, MeadowGateWest + 0.2f, MeadowGateEast - 0.2f, -NorthEdge - 3.4f, -RoadHalf - 0.1f, 1);
        }

        /// <summary>当たりを置かない低い野石の塀。歩ける所から離れた畑の境に</summary>
        static void FieldWallBare(Banks b, Vector3 from, Vector3 to, float high)
        {
            var run = to - from;
            var len = run.magnitude;
            var rot = Quaternion.LookRotation(run / len, Vector3.up);
            b.Stone.Box((from + to) * 0.5f + Vector3.up * (high * 0.5f), new Vector3(0.5f, high, len), rot);
            Coping(b, from + Vector3.up * high, to + Vector3.up * high, 0.42f, 0.55f);
        }

        static bool OnPond(Vector3 at, float grow)
        {
            var x = (at.x - PondAt.x) / (PondHalf.x * grow);
            var z = (at.z - PondAt.z) / (PondHalf.y * grow);
            return x * x + z * z < 1f;
        }

        /// <summary>羊の水飲みの池。踏まれた泥の縁と、奥に寄せた藺草</summary>
        static void Pond(Banks b)
        {
            const int sides = 18;
            var mud = new Vector2[sides];
            var rim = new Vector2[sides];
            for (var i = 0; i < sides; i++)
            {
                var a = Mathf.PI * 2f * i / sides;
                var r = 0.9f + Hash(1111, i) * 0.16f;
                rim[i] = new Vector2(PondAt.x + Mathf.Cos(a) * PondHalf.x * r, PondAt.z + Mathf.Sin(a) * PondHalf.y * r);
                mud[i] = new Vector2(PondAt.x + Mathf.Cos(a) * (PondHalf.x * r + 0.5f), PondAt.z + Mathf.Sin(a) * (PondHalf.y * r + 0.45f));
            }
            b.Soil.FanY(PondAt + Vector3.up * 0.006f, mud);
            b.Water.FanY(PondAt + Vector3.up * 0.022f, rim);
            for (var i = 0; i < 44; i++)
            {
                var a = Mathf.PI * 2f * (i + Hash(1112, i)) / 44f;
                // 路地の側（北）は疎らにして水面を見せる
                if (Mathf.Sin(a) > 0.2f && Hash(1113, i) < 0.75f) continue;
                var at = PondAt + new Vector3(Mathf.Cos(a) * (PondHalf.x + 0.05f), 0f, Mathf.Sin(a) * (PondHalf.y + 0.05f));
                Tuft(b.Leaf, i % 5 == 0 ? Wild.Meadowsweet : Wild.Rush, at, 0.6f + Hash(1114, i) * 0.5f, Hash(1115, i) * 180f);
            }
            for (var i = 0; i < 9; i++)
            {
                var a = Mathf.PI * 2f * Hash(1116, i);
                var at = PondAt + new Vector3(Mathf.Cos(a) * (PondHalf.x + 0.25f), 0.06f, Mathf.Sin(a) * (PondHalf.y + 0.2f));
                b.Stone.Box(at, new Vector3(0.3f + Hash(1117, i) * 0.3f, 0.22f, 0.28f), Quaternion.Euler(0f, Hash(1118, i) * 180f, 0f));
            }
        }

        /// <summary>牧場の石の納屋。棟は x に沿い、路地の側に開いた口</summary>
        static void Byre(Banks b, Vector3 at)
        {
            const float half = 3.1f;
            const float deep = 2.1f;
            const float eaves = 2.2f;
            const float rise = 1.9f;
            var x0 = at.x - half;
            var x1 = at.x + half;
            var z0 = at.z - deep;
            var z1 = at.z + deep;
            b.Stone.FaceZHoles(z1, x0, x1, 0f, eaves, 1, new System.Collections.Generic.List<Vector4> { new Vector4(at.x - 1.9f, at.x - 0.1f, 0f, 1.95f), new Vector4(at.x + 1.2f, at.x + 1.7f, 1.0f, 1.6f) });
            b.Stone.FaceZ(z0, x0, x1, 0f, eaves, -1);
            b.Stone.FaceX(x0, z0, z1, 0f, eaves, -1);
            b.Stone.FaceX(x1, z0, z1, 0f, eaves, 1);
            b.Dark.FaceZ(z1 - 0.45f, x0 + 0.1f, x1 - 0.1f, 0f, eaves, 1);
            b.Dressed.Box(new Vector3(at.x - 1.0f, 2.05f, z1 + 0.02f), new Vector3(2.3f, 0.24f, 0.2f));
            foreach (var x in new[] { x0, x1 })
                Face(b.Stone, new Vector3(x, eaves, z0), new Vector3(x, eaves, z1), new Vector3(x, eaves + rise, at.z), new Vector3(x, eaves + rise, at.z), new Vector3(x == x0 ? -1f : 1f, 0f, 0f));
            foreach (var side in new[] { -1f, 1f })
            {
                var ze = at.z + side * (deep + 0.25f);
                var ye = eaves - 0.25f * rise / deep + 0.1f;
                var e0 = new Vector3(x0 - 0.18f, ye, ze);
                var e1 = new Vector3(x1 + 0.18f, ye, ze);
                var k0 = new Vector3(x0 - 0.18f, eaves + rise + 0.1f, at.z);
                var k1 = new Vector3(x1 + 0.18f, eaves + rise + 0.1f, at.z);
                var outward = new Vector3(0f, deep, side * rise);
                Face(b.Slate, e0, e1, k1, k0, outward);
                Slates(b, e0, e1, k1, k0, outward, side < 0f ? 171 : 177);
                Face(b.Dark, e0, e1, k1, k0, -outward);
            }
            RidgeStones(b, new Vector3(x0 - 0.18f, eaves + rise + 0.16f, at.z), new Vector3(x1 + 0.18f, eaves + rise + 0.16f, at.z), 181);
            // 半分だけ開いた戸と、口の脇の干し草
            Tint(b.Swatch, new Vector3(at.x - 1.95f, 0.98f, z1 + 0.42f), new Vector3(0.06f, 1.9f, 0.9f), Quaternion.Euler(0f, 14f, 0f), SwOxblood);
            Tint(b.Swatch, new Vector3(at.x + 0.7f, 0.25f, z1 + 0.45f), new Vector3(1.0f, 0.5f, 0.55f), Quaternion.Euler(0f, 8f, 0f), SwSeed);
            Tint(b.Swatch, new Vector3(at.x + 0.62f, 0.73f, z1 + 0.42f), new Vector3(0.9f, 0.46f, 0.5f), Quaternion.Euler(0f, -6f, 0f), SwSeed);
        }

        // ---- 広場 -----------------------------------------------------------------------

        /// <summary>
        /// 北の小さな広場。生け垣を奥へ折って、三段の石段に村の十字（マーカット・クロス）を立てる。
        /// 脇に湧き水の石の水桶、石のベンチ、花を植えた樽。中へは入れない（口に見えない壁。LaneFronts の当たりと揃える）
        /// </summary>
        static void Green(Banks b)
        {
            var zn = NorthEdge + 0.45f;
            Clipped(b, null, null, Shrub.Thorn, new Vector3(GreenWest, 0f, zn), new Vector3(GreenWest, 0f, GreenBack), 1.5f, 0.8f, 1201);
            Clipped(b, null, null, Shrub.Thorn, new Vector3(GreenEast, 0f, zn), new Vector3(GreenEast, 0f, GreenBack), 1.5f, 0.8f, 1203);
            Clipped(b, null, null, Shrub.Thorn, new Vector3(GreenWest, 0f, GreenBack), new Vector3(GreenEast, 0f, GreenBack), 1.7f, 0.9f, 1205);

            var at = new Vector3(-55.2f, 0f, 5.15f);
            b.Flag.FaceY(0.025f, at.x - 2.0f, at.x + 2.0f, NorthEdge - 0.55f, at.z + 1.5f, 1);
            for (var i = 0; i < 3; i++) Prism(b.Stone, at + Vector3.up * (i * 0.24f), 1.35f - i * 0.36f, 0.24f, 8);
            // 台石と、先の細る八角の柱、頭の飾りと十字
            b.Dressed.Box(at + Vector3.up * 0.95f, new Vector3(0.62f, 0.46f, 0.62f));
            Prism(b.Dressed, at + Vector3.up * 1.18f, 0.17f, 2.05f, 8, 0.12f);
            b.Dressed.Box(at + Vector3.up * 3.28f, new Vector3(0.40f, 0.14f, 0.40f));
            b.Dressed.Box(at + Vector3.up * 3.70f, new Vector3(0.17f, 0.76f, 0.15f));
            b.Dressed.Box(at + Vector3.up * 3.80f, new Vector3(0.66f, 0.17f, 0.15f));
            foreach (var s in new[] { -1f, 1f })
                b.Dressed.Box(at + new Vector3(s * 0.31f, 3.80f, 0f), new Vector3(0.09f, 0.27f, 0.17f));
            // 台石の苔
            Tint(b.Swatch, at + new Vector3(-0.1f, 1.19f, -0.2f), new Vector3(0.4f, 0.03f, 0.2f), Quaternion.identity, SwBarrow);
            Tint(b.Swatch, at + new Vector3(0.62f, 0.485f, -0.38f), new Vector3(0.36f, 0.03f, 0.22f), Quaternion.Euler(0f, 40f, 0f), SwBarrow);

            // 湧き水。奥の石の立ち上がりから管で落ちる水を、長い石の桶が受ける
            var trough = new Vector3(-52.95f, 0f, 5.1f);
            b.Stone.Box(trough + new Vector3(0.42f, 0.6f, 0f), new Vector3(0.36f, 1.2f, 1.5f));
            b.Dressed.Box(trough + new Vector3(0.42f, 1.24f, 0f), new Vector3(0.46f, 0.1f, 1.62f));
            foreach (var s in new[] { -1f, 1f })
            {
                b.Dressed.Box(trough + new Vector3(0f, 0.27f, s * 0.82f), new Vector3(0.72f, 0.54f, 0.14f));
                b.Dressed.Box(trough + new Vector3(s * 0.31f, 0.27f, 0f), new Vector3(0.12f, 0.54f, 1.6f));
            }
            b.Water.FaceY(0.46f, trough.x - 0.26f, trough.x + 0.26f, trough.z - 0.76f, trough.z + 0.76f, 1);
            b.Iron.Box(trough + new Vector3(0.12f, 0.86f, 0f), new Vector3(0.28f, 0.06f, 0.06f));
            Tint(b.Swatch, trough + new Vector3(-0.02f, 0.65f, 0f), new Vector3(0.03f, 0.40f, 0.03f), Quaternion.identity, SwPane);

            // 石のベンチ
            var seat = new Vector3(-57.25f, 0f, 5.3f);
            foreach (var s in new[] { -1f, 1f })
                b.Stone.Box(seat + new Vector3(0f, 0.2f, s * 0.6f), new Vector3(0.36f, 0.4f, 0.22f));
            b.Dressed.Box(seat + Vector3.up * 0.45f, new Vector3(0.46f, 0.1f, 1.6f));

            // 花を植えた樽を口の両脇に、野の花を石段の根元と奥に
            var f = b.Leaf;
            foreach (var x in new[] { GreenWest + 0.95f, GreenEast - 0.95f })
            {
                var tub = new Vector3(x, 0f, NorthEdge + 0.35f);
                TintPrism(b.Swatch, tub, 0.30f, 0.42f, 10, Quaternion.identity, SwLog, 0.36f);
                TintPrism(b.Swatch, tub + Vector3.up * 0.30f, 0.352f, 0.05f, 10, Quaternion.identity, SwBlack, -1f, false);
                Tuft(f, Wild.Poppies, tub + Vector3.up * 0.38f, 0.48f, 20f, 3);
                Tuft(f, Wild.Daisies, tub + new Vector3(0.05f, 0.38f, -0.1f), 0.34f, 70f, 3);
                Tuft(f, Wild.Harebells, tub + new Vector3(-0.08f, 0.36f, -0.16f), 0.36f, 110f, 2);
            }
            for (var i = 0; i < 46; i++)
            {
                var a = Hash(1211, i);
                var p = new Vector3(Mathf.Lerp(GreenWest + 0.6f, GreenEast - 0.6f, a), 0f, Mathf.Lerp(NorthEdge + 0.5f, GreenBack - 0.55f, Mathf.Sqrt(Hash(1212, i))));
                var flat = p - at;
                if (flat.x * flat.x + flat.z * flat.z < 2.0f || Mathf.Abs(p.x - trough.x) < 0.75f || Mathf.Abs(p.x - seat.x) < 0.45f) continue;
                var back = p.z > GreenBack - 1.3f;
                var pick = Hash(1213, i);
                Tuft(f, back ? (pick < 0.4f ? Wild.Willowherb : pick < 0.7f ? Wild.Parsley : Wild.Fern) : pick < 0.4f ? Wild.Daisies : pick < 0.6f ? Wild.Clover : Wild.GrassTuft,
                    p, back ? 0.6f + Hash(1214, i) * 0.4f : 0.2f + Hash(1214, i) * 0.1f, Hash(1215, i) * 180f);
            }
        }

        // ---- 洗濯物 ---------------------------------------------------------------------

        /// <summary>
        /// 家 C の西の脇の庭の物干し。低いイボタの垣の上に、路地から見える高さで張る。
        /// 布の裾は東の風で少し流れた形に固める
        /// </summary>
        static void WashingLine(Banks b)
        {
            var from = new Vector3(-55.3f, 2.05f, -5.2f);
            var to = new Vector3(-52.7f, 2.15f, -7.0f);
            b.Boards.Box(new Vector3(from.x, 1.08f, from.z), new Vector3(0.1f, 2.16f, 0.1f));
            Beam(b.Iron, from, to, 0.012f, 0.012f);
            // (綱の上の始め, 終わり, 丈, 色)
            var cloth = new[]
            {
                new Vector4(0.05f, 0.36f, 1.05f, SwSheet), new Vector4(0.40f, 0.52f, 0.62f, SwShirt), new Vector4(0.55f, 0.67f, 0.66f, SwPink),
                new Vector4(0.70f, 0.79f, 0.48f, SwOchre), new Vector4(0.82f, 0.95f, 0.72f, SwSageCloth),
            };
            var wind = new Vector3(-0.16f, 0f, -0.10f);
            for (var i = 0; i < cloth.Length; i++)
            {
                var c = cloth[i];
                var folds = i == 0 ? 4 : 2;
                for (var k = 0; k < folds; k++)
                {
                    var p = Vector3.Lerp(from, to, Mathf.Lerp(c.x, c.y, k / (float)folds)) + Vector3.down * 0.02f;
                    var q = Vector3.Lerp(from, to, Mathf.Lerp(c.x, c.y, (k + 1f) / folds)) + Vector3.down * 0.02f;
                    var lp = p + Vector3.down * c.z + wind * (0.5f + ((k + i) % 2) * 0.9f);
                    var lq = q + Vector3.down * c.z + wind * (0.5f + ((k + 1 + i) % 2) * 0.9f);
                    var n = Vector3.Cross(q - p, Vector3.up);
                    TintFace(b.Swatch, lp, lq, q, p, n, (int)c.w);
                    TintFace(b.Swatch, lp - n * 0.01f, lq - n * 0.01f, q - n * 0.01f, p - n * 0.01f, -n, (int)c.w);
                }
            }
            // 足元の籠
            Tint(b.Swatch, new Vector3(-54.4f, 0.16f, -5.3f), new Vector3(0.6f, 0.32f, 0.42f), Quaternion.Euler(0f, 25f, 0f), SwLogEnd);
            Tint(b.Swatch, new Vector3(-54.4f, 0.33f, -5.3f), new Vector3(0.48f, 0.08f, 0.32f), Quaternion.Euler(0f, 25f, 0f), SwSheet);
        }
    }
}
