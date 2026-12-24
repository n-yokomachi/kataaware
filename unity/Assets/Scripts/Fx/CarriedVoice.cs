using UnityEngine;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>場面の境を越えて鳴らし続け、次の場面が出たらなだらかに消える音</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class CarriedVoice : MonoBehaviour
    {
        /// <summary>次の場面が出てから消えきるまでの秒</summary>
        const float Fall = 1.6f;

        AudioSource voice;
        float full;
        float left = Fall;
        bool arrived;

        /// <summary>場面の外へ移す。今の大きさのまま鳴り続ける</summary>
        public void Go()
        {
            voice = GetComponent<AudioSource>();
            full = voice.volume;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += Arrive;
        }

        void Arrive(Scene scene, LoadSceneMode mode) { arrived = true; }

        void Update()
        {
            if (!arrived || voice == null) return;
            // 読み込みの直後の長いフレームで一度に消さない
            left -= Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            voice.volume = full * Mathf.Clamp01(left / Fall);
            if (left <= 0f) Destroy(gameObject);
        }

        void OnDestroy() { SceneManager.sceneLoaded -= Arrive; }
    }
}
