using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// シーンのファイルに入れずに Resources から読む音の素材と大きさ。鳴らす側が名前で読む（<see cref="Load"/>）。
    /// 音源は鳴らす側が実行時に作るか、手持ちの物で鳴らす。
    ///
    /// 場面8が2つ使う。ガレージの空気の音（<see cref="DriveSound.AirCue"/>）と、朝の道で窓を開けた時に吸う息（<see cref="DriveSound.InhaleCue"/>）
    /// </summary>
    public sealed class SoundCue : ScriptableObject
    {
        [Tooltip("鳴らす素材")]
        public AudioClip clip;
        [Tooltip("大きさ")]
        [Range(0f, 1f)] public float volume = 0.25f;

        /// <summary>Resources から名前で読む。無ければ null</summary>
        public static SoundCue Load(string name)
        {
            return Resources.Load<SoundCue>(name);
        }
    }
}
