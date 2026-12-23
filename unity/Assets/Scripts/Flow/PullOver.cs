using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面8の仮眠の前に車が路肩へ動いて停まる所の時刻表。
    /// 車は速さを落としながら路肩へ動く。停まった所でエンジンが止まる。少し置いた後に瞼（<see cref="NapBlink"/>）へ渡す。
    ///
    /// 秒は速さを落とし始めた時から数える。速さと左右の位置は割合で返す。帯の速さと路肩までの幅は呼ぶ側が掛ける
    /// </summary>
    public readonly struct PullOver
    {
        /// <summary>路肩へ動ききるまでの秒が停まるまでの秒に占める割合。停まる手前では真っ直ぐ進んでいる</summary>
        public const float ShiftShare = 0.65f;

        /// <summary>速さを落とし始めてから停まるまでの秒</summary>
        public readonly float Slow;
        /// <summary>停まってからエンジンが止まりきるまでの秒</summary>
        public readonly float Kill;
        /// <summary>停まってから瞼が落ち始めるまでの秒</summary>
        public readonly float Doze;

        public PullOver(float slow, float kill, float doze)
        {
            Slow = Mathf.Max(0f, slow);
            Kill = Mathf.Max(0f, kill);
            Doze = Mathf.Max(0f, doze);
        }

        /// <summary>路肩へ動ききる時刻</summary>
        public float ShiftedAt => Slow * ShiftShare;

        /// <summary>停まる時刻。ハンドブレーキを引く</summary>
        public float StopAt => Slow;

        /// <summary>瞼が落ち始める時刻</summary>
        public float LidsAt => Slow + Doze;

        /// <summary>t 秒目の速さ。帯の速さに対する割合で返す。1から0へ下がる。始まりと停まる所の両方をなだらかにする</summary>
        public float Speed(float t)
        {
            return 1f - WakeBlink.Ease(t, Slow);
        }

        /// <summary>t 秒目の減速の強さ。1秒あたりに落ちる速さを帯の速さに対する割合で返す。停まった後は0</summary>
        public float Braking(float t)
        {
            return Slope(t, Slow);
        }

        /// <summary>t 秒目に路肩へ動いた量。路肩までの幅に対する割合で返す。0から1</summary>
        public float Side(float t)
        {
            return WakeBlink.Ease(t, ShiftedAt);
        }

        /// <summary>t 秒目に路肩へ動いていく速さ。1秒あたりの量を路肩までの幅に対する割合で返す。動ききった後は0</summary>
        public float Sliding(float t)
        {
            return Slope(t, ShiftedAt);
        }

        /// <summary>t 秒目のエンジンの回り方。停まるまでは1。そこから <see cref="Kill"/> 秒で0へ下がる</summary>
        public float Engine(float t)
        {
            if (t < Slow) return 1f;
            return 1f - WakeBlink.Ease(t - Slow, Kill);
        }

        /// <summary><see cref="WakeBlink.Ease"/> の傾き。0から seconds 秒の間だけ値がある。真ん中で 1.5 ÷ seconds になる</summary>
        static float Slope(float t, float seconds)
        {
            if (seconds <= 0f || t <= 0f || t >= seconds) return 0f;
            var k = t / seconds;
            return 6f * k * (1f - k) / seconds;
        }
    }
}
