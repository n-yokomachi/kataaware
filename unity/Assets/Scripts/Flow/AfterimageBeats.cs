using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// さっきまで見ていた記憶の景色が場面1の冒頭で目に残っている間の段取り。
    /// 原作の冒頭の「さっきまで見ていた見知らぬ地の光景が徐々にその色彩を失っていき、反対に見慣れた自分の部屋の様子が鮮明に見えてくる」を絵にする。
    ///
    /// 瞬きの秒（<see cref="WakeBlink"/>）は変えない。景色を出すのは2度だけ。
    /// - 開きかけて閉じるまでの間。記憶の霞と一緒に色の付いた景色を見せる
    /// - 明け始めてからしばらくの間。色の抜けた景色を薄く重ねて部屋が見えてくるのに合わせて消す
    ///
    /// 色は開きかけ始めた時から景色が消えきる時まで同じ速さで抜く。
    /// 秒は冒頭から数える（<see cref="WakeBlink.Level"/>と同じ）
    /// </summary>
    public readonly struct AfterimageBeats
    {
        /// <summary>開きかけて止まった時の景色の濃さの既定</summary>
        public const float DefaultPeak = 0.6f;
        /// <summary>明け始めてから重ねる景色の濃さの上限の既定</summary>
        public const float DefaultGhost = 0.25f;
        /// <summary>明け始めてから景色が消えきるまでの秒の既定</summary>
        public const float DefaultGhostSeconds = 2f;

        /// <summary>明け始めてから景色がいちばん濃くなるまでの割合。残りの時間で消す</summary>
        const float GhostRise = 0.45f;

        /// <summary>冒頭の黒と瞬きの間合い</summary>
        public readonly WakeBlink Blink;
        /// <summary>開きかけて止まった時の景色の濃さ。0から1</summary>
        public readonly float Peak;
        /// <summary>明け始めてから重ねる景色の濃さの上限。0から1。0で重ねない</summary>
        public readonly float Ghost;
        /// <summary>明け始めてから景色が消えきるまでの秒。明けきるまでの秒より長くはしない</summary>
        public readonly float GhostSeconds;

        public AfterimageBeats(WakeBlink blink, float peak, float ghost, float ghostSeconds)
        {
            Blink = blink;
            Peak = Mathf.Clamp01(peak);
            Ghost = Mathf.Clamp01(ghost);
            GhostSeconds = Mathf.Clamp(ghostSeconds, 0f, blink.Open);
        }

        /// <summary>景色が消えきる時刻</summary>
        public float End { get { return Blink.OpenAt + (Ghost > 0f ? GhostSeconds : 0f); } }

        /// <summary>
        /// t秒目の景色の濃さ。0で見えない。
        /// 開きかけて閉じるまでは瞬きと同じ秒で上げて保って戻す。明け始めてからは上げてすぐ戻す
        /// </summary>
        public float Alpha(float t)
        {
            if (t < Blink.OpenAt) return new EchoPulse(Peak, Blink.Peek, Blink.Hold, Blink.Shut).At(t - Blink.PeekAt);
            var rise = GhostSeconds * GhostRise;
            return new EchoPulse(Ghost, rise, 0f, GhostSeconds - rise).At(t - Blink.OpenAt);
        }

        /// <summary>t秒目に景色に残っている色。1で元の色。0で灰色</summary>
        public float Colour(float t)
        {
            var span = End - Blink.PeekAt;
            if (span <= 0f) return t < Blink.PeekAt ? 1f : 0f;
            return 1f - Mathf.Clamp01((t - Blink.PeekAt) / span);
        }

        /// <summary>
        /// t秒目の記憶の霞の濃さ。開きかけて閉じるまでの間は景色の濃さに合わせて出す。
        /// 明け始めてからは出さない。そこから見えてくるのは自分の部屋である
        /// </summary>
        public float Haze(float t)
        {
            if (Peak <= 0f || t >= Blink.OpenAt) return 0f;
            return Mathf.Clamp01(Alpha(t) / Peak);
        }
    }
}
