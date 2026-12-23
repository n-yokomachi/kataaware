namespace HalfAware
{
    /// <summary>場面8で仮眠から覚めた後の今の段</summary>
    public enum ColdStartBeat
    {
        /// <summary>この段取りの外。エンジンは掛かっていて仮眠の段も済んでいる</summary>
        Off,
        /// <summary>車は停まっていてエンジンは止まっている。アクセルを待っている</summary>
        Parked,
        /// <summary>鍵を回している。エンジンが掛かるまで車は動かない</summary>
        Cranking,
        /// <summary>エンジンが掛かった。走り出して仮眠の段を出す所を待っている</summary>
        Away,
    }

    /// <summary>
    /// 場面8で仮眠から覚めた後の段取り。停まった車でアクセルを踏むと鍵を回す。エンジンが掛かった後に車を動かせる。
    /// 走り出して少し進んだ所で仮眠の段を出す。
    ///
    /// 音と文が出るのは <see cref="TakeKey"/> と <see cref="TakeCatch"/> と <see cref="TakeLine"/> がtrueを返した一度だけ。
    /// 音を鳴らすのと文を出すのは呼ぶ側（<see cref="DriveDirector"/>）。
    ///
    /// テストで丸ごと確認するために <see cref="ArrivalClock"/> と同じくMonoBehaviourの外に出してある
    /// </summary>
    public sealed class ColdStart
    {
        /// <summary>鍵を回し始めてからの秒</summary>
        float cranked;

        public ColdStartBeat Beat { get; private set; }

        /// <summary>車をまだ動かせないか。エンジンが掛かるまでtrue</summary>
        public bool Stalled { get { return Beat == ColdStartBeat.Parked || Beat == ColdStartBeat.Cranking; } }

        /// <summary>仮眠から覚めた所へ置く。車は停まっていてエンジンは止まっている</summary>
        public void Park()
        {
            Beat = ColdStartBeat.Parked;
            cranked = 0f;
        }

        /// <summary>この段取りの外へ戻す。走っている所から始まる帯で呼ぶ</summary>
        public void Reset()
        {
            Beat = ColdStartBeat.Off;
            cranked = 0f;
        }

        /// <summary>
        /// アクセルを読む。停まっている間に pedal が dead 以上になったフレームだけtrueを返して鍵を回す段へ移る。
        /// ブレーキ（負の値）では移らない
        /// </summary>
        public bool TakeKey(float pedal, float dead)
        {
            if (Beat != ColdStartBeat.Parked || pedal < dead) return false;
            Beat = ColdStartBeat.Cranking;
            cranked = 0f;
            return true;
        }

        /// <summary>
        /// 鍵を回している時を dt 秒進める。回し始めてから seconds 秒たったフレームだけtrueを返してエンジンが掛かった段へ移る。
        /// 回し始めた後はアクセルを離しても掛かる
        /// </summary>
        public bool TakeCatch(float dt, float seconds)
        {
            if (Beat != ColdStartBeat.Cranking) return false;
            cranked += dt;
            if (cranked < seconds) return false;
            Beat = ColdStartBeat.Away;
            return true;
        }

        /// <summary>
        /// 走った距離を読む。エンジンが掛かってから travelled が after 以上になったフレームだけtrueを返して段取りを終える。
        /// travelled は景色を入れ替えた所から測った距離
        /// </summary>
        public bool TakeLine(float travelled, float after)
        {
            if (Beat != ColdStartBeat.Away || travelled < after) return false;
            Beat = ColdStartBeat.Off;
            return true;
        }
    }
}
