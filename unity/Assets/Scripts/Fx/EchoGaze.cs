using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 対象1つを見つめている状態。角度の内外と時間から反応するかを出す。<see cref="MemoryEcho"/>が使う。
    /// <see cref="Step"/>が次の状態を返す。既定値はまだ一度も見つめていない状態
    /// </summary>
    public readonly struct EchoGaze
    {
        /// <summary>続けて見つめている秒</summary>
        public readonly float Held;
        /// <summary>次に反応できるまでの残りの秒</summary>
        public readonly float Rest;
        /// <summary>今回見つめている間にもう反応したか。目を離すとfalseに戻る</summary>
        public readonly bool Spent;
        /// <summary>この一歩で反応したか。反応した一歩だけtrue</summary>
        public readonly bool Fired;

        EchoGaze(float held, float rest, bool spent, bool fired)
        {
            Held = held;
            Rest = rest;
            Spent = spent;
            Fired = fired;
        }

        /// <summary>
        /// dt秒進める。insideは対象が見つめる範囲の内にあるか。
        /// dwell秒続けて内にあれば反応する。その後cooldown秒は反応しない。見つめ続けても目を離すまで繰り返さない
        /// </summary>
        public EchoGaze Step(bool inside, float dt, float dwell, float cooldown)
        {
            var rest = Mathf.Max(0f, Rest - dt);
            if (!inside) return new EchoGaze(0f, rest, false, false);
            var held = Held + dt;
            if (Spent || held < dwell || rest > 0f) return new EchoGaze(held, rest, Spent, false);
            return new EchoGaze(held, Mathf.Max(0f, cooldown), true, true);
        }
    }
}
