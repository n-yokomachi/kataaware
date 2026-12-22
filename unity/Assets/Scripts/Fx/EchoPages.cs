using UnityEngine;

namespace HalfAware
{
    /// <summary>テーブルの独白の間の霞の濃さ。<see cref="MemoryEcho"/>が使う</summary>
    public static class EchoPages
    {
        /// <summary>
        /// pages枚のうちpage枚目（0から）の濃さ。1ページ目のfirstから最後のページのlastまで直線で変える。
        /// 1枚しか無ければそれが最後のページなのでlast。ページを出していなければ0
        /// </summary>
        public static float Level(int page, int pages, float first, float last)
        {
            if (page < 0 || pages <= 0) return 0f;
            if (pages == 1) return last;
            return Mathf.Lerp(first, last, page / (float)(pages - 1));
        }

        /// <summary>fromからtoへseconds秒かけてなめらかに近づける途中の濃さ。elapsedは変え始めてからの秒</summary>
        public static float Blend(float from, float to, float elapsed, float seconds)
        {
            if (seconds <= 0f) return to;
            return Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / seconds));
        }
    }
}
