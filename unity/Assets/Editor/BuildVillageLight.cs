using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 庭のアーチの木漏れ日と、アーチの中の日の筋と埃。村の組み立ての後に掛ける。
    ///
    /// 朝の日は仰角 15 度、夕方は 9 度で、アーチの中の煉瓦の道には横からしか届かず、道は一様な陰になっていた。
    /// 葉の屋根を抜けて道に落ちる丸い日の斑は、頭の上からの影つきの灯り一つで作る。
    /// 抜けの形は葉のシェーダーが開ける（HalfAware/Foliage の Dapple）ので、葉が揺れれば斑も揺れる。
    ///
    /// 灯りは煉瓦の道・アーチの枠・人だけを照らす（Rendering Layer）。円い光の溜まりが両脇の芝に出ないように
    /// </summary>
    public static partial class BuildVillage
    {
        /// <summary>アーチの中の木漏れ日を受ける物の Rendering Layer。TagManager に名前のある 0〜7 番だけが使える（ほかの番号は URP が 0 に落とし、何も照らさなくなる）</summary>
        const uint DappleLayer = 1u << 3;

        /// <summary>内側の花と葉に当たる日の、道の斑に対する強さ</summary>
        const float PetalShare = 0.6f;

        [MenuItem("HalfAware/Light the garden arch", false, 293)]
        public static void LightArchMenu()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("再生中は置き直さない。止めてからもう一度"); return; }
            var root = GameObject.Find("/Village");
            var hours = root != null ? root.transform.Find("Hours") : null;
            if (hours == null) { Debug.LogError("Village.unity を開いてから"); return; }
            Debug.Log(ArchLight(root.transform, hours));
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
            AssetDatabase.SaveAssets();
        }

        static string ArchLight(Transform root, Transform hours)
        {
            var ahead = new Vector3(TunnelAxis.x, 0f, TunnelAxis.y);
            var centre = new Vector3(TunnelAt.x, 0f, TunnelAt.y) - ahead * ((TunnelHoops - 1) * TunnelStep * 0.5f);
            // 朝は東北東、夕方は北西に日がある。頭の真上から日の側へ寄せて、斑が日と反対へ伸びるようにする
            Dapples(hours.Find("Morning"), centre, Quaternion.Euler(0f, 70f, 0f) * Vector3.forward, new Color(1f, 0.92f, 0.76f), 210f);
            Dapples(hours.Find("Evening"), centre, Quaternion.Euler(0f, EveningSunAzimuth, 0f) * Vector3.forward, new Color(1f, 0.64f, 0.36f), 170f);

            var lit = 0;
            foreach (var path in new[] { "Built/VillageBrick", "Built/VillagePaint", "Built/VillageSoil", "Reunion", "GardenMemory" })
            {
                var t = root.Find(path);
                if (t == null) continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { r.renderingLayerMask |= DappleLayer; EditorUtility.SetDirty(r); lit++; }
            }
            var player = GameObject.Find("Player");
            if (player != null)
                foreach (var r in player.GetComponentsInChildren<Renderer>(true)) { r.renderingLayerMask |= DappleLayer; EditorUtility.SetDirty(r); lit++; }

            // 日の筋と埃。朝は東から、夕方は北西から、葉の隙間を横に抜ける日を見せる
            SunAirKit.Place(root, "ArchAir", centre + Vector3.up * 1.45f, Quaternion.Euler(0f, TunnelYaw, 0f), new Vector3(2.6f, 3.0f, 7.4f), new SunAirKit.Look
            {
                tint = Color.white, density = 0.016f, forward = 0.5f, edge = 0.25f, motes = 150, gain = 0.8f, dot = 0.0026f,
            });
            return "アーチの木漏れ日: 真ん中 " + centre.ToString("F2") + "、受ける物 " + lit;
        }

        static void Dapples(Transform hour, Vector3 centre, Vector3 sunward, Color hue, float power)
        {
            if (hour == null) return;
            var old = hour.Find("ArchDapple");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var at = centre + Vector3.up * 9f + sunward * 2.6f;
            var l = BuildDive.Lamp(hour, "ArchDapple", LightType.Spot, at, Vector3.zero, hue, power, 14f);
            l.transform.rotation = Quaternion.LookRotation(centre - at, Vector3.forward);
            l.spotAngle = 46f;
            l.innerSpotAngle = 34f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 1f;
            // アーチの頭（3 m）より上は影の絵に入れない
            l.shadowNearPlane = 4.5f;
            l.shadowBias = 0.03f;
            l.shadowNormalBias = 0.2f;
            var data = l.GetUniversalAdditionalLightData();
            data.renderingLayers = DappleLayer;
            data.softShadowQuality = SoftShadowQuality.Low;
            var so = new SerializedObject(data);
            var tier = so.FindProperty("m_AdditionalLightsShadowResolutionTier");
            if (tier != null) tier.intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
            // 照らす相手だけを絞り、影は葉も枠も落とす
            var own = so.FindProperty("m_CustomShadowLayers");
            if (own != null) own.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            data.customShadowLayers = true;
            data.shadowRenderingLayers = 0xFFFFFFFF;

            var near = l.gameObject.AddComponent<NearLamp>();
            var nso = new SerializedObject(near);
            nso.FindProperty("centre").vector3Value = centre + Vector3.up * 1.5f;
            nso.FindProperty("power").floatValue = power;
            nso.ApplyModifiedPropertiesWithoutUndo();

            // 内側の花と葉。花は明るい色が多いので、道より弱くして白く飛ばさない。
            // 値を入れてから点けるため、いったん消してから付ける
            l.gameObject.SetActive(false);
            var petals = l.gameObject.AddComponent<ArchSun>();
            var pso = new SerializedObject(petals);
            pso.FindProperty("centre").vector3Value = centre + Vector3.up * 1.5f;
            pso.FindProperty("yaw").floatValue = TunnelYaw;
            pso.FindProperty("size").vector3Value = new Vector3(2.1f, 3.2f, 5.7f);
            pso.FindProperty("hue").colorValue = hue;
            pso.FindProperty("power").floatValue = power * PetalShare;
            pso.ApplyModifiedPropertiesWithoutUndo();
            l.gameObject.SetActive(true);
        }
    }
}
