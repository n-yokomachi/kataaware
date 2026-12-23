using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// エンディングの景色の帯の光。
    ///
    ///   - 雲の影（<see cref="CloudShade"/>）。海辺・荒野・麦畑・石垣の丘で、影が丘と畑を渡り、車の中の日も一緒に陰る
    ///   - 空の色の移り変わりと、日の方の靄（HalfAware/SunHaze）。地平へ近いほど霧の色へ寄せ、日の低い帯では日の円と、日の方ほど明るい空気を描く
    ///   - 車内の日の筋と埃（<see cref="SunAirKit"/>）。日が窓から客室を横切る帯に置く
    ///   - 海と湖のきらめき（HalfAware/Sea）
    /// </summary>
    public static partial class BuildEndingLand
    {
        /// <summary>日のある帯の空気。値はリニア</summary>
        struct AirLook
        {
            /// <summary>日の方の空に加える広い光。w は後ろの空を覆い隠す割合</summary>
            public Vector4 wide;
            /// <summary>日のまわりの狭い光</summary>
            public Vector4 core;
            /// <summary>日の円</summary>
            public Vector4 disc;
            /// <summary>日の円の半径。度</summary>
            public float size;
            /// <summary>地平の空の色と、上への減りの速さ（w。10 で仰角 4 度に半分）</summary>
            public Vector4 haze;
            /// <summary>車内の筋の濃さ。0 で置かない</summary>
            public float air;
        }

        static AirLook LookOf(Scene scene)
        {
            var g = new AirLook();
            // 地平の空は、丘や海が溶けていく先の霧と同じ色にする
            foreach (var leg in Route)
                if (leg.scene == scene)
                {
                    var c = leg.sky.haze.linear;
                    g.haze = new Vector4(c.r, c.g, c.b, 9f);
                }
            switch (scene)
            {
                // 樹冠の隙間から差す日。空は葉に隠れるので、車内の筋だけ
                case Scene.Forest:
                    g.haze = Vector4.zero;
                    g.air = 0.030f;
                    return g;
                // 日は高いので円は見えない。日の下の空と水平線だけが白む
                case Scene.Coast:
                    g.wide = new Vector4(0.42f, 0.40f, 0.33f, 0.3f);
                    return g;
                case Scene.Pasture:
                    g.wide = new Vector4(0.52f, 0.37f, 0.16f, 0.45f);
                    g.core = new Vector4(0.60f, 0.42f, 0.20f, 0f);
                    g.disc = new Vector4(2.6f, 2.0f, 1.1f, 0f);
                    g.size = 1.1f;
                    g.air = 0.018f;
                    return g;
                case Scene.Beech:
                    g.wide = new Vector4(0.60f, 0.29f, 0.09f, 0.35f);
                    g.core = new Vector4(0.90f, 0.48f, 0.18f, 0f);
                    g.disc = new Vector4(3.0f, 1.6f, 0.60f, 0f);
                    g.size = 1.4f;
                    g.air = 0.024f;
                    return g;
                // 月明かりの靄。地平の近くの空は天頂より明るく、向こう岸の丘の影はこの明るみに対して黒く立つ
                // （霧と同じ色では、丘が空に溶けて見分けられない）。月のまわりにも淡い光
                case Scene.Lake:
                    g.haze = new Vector4(0.072f, 0.102f, 0.195f, 7f);
                    g.wide = new Vector4(0.020f, 0.026f, 0.044f, 0f);
                    g.core = new Vector4(0.110f, 0.130f, 0.180f, 0f);
                    return g;
                default:
                    return g;
            }
        }

        /// <summary>日の方の靄と車内の筋を、帯の遠景の入れ物へ入れる。帯と一緒に出し入れされる</summary>
        static void Air(Scene scene, Transform parent)
        {
            var g = LookOf(scene);
            if (g.wide != Vector4.zero || g.haze.w > 0f)
            {
                // 空の内側の筒。シェーダーがいちばん奥へ描くので、半径は見え方に関わらない
                const int steps = 32;
                const float radius = 300f;
                var bank = new Bank { Texel = 1f };
                for (var i = 0; i < steps; i++)
                {
                    var a = i * Mathf.PI * 2f / steps;
                    var b = (i + 1) * Mathf.PI * 2f / steps;
                    var from = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
                    var to = new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b)) * radius;
                    bank.Patch(from + Vector3.up * 420f, to + Vector3.up * 420f, to + Vector3.down * 12f, from + Vector3.down * 12f,
                        Vector2.up, Vector2.one, Vector2.right, Vector2.zero);
                }
                var go = bank.Emit(parent, "SunHaze", SunHazeMat(scene, g), false, BuildEnding.Generated + "Far" + scene + "_");
                if (go != null) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            if (g.air > 0f)
            {
                // 客室。前は風防、後ろは荷室の手前まで（場面 8 の朝靄の帯と同じ箱）
                SunAirKit.Place(parent, "Ending" + scene + "Air", new Vector3(0f, 1.32f, -0.15f), Quaternion.identity, new Vector3(1.70f, 1.05f, 1.75f), new SunAirKit.Look
                {
                    tint = Color.white, density = g.air, forward = 0.45f, edge = 0.12f, motes = 90, gain = 0.7f, dot = 0.0011f,
                });
            }
        }

        static Material SunHazeMat(Scene scene, AirLook g)
        {
            var m = Shaded("EndingSunHaze" + scene, "HalfAware/SunHaze");
            m.SetVector("_SunHaze", g.wide);
            m.SetVector("_Core", g.core);
            m.SetVector("_Disc", g.disc);
            m.SetVector("_Haze", g.haze);
            m.SetFloat("_Size", Mathf.Max(g.size, 0.2f));
            // 雲（2950）の後
            m.renderQueue = 2960;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>名前のマテリアルを引く。無ければ作る。シェーダーは組み直すたびに結び直す</summary>
        static Material Shaded(string name, string shader)
        {
            var path = BuildEnding.Materials + name + ".mat";
            var found = Shader.Find(shader);
            if (found == null) Debug.LogWarning(shader + " が見つからない");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(found) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = found;
            return m;
        }

        // ---- 海と湖 ----------------------------------------------------------------------

        /// <summary>
        /// 水の面。遠景の入れ物へ動かない一枚を置く。x は岸から沖へ、z は後ろの窓の見える端の先から水平線の先まで。
        /// 波の絵ときらめきは、シェーダーが走った距離ぶん流す
        /// </summary>
        static int Water(Transform parent, string name, Material mat, float shore, float y)
        {
            const float outer = 1500f, back = -400f, ahead = 1500f;
            var bank = new Bank { Texel = 1f };
            bank.Patch(new Vector3(shore, y, ahead), new Vector3(outer, y, ahead), new Vector3(outer, y, back), new Vector3(shore, y, back),
                Vector2.up, Vector2.one, Vector2.right, Vector2.zero);
            var go = bank.Emit(parent, name, mat, false, BuildEnding.Generated + "Far" + name + "_");
            if (go != null) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return bank.Count;
        }

        /// <summary>波の絵の一辺。横 8 m、道の向き 4 m</summary>
        static readonly Vector2 WaveScale = new Vector2(1f / 8f, 1f / 4f);

        /// <summary>海辺の帯の海。昼前の青。日の方位（前の右）へ、きらめきの帯が水平線まで伸びる</summary>
        static Material SeaMat()
        {
            var m = Shaded("EndingSea", "HalfAware/Sea");
            m.SetTexture("_BaseMap", WaterTexture());
            m.SetTextureScale("_BaseMap", WaveScale);
            m.SetVector("_Deep", new Vector4(0.005f, 0.055f, 0.130f, 0f));
            m.SetVector("_Mirror", new Vector4(0.230f, 0.448f, 0.787f, 0.55f));
            m.SetFloat("_Rough", 0.10f);
            m.SetFloat("_Fill", 0.42f);
            m.SetFloat("_Glint", 1.5f);
            m.SetFloat("_Sheen", 0.06f);
            m.SetFloat("_Grain", 1.6f);
            m.SetFloat("_Pace", 0.8f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>夜の湖。月の方位へ光の道が伸びて瞬く。波は静かなので、散らばりを狭くする</summary>
        static Material WaterMat()
        {
            var m = Shaded("EndingWater", "HalfAware/Sea");
            m.SetTexture("_BaseMap", WaterTexture());
            m.SetTextureScale("_BaseMap", WaveScale);
            m.SetVector("_Deep", new Vector4(0.0018f, 0.0035f, 0.0080f, 0f));
            m.SetVector("_Mirror", new Vector4(0.0052f, 0.0082f, 0.0190f, 0.80f));
            m.SetFloat("_Rough", 0.030f);
            m.SetFloat("_Fill", 0.55f);
            // どちらも月の明かりの強さ（NightLake の power）に掛かる
            m.SetFloat("_Glint", 1.0f);
            m.SetFloat("_Sheen", 0.043f);
            m.SetFloat("_Grain", 2.0f);
            m.SetFloat("_Pace", 0.6f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- 雲の影 ----------------------------------------------------------------------

        /// <summary>日の物に雲の影を付ける。影の大きさは帯の表（<see cref="Leg.cloud"/>）から</summary>
        public static CloudShade Clouded(Light sun, DriveWorld world)
        {
            var shade = sun.GetComponent<CloudShade>();
            if (shade == null) shade = sun.gameObject.AddComponent<CloudShade>();
            var so = new SerializedObject(shade);
            so.FindProperty("world").objectReferenceValue = world;
            so.FindProperty("shade").objectReferenceValue = CloudShadeTexture();
            var spans = so.FindProperty("spans");
            spans.arraySize = Route.Length;
            for (var i = 0; i < Route.Length; i++) spans.GetArrayElementAtIndex(i).floatValue = Route[i].cloud;
            so.ApplyModifiedPropertiesWithoutUndo();
            return shade;
        }

        /// <summary>雲の影の中に残る日の割合。空は明るいままなので、環境光は変えない</summary>
        const float ShadeLeft = 0.22f;

        /// <summary>雲の影の絵。繰り返しの継ぎ目が無い、大きさの違う斑を重ねて、濃い所だけを影にする。白が日なた</summary>
        static Texture2D CloudShadeTexture()
        {
            const int n = 256;
            var px = new Color32[n * n];
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    double u = (x + 0.5) / n, v = (y + 0.5) / n;
                    var f = (Blot(u, v, 4, 11) + 0.5 * Blot(u, v, 8, 12) + 0.25 * Blot(u, v, 16, 13) + 0.12 * Blot(u, v, 32, 14)) / 1.87;
                    var t = Mathf.SmoothStep(0f, 1f, (float)((f - 0.45) / 0.19));
                    var lit = Mathf.LinearToGammaSpace(Mathf.Lerp(1f, ShadeLeft, t));
                    var b = (byte)Mathf.RoundToInt(lit * 255f);
                    px[y * n + x] = new Color32(b, b, b, 255);
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false, false);
            tex.SetPixels32(px);
            tex.Apply();
            return SavePng(tex, BuildEnding.Textures + "EndingCloudShade.png", FilterMode.Bilinear, TextureWrapMode.Repeat, false);
        }

        /// <summary>一辺を n に割った格子の値を滑らかに繋いだ斑。端と端が繋がる</summary>
        static double Blot(double u, double v, int n, int seed)
        {
            double x = u * n, y = v * n;
            int ix = (int)System.Math.Floor(x), iy = (int)System.Math.Floor(y);
            double fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            System.Func<int, int, double> at = (a, b) =>
            {
                var s = System.Math.Sin((a % n) * 127.1 + (b % n) * 311.7 + seed * 74.7) * 43758.5453;
                return s - System.Math.Floor(s);
            };
            var low = at(ix, iy) * (1 - fx) + at(ix + 1, iy) * fx;
            var high = at(ix, iy + 1) * (1 - fx) + at(ix + 1, iy + 1) * fx;
            return low * (1 - fy) + high * fy;
        }
    }
}
