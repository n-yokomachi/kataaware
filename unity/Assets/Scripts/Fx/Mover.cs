using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 記憶の中で人や鳩を一直線に動かす。
    ///
    /// **線は二本まで。** 一本目の終わり（<see cref="To"/>）から二本目の先（<see cref="Next"/>）へ続けて動ける。
    /// 駆け出して戻ってくる人（記憶 9 の孫息子）のため。二本目の秒（<see cref="NextSpan"/>）が 0 なら一本だけ。
    /// 同じ人に Mover を二つ付けると、後から置いた方が先の方の位置を毎フレーム上書きするので、一つにまとめる。
    ///
    /// **自分の時計を持たない。** 記憶の再生位置は DiveDirector が握っていて、
    /// 同じ人へ戻れば頭から流し直すので、ここが Update で数えると主の体とずれる。
    /// 経過秒は外から渡してもらう。
    ///
    /// 位置は Take のローカル。場所ごと動かしても付いてくるようにするため。
    ///
    /// **鳩（<see cref="Pigeon"/>）の線は運ばない。** 同じ物に鳩が付いていれば、渡された秒をそのまま鳩へ回し、
    /// 鳩が線を飛び立ちと降りてくる所の秒と行き先として読んで自分で置く
    /// </summary>
    public sealed class Mover : MonoBehaviour
    {
        // 線はふつう真っすぐ。角を曲がって駆ける人（記憶 1 の娘）だけ、途中で通る点を持つ
        [Tooltip("開始位置。Take からのローカル")]
        [SerializeField] Vector3 from;
        [Tooltip("終了位置。Take からのローカル")]
        [SerializeField] Vector3 to;
        [Tooltip("記憶の頭から数えて、動き出す秒")]
        [SerializeField] float at;
        [Tooltip("動いているあいだの秒")]
        [SerializeField] float span = 1f;
        [Tooltip("端の 0.6 秒だけで速さを上げ下げし、途中は同じ速さで進む。歩く人のため。鳩の飛び立ちのように弾けるものは切る")]
        [SerializeField] bool ease = true;
        [Tooltip("ease より短い端（0.3 秒）で速さを上げ下げし、途中は同じ速さで進む。駆ける人のため。入れると ease は見ない")]
        [SerializeField] bool brisk;
        [Tooltip("一本目の途中で通る所。並びの順。Take からのローカル。角は丸めて通る。空なら真っすぐ")]
        [SerializeField] Vector3[] through = new Vector3[0];
        [Tooltip("二本目の途中で通る所")]
        [SerializeField] Vector3[] nextThrough = new Vector3[0];
        [Tooltip("足元を床へ下ろす。飛ぶものは切る")]
        [SerializeField] bool ground = true;
        [Tooltip("何行目の台詞が出たら動き出すか。-1 なら記憶の時計で動く")]
        [SerializeField] int cue = -1;
        [Tooltip("二本目の線の先。一本目の終わり（to）からここへ。Take からのローカル")]
        [SerializeField] Vector3 next;
        [Tooltip("二本目の線を動き出す秒。一本目と同じ時計で数える")]
        [SerializeField] float nextAt;
        [Tooltip("二本目の線を動いているあいだの秒。0 なら二本目は無い")]
        [SerializeField] float nextSpan;
        [Tooltip("二本目の線を動き出す合図。何行目の台詞が出たら数え始めるか。-1 なら一本目と同じ時計で数える")]
        [SerializeField] int nextCue = -1;
        [Tooltip("動き出す秒で向きを変える。その場で振り向く人のため")]
        [SerializeField] bool turns;
        [Tooltip("動き出す前の向き。度。Take からのローカル")]
        [SerializeField] float yawFrom;
        [Tooltip("動き出してからの向き。度。Take からのローカル")]
        [SerializeField] float yawTo;
        [Tooltip("一本目を歩き終えたら向き直る。歩いた向きのまま止まると、話す相手に背を向ける人のため")]
        [SerializeField] bool settles;
        [Tooltip("一本目を歩き終えてからの向き。度。Take からのローカル")]
        [SerializeField] float yawEnd;
        [Tooltip("二本目を歩き出してからの向き。度。Take からのローカル。向き直る者（settles）で二本目があるときだけ見る")]
        [SerializeField] float yawNext;

        public Vector3 From { get { return from; } }
        public Vector3 To { get { return to; } }
        public float At { get { return at; } }
        public float Span { get { return span; } }
        public Vector3 Next { get { return next; } }
        public float NextAt { get { return nextAt; } }
        public float NextSpan { get { return nextSpan; } }
        /// <summary>動き出す秒で向きを変えるか</summary>
        public bool Turns { get { return turns; } }
        public float YawFrom { get { return yawFrom; } }
        public float YawTo { get { return yawTo; } }
        /// <summary>二本目があるか</summary>
        public bool Returns { get { return nextSpan > 0f; } }
        /// <summary>動き終わる所。二本目があればその先</summary>
        public Vector3 End { get { return Returns ? next : to; } }
        /// <summary>動き終わる秒</summary>
        public float Until { get { return Returns ? Mathf.Max(at + span, nextAt + nextSpan) : at + span; } }

        /// <summary>
        /// 動き出す合図。これだけの行数が出たら動き始める。-1 なら記憶の時計で動く。
        ///
        /// **会話が歩いて進むのに、人だけ秒で動くのはちぐはぐ。** 台詞はプレイヤーが
        /// 点へ入るまで待つのに、娘は記憶が始まって 6 秒で階段を駆け上がっていた。
        /// まだ話しかけられてもいないうちに動き出す人を見て、意図した動きなのかと問われた。
        /// 合図を持つ者は、その行が出てから数え始める
        /// </summary>
        public int Cue { get { return cue; } }

        /// <summary>
        /// 二本目の線の合図。これだけの行数が出たら二本目を数え始める。-1 なら一本目と同じ時計。
        ///
        /// **駆け出す線と戻ってくる線は、別の行で動き出す。** 記憶 10 の孫息子は、夫とのやりとりのあとで
        /// 鳩を追って駆け出し、名を呼ばれて「今行くって」と返してから戻ってくる。
        /// 二本とも一つの合図の時計で数えると、呼ばれる前に戻ってくるか、返事の後もしばらく池にいる
        /// </summary>
        public int NextCue { get { return nextCue; } }

        /// <summary>
        /// 一本目を動き出したか。最後に置き直した秒で見る。
        /// 手すりから身を乗り出していた人が歩き出したら、据えた形を解くのに使う（<see cref="PersonMotion"/>）
        /// </summary>
        public bool Started { get { return started; } }
        bool started;

        /// <summary>同じ物に付いた鳩（<see cref="Pigeon"/>）。付いていれば、置くのは鳩に任せる</summary>
        Pigeon Bird
        {
            get
            {
                if (!birdLooked) { bird = GetComponent<Pigeon>(); birdLooked = true; }
                return bird;
            }
        }
        Pigeon bird;
        bool birdLooked;

        /// <summary>同じ物に付いた人（<see cref="PersonMotion"/>）</summary>
        PersonMotion Person
        {
            get
            {
                if (!personLooked) { person = GetComponent<PersonMotion>(); personLooked = true; }
                return person;
            }
        }
        PersonMotion person;
        bool personLooked;

        /// <summary>一度きりの動き（<see cref="PersonMotion.Act"/>）を流している最中か、流して着いた後か。着いた所と、その時の二つの時計</summary>
        bool acting, landed;
        Vector3 landing;
        float landedAt, landedAfter;

        /// <summary>頭から流し直すので、有効になった瞬間は開始位置に戻しておく</summary>
        void OnEnable()
        {
            acting = landed = false;
            Play(0f);
        }

        /// <summary>記憶の頭からの秒を渡して置き直す</summary>
        public void Play(float t)
        {
            Play(t, t);
        }

        /// <summary>
        /// 一本目の時計 t と、二本目の合図からの秒 after を渡して置き直す。
        /// 二本目が一本目と同じ時計（<see cref="NextCue"/> が -1）なら after は見ない。
        /// 二本目の合図がまだなら after は負
        /// </summary>
        public void Play(float t, float after)
        {
            started = t >= at;
            Backing = Backs(t, after);
            // **鳩は自分で置く。** 線は飛び立ちと降りてくる所の秒と行き先として読むだけで、
            // 一直線に運ぶと、ついばんでいる鳩が合図の前から地面を滑り、飛び立った後は空に止まる
            if (Bird != null) { bird.Cue(t, after); return; }
            // 一度きりの動きの間は、根もその動きが運ぶ
            if (Person != null && Person.Acting) { acting = true; return; }
            if (acting)
            {
                acting = false;
                landed = true;
                landing = transform.localPosition;
                landedAt = t;
                landedAfter = after;
            }
            if (landed && t < landedAt) landed = false;
            transform.localPosition = landed ? Onward(t, after) : nextCue < 0 ? Where(t) : Where(t, after);
            // **根の向きは一息に替える。** 模型は PersonMotion がこまの頭ごとに根の向きへ寄せるので
            // （TurnPerTick）、振り向きはそちらで段々に回って見える
            if (turns) transform.localRotation = Quaternion.Euler(0f, Yaw(t, after), 0f);
            if (ground) Land();
        }

        /// <summary>後ろや横へ小さく下がる二本目とみなす、線の長さの上限（m）と、向きと進む向きの差の下限（度）</summary>
        public const float BackMost = 0.8f, BackTurn = 100f;

        /// <summary>
        /// いま、向きを変えずに後ろや横へ小さく下がる二本目を動いているか。椅子の前まで来て、椅子に背を向けて下がる人のため。
        /// 進む向きへ体を向けると、椅子の方を向いてから回り直す事になる。長い二本目（駆けて戻る人）は進む向きを向く
        /// </summary>
        public bool Backing { get; private set; }

        /// <summary>二本目の着く所までの残り。世界の座</summary>
        public Vector3 Remaining
        {
            get
            {
                var left = next - transform.localPosition;
                left.y = 0f;
                return transform.parent != null ? transform.parent.TransformVector(left) : left;
            }
        }

        bool Backs(float t, float after)
        {
            var second = nextCue < 0 ? t : after;
            if (!turns || !settles || !Returns || second < nextAt || second >= nextAt + nextSpan) return false;
            var way = next - to;
            way.y = 0f;
            return way.magnitude <= BackMost && way.sqrMagnitude > 1e-6f && Mathf.Abs(Mathf.DeltaAngle(yawNext, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg)) > BackTurn;
        }

        /// <summary>
        /// 根の向き。動き出す前は yawFrom、一本目を歩くあいだは yawTo、
        /// 向き直る者（settles）は一本目を歩き終えたら yawEnd、二本目を歩き出したら yawNext
        /// </summary>
        float Yaw(float t, float after)
        {
            if (t < at) return yawFrom;
            if (!settles) return yawTo;
            var second = nextCue < 0 ? t : after;
            if (Returns && second >= nextAt) return yawNext;
            return t >= at + span ? yawEnd : yawTo;
        }

        /// <summary>
        /// 足元を真下の床へ下ろす。
        ///
        /// **一直線では段を追えない。** 階段を降りる人も、教壇から降りる人も、
        /// 始まりと終わりを結んだ線の途中では段板から浮いたり沈んだりする。
        /// 実測で最大 1.64 m 宙に立っていた。線は前後左右だけに使い、
        /// 上下はその場の床に任せる
        /// </summary>
        void Land()
        {
            RaycastHit floor;
            var from = transform.position + Vector3.up * Reach;
            if (!Physics.Raycast(from, Vector3.down, out floor, Reach + Drop)) return;
            var at = transform.position;
            transform.position = new Vector3(at.x, floor.point.y, at.z);
        }

        /// <summary>床を探し始める高さ。頭の上の荷棚や天井を拾わないよう、足元のすぐ上から</summary>
        const float Reach = 0.3f;
        /// <summary>そこから下へ探す長さ。これより下に何も無ければ、線のままにしておく</summary>
        const float Drop = 4f;

        /// <summary>t 秒の位置。始まる前は開始位置、終わった後は終了位置（二本目があればその先）</summary>
        public Vector3 Where(float t)
        {
            if (Returns && t >= nextAt) return Leg(to, nextThrough, next, t, nextAt, nextSpan);
            return Leg(from, through, to, t, at, span);
        }

        /// <summary>二本目を別の合図で数えるときの位置。合図の前（after が負）は一本目の線の上</summary>
        public Vector3 Where(float t, float after)
        {
            if (Returns && after >= 0f) return Leg(to, nextThrough, next, after, nextAt, nextSpan);
            return Leg(from, through, to, t, at, span);
        }

        /// <summary>
        /// 一度きりの動きで着いた後の位置。着いた所から、まだ終わっていない線の先へ、その線の残りの秒で進む。
        /// 線の終わる秒を過ぎて着いたら、次の線が始まるまでそこに居る
        /// </summary>
        Vector3 Onward(float t, float after)
        {
            var end = at + span;
            if (Returns)
            {
                var second = nextCue < 0 ? t : after;
                var since = nextCue < 0 ? landedAt : landedAfter;
                if (second >= nextAt)
                {
                    var until = nextAt + nextSpan;
                    if (since >= until) return landing;
                    // 二本目の途中で着いたら着いた所から。前に着いていたら、一本目を歩き終えた所から
                    if (since > nextAt) return Leg(landing, null, next, second, since, until - since);
                    return Leg(landedAt >= end ? landing : to, nextThrough, next, second, nextAt, nextSpan);
                }
            }
            if (landedAt >= end) return landing;
            var start = Mathf.Max(at, landedAt);
            return Leg(landing, landedAt > at ? null : through, to, t, start, end - start);
        }

        /// <summary>
        /// いま線の上を動いているか。一本目の時計 t と、二本目の合図からの秒 after（合図の前は負）で見る。
        /// 動き出す前と動き終えた後は止まっている
        /// </summary>
        public bool Moving(float t, float after)
        {
            if (t >= at && t < at + span) return true;
            if (!Returns) return false;
            var second = nextCue < 0 ? t : after;
            return second >= nextAt && second < nextAt + nextSpan;
        }

        Vector3 Leg(Vector3 a, Vector3[] by, Vector3 b, float t, float start, float length)
        {
            if (length <= 0f) return t < start ? a : b;
            var k = Mathf.Clamp01((t - start) / length);
            k = brisk ? Brisk(k, BriskSeconds / length) : ease ? Brisk(k, Mathf.Min(EaseSeconds / length, EaseEdgeMost)) : k;
            return by == null || by.Length == 0 ? Vector3.Lerp(a, b, k) : Along(a, by, b, k);
        }

        /// <summary>
        /// 歩き出してから同じ速さになるまでと、止まるまでの秒（ease）。
        ///
        /// **線の全体では加減速しない。** 全体を滑らかに繋ぐと速さの頂点が平均の 1.5 倍になり、
        /// 歩くはずの人が線の途中で走りに切り替わる（<see cref="PersonMotion.RunEnter"/>）
        /// </summary>
        public const float EaseSeconds = 0.6f;

        /// <summary>歩く人の端が線の長さに占める割合の上限。短い線でも速さの頂点が平均の 1.5 倍を超えない</summary>
        public const float EaseEdgeMost = 1f / 3f;

        /// <summary>駆け出してから同じ速さになるまでと、止まるまでの秒</summary>
        public const float BriskSeconds = 0.3f;

        /// <summary>途中の角を丸める長さ。m。角の前後これだけの道のりを均す</summary>
        public const float CornerReach = 0.35f;

        /// <summary>0〜1 の進み。両端の edge（全体に対する割合）だけで速さを上げ下げし、途中は同じ速さ</summary>
        public static float Brisk(float k, float edge)
        {
            edge = Mathf.Clamp(edge, 1e-4f, 0.5f);
            k = Mathf.Clamp01(k);
            var top = 1f / (1f - edge);
            if (k < edge) return top * k * k / (2f * edge);
            if (k > 1f - edge) return 1f - top * (1f - k) * (1f - k) / (2f * edge);
            return top * (k - edge * 0.5f);
        }

        /// <summary>
        /// 途中の点を通る折れ線の、道のりの割合 k の所。角の前後の道のりを均して丸める。
        /// 端へ近づくほど均す幅を詰めるので、始まりと終わりは点の上に来る
        /// </summary>
        public static Vector3 Along(Vector3 a, Vector3[] by, Vector3 b, float k)
        {
            var whole = 0f;
            for (var i = 0; i <= by.Length; i++) whole += Vector3.Distance(i == 0 ? a : by[i - 1], i == by.Length ? b : by[i]);
            var s = Mathf.Clamp01(k) * whole;
            var reach = Mathf.Min(CornerReach, Mathf.Min(s, whole - s));
            var sum = Vector3.zero;
            const int samples = 8;
            for (var i = 0; i <= samples; i++) sum += OnLine(a, by, b, s + reach * (2f * i / samples - 1f));
            return sum / (samples + 1);
        }

        /// <summary>折れ線の、始まりから道のり s の所</summary>
        static Vector3 OnLine(Vector3 a, Vector3[] by, Vector3 b, float s)
        {
            for (var i = 0; i <= by.Length; i++)
            {
                Vector3 p = i == 0 ? a : by[i - 1], q = i == by.Length ? b : by[i];
                var d = Vector3.Distance(p, q);
                if (s <= d && d > 0f) return Vector3.Lerp(p, q, s / d);
                s -= d;
            }
            return b;
        }
    }
}
