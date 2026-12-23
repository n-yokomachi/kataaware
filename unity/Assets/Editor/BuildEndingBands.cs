using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// エンディングの景色の帯の中身（<see cref="BuildEndingLand.Route"/> の各行）。区切り 20 m 一枚ぶんを組む。
    /// 右（+x）が運転席の側、左（-x）が助手席の側。起伏は環の一周で閉じる形（区切りの継ぎ目と、環の継ぎ目で段が出ない）
    /// </summary>
    public static partial class BuildEndingLand
    {
        const float VergeY = -0.015f;
        const float FloorY = -0.03f;

        // ---- 道 --------------------------------------------------------------------------

        /// <summary>村へ続く土の道（村の路面の絵）。区切りに 3 回繰り返す</summary>
        static void DirtRoad(Slice s)
        {
            const float r = 3f;
            s.road.Patch(new Vector3(-RoadHalf, 0f, TileLength), new Vector3(RoadHalf, 0f, TileLength),
                new Vector3(RoadHalf, 0f, 0f), new Vector3(-RoadHalf, 0f, 0f),
                new Vector2(0f, r), new Vector2(1f, r), new Vector2(1f, 0f), new Vector2(0f, 0f));
        }

        /// <summary>舗装の道。真ん中に擦れた白線の破線</summary>
        static void PavedRoad(Slice s, float half)
        {
            s.paint.Flat(-half, half, 0f, TileLength, 0f, Swatch.Asphalt);
            for (var z = 1f; z < TileLength; z += 5f)
                s.paint.Flat(-0.06f, 0.06f, z, z + 2.2f, 0.006f, Swatch.Line);
        }

        // ---- 帯の共通 -----------------------------------------------------------------------

        /// <summary>道の片側の、z に沿った平らな帯</summary>
        static void Strip(Slice s, int side, float near, float far, float y, Swatch col)
        {
            s.paint.Flat(Mathf.Min(side * near, side * far), Mathf.Max(side * near, side * far), 0f, TileLength, y, col);
        }

        // ---- 海辺の崖（帯 2） ---------------------------------------------------------------

        /// <summary>海の面の高さ。崖の上の道から 11 m 下</summary>
        const float SeaY = -11f;

        /// <summary>崖の縁の、道の真ん中からの隔たり（環の中の z で決まる。環の一周で閉じる）</summary>
        static float CliffEdge(Slice s, float zRing)
        {
            var w = 2f * Mathf.PI * zRing / s.Span;
            return 6.0f + 1.0f * Mathf.Sin(w * 3f + 0.7f) + 0.5f * Mathf.Sin(w * 7f + 2.1f);
        }

        /// <summary>水の面の上の、ぎざぎざの輪の泡</summary>
        static void Foam(Slice s, Vector3 centre, float inner, float outer)
        {
            const int n = 12;
            for (var i = 0; i < n; i++)
            {
                var a0 = 2f * Mathf.PI * i / n;
                var a1 = 2f * Mathf.PI * (i + 1) / n;
                var o0 = outer * s.Range(0.8f, 1.15f);
                var o1 = outer * s.Range(0.8f, 1.15f);
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                // 上を向く巻き（上から見て右回り）
                s.paint.Quad(centre + d0 * inner, centre + d1 * inner, centre + d1 * o1, centre + d0 * o0, Swatch.Foam);
            }
        }

        // ---- 起伏のある地面（帯 4） -------------------------------------------------------

        /// <summary>
        /// 丘の高さ。道の近く（near まで）は平ら、そこから high m へなだらかに上がり、環に沿って波打つ。
        /// 波の周期は環の一周を割り切る（継ぎ目で段が出ない）
        /// </summary>
        static float Hill(Slice s, float d, float zRing, float near, float high, float wide, float roll)
        {
            if (d <= near) return VergeY;
            var t = d - near;
            var rise = high * (1f - Mathf.Exp(-(t / wide) * (t / wide)));
            var w = 2f * Mathf.PI * zRing / s.Span;
            var wave = roll * Mathf.Clamp01(t / 12f) * (Mathf.Sin(w * 2f + d * 0.045f) + 0.5f * Mathf.Sin(w * 5f - d * 0.08f + 1.3f));
            return VergeY + rise + wave;
        }

        /// <summary>麦の株の背。場面 8 の麦と同じくらい</summary>
        const float WheatHigh = 0.95f;

        /// <summary>羊。胴は白い毛、face は顔と脚の色</summary>
        static void Sheep(Slice s, Vector3 foot, float yaw, Swatch face)
        {
            var r = Quaternion.Euler(0f, yaw, 0f);
            s.paint.Box(foot + new Vector3(0f, 0.62f, 0f), new Vector3(0.62f, 0.55f, 1.05f), yaw, Swatch.Wool, Swatch.Wool);
            s.paint.Box(foot + r * new Vector3(0f, 0.72f, 0.62f), new Vector3(0.26f, 0.30f, 0.34f), yaw, face, face);
            for (var i = 0; i < 4; i++)
            {
                var x = (i % 2 == 0 ? -0.2f : 0.2f);
                var z = (i < 2 ? -0.35f : 0.35f);
                s.paint.Box(foot + r * new Vector3(x, 0.18f, z), new Vector3(0.09f, 0.36f, 0.09f), yaw, face, face);
            }
        }

        // ---- 夜の湖（帯 7） ------------------------------------------------------------------

        /// <summary>湖の面の高さ</summary>
        const float LakeY = -0.6f;
        /// <summary>湖の岸（道の真ん中から）</summary>
        const float Shore = 5.2f;

        // ---- 遠景（動かない） ------------------------------------------------------------

        /// <summary>
        /// 帯ごとの遠景。環に乗せず、場面に据えたまま置く（遠い物ほど車が進んでも向きが変わらないので、動かないのが正しい）。
        /// 霞に溶ける所まで離すので、色は暗めでよい
        /// </summary>
        static void Backdrop(Scene scene, Transform parent, Stats stats)
        {
            var p = new Paint();
            var glow = new Paint();
            var trees = new Bank { Texel = 1f, Rooted = true, CardLift = 1.4f };
            var rnd = new System.Random(77 + (int)scene * 13);
            var clouds = false;
            switch (scene)
            {
                case Scene.Coast:
                {
                    // 昼前の空に千切れ雲（帯 3〜5 と揃える。2026-09-28 親）
                    clouds = true;
                    // 入り江の向こうの岬。海から立つ崖の面と、上の芝と、根元の白い波。岬のいちばん高い所に錫の鉱山の機関場
                    Ridge(p, rnd, 380f, 22f, 78f, 18f, 42f, Swatch.Rock, SeaY - 1f, false, 8f);
                    var headDeg = 30f;
                    for (var d = 30f; d <= 60f; d += 1f)
                        if (RidgeTop(d, 22f, 78f, 18f, 42f) > RidgeTop(headDeg, 22f, 78f, 18f, 42f)) headDeg = d;
                    var head = RidgeTop(headDeg, 22f, 78f, 18f, 42f);
                    // 芝は厚めに（薄いと霞に消えて、岬が灰色の板に見えた）
                    Ridge(p, rnd, 379f, 22f, 78f, 3f, 7f, Swatch.Turf, SeaY - 1f, true, 8f);
                    Surf(p, 380f, 22f, 78f);
                    EngineHouse(p, headDeg, 392f, head + 4f);
                    break;
                }
                case Scene.Moor:
                case Scene.Wheat:
                case Scene.Pasture:
                    FarmBackdrop(scene, p, trees, rnd);
                    clouds = true;
                    break;
                case Scene.Beech:
                    DuskBackdrop(p, trees, rnd);
                    break;
                case Scene.Lake:
                    LakeBackdrop(p, glow, rnd);
                    break;
            }
            stats.far = p.Count + glow.Count + trees.Count;
            var dir = BuildEnding.Generated + "Far" + scene + "_";
            var m = Materials();
            var land = p.Bake(dir + "Land.asset");
            if (land != null) Put(parent, "Land", land, m.swatch);
            var lit = glow.Bake(dir + "Glow.asset");
            if (lit != null) Put(parent, "Glow", lit, m.glow);
            var grove = trees.Emit(parent, "Trees", m.farm, false, dir);
            if (grove != null) grove.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (scene == Scene.Coast) stats.far += Water(parent, "Sea", m.sea, 6f, SeaY);
            if (scene == Scene.Lake) stats.far += Water(parent, "Lake", m.water, Shore, LakeY);
            if (scene == Scene.Coast) stats.far += Gulls(parent) * 2;
            if (clouds)
            {
                Clouds(parent);
                stats.far += 4;
            }
            Air(scene, parent);
            // 遠景の子はどれも一つのレンダラー
            stats.farCalls = parent.childCount;
        }

        /// <summary>直前に立てた稜線（<see cref="Ridge"/>）の、方位 deg での高さ</summary>
        static float RidgeTop(float deg, float from, float to, float low, float high)
        {
            var t = Mathf.InverseLerp(from, to, deg);
            return Mathf.Lerp(low, high, 0.5f + 0.35f * Mathf.Sin(t * 9f + lastPhase) + 0.15f * Mathf.Sin(t * 23f + lastPhase * 2f));
        }

        static void Put(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>
        /// 遠い丘の稜線。原点の周りの円弧（度。+z が 0 で右回り）に、半径 radius、高さ low〜high で波打つ帯を立てる。
        /// 足元は footY。cap なら、同じ波で上へ少しだけ立てる（崖の上の芝の縁）。
        /// 両端は taper 度のあいだで足元まで下ろす。下ろさないと、丘が端で縦に切れた板に見える
        /// </summary>
        static void Ridge(Paint p, System.Random rnd, float radius, float from, float to, float low, float high, Swatch col, float footY, bool cap, float taper)
        {
            const int n = 48;
            var prev = Vector3.zero;
            var prevTop = Vector3.zero;
            var phase = cap ? lastPhase : (float)rnd.NextDouble() * 6f;
            lastPhase = phase;
            for (var i = 0; i <= n; i++)
            {
                var deg = Mathf.Lerp(from, to, i / (float)n);
                var a = deg * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var t = i / (float)n;
                var hgt = Mathf.Lerp(cap ? lastLow : low, cap ? lastHigh : high, 0.5f + 0.35f * Mathf.Sin(t * 9f + phase) + 0.15f * Mathf.Sin(t * 23f + phase * 2f));
                // 頂の側は緩く、足元の側は急に落ちる
                var end = 1f - Mathf.Clamp01(Mathf.Min(deg - from, to - deg) / taper);
                var keep = 1f - end * end;
                hgt = Mathf.Lerp(footY, hgt, keep);
                var foot = d * radius + Vector3.up * (cap ? hgt - 0.2f : footY);
                var top = d * radius + Vector3.up * (cap ? hgt + Mathf.Lerp(low, high, 0.5f) * keep : hgt);
                if (i > 0) p.Quad(prevTop, top, foot, prev, col);
                prev = foot;
                prevTop = top;
            }
            if (!cap)
            {
                lastLow = low;
                lastHigh = high;
            }
        }

        /// <summary>直前の稜線の波（cap の芝を同じ稜線に載せるため）</summary>
        static float lastPhase, lastLow, lastHigh;

        /// <summary>遠い崖の根元の白い波。海の面の上に、円弧に沿った帯</summary>
        static void Surf(Paint p, float radius, float from, float to)
        {
            const int n = 48;
            for (var i = 0; i < n; i++)
            {
                var a0 = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad;
                var a1 = Mathf.Lerp(from, to, (i + 1) / (float)n) * Mathf.Deg2Rad;
                var d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0));
                var d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));
                var y = Vector3.up * (SeaY + 0.3f);
                var near = radius - 6f - 3f * Mathf.Abs(Mathf.Sin(i * 1.7f));
                // 上を向く巻き（上から見て右回り）。角が増すほど右へ回るので、外 a0 → 外 a1 → 内 a1 → 内 a0
                p.Quad(d0 * radius + y, d1 * radius + y, d1 * near + y, d0 * near + y, Swatch.Foam);
            }
        }

        /// <summary>月。前の右の低い所に、平らな円（原点を向く）</summary>
        static void Moon(Paint glow)
        {
            // 右の窓の、柱のすぐ右に見える所（前の右 37 度、13 度の高さ）。運転席の既定の向きでは、22 度は柱（17〜31 度）の陰に入った。
            // 湖に伸びる光の道は、水の面のシェーダー（HalfAware/Sea）が月の明かりの向きから描く
            const float azimuth = 37f, elevation = 13f, dist = 200f, radius = 3.4f;
            var dir = Quaternion.Euler(-elevation, azimuth, 0f) * Vector3.forward;
            var centre = dir * dist;
            var right = Vector3.Cross(Vector3.up, dir).normalized;
            var up = Vector3.Cross(dir, right).normalized;
            const int n = 20;
            for (var i = 0; i < n; i++)
            {
                var a0 = 2f * Mathf.PI * i / n;
                var a1 = 2f * Mathf.PI * (i + 1) / n;
                glow.Tri(centre, centre + (right * Mathf.Cos(a1) + up * Mathf.Sin(a1)) * radius, centre + (right * Mathf.Cos(a0) + up * Mathf.Sin(a0)) * radius, Swatch.Moon);
            }
        }

        /// <summary>星。原点を向く小さな四角を、空の上の半分に散らす</summary>
        static void Stars(Paint glow, System.Random rnd)
        {
            for (var i = 0; i < 260; i++)
            {
                var az = (float)rnd.NextDouble() * 360f;
                var el = Mathf.Lerp(10f, 75f, Mathf.Sqrt((float)rnd.NextDouble()));
                var dir = Quaternion.Euler(-el, az, 0f) * Vector3.forward;
                var size = Mathf.Lerp(1.2f, 2.4f, (float)rnd.NextDouble());
                Face(glow, dir * 230f, size, size, (float)rnd.NextDouble() < 0.6f ? Swatch.Star : Swatch.MoonDim);
            }
        }

        /// <summary>原点を向く四角</summary>
        static void Face(Paint p, Vector3 at, float wide, float high, Swatch col)
        {
            var dir = (-at).normalized;
            var right = Vector3.Cross(Vector3.up, dir).normalized;
            if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
            var up = Vector3.Cross(dir, right).normalized;
            var r = right * wide * 0.5f;
            var u = up * high * 0.5f;
            // 原点から見て右回り（right は原点から見ると左を指す）
            p.Quad(at + r + u, at - r + u, at - r - u, at + r - u, col);
        }
    }
}
