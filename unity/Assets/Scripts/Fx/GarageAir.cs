using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面8のガレージの空気の音の素材と大きさ（Resources/GarageAir.asset）。
    /// ガレージにはほかに環境の音が無いので、これが無いと足音と戸の音の合間が無音になる。
    /// 自室の空気の音と同じ素材（RoomTone.wav）を自室より小さく流し続ける。
    /// 鳴らすのは <see cref="DriveSound.Air"/>。音源は実行時に作る。シーンのファイルには入れない
    /// </summary>
    public sealed class GarageAir : ScriptableObject
    {
        /// <summary>Resources からの名前</summary>
        public const string Path = "GarageAir";

        [Tooltip("空気の音。輪で鳴らす")]
        public AudioClip clip;
        [Tooltip("大きさ。自室（RoomTone.DefaultVolume）より小さくして戸やエンジンの音に隠れる大きさにする")]
        [Range(0f, 1f)] public float volume = 0.25f;
    }
}
