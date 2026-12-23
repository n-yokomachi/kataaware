using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面4の会話で、いまの行を次へ送る時を決める時計。
    ///
    /// 初めて読む行はEで送る。別の記憶でもう読んだ行は、出しておく秒が尽きると次へ進む。Eを押せばすぐ進む。
    ///
    /// **行が流れて替わった直後のEは受けない。** 流れる行を早く送ろうとして押したEが少し遅れると、
    /// 替わったばかりのまだ読んでいない行を送ってしまう
    /// </summary>
    public class DiveSkim
    {
        float left;
        float guard;

        /// <summary>流している行の残りの秒。Eで送る行なら0</summary>
        public float Left { get { return left; } }

        /// <summary>行を出した。seconds が正なら、その秒で流れる行。0以下ならEで送る行</summary>
        public void Show(float seconds)
        {
            left = Mathf.Max(0f, seconds);
        }

        /// <summary>会話を閉じた。流す秒もEを受けない秒も残さない</summary>
        public void Clear()
        {
            left = 0f;
            guard = 0f;
        }

        /// <summary>
        /// 1フレーム分。いまの行を次へ送るなら true。press はこのフレームに押したE、
        /// hold は行が流れて替わった後にEを受けない秒
        /// </summary>
        public bool Tick(float dt, bool press, float hold)
        {
            guard = Mathf.Max(0f, guard - dt);
            if (left > 0f)
            {
                left -= dt;
                if (left <= 0f)
                {
                    left = 0f;
                    guard = hold;
                    return true;
                }
            }
            return press && guard <= 0f;
        }
    }
}
