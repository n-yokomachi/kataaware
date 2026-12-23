using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// 物の足元・家具の下・部屋の隅に付く薄い影（URP の Screen Space Ambient Occlusion）の濃さを、場面ごとに替える。
    ///
    /// 記憶の中の部屋は明かりが平らで、影が無いと皿や箱が棚から浮いて見える。自室と村は元の陰が深く、
    /// 同じ濃さでは家具の下がつぶれ、アーチの花が黒くなる。夜の車は暗くて付けても読めないので掛けない。
    ///
    /// 濃さはレンダラーのアセット（PC_Renderer）の値で、URP はこれを外から変える口を持たない。
    /// 項目を名前で引いて書き、再生を抜けるときに元へ戻す
    /// </summary>
    public sealed class ContactShade : MonoBehaviour
    {
        const string SettingsField = "m_Settings";
        const string IntensityField = "Intensity";

        static ContactShade instance;
        static bool warned;

        float kept = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            if (instance != null) return;
            var go = new GameObject("ContactShade");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ContactShade>();
            instance.kept = Read();
            SceneManager.sceneLoaded += instance.Enter;
        }

        /// <summary>シーン scene の影の濃さ。0 なら影の計算そのものを飛ばす</summary>
        public static float Of(string scene)
        {
            switch (scene)
            {
                case "Alley":
                    return 1.2f;
                case "Dive":
                    return 1.1f;
                case "Room":
                case "Connect":
                case "Rest":
                case "Notice":
                    return 0.7f;
                case "Ending":
                    return 0.6f;
                case "Village":
                    return 0.5f;
                default:
                    return 0f;
            }
        }

        void Enter(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) Put(Of(scene.name));
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= Enter;
            if (kept >= 0f) Put(kept);
            if (instance == this) instance = null;
        }

        /// <summary>いまの濃さ。影の機能が見つからなければ -1</summary>
        public static float Read()
        {
            foreach (var settings in All())
                return (float)settings.GetType().GetField(IntensityField, Hidden).GetValue(settings);
            return -1f;
        }

        /// <summary>濃さを書く。アセットは保存の対象にしない（SetDirty を呼ばない）</summary>
        public static void Put(float amount)
        {
            var found = false;
            foreach (var settings in All())
            {
                settings.GetType().GetField(IntensityField, Hidden).SetValue(settings, amount);
                found = true;
            }
            if (found || warned) return;
            warned = true;
            Debug.LogWarning("接地の影の設定が見つからない。URP の項目の名前が変わったか、レンダラーから外れている");
        }

        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        static List<object> All()
        {
            var all = new List<object>();
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null) return all;
            foreach (var data in asset.rendererDataList)
            {
                if (data == null) continue;
                foreach (var feature in data.rendererFeatures)
                {
                    if (!(feature is ScreenSpaceAmbientOcclusion)) continue;
                    var field = typeof(ScreenSpaceAmbientOcclusion).GetField(SettingsField, Hidden);
                    var settings = field != null ? field.GetValue(feature) : null;
                    if (settings != null && settings.GetType().GetField(IntensityField, Hidden) != null) all.Add(settings);
                }
            }
            return all;
        }
    }
}
