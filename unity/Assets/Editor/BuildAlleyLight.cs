using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 路地裏の光（場面 2）。組み終えて箱をまとめた後に置き直す。
    ///
    /// <list type="table">
    /// <item><term>街灯と裸電球</term><description>全方向の点の明かりだったので、通りは床から屋根まで一様に明るく、人も露店も影を持たずに浮いていた。
    /// 笠の付いた灯りとして下へ向ける。壁は街灯の高さまでだけが明るみ、上は看板の色と窓の灯りになる</description></item>
    /// <item><term>影</term><description>見ている先に近い灯り三つだけが、人・露店・箱・看板の影を落とす（<see cref="LampShadows"/>）。
    /// 建物の壁と道は影を落とさせない。落とす相手が見えず、mesh が大きくて重い</description></item>
    /// <item><term>月明かり</term><description>強さ 0.16 の明かりの影を、50 m 先まで四段の絵で描いていた。画面では読めないので影だけやめる</description></item>
    /// <item><term>店と自動販売機</term><description>光る面の前の路面と荷に、その色の光をこぼす（<see cref="Shine"/>）。
    /// 一度に見える灯りは 64 までなので、近くの物だけを点ける（<see cref="NearLights"/>）</description></item>
    /// <item><term>映り込み</term><description>通り・小路・市で撮った絵を渡す（<see cref="MirrorKit"/>）</description></item>
    /// </list>
    /// </summary>
    public static partial class BuildAlley
    {
        /// <summary>街灯の影を落とす物の Rendering Layer</summary>
        const uint CasterLayer = 1u << 4;

        /// <summary>影を落とさせない束。建物・道・空・自分で光る物・街灯そのもの</summary>
        static readonly string[] Shadeless =
        {
            "Shell", "Heritage", "Backdrop", "Sky", "Roofs", "Neon", "Wet", "Puddles", "Lamps", "Bounds", "Mirrors",
        };

        /// <summary>路地裏を組み直さずに、光だけを置き直す</summary>
        [MenuItem("HalfAware/Light the alley", false, 222)]
        public static void LightMenu()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("再生中は置き直さない。止めてからもう一度"); return; }
            var go = GameObject.Find("Alley");
            if (go == null) { Debug.LogError("Alley.unity を開いてから"); return; }
            Debug.Log(Lighting(go.transform));
            BakeMirrors(go.transform);
            Mark(go);
            EditorSceneManager.SaveScene(go.scene);
            AssetDatabase.SaveAssets();
        }

        static string Lighting(Transform root)
        {
            var shaded = new List<Light>();
            Hoods(root.Find("Lamps"), "Lamp", 30f, 14f, 146f, 100f, 0f, shaded);
            // 裸電球は 3 m の高さに吊ってあり、頭まで 1.4 m しかない。玉の所から照らすと、頭と肩は床の 5 倍の光を受けて白く飛ぶ。
            // 1.6 m 上から照らすと 2.5 倍に収まる。真下の床は暗くなるが、離れた床と壁へは同じくらい届く
            Hoods(root.Find("Market/Bulbs"), "Bulb", 30f, 10.5f, 150f, 114f, 1.6f, shaded);
            // 笠のぶん横へ届く光が減り、灯りの真下を外れた人の顔が読めなくなるので、回り込む光を持ち上げる
            RenderSettings.ambientSkyColor = new Color(0.100f, 0.094f, 0.138f);
            RenderSettings.ambientEquatorColor = new Color(0.084f, 0.084f, 0.112f);
            RenderSettings.ambientGroundColor = new Color(0.058f, 0.059f, 0.074f);
            WaterMat("WetRoad", "AlleyAsphalt");
            WaterMat("WetStone", "AlleyCobble");
            var casters = Casters(root);
            var dimmed = Expose(root, shaded);
            var signs = NeonSigns(root.Find("Neon"));

            var moon = GameObject.Find("Directional Light");
            var sky = moon != null ? moon.GetComponent<Light>() : null;
            if (sky != null)
            {
                sky.shadows = LightShadows.None;
                EditorUtility.SetDirty(sky);
            }

            var run = root.GetComponent<LampShadows>();
            if (run == null) run = root.gameObject.AddComponent<LampShadows>();
            var so = new SerializedObject(run);
            var row = so.FindProperty("lamps");
            row.arraySize = shaded.Count;
            for (var i = 0; i < shaded.Count; i++) row.GetArrayElementAtIndex(i).objectReferenceValue = shaded[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(run);
            var leaking = new List<Light>();
            var clutter = root.Find("Clutter");
            if (clutter != null)
                foreach (Transform t in clutter)
                    if (t.name.StartsWith(LeakName)) leaking.Add(t.GetComponent<Light>());
            Nearby(root, leaking, 20f, 28f, LeakMost);
            return "路地裏の光: 下へ向けた灯り " + shaded.Count + "、店と自動販売機からこぼれる光 " + leaking.Count + "、影を落とす物 " + casters + "、色を抑えた人 " + dimmed + "、まとめたネオンの面 " + signs;
        }

        /// <summary>
        /// ネオンの面を、同じ絵ごとに一つの mesh へまとめる。看板 36 枚と裏の面 18 枚を一枚ずつ描いていたが、絵は十数種類しか無い。
        /// 元の面は切るだけで残す（見直しが一枚ずつ読む）。管と腕のまとめ（BuildAlley.Merge）は元の形に戻せないので、解かずに残す
        /// </summary>
        static int NeonSigns(Transform neon)
        {
            if (neon == null) return 0;
            for (var i = neon.childCount - 1; i >= 0; i--)
            {
                var c = neon.GetChild(i);
                if (c.name.StartsWith(MeshMerge.Prefix + ".Neon_")) Object.DestroyImmediate(c.gameObject);
                else if (IsSign(c.name))
                {
                    var r = c.GetComponent<MeshRenderer>();
                    if (r != null) r.enabled = true;
                }
            }
            return MeshMerge.Merge(neon, Generated, "Signs", r => !IsSign(r.name), false, null, true, true);
        }

        static bool IsSign(string name)
        {
            return name.StartsWith("Sign") && !name.EndsWith(".Arm");
        }

        /// <summary>同時に点ける店の光の数。街灯・看板・電球・平行光で 57 あり、合わせて 64 に収める</summary>
        const int LeakMost = 7;

        /// <summary>届く距離の短い灯りを、近い時だけ点ける。most は同時に点ける数の上限</summary>
        internal static void Nearby(Transform root, List<Light> lamps, float full, float gone, int most)
        {
            var near = root.GetComponent<NearLights>();
            if (near == null) near = root.gameObject.AddComponent<NearLights>();
            var sky = GameObject.Find("Directional Light");
            near.Take(lamps.ToArray(), full, gone, sky != null ? sky.GetComponent<Light>() : null, most);
            EditorUtility.SetDirty(near);
        }

        /// <summary>人の服と肌がいちばん明るい所で返す光の上限。これより上は色が抜け、1 を越えるとにじみ（ブルーム）で周りまで白くなる</summary>
        const float PersonPeak = 0.95f;

        /// <summary>
        /// 灯りのすぐ下に立つ人の色を、受ける光に合わせて抑える。裸電球から 3 m の頭と肩は、5 m 離れた床の 3 倍の光を受けるので、
        /// 白い服と明るい肌はテクスチャの色のままでは白く飛ぶ。灯りを弱めると市の床と壁が沈むので、人の側で合わせる。
        /// 体と頭は、それぞれの絵の明るい所から別に決める（白いシャツの人の顔まで暗くしない）。抑えた人の数を返す
        /// </summary>
        static int Expose(Transform root, List<Light> lights)
        {
            var bright = new Dictionary<string, float>();
            var n = 0;
            var people = root.Find("Crowd/People");
            if (people != null)
                foreach (Transform who in people)
                {
                    var walk = who.GetComponent<CrowdWalk>();
                    if (Expose(who, walk != null ? Along(walk, people, lights) : Falling(Shoulder(who), lights), bright)) n++;
                }
            // 買い手は卓の向こうで止まった所で合わせる
            foreach (var buyer in root.GetComponentsInChildren<BuyerWalk>(true))
            {
                var path = buyer.Path;
                if (path.Length == 0) continue;
                var stop = buyer.transform.parent.TransformPoint(path[path.Length - 1]);
                if (Expose(buyer.transform, Falling(stop + Vector3.up * 1.6f, lights), bright)) n++;
            }
            return n;
        }

        static bool Expose(Transform who, float light, Dictionary<string, float> bright)
        {
            var changed = false;
            foreach (var r in who.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty("_BaseMap")) continue;
                    // 髪の房は群衆で使い回すので触らない。煙草と火も外す
                    if (!m.name.EndsWith("_Body") && !m.name.EndsWith("_Head") && !m.name.EndsWith("_Buyer_Hair")) continue;
                    var tone = Mathf.Clamp(PersonPeak / Mathf.Max(0.01f, light * Bright(m.GetTexture("_BaseMap"), bright)), 0.25f, 1f);
                    // _BaseColor は sRGB の色なので、掛けたいリニアの倍率から直す
                    var c = Mathf.LinearToGammaSpace(tone);
                    m.SetColor("_BaseColor", new Color(c, c, c, 1f));
                    EditorUtility.SetDirty(m);
                    changed |= tone < 1f;
                }
            return changed;
        }

        /// <summary>立つ人も座る人も、肩と頭のあたり</summary>
        static Vector3 Shoulder(Transform who)
        {
            var top = who.position.y;
            foreach (var r in who.GetComponentsInChildren<Renderer>(true)) top = Mathf.Max(top, r.bounds.max.y);
            return new Vector3(who.position.x, Mathf.Min(top, who.position.y + 1.9f) - 0.25f, who.position.z);
        }

        /// <summary>歩く人は灯りの下を出入りするので、道筋のいちばん明るい所と平均の真ん中に合わせる</summary>
        static float Along(CrowdWalk walk, Transform parent, List<Light> lights)
        {
            var points = new SerializedObject(walk).FindProperty("points");
            var most = 0f;
            var sum = 0f;
            var n = 0;
            for (var i = 0; i + 1 < points.arraySize; i++)
            {
                var a = parent.TransformPoint(points.GetArrayElementAtIndex(i).vector3Value);
                var b = parent.TransformPoint(points.GetArrayElementAtIndex(i + 1).vector3Value);
                var steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.5f));
                for (var k = 0; k < steps; k++)
                {
                    var e = Falling(Vector3.Lerp(a, b, k / (float)steps) + Vector3.up * 1.6f, lights);
                    most = Mathf.Max(most, e);
                    sum += e;
                    n++;
                }
            }
            return n == 0 ? 0f : (most + sum / n) * 0.5f;
        }

        /// <summary>at の上を向いた面が、下へ向けた灯りから受ける光（リニア）。減り方は URP のスポット光と同じ式</summary>
        static float Falling(Vector3 at, List<Light> lights)
        {
            var sum = 0f;
            foreach (var l in lights)
            {
                var to = l.transform.position - at;
                var far = to.sqrMagnitude;
                if (to.y <= 0f || far >= l.range * l.range) continue;
                var edge = 1f - far * far / (l.range * l.range * l.range * l.range);
                var down = to.y / Mathf.Sqrt(far);
                var outer = Mathf.Cos(l.spotAngle * 0.5f * Mathf.Deg2Rad);
                var inner = Mathf.Cos(l.innerSpotAngle * 0.5f * Mathf.Deg2Rad);
                var cone = Mathf.Clamp01((down - outer) / Mathf.Max(0.001f, inner - outer));
                sum += l.intensity * l.color.linear.grayscale * edge * edge * cone * cone * down / Mathf.Max(0.01f, far);
            }
            return sum;
        }

        /// <summary>絵の明るい所（上から 5% の所）の明るさ。リニア</summary>
        static float Bright(Texture texture, Dictionary<string, float> known)
        {
            var path = AssetDatabase.GetAssetPath(texture);
            float v;
            if (known.TryGetValue(path, out v)) return v;
            v = 0.5f;
            if (path.EndsWith(".png"))
            {
                var read = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                read.LoadImage(System.IO.File.ReadAllBytes(path));
                var pixels = read.GetPixels32();
                Object.DestroyImmediate(read);
                var levels = new int[256];
                foreach (var p in pixels) levels[(p.r * 54 + p.g * 183 + p.b * 19) >> 8]++;
                var left = pixels.Length / 20;
                var level = 255;
                while (level > 0 && (left -= levels[level]) > 0) level--;
                v = Mathf.GammaToLinearSpace(level / 255f);
            }
            known[path] = v;
            return v;
        }

        /// <summary>
        /// parent の下の name で始まる灯りを、下へ向けた灯りに替える。灯りの物は回さず、子（Down）に持たせる
        /// （光る玉が同じ物の子なので、回すと玉まで倒れる）。reach は届く距離、lift は玉より上へ離す高さ。
        /// 玉より上にある物は影を落とさせない
        /// </summary>
        static void Hoods(Transform parent, string name, float power, float reach, float angle, float inner, float lift, List<Light> into)
        {
            if (parent == null) { Debug.LogWarning("灯りの束が無い: " + name); return; }
            foreach (Transform head in parent)
            {
                if (!head.name.StartsWith(name)) continue;
                var was = head.GetComponent<Light>();
                var t = head.Find("Down");
                if (t == null)
                {
                    if (was == null) continue;
                    t = new GameObject("Down").transform;
                    t.SetParent(head, false);
                }
                var l = t.GetComponent<Light>();
                if (l == null) l = t.gameObject.AddComponent<Light>();
                if (was != null)
                {
                    l.color = was.color;
                    var extra = head.GetComponent<UniversalAdditionalLightData>();
                    if (extra != null) Object.DestroyImmediate(extra);
                    Object.DestroyImmediate(was);
                }
                t.SetPositionAndRotation(head.position + Vector3.up * lift, Quaternion.Euler(90f, 0f, 0f));
                l.type = LightType.Spot;
                l.intensity = power;
                l.range = reach;
                l.spotAngle = angle;
                l.innerSpotAngle = inner;
                l.shadows = LightShadows.None;
                l.shadowNearPlane = lift + 0.35f;
                l.shadowBias = 0.05f;
                l.shadowNormalBias = 0.4f;
                var data = l.GetUniversalAdditionalLightData();
                data.customShadowLayers = true;
                data.shadowRenderingLayers = CasterLayer;
                data.softShadowQuality = SoftShadowQuality.Medium;
                var so = new SerializedObject(data);
                var tier = so.FindProperty("m_AdditionalLightsShadowResolutionTier");
                if (tier != null) tier.intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(l);
                EditorUtility.SetDirty(data);
                into.Add(l);
            }
        }

        /// <summary>影を落とす物に印を付ける。数を返す</summary>
        static int Casters(Transform root)
        {
            var n = 0;
            foreach (Transform group in root)
            {
                if (System.Array.IndexOf(Shadeless, group.name) >= 0) continue;
                foreach (var r in group.GetComponentsInChildren<Renderer>(true)) { r.renderingLayerMask |= CasterLayer; n++; }
            }
            var player = GameObject.Find("Player");
            if (player != null)
                foreach (var r in player.GetComponentsInChildren<Renderer>(true)) { r.renderingLayerMask |= CasterLayer; n++; }
            return n;
        }
    }
}
