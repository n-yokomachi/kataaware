using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面4の照合の進み。その記憶にいる人の全員の名が右上の並びに入ると始まる。
    ///
    /// 端末は名を並びの頭から1つずつ利用者と照合する。全部の名を通ると利用者の行で止まって結果（<see cref="DivePeople.NoMatch"/>）が出る。
    /// 主人公は誰かの記憶に自分の姿を探している。この記憶にも自分は居なかった事を独白を使わずに端末の表示で見せる。
    /// 結果が出た瞬間に場所の環境音を少し引く（<see cref="Gain"/>）。
    ///
    /// ここは時計だけを持つ。右上の字は <see cref="DivePeople.Caption"/> が <see cref="At"/> と <see cref="Told"/> から組む。環境音は <see cref="DiveDirector"/> が <see cref="Gain"/> を掛ける
    /// </summary>
    public sealed class DiveMatch
    {
        /// <summary>全員の名が入ってから照合が始まるまでの秒</summary>
        public const float Settle = 0.9f;
        /// <summary>名1つを照合する秒</summary>
        public const float PerName = 0.45f;
        /// <summary>利用者の行で止まってから結果が出るまでの秒</summary>
        public const float OnUser = 1.1f;
        /// <summary>結果が出た時に環境音を引く先の割合、引く秒、戻す秒</summary>
        public const float HushTo = 0.35f, HushIn = 0.3f, HushOut = 2.2f;

        /// <summary>照合を1つ終えるごとに次の照合が速くなる分と、速さの上限。初めの速さに対する倍率</summary>
        public const float PaceStep = 0.25f, PaceMost = 3f;

        /// <summary>
        /// 照合の時計の速さ。done はもう終えた照合の数。初めの照合は1で、終えるたびに <see cref="PaceStep"/> ずつ速くなって <see cref="PaceMost"/> で止まる。
        /// 同じ見せ方が続くと見なくなるので、回を重ねた照合は短く済ませる。<see cref="Tick"/> へ渡す秒に掛ける
        /// </summary>
        public static float Pace(int done)
        {
            return Mathf.Min(PaceMost, 1f + PaceStep * Mathf.Max(0, done));
        }

        /// <summary>結果が出た時の環境音の引き。引く深さ、引く秒、保つ秒、戻す秒</summary>
        static readonly EchoPulse Dip = new EchoPulse(1f - HushTo, HushIn, 0f, HushOut);

        int count;
        float clock;
        bool told;
        /// <summary>結果が出てからの秒。環境音を引いて戻す間だけ0以上</summary>
        float since = -1f;

        /// <summary>照合の途中か。始まる前の待ちも含む</summary>
        public bool Running { get { return count > 0 && !told; } }

        /// <summary>結果が出たか</summary>
        public bool Told { get { return told; } }

        /// <summary>始めてから結果が出るまでの秒</summary>
        public float Total { get { return Settle + count * PerName + OnUser; } }

        /// <summary>
        /// 今照合している人の番号。始まる前の待ちの間、結果が出た後、照合していない時は-1。全部の名を通って利用者の行にいる間は人数と同じ数
        /// </summary>
        public int At
        {
            get
            {
                if (!Running || clock < Settle) return -1;
                return Mathf.Min(count, Mathf.FloorToInt((clock - Settle) / PerName));
            }
        }

        /// <summary>環境音を引いて戻す間か</summary>
        public bool Hushing { get { return since >= 0f; } }

        /// <summary>今の環境音の割合。結果が出た瞬間から引いてゆっくり戻る。それ以外は1</summary>
        public float Gain { get { return Hush(since); } }

        /// <summary>count人の照合を頭から始める</summary>
        public void Begin(int count)
        {
            Reset();
            this.count = Mathf.Max(0, count);
        }

        /// <summary>
        /// 照合していない形へ戻す。別の記憶へ移った時に呼ぶ。環境音の引きも止める。
        /// told をtrueにすると結果が出た形にする。もう照合を終えた記憶へ戻った時に使う
        /// </summary>
        public void Reset(bool told = false)
        {
            count = 0;
            clock = 0f;
            since = -1f;
            this.told = told;
        }

        /// <summary>照合をdt秒進める。結果が出たフレームだけtrueを返す。そこから環境音の時計が動き出す</summary>
        public bool Tick(float dt)
        {
            if (!Running) return false;
            clock += Mathf.Max(0f, dt);
            if (clock < Total) return false;
            told = true;
            since = 0f;
            return true;
        }

        /// <summary>結果が出た後の環境音の時計をdt秒進める。照合と違って会話の間も進める</summary>
        public void Fade(float dt)
        {
            if (since < 0f) return;
            since += Mathf.Max(0f, dt);
            if (since >= Dip.Length) since = -1f;
        }

        /// <summary>結果が出てからsince秒の環境音の割合。負の秒と戻りきった後は1</summary>
        public static float Hush(float since)
        {
            return 1f - Dip.At(since);
        }
    }
}
