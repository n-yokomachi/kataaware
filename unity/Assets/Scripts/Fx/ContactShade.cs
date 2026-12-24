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
    /// 顔が画面いっぱいまで寄る時（場面 10 の対面）は影を消す。面の向きを深度から求めているので、
    /// 寄った顔では鼻と頬にポリゴンの形の染みが出る。
    ///
    /// 濃さはレンダラーのアセット（PC_Renderer）の値で、URP はこれを外から変える口を持たない。
    /// 項目を名前で引いて書き、再生を抜けるときに元へ戻す
    /// </summary>
    public sealed class ContactShade : MonoBehaviour
    {
        const string SettingsField = "m_Settings";
        const string IntensityField = "Intensity";

        /// <summary>あごから頭の上までの高さ。m</summary>
        const float FaceTall = 0.24f;
        /// <summary>顔の高さが画面の縦のこの割合を超えると影を薄め始め、<see cref="FaceFull"/> で消す</summary>
        const float FaceFrom = 0.3f;
        const float FaceFull = 0.5f;
        /// <summary>濃さが動く速さ。1 秒あたり。寄った顔が画面から外れた時に急に戻らない</summary>
        const float PerSecond = 1.2f;
        /// <summary>頭のボーンの名の終わり（Rocketbox の Bip01 Head）</summary>
        const string HeadBone = " Head";

        static ContactShade instance;
        static bool warned;

        readonly List<Transform> heads = new List<Transform>();
        float kept = -1f;
        float amount;
        float shown;
        Camera eye;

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
                case "Prologue":
                    return 1.1f;
                case "Room":
                case "Connect":
                case "Rest":
                case "Notice":
                    return 0.5f;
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
            if (mode != LoadSceneMode.Single) return;
            amount = shown = Of(scene.name);
            Put(amount);
            eye = Camera.main;
            heads.Clear();
            if (amount > 0f) FindHeads(heads);
        }

        /// <summary>開いているシーンの人の頭のボーンを into に集める。伏せてある人も含む</summary>
        public static void FindHeads(List<Transform> into)
        {
            into.Clear();
            foreach (var person in FindObjectsByType<PersonMotion>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var bone in person.GetComponentsInChildren<Transform>(true))
                    if (bone.name.EndsWith(HeadBone, System.StringComparison.Ordinal))
                    {
                        into.Add(bone);
                        break;
                    }
        }

        void LateUpdate()
        {
            if (heads.Count == 0) return;
            if (eye == null) eye = Camera.main;
            if (eye == null) return;
            var share = 0f;
            foreach (var head in heads) share = Mathf.Max(share, Share(eye, head));
            var goal = amount * Near(share);
            if (Mathf.Approximately(goal, shown)) return;
            shown = Mathf.MoveTowards(shown, goal, PerSecond * Time.deltaTime);
            Put(shown);
        }

        /// <summary>頭のボーン head の顔の高さが、カメラ cam の画面の縦に占める割合。画面の外、伏せてある人、カメラと同じ体の頭は 0</summary>
        public static float Share(Camera cam, Transform head)
        {
            if (cam == null || head == null) return 0f;
            var from = cam.transform;
            if (!head.gameObject.activeInHierarchy || head.root == from.root) return 0f;
            var to = from.InverseTransformPoint(head.position);
            if (to.z < 0.1f) return 0f;
            var tall = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * to.z;
            if (Mathf.Abs(to.y) > tall + FaceTall || Mathf.Abs(to.x) > tall * cam.aspect + FaceTall) return 0f;
            return FaceTall / (2f * tall);
        }

        /// <summary>顔の高さが画面の縦の share を占める時に残す濃さの割合。1 で元のまま、0 で消す</summary>
        public static float Near(float share)
        {
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FaceFrom, FaceFull, share));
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
