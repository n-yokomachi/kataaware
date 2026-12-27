using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面 2 の露店で、買い手に渡すチップを卓から選ぶ所の計算（<see cref="AlleyDirector"/>）。
    /// 目を向けたチップを少し持ち上げて案内に札を出し、合うチップで押すと買い手の方へ差し出す。
    /// 違うチップで押すと、差し出しかけて卓へ戻す
    /// </summary>
    public static class ChipPick
    {
        /// <summary>
        /// 目の向きからこの角の内にあるチップを、目を向けたチップとする。度。
        /// 売り手の目からは隣のチップが 4.1 度ほど離れて見え、1 枚抜けた間は 8.1 度ほどになる。その間を見ていても近い方が選ばれ、
        /// 卓の外や買い手の顔を見ている時は選ばれない
        /// </summary>
        public const float Within = 5f;

        /// <summary>目を向けたチップを卓から持ち上げる高さ。m</summary>
        public const float Lift = 0.022f;
        /// <summary>持ち上げる・下ろすのにかける秒</summary>
        public const float LiftSeconds = 0.14f;
        /// <summary>渡すチップを買い手の方へ押し出す距離。m。卓の買い手の側の縁の内に収まる</summary>
        public const float Offer = 0.10f;
        /// <summary>押し出すのにかける秒</summary>
        public const float OfferSeconds = 0.4f;

        /// <summary>違うチップを差し出しかける距離。m。合うチップを押し出す距離の半分</summary>
        public const float RefuseOut = 0.05f;
        /// <summary>違うチップを差し出しかけるのにかける秒</summary>
        public const float RefuseOutSeconds = 0.14f;
        /// <summary>差し出しかけた所で止める秒。買い手が受け取らないのを見る間</summary>
        public const float RefuseHold = 0.16f;
        /// <summary>元の所へ引いて卓へ下ろすのにかける秒</summary>
        public const float RefuseBackSeconds = 0.2f;
        /// <summary>卓へ下ろしたまま置く秒。目を向けたままでも、この間は持ち上げ直さない。置いた事が見える</summary>
        public const float RefuseRest = 0.25f;
        /// <summary>違うチップを押してから、持ち上げ直せるようになるまでの秒</summary>
        public const float RefuseSeconds = RefuseOutSeconds + RefuseHold + RefuseBackSeconds + RefuseRest;

        /// <summary>
        /// 目 eye が forward を向いている時に、目を向けているチップの番号。spots はチップの置いてある所、shown は卓に出ているか。
        /// 向きから within 度の内でいちばん近い物。無ければ -1
        /// </summary>
        public static int Aimed(Vector3 eye, Vector3 forward, IReadOnlyList<Vector3> spots, IReadOnlyList<bool> shown, float within)
        {
            var best = -1;
            var nearest = within;
            for (var i = 0; i < spots.Count; i++)
            {
                if (!shown[i]) continue;
                var angle = Vector3.Angle(forward, spots[i] - eye);
                if (angle > nearest) continue;
                nearest = angle;
                best = i;
            }
            return best;
        }

        /// <summary>卓に出ているチップの置いてある所の真ん中。選び始める時に目を落とす所。1 枚も出ていなければ fallback</summary>
        public static Vector3 Middle(IReadOnlyList<Vector3> spots, IReadOnlyList<bool> shown, Vector3 fallback)
        {
            var sum = Vector3.zero;
            var count = 0;
            for (var i = 0; i < spots.Count; i++)
            {
                if (!shown[i]) continue;
                sum += spots[i];
                count++;
            }
            return count > 0 ? sum / count : fallback;
        }

        /// <summary>
        /// 渡すチップを差し出し始めて t 秒の時の置き場所。rest は卓の上の元の所、lifted は押した時の持ち上がり（0〜1）、toward は買い手の方（水平の単位の向き）。
        /// 持ち上がった所から、買い手の方へ <see cref="Offer"/> だけ出た卓の上へ下ろす
        /// </summary>
        public static Vector3 Offered(Vector3 rest, float lifted, Vector3 toward, float t)
        {
            var k = Gaze.Ease(OfferSeconds > 0f ? t / OfferSeconds : 1f);
            return rest + toward * (Offer * k) + Vector3.up * (Lift * Gaze.Ease(lifted) * (1f - k));
        }

        /// <summary>
        /// 違うチップを押して t 秒の時の置き場所。rest は卓の上の元の所、lifted は押した時の持ち上がり（0〜1）、toward は買い手の方（水平の単位の向き）。
        /// 持ち上げきりながら買い手の方へ <see cref="RefuseOut"/> だけ出て止まり、元の所へ引いて卓へ下ろす。
        /// 持ち上がる前に押した時も、出る間に <see cref="Lift"/> まで上がる（卓の上を滑らせない）。
        /// 合うチップと同じ動き出しで、買い手が受け取らずに戻ってくる形にする。<see cref="RefuseSeconds"/> を過ぎるまでは卓の上
        /// </summary>
        public static Vector3 Refused(Vector3 rest, float lifted, Vector3 toward, float t)
        {
            if (t < RefuseOutSeconds + RefuseHold)
            {
                var k = Gaze.Ease(RefuseOutSeconds > 0f ? t / RefuseOutSeconds : 1f);
                return rest + toward * (RefuseOut * k) + Vector3.up * (Lift * Mathf.Lerp(Gaze.Ease(lifted), 1f, k));
            }
            var back = Gaze.Ease(RefuseBackSeconds > 0f ? (t - RefuseOutSeconds - RefuseHold) / RefuseBackSeconds : 1f);
            return rest + (toward * RefuseOut + Vector3.up * Lift) * (1f - back);
        }
    }
}
