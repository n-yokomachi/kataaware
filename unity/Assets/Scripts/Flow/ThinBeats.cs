using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面10で片割れが場面6の記憶の切れた距離を越えた時の音の段取り。音を細くして0のままおいてから元へ戻す。
    /// 越えてからの秒だけで決まる計算を持つ。音源へは<see cref="ReunionDirector"/>が渡す
    /// </summary>
    public readonly struct ThinBeats
    {
        readonly float thin;
        readonly float hold;
        readonly float back;

        /// <summary>細くする秒、0のままおく秒、元へ戻す秒。負の値は0として扱う</summary>
        public ThinBeats(float thin, float hold, float back)
        {
            this.thin = Mathf.Max(0f, thin);
            this.hold = Mathf.Max(0f, hold);
            this.back = Mathf.Max(0f, back);
        }

        /// <summary>元の大きさに戻りきる秒</summary>
        public float End { get { return thin + hold + back; } }

        /// <summary>越えてからt秒での音の割合。1が元の大きさで0が無音</summary>
        public float Level(float t)
        {
            if (t < 0f || t >= End) return 1f;
            if (t < thin) return 1f - t / thin;
            t -= thin;
            if (t < hold || back <= 0f) return 0f;
            return Mathf.Clamp01((t - hold) / back);
        }
    }
}
