using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 走る車を次々に照らす灯りの計算。<see cref="LampSweep"/> が使う。
    ///
    /// 影つきの灯りは列ごとに一つしか置かない。道の灯りは何本も流れてくるので、
    /// 一つの灯りを、そのとき一番強く届く道の灯りへ順に付け替える。
    /// 付け替わる瞬間に明るさが飛ばないよう、次の灯りが追い付くにつれて弱め、並んだところで 0 にする
    /// </summary>
    public static class SweepShare
    {
        /// <summary>灯りが届く前後の距離のうち、弱まり始めるまでの割合</summary>
        const float Full = 0.55f;

        /// <summary>前後の距離による弱まり。車の真横から reach までで 1 から 0 へ落ちる</summary>
        public static float Fade(float ahead, float reach)
        {
            if (reach <= 0f) return 0f;
            var t = Mathf.InverseLerp(reach * Full, reach, Mathf.Abs(ahead));
            return 1f - t * t * (3f - 2f * t);
        }

        /// <summary>
        /// 前照灯のように向きのある灯りの、車へ向く割合。lobe が 0 なら全方向へ同じ強さで出る。
        /// 大きいほど細く、すれ違うと急に消える
        /// </summary>
        public static float Lobe(Vector3 forward, Vector3 toCar, float lobe)
        {
            if (lobe <= 0f) return 1f;
            var c = Vector3.Dot(forward.normalized, toCar.normalized);
            return c <= 0f ? 0f : Mathf.Pow(c, lobe);
        }

        /// <summary>一番強い灯りと次の灯りから、付け替えの割合を出す。並んだところで 0、離れているほど 1</summary>
        public static float Share(float best, float second)
        {
            if (best <= 0f) return 0f;
            return Mathf.Clamp01(1f - Mathf.Max(second, 0f) / best);
        }

        /// <summary>
        /// 車内へ入る割合。前から来る灯りは風防を抜けて計器盤と膝まで届き、
        /// 真横を過ぎる灯りは窓の高さのぶんだけ入り、後ろへ抜けた灯りは屋根が遮る
        /// </summary>
        public static float Enter(float ahead)
        {
            var t = Mathf.InverseLerp(0.5f, 5f, ahead);
            var front = t * t * (3f - 2f * t);
            var side = 0.35f * Mathf.Exp(-(ahead / 2.2f) * (ahead / 2.2f));
            return Mathf.Clamp01(front + side);
        }

        /// <summary>球（中心までの距離と半径）がちょうど収まる円錐の開き。度</summary>
        public static float Cone(float distance, float radius)
        {
            var d = Mathf.Max(distance, radius * 1.05f);
            return 2f * Mathf.Asin(radius / d) * Mathf.Rad2Deg;
        }
    }
}
