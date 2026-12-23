using UnityEngine;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// 現実のロンドン（自室・路地裏・ガレージ）では、黄・緑・茶だけが薄い。記憶の中と村には全部の色がある。
    /// 車で村へ向かう場面 8 では、帯が進むごとに色が戻る。
    ///
    /// 薄める量をシェーダーのグローバルの値 <see cref="GlobalName"/> で渡し、画面の加工（Ps1.shader）が色を刻む前に掛ける。
    /// UI は別のカメラで描いて重ねるので変わらない。再生を抜けるときに 0 へ戻す（エディタの絵に残さない）
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed class LostColor : MonoBehaviour
    {
        /// <summary>薄める量を渡すグローバルの値の名（LostColor.hlsl）</summary>
        public const string GlobalName = "_HaLost";

        /// <summary>現実のロンドンで薄める量。1 で黄・緑・茶が灰になる</summary>
        public const float London = 0.7f;

        /// <summary>
        /// 車の場面の帯ごとの量。市街・夜の高速・朝靄の道の順に戻る。
        /// 夜の高速は街灯の橙が車体と車内を流れる所なので、橙が読める量まで下げる（0.45 では灰に近かった）
        /// </summary>
        static readonly float[] Bands = { London, 0.15f, 0f };

        /// <summary>車の場面で色が戻る速さ。1 秒あたり。次の帯へ進んだ時に急に変わらない</summary>
        const float PerSecond = 0.02f;

        static readonly int Id = Shader.PropertyToID(GlobalName);
        static LostColor instance;

        float shown;
        int band = -1;
        DriveDirector drive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            if (instance != null) return;
            var go = new GameObject("LostColor");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LostColor>();
            SceneManager.sceneLoaded += instance.Enter;
        }

        /// <summary>シーン scene の量。band は車の場面のいまの帯（乗る前は -1）</summary>
        public static float Of(string scene, int band)
        {
            switch (scene)
            {
                case "Room":
                case "Alley":
                case "Connect":
                case "Rest":
                case "Notice":
                    return London;
                case "Drive":
                    return Bands[Mathf.Clamp(band, 0, Bands.Length - 1)];
                default:
                    return 0f;
            }
        }

        void Enter(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            drive = scene.name == "Drive" ? FindFirstObjectByType<DriveDirector>() : null;
            band = drive != null ? drive.Shown : -1;
            Show(Of(scene.name, band));
        }

        void Update()
        {
            if (drive == null) return;
            var from = band;
            band = drive.Shown;
            var goal = Of("Drive", band);
            if (Skipped(from, band)) Show(goal);
            else if (!Mathf.Approximately(goal, shown)) Show(Mathf.MoveTowards(shown, goal, PerSecond * Time.deltaTime));
        }

        /// <summary>
        /// 帯を順に進まずに移ったか（途中からの再開と、コンソールの場面の移動）。
        /// 走ってきた道のりが無いので、前の帯の色を引きずらずにその帯の色で始める
        /// </summary>
        public static bool Skipped(int from, int to)
        {
            return to < from || to > from + 1;
        }

        void Show(float amount)
        {
            shown = amount;
            Shader.SetGlobalFloat(Id, amount);
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= Enter;
            if (instance == this) instance = null;
            Shader.SetGlobalFloat(Id, 0f);
        }
    }
}
