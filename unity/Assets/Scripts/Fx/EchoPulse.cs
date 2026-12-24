using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// パルス1つ。0から<see cref="Peak"/>まで上げて保ってから0へ戻す。霞の濃さ（<see cref="MemoryEcho"/>）と照合の後の環境音の引き（<see cref="DiveMatch"/>）が使う。
    /// 上げる所と戻す所は始めと終わりで速さが急に変わらないようになめらかにつなぐ
    /// </summary>
    public readonly struct EchoPulse
    {
        /// <summary>いちばん濃い所の濃さ</summary>
        public readonly float Peak;
        /// <summary>上げる秒</summary>
        public readonly float Rise;
        /// <summary>保つ秒</summary>
        public readonly float Hold;
        /// <summary>戻す秒</summary>
        public readonly float Fall;

        public EchoPulse(float peak, float rise, float hold, float fall)
        {
            Peak = Mathf.Clamp01(peak);
            Rise = Mathf.Max(0f, rise);
            Hold = Mathf.Max(0f, hold);
            Fall = Mathf.Max(0f, fall);
        }

        /// <summary>パルスの全体の秒</summary>
        public float Length { get { return Rise + Hold + Fall; } }

        /// <summary>始まりからseconds秒の濃さ。始まる前と終わった後は0</summary>
        public float At(float seconds)
        {
            if (seconds < 0f || seconds >= Length) return 0f;
            if (seconds < Rise) return Peak * Mathf.SmoothStep(0f, 1f, seconds / Rise);
            var past = seconds - Rise - Hold;
            if (past <= 0f) return Peak;
            return Peak * (1f - Mathf.SmoothStep(0f, 1f, past / Fall));
        }
    }
}
