using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 押している間だけ吸う一服（場面5と場面7）の秒数の計算。吸う長さの丸め、吐く長さ、音量の下げ方、吸った合計から決める眩暈の濃さを持つ。
    /// 進めるのは <see cref="Cigarette"/>。押しているかを読むのは <see cref="SmokeInput"/>。
    /// 場面1と場面8の一服は <see cref="SmokeBeats"/> の時刻表で進むのでここの値を使わない
    /// </summary>
    public static class SmokeHold
    {
        /// <summary>押してから吸い始めるまで。秒。右手が煙草を口元へ運ぶ間（<see cref="SmokeArm.Carry.raise"/>）で、9割ほど上がった所で吸う音が始まる</summary>
        public const float Lift = 0.35f;
        /// <summary>一口の最短。秒。これより早く離してもここまでは吸い続ける</summary>
        public const float ShortestDrag = 0.8f;
        /// <summary>一口の最長。秒。吸う音の長さと同じ</summary>
        public const float LongestDrag = SmokeBeats.DragSeconds;
        /// <summary>最短の一口を吐く長さ。秒</summary>
        public const float ShortestBlow = 1.4f;
        /// <summary>吐き終わってから次を吸えるようになるまで。秒</summary>
        public const float Gap = 0.3f;
        /// <summary>吸う音を途中で止める時に音量を0まで下げる秒</summary>
        public const float DragFade = 0.12f;
        /// <summary>吐く音を短く切る時に最後の何秒で音量を0まで下げるか</summary>
        public const float BlowFade = 0.3f;

        /// <summary>吸える間に出す案内。対象の名前の後ろに長押しと付ける</summary>
        public static readonly string Prompt = HudView.Prompt("煙草をふかす") + "（長押し）";

        /// <summary>held秒押した一口で吸う長さ</summary>
        public static float DragLength(float held)
        {
            return Mathf.Clamp(held, ShortestDrag, LongestDrag);
        }

        /// <summary>drag秒吸った後に吐く長さ。最短なら <see cref="ShortestBlow"/> で最長なら <see cref="SmokeBeats.BlowSeconds"/></summary>
        public static float BlowLength(float drag)
        {
            return Mathf.Lerp(ShortestBlow, SmokeBeats.BlowSeconds, Mathf.InverseLerp(ShortestDrag, LongestDrag, drag));
        }

        /// <summary>吸う音を止め始めてから t 秒の音量の割合</summary>
        public static float DragGain(float t)
        {
            return 1f - Mathf.Clamp01(t / DragFade);
        }

        /// <summary>length秒だけ吐く時に吐き始めてからt秒の音量の割合。最長まで吐く時は音源の終わりまで下げない</summary>
        public static float BlowGain(float t, float length)
        {
            if (length >= SmokeBeats.BlowSeconds) return 1f;
            return Mathf.Clamp01((length - t) / BlowFade);
        }

        /// <summary>眩暈が消えるまでに吸う長さの合計。puffs は最長の一口で数えた口数</summary>
        public static float Need(float puffs)
        {
            return Mathf.Max(0f, puffs) * LongestDrag;
        }

        /// <summary>
        /// 合計drawn秒で必要な長さneedに届いたか。合計は毎フレーム加えていく。最長の一口を重ねても誤差で届かないことがないように少し手前から真にする
        /// </summary>
        public static bool Enough(float drawn, float need)
        {
            return drawn >= need - 0.001f;
        }

        /// <summary>合計drawn秒まで吸った時の眩暈の濃さ。depthからdepth×floorまで合計に比例して下がってそこで止まる</summary>
        public static float Daze(float depth, float floor, float drawn, float need)
        {
            var share = need > 0f ? Mathf.Clamp01(drawn / need) : 1f;
            return depth * Mathf.Lerp(1f, floor, share);
        }

        /// <summary>押し続けた時に吸い始めてから最後の一口を吐き終わるまでの長さ。秒</summary>
        public static float Span(float puffs)
        {
            var n = Mathf.Max(1, Mathf.CeilToInt(puffs - 0.001f));
            return n * (Lift + LongestDrag + SmokeBeats.HoldSeconds + SmokeBeats.BlowSeconds) + (n - 1) * Gap;
        }
    }
}
