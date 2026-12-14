using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 潜るときの音（場面 3 から場面 4、場面 5 から場面 6）。ジャックを挿す音（<c>JackPlug.wav</c>）に、
    /// データが飛ぶ音（<c>SignalGlitch.wav</c>）の頭だけを重ねる。場面 6 の終わりの途切れの音（<c>SignalCut.wav</c>）と同じ系統で、
    /// 庭の記憶を「入る音」と「切られる音」で挟む。
    ///
    /// **次の場面まで鳴り残る。** 「はい」の次のフレームに次のシーンを読むので、場面の中の音源で鳴らすと読み替えで切れる。
    /// シーンの外（DontDestroyOnLoad）に音源を作って鳴らし、鳴り終えたら自分を消す
    /// </summary>
    public sealed class DiveSound : MonoBehaviour
    {
        /// <summary>データが飛ぶ音のうち、鳴らす頭の長さ。秒</summary>
        public const float GlitchSeconds = 0.42f;
        /// <summary>頭の尻をなだらかに絞る長さ。秒。ぶつりと切らない</summary>
        public const float GlitchTail = 0.10f;
        /// <summary>挿す音の大きさ</summary>
        public const float PlugVolume = 0.55f;
        /// <summary>データが飛ぶ音の大きさ。挿す音の下に薄く敷く</summary>
        public const float GlitchVolume = 0.32f;

        AudioSource glitch;
        float clock;
        float life;

        /// <summary>
        /// 鳴らす。どちらの音が無くても、ある方だけ鳴らす。エディタで撮る時など再生中でなければ何もしない
        /// </summary>
        public static void Play(AudioClip plug, AudioClip glitchClip)
        {
            if (!Application.isPlaying || (plug == null && glitchClip == null)) return;
            var go = new GameObject("DiveSound");
            DontDestroyOnLoad(go);
            var self = go.AddComponent<DiveSound>();
            if (plug != null)
            {
                var a = self.Source(PlugVolume);
                a.PlayOneShot(plug);
                self.life = Mathf.Max(self.life, plug.length);
            }
            if (glitchClip != null)
            {
                self.glitch = self.Source(GlitchVolume);
                self.glitch.clip = glitchClip;
                self.glitch.Play();
                self.life = Mathf.Max(self.life, Mathf.Min(glitchClip.length, GlitchSeconds));
            }
            self.life += 0.05f;
        }

        /// <summary>頭の尻の大きさ。t は鳴らし始めてからの秒。GlitchSeconds − GlitchTail から 0 へ下げ、GlitchSeconds で 0</summary>
        public static float GlitchGain(float t)
        {
            if (t <= GlitchSeconds - GlitchTail) return 1f;
            if (t >= GlitchSeconds) return 0f;
            return (GlitchSeconds - t) / GlitchTail;
        }

        AudioSource Source(float volume)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = false;
            a.spatialBlend = 0f;
            a.volume = volume;
            return a;
        }

        void Update()
        {
            clock += Time.unscaledDeltaTime;
            if (glitch != null)
            {
                glitch.volume = GlitchVolume * GlitchGain(clock);
                if (clock >= GlitchSeconds && glitch.isPlaying) glitch.Stop();
            }
            if (clock >= life) Destroy(gameObject);
        }
    }
}
