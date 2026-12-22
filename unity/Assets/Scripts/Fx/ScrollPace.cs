using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// モニターの文字の流れを止める時と戻す時の速さの倍率（<see cref="TerminalScreen.Pace"/>）。
    /// 倍率は0（停止）から1（元の速さ）。倍率は時間に比例して動かす。速さへ直す時に両端をなだらかにする。
    /// 比例のまま速さにすると止まる瞬間と動き出す瞬間に速さが急に変わり機械が止めたように見える
    /// </summary>
    public static class ScrollPace
    {
        /// <summary>倍率をdt秒の分だけtargetへ近づける。secondsは0から1まで動くのにかける秒。0以下ならその場でtargetにする</summary>
        public static float Step(float now, float target, float seconds, float dt)
        {
            if (seconds <= 0f) return target;
            return Mathf.MoveTowards(now, target, Mathf.Max(0f, dt) / seconds);
        }

        /// <summary>倍率を流す速さに掛ける値へ直す。0と1はそのまま返す。間は両端をなだらかにする</summary>
        public static float Speed(float pace)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pace));
        }
    }
}
