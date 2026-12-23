using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面8の夜の高速から朝の道へ替わる所の瞼。仮眠を挟んで夜が明ける。
    /// 瞼が落ちかけ、少し持ち直してから閉じきり、黒のまま置いてからゆっくり開く。景色は黒の真ん中で入れ替える。
    ///
    /// 冒頭の明け（<see cref="WakeBlink"/>）と同じく瞼の形は作らず、画面の黒い層（<see cref="HudView.SetFade"/>）の濃さだけで見せる。
    /// 秒は瞼が落ち始めた時から数える。濃さは1が真っ黒で0が透明
    /// </summary>
    public readonly struct NapBlink
    {
        /// <summary>瞼が落ちかけるのにかける秒</summary>
        public readonly float Droop;
        /// <summary>落ちかけた時の濃さ。0から1</summary>
        public readonly float Heavy;
        /// <summary>持ち直すのにかける秒</summary>
        public readonly float Lift;
        /// <summary>持ち直した時の濃さ。0から <see cref="Heavy"/></summary>
        public readonly float Light;
        /// <summary>閉じきるのにかける秒</summary>
        public readonly float Shut;
        /// <summary>黒のまま置く秒</summary>
        public readonly float Dark;
        /// <summary>開ききるのにかける秒</summary>
        public readonly float Open;

        public NapBlink(float droop, float heavy, float lift, float light, float shut, float dark, float open)
        {
            Droop = Mathf.Max(0f, droop);
            Heavy = Mathf.Clamp01(heavy);
            Lift = Mathf.Max(0f, lift);
            Light = Mathf.Clamp(light, 0f, Heavy);
            Shut = Mathf.Max(0f, shut);
            Dark = Mathf.Max(0f, dark);
            Open = Mathf.Max(0f, open);
        }

        /// <summary>閉じきり始める時刻</summary>
        public float ShutAt => Droop + Lift;

        /// <summary>閉じきる時刻。ここから黒</summary>
        public float DarkAt => ShutAt + Shut;

        /// <summary>景色を入れ替える時刻。黒の真ん中</summary>
        public float SwapAt => DarkAt + Dark * 0.5f;

        /// <summary>開き始める時刻</summary>
        public float OpenAt => DarkAt + Dark;

        /// <summary>開ききる時刻</summary>
        public float Total => OpenAt + Open;

        /// <summary>t 秒目の黒の層の濃さ。1が真っ黒</summary>
        public float Level(float t)
        {
            if (t < Droop) return Mathf.Lerp(0f, Heavy, WakeBlink.Ease(t, Droop));
            if (t < ShutAt) return Mathf.Lerp(Heavy, Light, WakeBlink.Ease(t - Droop, Lift));
            if (t < DarkAt) return Mathf.Lerp(Light, 1f, WakeBlink.Ease(t - ShutAt, Shut));
            if (t < OpenAt) return 1f;
            if (t < Total) return 1f - WakeBlink.Ease(t - OpenAt, Open);
            return 0f;
        }

        /// <summary>
        /// t 秒目に走行音と雨へ掛ける大きさ。1で元のまま、0で消える。
        /// 瞼が閉じきるまでに消し、景色を入れ替えた所から開ききるまでに戻す。入れ替える前の半分の黒は走行音が無い
        /// </summary>
        public float Hear(float t)
        {
            if (t < DarkAt) return 1f - WakeBlink.Ease(t, DarkAt);
            if (t < SwapAt) return 0f;
            if (t < Total) return WakeBlink.Ease(t - SwapAt, Total - SwapAt);
            return 1f;
        }
    }
}
