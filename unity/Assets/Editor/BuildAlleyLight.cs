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
            Hoods(root.Find("Lamps"), "Lamp", 38f, 14f, 146f, 100f, 0f, shaded);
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
            return "路地裏の光: 下へ向けた灯り " + shaded.Count + "、影を落とす物 " + casters;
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
