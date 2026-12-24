using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 道の曲がりの並び。走った距離から道の向きを出す。場面8の朝の道が使う。
    ///
    /// 緩い曲がりを同じ長さと同じ角で繰り返す。向きは右・左・左・右の順に変える。4つ終えると元の向きへ戻る。
    /// 曲がり1つの中では向きをなめらかに変える。曲がりの始めと終わりで曲がりの強さは0になる。
    /// <see cref="Close"/> で繰り返しを終えられる。最後の曲がりも繰り返しの中の1つで位置と形を変えない。終えると最後の曲がりより先の曲がりだけが無くなる。
    ///
    /// 角は度で右が正。距離はm。MonoBehaviour の外に出してあるのはテストで丸ごと確認するため
    /// </summary>
    public sealed class RoadBend
    {
        /// <summary>曲がりを n 個終えた後の道の向き。曲がり1つの角に対する割合。4つで一巡する</summary>
        static readonly int[] Swing = { 0, 1, 0, -1 };

        readonly float first;
        readonly float length;
        readonly float gap;
        readonly float degrees;

        /// <summary>曲がりの数。<see cref="Close"/> を呼ぶまでは終わらない</summary>
        int turns = int.MaxValue;

        /// <summary>
        /// first m走った所から長さ length mの曲がりを繰り返す。曲がりの間に gap mの真っ直ぐな道を挟む。曲がり1つで向きが degrees 度変わる。
        /// length は1 mより短くしない
        /// </summary>
        public RoadBend(float first, float length, float gap, float degrees)
        {
            this.first = Mathf.Max(0f, first);
            this.length = Mathf.Max(1f, length);
            this.gap = Mathf.Max(0f, gap);
            this.degrees = degrees;
        }

        /// <summary>繰り返しを終えたか</summary>
        public bool Closed => turns != int.MaxValue;

        /// <summary>最後の曲がりが終わる距離。その先は真っ直ぐな道が続く。繰り返しを終えていなければ無限大</summary>
        public float End => Closed ? first + (turns - 1) * Pitch + length : float.PositiveInfinity;

        /// <summary>曲がりの始まりから次の曲がりの始まりまで</summary>
        float Pitch => length + gap;

        static int After(int n)
        {
            return Swing[n & 3];
        }

        /// <summary>k 番目の曲がりの向き。右が1で左が-1</summary>
        static int Side(int k)
        {
            return After(k + 1) - After(k);
        }

        /// <summary>距離 d の所が入っている枠の番号。枠は曲がり1つとその後の真っ直ぐな道。最初の曲がりより手前は-1</summary>
        int Slot(float d)
        {
            return d <= first ? -1 : Mathf.FloorToInt((d - first) / Pitch);
        }

        /// <summary>距離 d の所の道の向き。度。走り出した所の向きが0</summary>
        public float Heading(float d)
        {
            var slot = Slot(d);
            if (slot < 0) return 0f;
            if (slot >= turns) return degrees * After(turns);
            return degrees * (After(slot) + Side(slot) * Ease((d - first - slot * Pitch) / length));
        }

        /// <summary>距離 d の所の曲がりの強さ。1m進むと道の向きが変わる角。度/m</summary>
        public float Curve(float d)
        {
            var slot = Slot(d);
            if (slot < 0 || slot >= turns) return 0f;
            return degrees * Side(slot) * Slope((d - first - slot * Pitch) / length) / length;
        }

        /// <summary>
        /// 繰り返しを終える。at は今の距離。終わりが at から lead m以上先にある最初の曲がりを最後の曲がりにする。
        /// 無くなるのは最後の曲がりより先の曲がりだけで、いちばん近くても at から lead と間の真っ直ぐな道の長さを合わせた距離だけ先にある。
        /// 既定の値では103 m先から始まるので、見えている道のいちばん奥が少し動くだけで済む。もう終えていれば何もしない
        /// </summary>
        public void Close(float at, float lead)
        {
            if (Closed) return;
            turns = Mathf.Max(0, Mathf.CeilToInt((at + lead - first - length) / Pitch)) + 1;
        }

        /// <summary>
        /// 距離 to の所の道の横の位置。距離 from の所の道の向きを前として測る。m。右が正。to が from より手前なら後ろの位置を返す。
        /// 前へ進む距離は真っ直ぐな道と同じに数える。道の向きの差の分だけ横へずらす。step mごとに向きを読んで足し合わせる
        /// </summary>
        public float Shift(float from, float to, float step = 2f)
        {
            var span = to - from;
            var n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(span) / Mathf.Max(0.1f, step)));
            var h = span / n;
            var ahead = Heading(from);
            var x = 0f;
            for (var i = 0; i < n; i++) x += Mathf.Tan((Heading(from + (i + 0.5f) * h) - ahead) * Mathf.Deg2Rad) * h;
            return x;
        }

        /// <summary>0から1へなめらかに上がる形。始めと終わりで傾きが0</summary>
        static float Ease(float k)
        {
            k = Mathf.Clamp01(k);
            return k * k * (3f - 2f * k);
        }

        /// <summary><see cref="Ease"/> の傾き。真ん中で1.5</summary>
        static float Slope(float k)
        {
            if (k <= 0f || k >= 1f) return 0f;
            return 6f * k * (1f - k);
        }
    }
}
