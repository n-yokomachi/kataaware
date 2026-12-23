using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 記憶の中の五つの場所の草花と暮らしの物（2026-12-23）。元の組み立てには呼び出しだけを入れ、ここで上乗せする。
    ///
    /// 公園と団地は三月の頭の草と花（スイセン・クロッカス・スノードロップ）、落ち葉、植え込みの葉の外皮、つた、鉢と吊り鉢と洗濯物。
    /// 教室は地図とポスター、綱に吊った絵、窓辺の鉢、椅子の背の鞄。台所と廊下と居間は子どもの絵と写真と鉢。
    /// 電車は広告の絵と路線図、置き忘れの新聞と切符。
    ///
    /// **どれも当たりを持たない。** 人の歩く筋・座る席・目の位置は変えない。廊下の細い卓だけ見えない仕切りを置く。
    ///
    /// 絵は tools/make-dive-clutter.py の DiveClutter.png 1 枚。外の草花は風に揺れる HalfAware/Foliage、
    /// 貼り物と室内の鉢は裏表のある Lit で、場所ごとに描く回数が一つか二つ増えるだけ
    /// </summary>
    public static partial class BuildDive
    {
        /// <summary>升の種類。並びは tools/make-dive-clutter.py の LAYOUT と同じ</summary>
        enum Bit
        {
            Grass, GrassShort, Daffodils, DaffodilsFew, Crocus, CrocusGold,
            Reeds, Snowdrops, Leaves, LeavesFew, Pads, Ivy, Spray,
            SpiderPlant, Geranium, Fern, BigLeaf, Tulips, Primula, Basket, Herb,
            AdSea, AdDrink, AdBook, AdPlay, LineMap, AdSchool, AdTea,
            WorldMap, Periodic, Volcano, Heart, Shapes, Reading,
            KidHouse, KidFamily, KidHands, KidCat, PhotoPair, PhotoSea, Calendar, Notice,
            Laundry, Bunting, Paper, Litter, Bag, Towel,
        }

        /// <summary>升の (x, y, 横の升の数)。128 画素の升を 8×8。y は絵の上から数える</summary>
        static readonly int[,] BitCells =
        {
            { 0, 0, 2 }, { 2, 0, 2 }, { 4, 0, 1 }, { 5, 0, 1 }, { 6, 0, 1 }, { 7, 0, 1 },
            { 0, 1, 1 }, { 1, 1, 1 }, { 2, 1, 1 }, { 3, 1, 1 }, { 4, 1, 1 }, { 5, 1, 1 }, { 6, 1, 2 },
            { 0, 2, 1 }, { 1, 2, 1 }, { 2, 2, 1 }, { 3, 2, 1 }, { 4, 2, 1 }, { 5, 2, 1 }, { 6, 2, 1 }, { 7, 2, 1 },
            { 0, 3, 2 }, { 2, 3, 2 }, { 4, 3, 2 }, { 6, 3, 2 }, { 0, 4, 4 }, { 4, 4, 2 }, { 6, 4, 2 },
            { 0, 5, 2 }, { 2, 5, 2 }, { 4, 5, 1 }, { 5, 5, 1 }, { 6, 5, 1 }, { 7, 5, 1 },
            { 0, 6, 1 }, { 1, 6, 1 }, { 2, 6, 1 }, { 3, 6, 1 }, { 4, 6, 1 }, { 5, 6, 1 }, { 6, 6, 1 }, { 7, 6, 1 },
            { 0, 7, 2 }, { 2, 7, 2 }, { 4, 7, 1 }, { 5, 7, 1 }, { 6, 7, 1 }, { 7, 7, 1 },
        };

        static Rect BitUv(Bit k)
        {
            var i = (int)k;
            return BuildAlley.Px(BitCells[i, 0] * 128, BitCells[i, 1] * 128, BitCells[i, 2] * 128, 128);
        }

        /// <summary>場所一つぶんの入れ物。Print は貼り物と室内の鉢、Flora は外の草花</summary>
        sealed class Clutter
        {
            public readonly Bank Print = new Bank { Texel = 1f };
            public readonly Bank Flora = new Bank { Texel = 1f, Rooted = true, CardLift = 1.4f };

            public void Emit(Transform place, string prefix)
            {
                NoShadow(EstateEmit(place, prefix + "Print", Print, PrintMat(), false));
                NoShadow(EstateEmit(place, prefix + "Flora", Flora, FloraMat(), false));
            }
        }

        const string ClutterSheet = DiveTextures + "DiveClutter.png";

        static Texture2D ClutterPicture()
        {
            var importer = AssetImporter.GetAtPath(ClutterSheet) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("絵が無い。python tools/make-dive-clutter.py を走らせる: " + ClutterSheet);
                return null;
            }
            const string sign = "clutter1";
            if (importer.userData != sign)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = 0.5f;
                importer.maxTextureSize = 1024;
                importer.userData = sign;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ClutterSheet);
        }

        static Material ClutterMaterial(string name, string shaderName)
        {
            var path = Materials + name + ".mat";
            var shader = Shader.Find(shaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.shader != shader) m.shader = shader;
            m.SetTexture("_BaseMap", ClutterPicture());
            m.SetFloat("_Cutoff", 0.5f);
            return m;
        }

        /// <summary>貼り物と室内の鉢。裏表を描き、α で抜く</summary>
        static Material PrintMat()
        {
            var m = ClutterMaterial("DivePrint", "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", new Color(0.90f, 0.90f, 0.90f));
            m.SetFloat("_Smoothness", 0.05f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>外の草花。村の野の草（VillageMeadow）と同じシェーダーで、木漏れ日の抜けは使わない</summary>
        static Material FloraMat()
        {
            var m = ClutterMaterial("DiveFlora", "HalfAware/Foliage");
            m.SetColor("_BaseColor", new Color(0.88f, 0.88f, 0.84f));
            m.SetFloat("_Wrap", 0.45f);
            m.SetFloat("_Glow", 0.26f);
            m.SetFloat("_Shade", 0.45f);
            m.SetFloat("_SkyLift", 0.6f);
            m.SetFloat("_Sway", 0.06f);
            m.SetFloat("_SwayRate", 1.4f);
            m.SetFloat("_Dapple", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- 形 --------------------------------------------------------------------------

        static float Roll(System.Random rnd, float a, float b) { return a + (b - a) * (float)rnd.NextDouble(); }

        /// <summary>壁に貼る面。n は表の向き、roll は傾き（度）</summary>
        static void Pin(Clutter c, Bit k, Vector3 at, Vector3 n, float wide, float high, float roll = 0f)
        {
            BuildAlley.Stuck(c.Print, at, n, Vector3.up, wide, high, BitUv(k), roll);
        }

        /// <summary>床や卓に伏せて置く面</summary>
        static void Lay(Clutter c, Bit k, Vector3 at, float wide, float yaw)
        {
            BuildAlley.Stuck(c.Print, at, Vector3.up, Vector3.forward, wide * BitCells[(int)k, 2], wide, BitUv(k), yaw);
        }

        /// <summary>根から立てる札を交差させた株。green が偽なら室内の鉢として揺れない側へ溜める</summary>
        static void Sprig(Clutter c, Bit k, Vector3 foot, float high, float yaw, bool green = true, int cards = 2)
        {
            var b = green ? c.Flora : c.Print;
            b.RootY = foot.y;
            b.RootHigh = high;
            b.CardLift = green ? 1.4f : 0.6f;
            var uv = BitUv(k);
            var half = high * BitCells[(int)k, 2] * 0.5f;
            for (var i = 0; i < cards; i++)
            {
                var a = (yaw + 180f * i / cards) * Mathf.Deg2Rad;
                b.AtlasCard(foot + Vector3.down * 0.01f, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * half, Vector3.up * high, uv.min, uv.max);
            }
        }

        /// <summary>つたの札を一枚。top は垂れ始める所の真ん中、n は壁から外への向き</summary>
        static void Trail(Clutter c, Vector3 top, Vector3 n, float wide, float drop)
        {
            var b = c.Flora;
            var uv = BitUv(Bit.Ivy);
            b.Hanging = true;
            b.RootY = top.y;
            b.RootHigh = drop;
            b.CardLift = 0.5f;
            b.AtlasCard(top + Vector3.down * drop + n * 0.05f, Vector3.Cross(Vector3.up, n).normalized * (wide * 0.5f),
                Vector3.up * drop - n * 0.03f, uv.min, uv.max);
            b.Hanging = false;
        }

        /// <summary>植え込みの箱の面を葉の札で覆い、角の線を崩す。centre は箱の底の真ん中</summary>
        static void Leafed(Clutter c, Vector3 centre, Vector3 size, float yaw, System.Random rnd)
        {
            var b = c.Flora;
            var uv = BitUv(Bit.Spray);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            b.RootY = centre.y;
            b.RootHigh = size.y * 1.6f;
            b.CardLift = 0.7f;
            for (var s = 0; s < 4; s++)
            {
                var turn = rot * Quaternion.Euler(0f, s * 90f, 0f);
                var deep = (s % 2 == 0 ? size.z : size.x) * 0.5f;
                var wide = s % 2 == 0 ? size.x : size.z;
                var n = turn * Vector3.forward;
                var side = turn * Vector3.right;
                var count = Mathf.Max(1, Mathf.RoundToInt(wide / 0.9f));
                for (var i = 0; i < count; i++)
                    b.AtlasCard(centre + side * (((i + 0.5f) / count - 0.5f) * wide) + n * (deep + 0.02f),
                        side * (wide / count * 0.62f), Vector3.up * (size.y * Roll(rnd, 1.10f, 1.26f)) + n * 0.05f, uv.min, uv.max);
            }
            // 頭の刈り残し。二枚を交差させる
            for (var i = 0; i < 2; i++)
            {
                var across = rot * (i == 0 ? Vector3.right * size.x : Vector3.forward * size.z) * 0.52f;
                b.AtlasCard(centre + Vector3.up * (size.y * 0.72f), across, Vector3.up * (size.y * 0.28f + 0.20f), uv.min, uv.max);
            }
            // 頭の面。上から見下ろした時に箱の面が出ないよう、向きを変えて二枚伏せる
            for (var i = 0; i < 2; i++)
            {
                var turn = rot * Quaternion.Euler(0f, i * 180f, 0f);
                b.AtlasCard(centre + turn * new Vector3(0f, size.y + 0.075f + i * 0.02f, -size.z * 0.58f),
                    turn * Vector3.right * (size.x * 0.58f), turn * new Vector3(0f, 0.03f, size.z * 1.16f), uv.min, uv.max);
            }
        }

        /// <summary>鉢。胴と、少し張り出した口。返すのは土の面の真ん中</summary>
        static Vector3 Pot(Bank clay, Vector3 at, float wide, float high)
        {
            clay.Box(at + new Vector3(0f, high * 0.42f, 0f), new Vector3(wide * 0.82f, high * 0.84f, wide * 0.82f));
            clay.Box(at + new Vector3(0f, high * 0.88f, 0f), new Vector3(wide, high * 0.24f, wide));
            return at + Vector3.up * (high * 0.98f);
        }

        static void Potted(Clutter c, Bank clay, Vector3 at, float wide, float high, Bit k, float tall, float yaw, bool green = false)
        {
            Sprig(c, k, Pot(clay, at, wide, high), tall, yaw, green);
        }

        /// <summary>
        /// 花の群れ。真ん中ほど込み、縁で散る。free が偽の所には置かない
        /// </summary>
        static void Drift(Clutter c, Bit k, Vector3 at, float radius, int count, float high, System.Random rnd, System.Func<Vector2, bool> free)
        {
            for (var i = 0; i < count; i++)
            {
                var a = Roll(rnd, 0f, Mathf.PI * 2f);
                var d = radius * Mathf.Sqrt((float)rnd.NextDouble());
                var p = new Vector2(at.x + Mathf.Cos(a) * d, at.z + Mathf.Sin(a) * d);
                if (!free(p)) continue;
                Sprig(c, k, new Vector3(p.x, at.y, p.y), high * Roll(rnd, 0.8f, 1.15f), Roll(rnd, 0f, 180f));
            }
        }

        // ---- 公園 ------------------------------------------------------------------------

        /// <summary>柵の内側の芝の上か。小径・池・木の根元・ベンチと水飲み場の台を除く</summary>
        static bool ParkLawn(Vector2 p)
        {
            if (p.x < ParkWest + 0.3f || p.x > ParkEast - 0.3f || p.y < ParkSouth + 0.3f || p.y > GateZ - 0.3f) return false;
            if (ParkPathGap(p) < 0.16f) return false;
            if (ParkWaterGap(p) < 0.50f) return false;
            if ((p - new Vector2(2.15f, 2.6f)).magnitude < 0.55f) return false;
            foreach (var t in ParkTreeFeet)
                if ((p - t).magnitude < 0.42f) return false;
            return true;
        }

        /// <summary>池の縁の線から外への隔たり。水の上なら負</summary>
        static float ParkWaterGap(Vector2 p)
        {
            var d = p - new Vector2(Pond.x, Pond.z);
            if (d.magnitude < 0.01f) return -1f;
            var rim = ParkRimAt(Mathf.Atan2(d.y / ParkPondSide, d.x / (d.x >= 0f ? ParkPondNear : PondR)), 0f);
            return d.magnitude - (rim - new Vector2(Pond.x, Pond.z)).magnitude;
        }

        static void ParkClutter(Transform place, YardBanks y)
        {
            var c = new Clutter();
            var rnd = new System.Random(303);
            System.Func<Vector2, bool> free = ParkLawn;

            // 草の株。芝の真ん中はまばらに、小径の縁・柵の足元・木の根元・池の縁では込ませて背も上げる
            for (var i = 0; i < 2600; i++)
            {
                var p = new Vector2(Roll(rnd, ParkWest, ParkEast), Roll(rnd, ParkSouth, GateZ));
                if (!free(p)) continue;
                var edge = Mathf.Min(ParkPathGap(p), ParkWaterGap(p) - 0.45f);
                edge = Mathf.Min(edge, Mathf.Min(p.x - ParkWest, ParkEast - p.x));
                edge = Mathf.Min(edge, Mathf.Min(p.y - ParkSouth, GateZ - p.y));
                foreach (var t in ParkTreeFeet) edge = Mathf.Min(edge, (p - t).magnitude - 0.35f);
                var near = Mathf.Clamp01(1f - edge / 0.7f);
                if (rnd.NextDouble() > 0.30 + 0.70 * near) continue;
                var tall = rnd.NextDouble() < near * 0.55;
                Sprig(c, tall ? Bit.Grass : Bit.GrassShort, new Vector3(p.x, 0f, p.y), Roll(rnd, 0.13f, 0.20f) + near * Roll(rnd, 0f, 0.12f), Roll(rnd, 0f, 180f));
            }

            // スイセン。木の根元と、門からの小径の両脇、柵沿い
            foreach (var t in ParkTreeFeet)
                Drift(c, rnd.NextDouble() < 0.5 ? Bit.Daffodils : Bit.DaffodilsFew, new Vector3(t.x, 0f, t.y), 1.7f, 22, 0.36f, rnd, free);
            for (var i = 0; i < 7; i++)
            {
                Drift(c, Bit.Daffodils, new Vector3(-1.65f, 0f, 7.6f + i * 0.2f), 0.5f, 4, 0.36f, rnd, free);
                Drift(c, i % 2 == 0 ? Bit.Daffodils : Bit.DaffodilsFew, new Vector3(2.75f + i * 1.45f, 0f, GateZ - 0.75f), 0.7f, 8, 0.36f, rnd, free);
                Drift(c, i % 2 == 0 ? Bit.DaffodilsFew : Bit.Daffodils, new Vector3(-3.0f - i * 1.4f, 0f, GateZ - 0.65f), 0.6f, 7, 0.36f, rnd, free);
            }
            // クロッカス。芝の広い所に色ごとの群れ
            Drift(c, Bit.Crocus, new Vector3(4.4f, 0f, 3.4f), 1.36f, 82, 0.17f, rnd, free);
            Drift(c, Bit.CrocusGold, new Vector3(6.6f, 0f, 5.6f), 1.20f, 61, 0.17f, rnd, free);
            Drift(c, Bit.Crocus, new Vector3(8.8f, 0f, 2.6f), 1.28f, 64, 0.17f, rnd, free);
            Drift(c, Bit.CrocusGold, new Vector3(-1.9f, 0f, 1.5f), 0.64f, 32, 0.17f, rnd, free);
            Drift(c, Bit.Crocus, new Vector3(-6.4f, 0f, 1.5f), 1.12f, 57, 0.17f, rnd, free);
            Drift(c, Bit.CrocusGold, new Vector3(-8.4f, 0f, 4.6f), 0.96f, 46, 0.17f, rnd, free);
            Drift(c, Bit.Crocus, new Vector3(2.6f, 0f, -4.0f), 1.60f, 75, 0.17f, rnd, free);
            Drift(c, Bit.CrocusGold, new Vector3(-6.0f, 0f, -3.4f), 1.28f, 54, 0.17f, rnd, free);

            // 植え込みの葉の外皮と、足元のスノードロップ
            ParkHedgeLeaves(c, new Vector3(-0.6f, 0f, -1.5f), new Vector3(6.7f, 0f, -1.5f), rnd);
            ParkHedgeLeaves(c, new Vector3(1.95f, 0f, 3.7f), new Vector3(1.95f, 0f, 8.2f), rnd);
            var shrubs = new[] { new Vector4(-11.8f, -10.9f, 1.6f, 1f), new Vector4(11.8f, -10.9f, 1.5f, 2f), new Vector4(-12.0f, 7.9f, 1.4f, 3f), new Vector4(-12.1f, -4.0f, 1.2f, 4f) };
            foreach (var s in shrubs)
            {
                Leafed(c, new Vector3(s.x, 0f, s.y), new Vector3(s.z, s.z * 0.74f, s.z * 0.95f), s.w * 23f + 31f, rnd);
                Drift(c, Bit.Snowdrops, new Vector3(s.x, 0f, s.y), s.z * 1.15f, 22, 0.17f, rnd, free);
            }

            // 落ち葉。木の下と生け垣の際。小径の上は小径の面（2 cm）より上へ
            foreach (var t in ParkTreeFeet)
                for (var i = 0; i < 15; i++)
                {
                    var a = Roll(rnd, 0f, Mathf.PI * 2f);
                    var d = Roll(rnd, 0.4f, 3.6f);
                    ParkLeaf(c, new Vector2(t.x + Mathf.Cos(a) * d, t.y + Mathf.Sin(a) * d), rnd, i);
                }
            for (var i = 0; i < 16; i++) ParkLeaf(c, new Vector2(Roll(rnd, -0.6f, 6.7f), Roll(rnd, -1.1f, -0.7f)), rnd, i);
            for (var i = 0; i < 12; i++) ParkLeaf(c, new Vector2(Roll(rnd, 0.9f, 1.5f), Roll(rnd, 1.2f, 8.6f)), rnd, i);

            // 池。スイレンの葉と、奥の縁の内側のガマ、水鳥を三羽
            foreach (var p in new[] { new Vector4(-5.5f, 5.7f, 0.9f, 20f), new Vector4(-5.9f, 4.5f, 0.75f, 140f), new Vector4(-4.6f, 6.1f, 0.7f, 250f), new Vector4(-3.6f, 3.2f, 0.65f, 80f) })
                Lay(c, Bit.Pads, new Vector3(p.x, 0.085f, p.y), p.z, p.w);
            for (var i = 0; i < 15; i++)
            {
                var a = Mathf.Lerp(105f, 232f, i / 14f) * Mathf.Deg2Rad;
                if (i % 5 == 3) continue;
                var p = ParkRimAt(a, -0.18f - 0.16f * (i % 3));
                Sprig(c, Bit.Reeds, new Vector3(p.x, 0.05f, p.y), Roll(rnd, 0.7f, 1.05f), Roll(rnd, 0f, 180f));
            }
            Duck(y, new Vector3(-4.1f, 0.06f, 4.4f), 40f, true);
            Duck(y, new Vector3(-4.6f, 0.06f, 3.8f), 62f, false);
            Duck(y, new Vector3(-5.0f, 0.06f, 5.0f), 200f, true);

            // 掲示板の貼り紙と、ごみ箱の脇の紙くず
            Pin(c, Bit.Notice, new Vector3(3.3f - 0.28f, 1.30f, 8.75f - 0.054f), Vector3.back, 0.55f, 0.63f);
            Pin(c, Bit.WorldMap, new Vector3(3.3f + 0.28f, 1.44f, 8.75f - 0.054f), Vector3.back, 0.54f, 0.34f);
            Pin(c, Bit.Notice, new Vector3(3.3f + 0.28f, 1.12f, 8.75f - 0.054f), Vector3.back, 0.54f, 0.26f);
            Lay(c, Bit.Litter, new Vector3(6.55f, 0.034f, 0.05f), 0.55f, 30f);
            c.Emit(place, "Park");
        }

        static void ParkLeaf(Clutter c, Vector2 p, System.Random rnd, int i)
        {
            if (ParkWaterGap(p) < 0.40f) return;
            if (p.x < ParkWest || p.x > ParkEast || p.y < ParkSouth || p.y > GateZ) return;
            Lay(c, i % 3 == 0 ? Bit.Leaves : Bit.LeavesFew, new Vector3(p.x, 0.030f + (i % 4) * 0.002f, p.y), Roll(rnd, 0.55f, 0.95f), Roll(rnd, 0f, 360f));
        }

        /// <summary>低い生け垣（<see cref="ParkHedge"/>）の葉の外皮。同じ二点を渡す</summary>
        static void ParkHedgeLeaves(Clutter c, Vector3 from, Vector3 to, System.Random rnd)
        {
            var span = (to - from).magnitude;
            var yaw = Quaternion.LookRotation(to - from, Vector3.up).eulerAngles.y;
            var n = Mathf.Max(1, Mathf.RoundToInt(span / 0.8f));
            for (var i = 0; i <= n; i++)
            {
                var tall = 0.44f + Mathf.Repeat(i * 0.618f, 1f) * 0.16f;
                Leafed(c, Vector3.Lerp(from, to, i / (float)n), new Vector3(0.64f, tall + 0.12f, 0.80f), yaw, rnd);
            }
        }

        /// <summary>水に浮かぶマガモ。drake は緑の頭の雄</summary>
        static void Duck(YardBanks y, Vector3 at, float yaw, bool drake)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            System.Func<float, float, float, Vector3> p = (a, b, d) => at + rot * new Vector3(a, b, d);
            var body = drake ? y.Pole : y.Timber;
            body.Box(p(0f, 0.05f, 0f), new Vector3(0.17f, 0.11f, 0.32f), rot);
            body.Box(p(0f, 0.09f, -0.02f), new Vector3(0.12f, 0.08f, 0.24f), rot);
            (drake ? y.Iron : y.Timber).Box(p(0f, 0.09f, -0.18f), new Vector3(0.09f, 0.05f, 0.10f), rot * Quaternion.Euler(25f, 0f, 0f));
            (drake ? y.Rubber : y.Timber).Box(p(0f, 0.09f, 0.13f), new Vector3(0.13f, 0.10f, 0.09f), rot);
            if (drake) y.Line.Box(p(0f, 0.145f, 0.16f), new Vector3(0.076f, 0.02f, 0.076f), rot);
            (drake ? y.Leaf : y.Timber).Box(p(0f, 0.20f, 0.17f), new Vector3(0.085f, 0.11f, 0.10f), rot);
            y.Yellow.Box(p(0f, 0.19f, 0.25f), new Vector3(0.05f, 0.025f, 0.08f), rot);
        }

        // ---- 団地 ------------------------------------------------------------------------

        /// <summary>敷地の芝の上か。遊び場の舗装とベンチの足元を除く</summary>
        static bool YardLawn(Vector2 p)
        {
            if (p.x < YardWalkEast + 0.62f || p.x > YardEast - 0.4f || p.y < YardPath + 0.62f || p.y > YardEdge - 0.72f) return false;
            return p.x < 12.8f - 0.10f || p.x > 22.8f + 0.10f || p.y < YardPath + 1.2f - 0.10f || p.y > YardEdge - 2.3f + 0.10f;
        }

        static void EstateClutter(Transform place, EstateBanks b)
        {
            var c = new Clutter();
            var rnd = new System.Random(517);
            System.Func<Vector2, bool> free = YardLawn;

            // 芝の草。小道の縁・塀の足元・遊び場の柵の外で込ませる
            for (var i = 0; i < 2000; i++)
            {
                var p = new Vector2(Roll(rnd, YardWalkEast, YardEast), Roll(rnd, YardPath, YardEdge));
                if (!free(p)) continue;
                var edge = Mathf.Min(p.x - YardWalkEast - 0.6f, YardEast - 0.4f - p.x);
                edge = Mathf.Min(edge, Mathf.Min(p.y - YardPath - 0.6f, YardEdge - 0.7f - p.y));
                var play = Mathf.Max(Mathf.Max(12.8f - p.x, p.x - 22.8f), Mathf.Max(YardPath + 1.2f - p.y, p.y - YardEdge + 2.3f));
                var near = Mathf.Clamp01(1f - Mathf.Min(edge, play - 0.1f) / 0.6f);
                if (rnd.NextDouble() > 0.14 + 0.86 * near) continue;
                Sprig(c, rnd.NextDouble() < near * 0.5 ? Bit.Grass : Bit.GrassShort, new Vector3(p.x, 0.01f, p.y),
                    Roll(rnd, 0.11f, 0.18f) + near * Roll(rnd, 0f, 0.12f), Roll(rnd, 0f, 180f));
            }
            // スイセンとクロッカス。塀の内の植え込みの前、ベンチの脇、歩道の木の植え桝
            for (var i = 0; i < 9; i++)
                Drift(c, i % 2 == 0 ? Bit.Daffodils : Bit.DaffodilsFew, new Vector3(4.0f + i * 1.05f, 0.01f, YardEdge - 1.75f), 0.6f, 6, 0.36f, rnd, free);
            Drift(c, Bit.Daffodils, new Vector3(11.2f, 0.01f, -6.3f), 0.8f, 14, 0.36f, rnd, free);
            Drift(c, Bit.Crocus, new Vector3(5.4f, 0.01f, -5.2f), 0.96f, 54, 0.17f, rnd, free);
            Drift(c, Bit.CrocusGold, new Vector3(8.2f, 0.01f, -7.8f), 1.04f, 54, 0.17f, rnd, free);
            foreach (var x in new[] { -6.0f, 8.6f, 23.0f })
                for (var i = 0; i < 10; i++)
                {
                    var a = i * 36f * Mathf.Deg2Rad;
                    Sprig(c, i % 3 == 0 ? Bit.Crocus : Bit.DaffodilsFew, new Vector3(x + Mathf.Cos(a) * 0.46f, 0.01f, 1.25f + Mathf.Sin(a) * 0.42f),
                        i % 3 == 0 ? 0.15f : Roll(rnd, 0.28f, 0.36f), Roll(rnd, 0f, 180f));
                }

            // 植え込みの葉の外皮
            for (var i = 0; i < 4; i++) Leafed(c, new Vector3(6.0f + i * 1.9f, 0f, YardEdge - 0.75f), new Vector3(1.5f, 0.9f, 0.9f), 0f, rnd);
            Leafed(c, new Vector3(YardWest + 0.9f, 0f, YardEdge - 0.9f), new Vector3(1.1f, 1.1f, 1.1f), 0f, rnd);
            Leafed(c, new Vector3(YardEast - 0.9f, 0f, YardEdge - 0.9f), new Vector3(1.2f, 1.2f, 1.2f), 0f, rnd);

            for (var unit = 0; unit < 3; unit++)
            {
                var ox = FlatWest + FlatWide * unit;
                EstateFrontGarden(c, b, ox, unit, rnd);
                // 台所の窓の下の植木箱。地面の階とデッキの階
                SillBox(c, b, ox + 1.7f, KitchenSill, unit, rnd);
                SillBox(c, b, ox + 1.7f, EstateTop + KitchenSill, unit + 1, rnd);
                // 玄関の脇の吊り鉢
                foreach (var floor in new[] { 0f, EstateTop })
                {
                    var hook = new Vector3(ox + DoorAt + 0.86f, floor + 2.12f, EstateFace + 0.26f);
                    if (hook.x > WalkRight - 0.35f) hook.x = WalkRight - 0.35f;
                    b.Gear.Box(hook + new Vector3(0f, 0f, -0.12f), new Vector3(0.03f, 0.03f, 0.28f));
                    Sprig(c, Bit.Basket, hook + Vector3.down * 0.56f, 0.56f, 20f + unit * 25f);
                }
            }
            // B の老夫婦の鉢植え。箱の葉の上に花を重ねる
            for (var i = 0; i < 3; i++)
                Sprig(c, i == 1 ? Bit.Tulips : Bit.Geranium, new Vector3(DoorB - 0.55f + i * 0.40f, EstateTop + 0.29f, WalkFront - 0.36f), i == 1 ? 0.52f : 0.44f, 12f + i * 40f);

            // デッキの手すりの外。花の箱と、掛けて乾かす洗濯物。人が手すりに寄る所（x=2.5 の前後）は空ける
            foreach (var x in new[] { 5.0f, 11.2f, 13.0f })
            {
                b.Set.Box(new Vector3(x, EstateTop + 0.72f, WalkFront + 0.10f), new Vector3(1.0f, 0.18f, 0.20f));
                for (var i = 0; i < 4; i++)
                    Sprig(c, i % 2 == 0 ? Bit.Primula : Bit.Geranium, new Vector3(x - 0.36f + i * 0.24f, EstateTop + 0.80f, WalkFront + 0.10f), Roll(rnd, 0.26f, 0.34f), Roll(rnd, 0f, 180f));
                Trail(c, new Vector3(x, EstateTop + 0.80f, WalkFront + 0.20f), Vector3.forward, 0.95f, 0.5f);
            }
            Pin(c, Bit.Laundry, new Vector3(8.5f, EstateTop + 0.62f, WalkFront + 0.055f), Vector3.forward, 2.0f, 0.98f);
            Pin(c, Bit.Laundry, new Vector3(15.5f, EstateTop + 0.62f, WalkFront + 0.055f), Vector3.forward, 1.8f, 0.94f);

            // 二つ目の子どもの自転車。B の下の住戸の前庭に
            EstateKidBike(b, FlatWest + FlatWide + 2.95f, 0.02f, EstateFace + 0.80f);
            c.Emit(place, "Estate");
        }

        /// <summary>地面の階の前庭ひとつ。塀の内と小道の脇の花、植え込みの葉、塀の外へ垂れるつた、戸口の鉢</summary>
        static void EstateFrontGarden(Clutter c, EstateBanks b, float ox, int unit, System.Random rnd)
        {
            const float y = 0.02f;
            var west = unit == 0 ? PathEast + 0.35f : ox + 0.25f;
            var path = ox + DoorAt - DoorHalf;
            Leafed(c, new Vector3(ox + 1.9f, 0f, GardenEdge - 0.57f), new Vector3(1.6f, 0.70f, 0.55f), 0f, rnd);
            for (var x = west; x < path - 0.15f; x += 0.26f)
            {
                if (Mathf.Abs(x - ox - 1.9f) > 0.95f)
                    Sprig(c, rnd.NextDouble() < 0.6 ? Bit.Daffodils : Bit.Tulips, new Vector3(x, y, GardenEdge - 0.48f), Roll(rnd, 0.32f, 0.44f), Roll(rnd, 0f, 180f));
                if (x < ox + 3.2f)
                    Sprig(c, rnd.NextDouble() < 0.5 ? Bit.Primula : Bit.GrassShort, new Vector3(x, y, EstateFace + 0.22f), Roll(rnd, 0.18f, 0.28f), Roll(rnd, 0f, 180f));
            }
            for (var z = EstateFace + 0.8f; z < GardenEdge - 0.4f; z += 0.24f)
            {
                Sprig(c, rnd.NextDouble() < 0.6 ? Bit.Crocus : Bit.Primula, new Vector3(path - 0.14f, y, z), Roll(rnd, 0.13f, 0.20f), Roll(rnd, 0f, 180f));
                Sprig(c, Bit.GrassShort, new Vector3(Roll(rnd, west, path - 0.4f), y, z), Roll(rnd, 0.12f, 0.2f), Roll(rnd, 0f, 180f));
            }
            // 塀の外の面のつた。家ごとに量を変える
            var trails = unit == 0 ? 2 : unit == 1 ? 4 : 3;
            for (var i = 0; i < trails; i++)
                Trail(c, new Vector3(west + 0.5f + i * 0.78f, 0.80f, GardenEdge + 0.03f), Vector3.forward, 0.95f, Roll(rnd, 0.45f, 0.72f));
            // 戸の脇の鉢
            Potted(c, b.Red, new Vector3(ox + DoorAt + 0.72f, y, EstateFace + 0.28f), 0.30f, 0.28f, unit == 1 ? Bit.BigLeaf : Bit.Fern, 0.55f, 15f + unit * 30f, true);
            Potted(c, b.Red, new Vector3(ox + DoorAt - 0.72f, y, EstateFace + 1.05f), 0.24f, 0.22f, Bit.Tulips, 0.40f, 60f, true);
        }

        /// <summary>窓の下の植木箱と花</summary>
        static void SillBox(Clutter c, EstateBanks b, float x, float sill, int kind, System.Random rnd)
        {
            var z = EstateFace + 0.13f;
            b.Set.Box(new Vector3(x, sill - 0.14f, z), new Vector3(1.5f, 0.18f, 0.20f));
            for (var i = 0; i < 6; i++)
            {
                var k = (i + kind) % 3 == 0 ? Bit.Geranium : (i + kind) % 3 == 1 ? Bit.Primula : Bit.DaffodilsFew;
                Sprig(c, k, new Vector3(x - 0.60f + i * 0.24f, sill - 0.06f, z), Roll(rnd, 0.24f, 0.32f), Roll(rnd, 0f, 180f));
            }
        }

        // ---- 教室 ------------------------------------------------------------------------

        static void ClassClutter(Transform place, ClassBanks b)
        {
            var c = new Clutter();
            var rnd = new System.Random(1204);
            const float east = ClassEast - 0.012f;
            const float back = ClassBack + 0.012f;
            const float fore = ClassFore - 0.012f;

            // 廊下側の壁。掲示板の両脇に地図とポスター
            Pin(c, Bit.WorldMap, new Vector3(east, 1.70f, -3.20f), Vector3.left, 1.36f, 0.86f);
            Pin(c, Bit.Volcano, new Vector3(east, 1.66f, 0.98f), Vector3.left, 0.52f, 0.74f, 1f);
            Pin(c, Bit.Heart, new Vector3(east, 1.64f, 1.56f), Vector3.left, 0.52f, 0.74f, -1f);
            Pin(c, Bit.Reading, new Vector3(east, 1.68f, 2.12f), Vector3.left, 0.48f, 0.68f);
            Pin(c, Bit.Notice, new Vector3(east, 1.50f, 4.20f), Vector3.left, 0.62f, 0.62f);
            // 前の壁。白板の窓側に周期表、廊下側にポスター
            Pin(c, Bit.Periodic, new Vector3(-2.88f, 1.66f, fore), Vector3.back, 1.70f, 0.98f);
            Pin(c, Bit.Shapes, new Vector3(2.24f, 1.60f, fore), Vector3.back, 0.52f, 0.74f);
            Pin(c, Bit.Volcano, new Vector3(2.86f, 1.50f, fore), Vector3.back, 0.50f, 0.70f, 1.5f);
            Pin(c, Bit.Reading, new Vector3(3.50f, 1.62f, fore), Vector3.back, 0.50f, 0.72f, -1f);
            // 後ろの壁。本棚の上と、掲示板の見出しの上の旗
            Pin(c, Bit.Heart, new Vector3(2.92f, 1.72f, back), Vector3.forward, 0.52f, 0.74f);
            Pin(c, Bit.Shapes, new Vector3(3.56f, 1.76f, back), Vector3.forward, 0.52f, 0.74f, 1f);
            Pin(c, Bit.KidHands, new Vector3(4.18f, 1.70f, back), Vector3.forward, 0.50f, 0.60f, -2f);
            for (var i = 0; i < 4; i++)
                Pin(c, Bit.Bunting, new Vector3(-3.02f + i * 1.95f, 2.18f, back + 0.02f), Vector3.forward, 1.95f, 1.0f);
            // 掲示板の絵。無地の札の上に子どもの絵を重ねる
            var arts = new[] { Bit.KidHouse, Bit.KidFamily, Bit.KidHands, Bit.KidCat };
            for (var r = 0; r < 3; r++)
                for (var k = 0; k < 6; k++)
                    if (-3.22f + k * 0.40f < -1.05f)
                        Pin(c, arts[(k + r * 3) % 4], new Vector3(-3.20f + k * 0.40f, 1.95f - r * 0.36f, ClassBack + 0.036f), Vector3.forward, 0.30f, 0.32f, Roll(rnd, -4f, 4f));

            // 綱に吊った絵。人の頭より上（下の縁で 2.14 m）
            foreach (var z in new[] { -2.05f, 1.35f })
            {
                b.White.Box(new Vector3((ClassWest + ClassEast) * 0.5f, 2.50f, z), new Vector3(ClassEast - ClassWest, 0.008f, 0.008f));
                // 同じ絵が隣に並ばないよう順に掛ける
                var turn = z < 0f ? 0 : 2;
                for (var x = ClassWest + 0.6f; x < ClassEast - 0.4f; x += 0.62f)
                    Pin(c, arts[turn++ % 4], new Vector3(x + Roll(rnd, -0.06f, 0.06f), 2.325f, z), z < 0f ? Vector3.back : Vector3.forward, 0.36f, 0.35f, Roll(rnd, -3f, 3f));
            }

            // 窓台の鉢
            var pots = new[] { Bit.SpiderPlant, Bit.Geranium, Bit.Fern, Bit.Herb, Bit.BigLeaf, Bit.Geranium };
            var clay = new[] { b.Red, b.White, b.Red, b.Yellow, b.White, b.Red };
            for (var i = 0; i < pots.Length; i++)
                Potted(c, clay[i], new Vector3(ClassWest + 0.02f, ClassPaneLow + 0.02f, ClassPaneAt(i * 4 / pots.Length) + (i % 3 == 0 ? -0.36f : i % 3 == 1 ? 0.30f : 0.02f)),
                    0.17f, 0.15f, pots[i], 0.36f, 35f + i * 40f);
            // 本棚と先生の机の上の鉢
            Potted(c, b.White, new Vector3(4.25f, 1.20f, ClassBack + 0.17f), 0.20f, 0.17f, Bit.SpiderPlant, 0.40f, 10f);

            // 椅子の背に掛けた鞄。二人の席（二列目の真ん中）は除く
            var bag = BitUv(Bit.Bag);
            for (var r = 0; r < DeskZ.Length; r++)
                for (var s = 0; s < 4; s++)
                {
                    if (r == 1 && s >= 2) continue;
                    if (rnd.NextDouble() < 0.35) continue;
                    BuildAlley.Case(c.Print, new Vector3(DeskX[s] + Roll(rnd, -0.03f, 0.03f), 0.60f, DeskZ[r] - 0.56f - 0.29f),
                        new Vector3(0.30f, 0.38f, 0.13f), Quaternion.Euler(-6f, Roll(rnd, -6f, 6f), Roll(rnd, -4f, 4f)), bag, bag, bag, 0.94f);
                }
            c.Emit(place, "Class");
        }

        // ---- 台所・廊下・居間 ----------------------------------------------------------------

        /// <summary>額の中の写真。<see cref="KitchenFrameZ"/>・<see cref="KitchenFrameX"/> の額の上に重ねる</summary>
        static void Framed(Clutter c, Bit k, Vector3 wall, Vector3 n, float wide, float high)
        {
            Pin(c, k, wall + n * 0.029f, n, wide, high);
        }

        static void KitchenClutter(Transform place, KitchenBanks b)
        {
            var c = new Clutter();
            const float west = KitchenWest + 0.012f;
            const float east = KitchenEast - 0.012f;

            // 西の壁。暦の絵と、子どもの絵、写真
            var t = KitchenTablePos;
            Pin(c, Bit.Calendar, new Vector3(KitchenWest + 0.021f, 1.45f, t.z + 0.62f), Vector3.right, 0.31f, 0.43f);
            Pin(c, Bit.KidFamily, new Vector3(west, 1.62f, 0.28f), Vector3.right, 0.30f, 0.32f, 3f);
            Pin(c, Bit.KidHouse, new Vector3(west, 1.56f, 0.66f), Vector3.right, 0.30f, 0.32f, -4f);
            Pin(c, Bit.KidCat, new Vector3(west, 1.96f, 0.48f), Vector3.right, 0.28f, 0.30f, 2f);
            Pin(c, Bit.PhotoSea, new Vector3(west, 1.78f, 2.42f), Vector3.right, 0.34f, 0.40f);

            // 冷蔵庫の扉
            const float door = KitchenFridgeFace - 0.0075f;
            const float mid = (KitchenFridge0 + KitchenFridge1) * 0.5f;
            Pin(c, Bit.KidHouse, new Vector3(mid - 0.14f, 1.51f, door), Vector3.back, 0.22f, 0.25f, 4f);
            Pin(c, Bit.Notice, new Vector3(mid + 0.16f, 1.45f, door), Vector3.back, 0.22f, 0.30f, -3f);
            Pin(c, Bit.KidCat, new Vector3(mid + 0.14f, 0.82f, door), Vector3.back, 0.24f, 0.26f, -5f);
            Pin(c, Bit.KidHands, new Vector3(mid - 0.12f, 0.70f, door), Vector3.back, 0.24f, 0.27f, 3f);

            // 東の窓。格子柄の短い幕と両脇の布、窓台の香草。東の壁の残りに写真
            var gingham = BitUv(Bit.Towel);
            var strip = new Rect(gingham.x, gingham.y, gingham.width, gingham.height * 0.55f);
            for (var i = 0; i < 3; i++)
                BuildAlley.Stuck(c.Print, new Vector3(KitchenEast - 0.055f, 2.10f, 0.83f + i * 0.47f), Vector3.left, Vector3.up, 0.47f, 0.25f, strip);
            foreach (var z in new[] { 0.62f, 1.98f })
                for (var i = 0; i < 3; i++)
                    BuildAlley.Stuck(c.Print, new Vector3(KitchenEast - 0.045f, 2.02f - i * 0.42f, z), Vector3.left, Vector3.up, 0.24f, 0.42f,
                        new Rect(gingham.x, gingham.y, gingham.width * 0.55f, gingham.height));
            b.Brass.Box(new Vector3(KitchenEast - 0.05f, 2.24f, 1.30f), new Vector3(0.02f, 0.02f, 1.66f));
            var herbs = new[] { Bit.Herb, Bit.Primula, Bit.Herb };
            for (var i = 0; i < 3; i++)
                Potted(c, i == 1 ? b.Blue : b.Runner, new Vector3(KitchenEast + 0.05f, SashY0 + 0.01f, 0.95f + i * 0.35f), 0.13f, 0.12f, herbs[i], 0.24f, 30f + i * 50f);
            Pin(c, Bit.PhotoPair, new Vector3(east, 1.62f, 2.30f), Vector3.left, 0.28f, 0.34f);

            // 南の壁の献立の板と額
            Pin(c, Bit.KidHands, new Vector3(1.10f, 1.59f, KitchenDoorZ + 0.0405f), Vector3.forward, 0.18f, 0.22f, -4f);
            Pin(c, Bit.Notice, new Vector3(1.36f, 1.54f, KitchenDoorZ + 0.0405f), Vector3.forward, 0.22f, 0.26f, 3f);
            Framed(c, Bit.PhotoSea, new Vector3(2.05f, 1.65f, KitchenDoorZ + 0.01f), Vector3.forward, 0.26f, 0.34f);

            // 天火の取っ手に掛けた布巾、吊り戸棚の上の垂れる鉢、卓の花
            Pin(c, Bit.Towel, new Vector3(0.24f, 0.60f, CounterFace - 0.065f), Vector3.back, 0.26f, 0.40f);
            Potted(c, b.Ceramic, new Vector3(-2.05f, 2.25f, 3.02f), 0.16f, 0.10f, Bit.SpiderPlant, 0.24f, 15f);
            Potted(c, b.Runner, new Vector3(-0.55f, 2.25f, 3.02f), 0.16f, 0.10f, Bit.Fern, 0.22f, 70f);
            Potted(c, b.Blue, t + new Vector3(0.40f, 0.76f, -0.27f), 0.09f, 0.13f, Bit.Tulips, 0.28f, 25f);

            // 廊下。居間の側の壁の暗い東半分に細い卓・鉢・電話、上に家族の写真
            const float hs = KitchenHallSouth;
            b.Oak.Box(new Vector3(0.76f, 0.80f, hs + 0.14f), new Vector3(0.88f, 0.035f, 0.26f));
            b.Oak.Box(new Vector3(0.76f, 0.74f, hs + 0.14f), new Vector3(0.80f, 0.09f, 0.22f));
            for (var i = 0; i < 4; i++)
                b.Oak.Box(new Vector3(i % 2 == 0 ? 0.37f : 1.15f, 0.36f, hs + (i < 2 ? 0.05f : 0.23f)), new Vector3(0.04f, 0.72f, 0.04f));
            b.Oak.Box(new Vector3(0.76f, 0.20f, hs + 0.14f), new Vector3(0.80f, 0.025f, 0.20f));
            KitchenShoe(b.White, new Vector3(0.52f, 0.215f, hs + 0.14f), 78f);
            KitchenShoe(b.Runner, new Vector3(0.94f, 0.215f, hs + 0.15f), 96f);
            Potted(c, b.Ceramic, new Vector3(1.06f, 0.82f, hs + 0.14f), 0.18f, 0.15f, Bit.Fern, 0.36f, 20f);
            b.Runner.Box(new Vector3(0.62f, 0.85f, hs + 0.14f), new Vector3(0.20f, 0.07f, 0.16f));
            b.Runner.Box(new Vector3(0.62f, 0.91f, hs + 0.14f), new Vector3(0.24f, 0.04f, 0.06f));
            Lay(c, Bit.Paper, new Vector3(0.84f, 0.822f, hs + 0.15f), 0.18f, 20f);
            Pin(c, Bit.PhotoPair, new Vector3(0.52f, 1.62f, hs + 0.012f), Vector3.forward, 0.32f, 0.40f);
            Pin(c, Bit.PhotoSea, new Vector3(0.90f, 1.72f, hs + 0.012f), Vector3.forward, 0.28f, 0.28f);
            Pin(c, Bit.KidFamily, new Vector3(0.90f, 1.42f, hs + 0.012f), Vector3.forward, 0.24f, 0.24f);
            Pin(c, Bit.PhotoPair, new Vector3(1.18f, 1.60f, hs + 0.012f), Vector3.forward, 0.20f, 0.26f);
            Fence(place, "KitchenHallTable", new Vector3(0.76f, 0.42f, hs + 0.14f), new Vector3(0.88f, 0.84f, 0.27f));

            // 廊下と階段の額の中身
            Framed(c, Bit.PhotoSea, new Vector3(-1.98f, 1.62f, hs + 0.01f), Vector3.forward, 0.30f, 0.38f);
            Framed(c, Bit.PhotoPair, new Vector3(-1.50f, 1.70f, hs + 0.01f), Vector3.forward, 0.24f, 0.30f);
            for (var i = 0; i < 3; i++)
            {
                var z = -1.3f - i;
                Framed(c, i == 1 ? Bit.KidFamily : i == 0 ? Bit.PhotoPair : Bit.PhotoSea, new Vector3(KitchenEast - 0.01f, KitchenPitch(z) + 1.45f, z), Vector3.left, 0.28f, 0.36f);
            }
            Framed(c, Bit.PhotoSea, new Vector3(1.55f, 1.60f, KitchenHallNorth - 0.01f), Vector3.back, 0.42f, 0.56f);
            Framed(c, Bit.PhotoPair, new Vector3(2.12f, 1.72f, KitchenHallNorth - 0.01f), Vector3.back, 0.24f, 0.30f);
            Framed(c, Bit.KidHouse, new Vector3(0.95f, 1.70f, KitchenHallNorth - 0.01f), Vector3.back, 0.32f, 0.26f);

            // 居間。東の隅の大きな鉢、本棚の上のつた、炉棚の絵、低い卓の新聞、壁の写真
            Potted(c, b.Ceramic, new Vector3(0.98f, 0f, KitchenLoungeNorth - 0.28f), 0.32f, 0.30f, Bit.BigLeaf, 0.95f, 25f);
            Pin(c, Bit.Ivy, new Vector3(0.80f, 1.62f, KitchenLoungeSouth + 0.325f), Vector3.forward, 0.52f, 0.42f);
            Potted(c, b.Ceramic, new Vector3(0.80f, 1.81f, KitchenLoungeSouth + 0.20f), 0.16f, 0.13f, Bit.Herb, 0.28f, 40f);
            Pin(c, Bit.KidHouse, new Vector3(-0.60f, 1.34f, KitchenLoungeSouth + 0.41f), Vector3.forward, 0.15f, 0.16f, 3f);
            Pin(c, Bit.PhotoPair, new Vector3(-0.02f, 1.35f, KitchenLoungeSouth + 0.41f), Vector3.forward, 0.16f, 0.19f, -2f);
            Potted(c, b.Blue, new Vector3(0.38f, 1.26f, KitchenLoungeSouth + 0.43f), 0.09f, 0.12f, Bit.Tulips, 0.28f, 10f);
            Lay(c, Bit.Paper, new Vector3(-1.12f, 0.433f, -3.82f), 0.28f, 12f);
            Pin(c, Bit.PhotoSea, new Vector3(-1.75f, 1.62f, KitchenLoungeSouth + 0.012f), Vector3.forward, 0.52f, 0.52f);
            Pin(c, Bit.PhotoPair, new Vector3(KitchenLoungeEast - 0.012f, 1.60f, -3.90f), Vector3.left, 0.38f, 0.46f);
            c.Emit(place, "Kitchen");
        }

        // ---- 電車 ------------------------------------------------------------------------

        static readonly Bit[] TrainAdBits = { Bit.AdSea, Bit.AdDrink, Bit.AdSchool, Bit.AdBook, Bit.AdPlay, Bit.AdTea };

        /// <summary>斜めの面の広告の絵。<see cref="CoveRect"/> と同じ割合の取り方。幅の狭い額は絵の右の半分だけ</summary>
        static void CovePrint(Bank bank, float side, float lift, float z0, float z1, float s0, float s1, Bit k)
        {
            var low = new Vector3(side * CarHalf, CoveWallY, 0f);
            var high = new Vector3(side * CoveRoofX, CarHigh, 0f);
            var up = (high - low).normalized;
            var n = new Vector3(-side * up.y, -Mathf.Abs(up.x), 0f).normalized;
            var p0 = Vector3.Lerp(low, high, s0) + n * lift;
            var p1 = Vector3.Lerp(low, high, s1) + n * lift;
            var mid = (p0 + p1) * 0.5f;
            mid.z = (z0 + z1) * 0.5f;
            var uv = BitUv(k);
            if (z1 - z0 < 0.6f) uv = new Rect(uv.x + uv.width * 0.5f, uv.y, uv.width * 0.5f, uv.height);
            BuildAlley.Stuck(bank, mid, n, up, z1 - z0, (p1 - p0).magnitude, uv);
        }

        static void TrainClutter(TrainBanks b)
        {
            var c = b.Loose;
            foreach (var side in new[] { -1f, 1f })
            {
                // 窓の上の帯の路線図
                Pin(c, Bit.LineMap, new Vector3(side * (CarHalf - 0.012f), 1.925f, 0f), new Vector3(-side, 0f, 0f), 0.92f, 0.16f);
                // 妻面の貼り紙。貫通路の戸の両脇
                foreach (var end in new[] { -1f, 1f })
                    Pin(c, side * end > 0f ? Bit.Notice : Bit.Reading, new Vector3(side * 0.88f, 1.55f, end * (CarLong - 0.012f)), new Vector3(0f, 0f, -end), 0.42f, 0.58f);
            }
            // 置き忘れの新聞と、床の切符。人の座る真ん中の席は空ける
            Lay(c, Bit.Paper, new Vector3(SeatX - 0.06f, SeatY + 0.056f, 3.05f), 0.36f, 24f);
            Lay(c, Bit.Paper, new Vector3(-SeatX + 0.05f, SeatY + 0.056f, -1.72f), 0.34f, -52f);
            Lay(c, Bit.Litter, new Vector3(0.62f, 0.008f, 2.35f), 0.42f, 15f);
            Lay(c, Bit.Litter, new Vector3(-0.58f, 0.008f, -2.75f), 0.38f, 130f);
        }
    }
}
