using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 手をつなぐ二人。<see cref="Gesture"/> の合図から、相手（partner）が主の脇へ来て手をつなぎ、主が歩けば並んで歩く。
    ///
    /// 主の体は描かないので、主の側は模型の腕を形のまま焼いた物（arm）を相手の手のひらに合わせて出す。
    /// 相手の手は、動きがボーンを置いた後に毎こま寄せる（<see cref="PersonMotion.Arms"/>）。
    /// 相手が遅れて腕が届かなくなったら手を離し、追いついたらつなぎ直す。
    ///
    /// 行き先（goal）があれば、相手はそこを知っている。主が立ち止まっているか行き先と違う方へ歩いている間は、
    /// 行き先の側へ出て主を振り返り、手を引く。主が行き先の近く（arrive）に入ったら手を離し、先に出て主を待つ。
    ///
    /// other があれば主ではなくその人と手をつなぐ。二人とも立ち位置は変えない。
    ///
    /// この部品の物の位置は、つないだ手の所にある。行の目の行き先に使う
    /// </summary>
    public sealed partial class HandInHand : GesturePart
    {
        [SerializeField] PersonMotion partner;
        [Tooltip("主の代わりに partner と手をつなぐ人。無ければ主とつなぐ")]
        [SerializeField] PersonMotion other;
        [Tooltip("主の腕の皮。原点が手のひらの真ん中、+z が主の前。右側の相手とつなぐ形。左の相手には裏返して使う")]
        [SerializeField] Renderer arm;
        [Tooltip("arm の手のひらから見た肩の所")]
        [SerializeField] Vector3 shoulder;
        [Tooltip("つないだ手の所。主（other があればその人）の足元から見て、x は相手の側、y は上、z は前")]
        [SerializeField] Vector3 meet = new Vector3(0.18f, 0.78f, 0.26f);
        [Tooltip("並ぶ所の、主の足元から横へ離れる長さ。m。主の目は足元より前にあって向きに付いて動くので、背の近い人や大きい人は体が目に掛からない所まで離す")]
        [SerializeField] float beside = 0.35f;
        [Tooltip("並ぶ所の、主より前へ出る長さ。m")]
        [SerializeField] float ahead = 0.15f;
        [Tooltip("partner は大人で、相手の小さい手を上から包む。切れば、大人の手を握る子ども")]
        [SerializeField] bool grown;
        [Tooltip("つなぎ始めに体を向ける所。Take からのローカル")]
        [SerializeField] Vector3 toward;
        [Tooltip("二人の行き先。Take からのローカル。arrive が 0 なら行き先は無い")]
        [SerializeField] Vector3 goal;
        [Tooltip("主が行き先からこの長さの内に入ったら着いたとみなす。m。次の会話を始められる長さ（DiveDirector の reach）より少し長くして、主があと少し歩けば会話が始まるようにする。0 なら行き先は無い")]
        [SerializeField] float arrive;
        [Tooltip("当たり判定は無いが、相手が立ち入らない所（生け垣など）。Take からのローカルの x と z")]
        [SerializeField] Rect[] shuns = new Rect[0];
        [Tooltip("歩き出したら手に無い事にする物")]
        [SerializeField] Renderer stowed;

        /// <summary>並んで歩く速さの変わり方。m/s²</summary>
        const float PaceGain = 5f;
        /// <summary>手をつなぐのにかける秒と、離すのにかける秒</summary>
        const float LinkSeconds = 0.4f, UnlinkSeconds = 0.25f;
        /// <summary>居る所からこれより遅れたら手を離し、これより近づいたらつなぐ。m</summary>
        const float LetGoGap = 0.55f, TakeGap = 0.3f;
        /// <summary>並んで歩く速さの上限。主の歩き（1.4 m/s）の角の外側を回る時も付いて行ける。m/s</summary>
        const float CatchPace = 2.1f;
        /// <summary>つなぐ前に、主の横のこの長さより外に居れば、居る側の手でつなぐ。m</summary>
        const float SideGap = 0.12f;
        /// <summary>立っている主の脇へ、向きを変えずに足を踏み替えて寄る長さ。m</summary>
        const float Sidles = 0.9f;
        /// <summary>相手の体を、主の目からこれより近づけない。m。背の低い相手は、頭の上との高さの差を引く</summary>
        const float EyeClear = 0.48f;
        /// <summary>つなぐ所が相手の体のこれより反対の側にあって、体の前へこれより出ていなければ、腕が胴を通る。m</summary>
        const float AcrossGap = 0.06f, AcrossFore = 0.24f;
        /// <summary>つないだ腕が胴を通る所にこの秒より長く居たら、手を離す。体が回る途中の一瞬は、手を体の外に留めて待つ</summary>
        const float CrossMost = 0.2f;
        /// <summary>手の届く脇にこの秒だけ続けて居たら、手をつなぐ。角を曲がる途中の一瞬だけ届いた時に、つないですぐ離さない</summary>
        const float ReadyFor = 0.2f;
        /// <summary>体の向きと進む向きがこの角までずれても普通に歩き、それより大きいほど遅くして、先に体を回す。度。横や後ろへ速く動くと足が滑る</summary>
        const float AskewFrom = 50f, AskewTo = 120f;
        /// <summary>横や後ろへ動く時の、速さの割合の下限。手をつなぐ前と、つないでいる間</summary>
        const float AskewSlow = 0.3f, AskewLinked = 0.6f;
        /// <summary>まだ手をつないでいない人が主の前から脇へ回る時に、並ぶ所より外へ膨らむ長さ。m</summary>
        const float Around = 0.3f;
        /// <summary>主がこれより大きく向きを変えて歩き出したら、近い方の脇へ付き直す。度</summary>
        const float AboutTurn = 100f;
        /// <summary>立てるかを見る体の太さ（半径）。m</summary>
        const float Girth = 0.14f;
        /// <summary>主がこの秒より長く立ち止まるか、この秒より長く行き先と違う方へ歩いたら、手を引く</summary>
        public const float PullStill = 0.8f, PullAway = 0.6f;
        /// <summary>主が歩いているとみなす速さ。m/s</summary>
        const float Strolls = 0.35f;
        /// <summary>手を引く時に、主から行き先の側へ出る長さ。m</summary>
        const float PullOut = 0.58f;
        /// <summary>手を引く時のつないだ手の所。主の足元から見て、行き先の側へと、足元からの高さ。m</summary>
        const float PullHand = 0.31f, PullHigh = 0.93f;
        /// <summary>手を引く形へ移る・戻る秒</summary>
        const float PullSeconds = 0.5f;
        /// <summary>手を引く人の体の向き（行き先の方からの角）と、主を振り返るために上体をひねる角。度</summary>
        /// <remarks>60 度では主が体の 120 度後ろになり、ひねっても首の回る範囲を越えて横顔で止まった</remarks>
        const float PullTurn = 110f, PullTwist = 35f;
        /// <summary>
        /// 着いた後に、主の足元から離れて待つ長さと、主がこれより近づいたら下がる長さ。m。
        /// 目は足元より 0.22 m 前にある。目から 1 m 余り離れれば、主が 25 度見下ろすだけで、背の低い子どもの顔が目の中央から 12 度の内に入る
        /// </summary>
        const float WaitOut = 1.25f, WaitClose = 0.9f;
        /// <summary>待つ所へ出る速さの上限と、着く前に主の方へ向き直り始める長さ。m/s と m</summary>
        const float WaitPace = 1.6f, WaitTurn = 0.15f;
        /// <summary>行き先の方へこの秒歩いたら、手を引くのをやめて並ぶ</summary>
        const float PullEnds = 0.25f;
        /// <summary>待つ所が塞がっている時に、行き先の方から左右へずらして探す角。度</summary>
        static readonly float[] Asides = { 0f, 20f, -20f, 40f, -40f };
        /// <summary>待つ所を探す長さ。先に遠い方を見る</summary>
        static readonly float[] WaitFars = { WaitOut, WaitOut * 0.8f };
        static readonly Vector3 Below = new Vector3(0f, -0.35f, -0.25f);
        static readonly Collider[] near = new Collider[16];

        [Tooltip("着いた主の脇を抜けて待つ所へ出る時に、主の目から離れる長さ。m")]
        [SerializeField] float berth = 0.9f;

        /// <summary>会話が始まった時に、主の足元からこれより遠いか、目の向きからこの度を越えて外れていれば、前へ来る。来る所は足元から TalkOut。m と度</summary>
        const float TalkFar = 1.8f, TalkAside = 40f, TalkOut = 1.25f;
        /// <summary>これより近いと顔が画面の下へ外れるので、主を向いたまま TalkOut まで下がる。下がる速さは BackPace。m と m/s</summary>
        const float TalkNear = 0.8f, BackPace = 0.9f;
        bool backs;
        Vector3 meetAt;
        bool meets;
        bool walked;
        float crossed, ready;
        bool begun, ended, wants, turned, pulls, arrived, waits, taken, sidles;
        float was, link, pace, side, heading, still, away, along, pull, lead;
        Vector3 at, footWas, stride, wait;
        PlayerController host;
        HandGuide mine, theirs;
        /// <summary>この部品を置く仕草。同じ物に付いている</summary>
        Gesture gesture;
        float mineSize, theirsSize;

        /// <summary>手をつないでいる強さ。0〜1</summary>
        public float Link { get { return link; } }
        /// <summary>相手の手のひらと、つなぐ所の隔たり。m</summary>
        public float Miss { get { return mine == null ? 0f : Vector3.Distance(Palm(), Meet()); } }
        /// <summary>主の歩く向き。度</summary>
        public float Heading { get { return heading; } }
        /// <summary>主から見た相手の居る所。x 右、z 前</summary>
        public Vector3 Offset { get { return host == null ? Vector3.zero : Quaternion.Inverse(Way) * (partner.transform.position - Foot); } }
        /// <summary>行き先の方へ手を引いている強さ。0〜1</summary>
        public float Pull { get { return pull; } }
        /// <summary>行き先に着いて手を離したか</summary>
        public bool Arrived { get { return arrived; } }
        /// <summary>並び始めたか</summary>
        public bool Begun { get { return begun; } }

        /// <summary>
        /// 合図の行は出たのに、まだ主と手をつなぎきっていないか。出た行数は spoken。
        /// 一度つなぎきった後、手を離した後、行き先に着いた後は false。other とつなぐ手は初めから false。
        /// true の間、主は次の会話を始めずに待つ（<c>DiveDirector.Joining</c>）。
        /// 待たずに次の会話を始めると主が動けなくなり、手をつながないまま、手をつないだ後の台詞が出る
        /// </summary>
        public bool Pending(int spoken)
        {
            if (other != null || taken || ended || arrived) return false;
            if (gesture == null) gesture = GetComponent<Gesture>();
            return gesture != null && gesture.Lasts(spoken);
        }

        /// <summary>会話が終わり、主が歩けるか。歩けるまま会話の行を聞いている間（<see cref="PlayerController.Listening"/>）は、まだ終わっていない</summary>
        public static bool Free(PersonMotion who)
        {
            var eye = who != null ? who.Watched : null;
            var player = eye != null ? eye.GetComponentInParent<PlayerController>() : null;
            return player != null && player.CanMove && !player.MoveHeld && !player.Listening;
        }

        /// <summary>主が行き先と違う方へ歩いているか。進む向き stride と行き先への向き way の内積で見る</summary>
        public static bool Astray(Vector3 stride, Vector3 way)
        {
            stride.y = way.y = 0f;
            return stride.magnitude > Strolls && Vector3.Dot(stride, way) <= 0f;
        }

        /// <summary>立ち止まっている秒 still と、行き先と違う方へ歩いている秒 away から、手を引くか</summary>
        public static bool Pulls(float still, float away)
        {
            return still > PullStill || away > PullAway;
        }

        /// <summary>主の足元 foot が、行き先 goal から arrive m の内に入ったか。arrive が 0 なら行き先は無い</summary>
        public static bool Reaches(Vector3 foot, Vector3 goal, float arrive)
        {
            return arrive > 0f && Flat(goal - foot).magnitude <= arrive;
        }

        public override void Clear()
        {
            if (partner != null && begun) partner.KeepFacing = false;
            begun = meets = backs = ended = wants = turned = pulls = arrived = waits = taken = sidles = walked = false;
            crossed = ready = link = pace = still = away = along = pull = 0f;
            FreshFetch();
            if (partner != null) partner.LookBack = 0f;
            if (arm != null) arm.enabled = false;
            if (partner != null) { partner.Arms = null; partner.Led = partner.Unhurried = false; }
            if (other != null) other.Arms = null;
        }

        public override void Place(int spoken, float clock, float weight, float held)
        {
            if (partner == null) return;
            if (!begun)
            {
                if (weight <= 0f || !Begin(spoken)) return;
                was = clock;
            }
            var dt = Mathf.Clamp(clock - was, 0f, 0.1f);
            was = clock;
            if (other != null)
            {
                link = weight;
                transform.position = Meet();
                return;
            }
            ended |= weight < 1f && held >= 0f;
            Walk(dt);
            crossed = Across() ? crossed + dt : 0f;
            ready = Gap < TakeGap && crossed <= 0f ? ready + dt : 0f;
            wants = !ended && !turned && !arrived && !Fetching && (wants ? Gap < LetGoGap && crossed < CrossMost : ready > ReadyFor);
            link = Mathf.MoveTowards(link, wants ? 1f : 0f, dt / (wants ? LinkSeconds : UnlinkSeconds));
            taken |= link >= 1f;
            if (stowed != null) stowed.enabled = false;
        }

        bool Begin(int spoken)
        {
            if (other == null)
            {
                // 会話の行が消えて主が動けるようになるまで待つ
                if (!Free(partner)) return false;
                host = partner.Watched.GetComponentInParent<PlayerController>();
                at = partner.transform.position;
                footWas = Foot;
                var to = transform.parent.TransformPoint(toward) - Foot;
                heading = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                lead = heading;
                MeetOthers();
                side = (Quaternion.Euler(0f, -heading, 0f) * (at - Foot)).x < 0f ? -1f : 1f;
                if (Blocked(Spot(side, ahead)) && !Blocked(Spot(-side, ahead))) side = -side;
                partner.Led = partner.Unhurried = true;
            }
            else
            {
                var way = other.transform.InverseTransformPoint(partner.transform.position);
                side = way.x < 0f ? -1f : 1f;
                heading = other.transform.eulerAngles.y;
                theirs = Guide(other, side > 0f, out theirsSize);
                other.Arms = () => Hold(theirs, theirsSize, other, !grown, side);
            }
            mine = Guide(partner, side < 0f, out mineSize);
            partner.Arms = () => { Hold(mine, mineSize, partner, grown, -side); Beckon(); };
            begun = true;
            return true;
        }

        static HandGuide Guide(PersonMotion who, bool right, out float size)
        {
            var an = who.GetComponentInChildren<Animator>(true);
            size = SizeOf(an, right);
            return new HandGuide(an, right);
        }

        /// <summary>手首から中指の付け根まで。手のひらの所はこれに比べて決める</summary>
        public static float SizeOf(Animator an, bool right)
        {
            var hand = an.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            var mid = an.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            return Vector3.Distance(hand.position, mid.position);
        }

        Vector3 Foot
        {
            get
            {
                var p = host.transform.position;
                return new Vector3(p.x, partner.transform.position.y, p.z);
            }
        }

        Quaternion Way { get { return Quaternion.Euler(0f, heading, 0f); } }
        Vector3 Spot(float x, float z) { return Foot + Way * new Vector3(x * beside, 0f, z); }
        /// <summary>行き先への向き（主の足元から）</summary>
        Quaternion Lead { get { return Quaternion.Euler(0f, lead, 0f); } }
        /// <summary>二人の手の向きの基になる向き。並ぶ間は主の歩く向き、手を引く間は行き先への向き</summary>
        Quaternion Facing { get { return Quaternion.Euler(0f, Mathf.LerpAngle(heading, lead, Eased), 0f); } }
        float Eased { get { return Mathf.SmoothStep(0f, 1f, pull); } }
        /// <summary>手を引く時に立つ所</summary>
        Vector3 Ahead { get { return Foot + Lead * new Vector3(side * 0.08f, 0f, PullOut); } }
        /// <summary>つないでいる間に相手の居る所</summary>
        Vector3 Post { get { return Vector3.Lerp(Spot(side, ahead), Ahead, Eased); } }
        float Gap { get { return Vector3.Distance(Flat(at), Flat(Post)); } }
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void Walk(float dt)
        {
            if (ended)
            {
                // 離した所に留まり、主の方を向く
                partner.Led = false;
                partner.LookBack = 0f;
                if (!meets)
                {
                    meets = true;
                    waits = false;
                    // 離れた所や主の後ろに居たまま会話が始まったら、主の前へ来て向き合う
                    var gap = Flat(at - Foot);
                    backs = gap.magnitude < TalkNear && Vector3.Angle(gap, Flat(partner.Watched.forward)) <= TalkAside;
                    meetAt = backs || gap.magnitude > TalkFar || Vector3.Angle(gap, Flat(partner.Watched.forward)) > TalkAside
                        ? Clear(Foot, Flat(partner.Watched.forward).normalized, TalkOut) : at;
                    // 少し動くだけなら、背を向けて歩き直さずに主を向いたまま踏み替える
                    backs |= Flat(meetAt - at).magnitude < Sidles;
                    partner.KeepFacing = backs;
                    fetch = Fetch.None;
                }
                if (Flat(meetAt - at).magnitude > 0.03f) Go(Past(meetAt, Foot), Foot, 0f, backs ? BackPace : DashPace * 0.7f, dt);
                partner.transform.position = at;
                var face = Flat(partner.Watched.position - at);
                if (face.sqrMagnitude > 1e-4f) partner.transform.rotation = Quaternion.LookRotation(face);
                return;
            }
            var foot = Foot;
            if (dt > 0f) stride = Vector3.Lerp(stride, Flat(foot - footWas) / dt, 1f - Mathf.Exp(-dt / 0.12f));
            footWas = foot;
            if (arrive > 0f && Heeds(foot, dt)) return;
            walked |= stride.magnitude > Strolls;
            if (stride.magnitude > Strolls)
            {
                var going = Mathf.Atan2(stride.x, stride.z) * Mathf.Rad2Deg;
                if (pulls) heading = Mathf.MoveTowardsAngle(heading, going, 150f * dt);
                else if (Mathf.Abs(Mathf.DeltaAngle(heading, going)) > AboutTurn)
                {
                    // 主が引き返した。前を横切らずに、いま居る側の脇へ付き直し、そちらの手でつなぐ
                    heading = going;
                    turned = true;
                }
                else heading = Mathf.MoveTowardsAngle(heading, going, 150f * dt);
            }
            else if (pulls) heading = Mathf.MoveTowardsAngle(heading, lead, 150f * dt);
            else if (walked && link <= 0f && pull <= 0f) Settled(foot);
            if (link <= 0f && pull <= 0f) Sided(foot);
            // 並ぶ所が塞がっていれば半歩後ろ、そこも塞がっていれば真後ろへ
            var post = Post;
            if (Blocked(post)) post = Spot(side * 0.9f, -0.3f);
            if (Blocked(post)) post = Spot(0f, -0.55f);
            if (Blocked(post)) post = at;
            // 主の真ん前に居たら、まず脇へ大きくよける。目のすぐ前を横切ると、体が画面を塞ぐ
            var from = Quaternion.Inverse(Way) * (at - foot);
            var wide = beside + (link > 0f ? 0.1f : Around);
            if (pull <= 0f && from.z > (link > 0f ? 0.1f : 0.3f) && Mathf.Abs(from.x) < wide - 0.1f)
                post = foot + Way * new Vector3((from.x < 0f ? -1f : 1f) * wide, 0f, from.z);
            var strolls = stride.magnitude > Strolls;
            var left = Flat(post - at).magnitude;
            sidles = !strolls && !pulls && link <= 0f && left > 0.03f && left < (sidles ? Sidles * 1.3f : Sidles);
            Go(post, foot, stride.magnitude, sidles ? BackPace : CatchPace, dt);
            // 手を引いて止まっている間は、体を行き先の側へ向けたまま主を振り返る
            var turns = pulls && stride.magnitude < Strolls;
            partner.LookBack = turns && pull > 0.2f ? -PullTwist * side : 0f;
            // 引く間に半歩動いても、体を進む向きへ戻さない
            partner.KeepFacing = turns || sidles;
            partner.transform.SetPositionAndRotation(at, turns ? Quaternion.Euler(0f, lead - PullTurn * side, 0f) : Way);
        }

        /// <summary>
        /// まだつないでいない間は、相手が今居る側の手でつなぐ。初めに決めた側へ回り込ませると、主が向きを変えるたびに
        /// 主の周りを回り続けて、いつまでも追いつかない
        /// </summary>
        void Sided(Vector3 foot)
        {
            var x = (Quaternion.Inverse(Way) * (at - foot)).x;
            var near = x < 0f ? -1f : 1f;
            var swaps = near != side && (turned || Mathf.Abs(x) > SideGap) && !Blocked(Spot(near, ahead))
                || Blocked(Spot(side, ahead)) && !Blocked(Spot(-side, ahead));
            turned = false;
            if (swaps) Swap();
        }

        /// <summary>
        /// 歩いた主が立ち止まったら、相手が今居る所がちょうど脇になる向きで並ぶ。歩いていた向きのまま待つと、
        /// 前に居る相手が脇まで大きく回り込む間、手をつなげない
        /// </summary>
        void Settled(Vector3 foot)
        {
            var off = Flat(at - foot);
            if (off.sqrMagnitude < 1e-4f) return;
            var bearing = Mathf.Atan2(off.x, off.z) * Mathf.Rad2Deg;
            var aside = Mathf.Atan2(beside, ahead) * Mathf.Rad2Deg;
            float right = bearing - aside, left = bearing + aside;
            var to = Mathf.Abs(Mathf.DeltaAngle(heading, right)) <= Mathf.Abs(Mathf.DeltaAngle(heading, left)) ? 1f : -1f;
            heading = to > 0f ? right : left;
            if (to != side) Swap();
        }

        void Swap()
        {
            side = -side;
            mine = Guide(partner, side < 0f, out mineSize);
        }

        /// <summary>つなぐ所が、相手の体を挟んで手の反対の側か後ろへ回っているか。つないだままだと腕が胴を通る</summary>
        bool Across()
        {
            return Crosses(Quaternion.Inverse(partner.Body.rotation) * Flat(Meet() - partner.Body.position), side);
        }

        /// <summary>相手の体から見たつなぐ所 palm（x 右、z 前）へ、主の side の側（右が 1）に居る相手の手を伸ばすと、腕が胴を通るか</summary>
        public static bool Crosses(Vector3 palm, float side)
        {
            return -side * palm.x < AcrossGap && palm.z < AcrossFore;
        }

        /// <summary>主の目の真下の床と、相手の体をそこから離す長さ</summary>
        Vector3 Beneath { get { var p = partner.Watched.position; p.y = at.y; return p; } }
        float Berth { get { return Clearance(partner.Watched.position.y - partner.HeadAt.y); } }

        /// <summary>目の高さが相手の頭より over m 高い時に、相手の体を目の真下から離す長さ</summary>
        public static float Clearance(float over)
        {
            over = Mathf.Max(0f, over - 0.12f);
            return over >= EyeClear ? 0f : Mathf.Sqrt(EyeClear * EyeClear - over * over);
        }

        /// <summary>
        /// 行き先のある二人。主が立ち止まっているか違う方へ歩いているかを見て、手を引くかを決める。
        /// 主が着いたら手を離して先へ出る。着いた後なら true（並んで歩く分は動かさない）
        /// </summary>
        bool Heeds(Vector3 foot, float dt)
        {
            var end = transform.parent.TransformPoint(goal);
            var way = Flat(end - foot);
            if (!arrived && way.sqrMagnitude > 1e-4f) lead = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            // 着いたのに止まらずに通り過ぎていく主の前へは、回り込む
            if (arrived && !Fetching && Leaves(way, dt))
            {
                arrived = waits = false;
                partner.KeepFacing = false;
                Round();
            }
            // 前へ回り込んで立ち止まるまでは、着いたとみなさない
            if (!arrived && fetch != Fetch.Round && fetch != Fetch.Front && Reaches(foot, end, arrive) && Settles(stride, way))
            {
                arrived = true;
                pulls = false;
                // 主が歩いていれば、止まるまでに進む分だけ先へ出る
                // 先に行って待っていたら、離れ過ぎも近過ぎもしない限りそこに居る
                var from = Flat(at - foot).magnitude;
                wait = fetch == Fetch.Wait && from > WaitClose && from < arrive ? at : Waiting(foot + stride * 0.12f, Lead);
            }
            pull = Mathf.MoveTowards(pull, pulls ? 1f : 0f, dt / PullSeconds);
            if (!arrived)
            {
                if (!Fetching) Strays(way, dt);
                if (Fetching) { Fetched(foot, end, dt); return true; }
                var strolls = stride.magnitude > Strolls;
                var astray = Astray(stride, way);
                // 手をつなぐまでは待たない。行き先の方へ歩き出したら、どちらも数え直す
                still = strolls || link <= 0f ? 0f : still + dt;
                away = astray ? away + dt : strolls ? 0f : away;
                along = strolls && !astray ? along + dt : 0f;
                if (along > PullEnds) pulls = false;
                else if (Pulls(still, away)) pulls = true;
                return false;
            }
            partner.LookBack = 0f;
            var off = Flat(wait - foot);
            if (waits && off.magnitude < WaitClose && off.sqrMagnitude > 1e-4f)
                wait = Waiting(foot, Quaternion.LookRotation(off));
            // 一度待つ所に着いたら、下がる間も主の方を向いたまま足を踏み替える
            // 着いた主の脇を抜けて待つ所へ出る時は、顔の前を横切らないよう、目から離れて回る
            Go(waits ? wait : Past(wait, foot + Flat(partner.Watched.position - foot), berth), foot, 0f, waits ? 0.9f : WaitPace, dt);
            waits |= Flat(wait - at).magnitude < WaitTurn;
            partner.KeepFacing = waits;
            var face = Flat(partner.Watched.position - at);
            partner.transform.SetPositionAndRotation(at, face.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(face) : Way);
            return true;
        }

        /// <summary>主の foot から way の方へ離れて待つ所。塞がっていれば左右へずらし、どこも塞がっていれば今の所</summary>
        Vector3 Waiting(Vector3 foot, Quaternion way)
        {
            foreach (var far in WaitFars)
                foreach (var aside in Asides)
                {
                    var p = foot + way * Quaternion.Euler(0f, aside, 0f) * new Vector3(0f, 0f, far);
                    // 下がる途中が塞がっている所も選ばない。そこで止まると、足だけが踏み替わる
                    if (!Blocked(p) && !Blocked(Vector3.Lerp(at, p, 0.5f))) return p;
                }
            return at;
        }

        /// <summary>居る所 at を post へ dt 秒分進める。along は主に付いて行く分の速さ</summary>
        void Go(Vector3 post, Vector3 foot, float along, float most, float dt)
        {
            post = Aloof(post);
            var left = Flat(post - at);
            var far = left.magnitude;
            pace = Mathf.MoveTowards(pace, far > 1e-3f ? Mathf.Min(most, along + far * 5f) : 0f, PaceGain * dt);
            var step = pace * dt;
            if (!Fetching && !partner.KeepFacing && far > 1e-3f)
                step *= Askew(Vector3.Angle(Flat(partner.Body.forward), left), link > 0f ? AskewLinked : AskewSlow);
            var next = far > 1e-4f ? at + left / far * Mathf.Min(far, step) : at;
            // 主の体は避けて回る
            var off = Flat(next - foot);
            if (off.magnitude < beside && off.sqrMagnitude > 1e-6f) next = foot + off.normalized * beside;
            // 先を急ぐ間とほかの人をよける間は、塞がっていれば斜めへ進む
            var slips = Fetching || Crowded(next);
            for (var i = 1; slips && i <= 6 && !Passes(next); i++)
                next = at + Quaternion.Euler(0f, (i % 2 == 0 ? -30f : 30f) * ((i + 1) / 2), 0f) * (left / Mathf.Max(far, 1e-4f)) * Mathf.Min(far, step);
            if (Passes(next)) at = next;
            // 主が歩いて重なってきたら、体の外へよける。目を回して寄ってきた時も、目の前を体で塞がない
            Shun(foot, beside, dt);
            Shun(Beneath, Berth, dt);
            RaycastHit floor;
            if (Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out floor, 1.3f, ~0, QueryTriggerInteraction.Ignore) && !Own(floor.collider)) at.y = floor.point.y;
        }

        /// <summary>from から far m の内に居たら外へ出る。一度に跳ばずに DashPace までの速さで離れる</summary>
        void Shun(Vector3 from, float far, float dt)
        {
            var off = Flat(at - from);
            if (off.magnitude >= far || off.sqrMagnitude < 1e-6f) return;
            var step = off.normalized * Mathf.Min(far - off.magnitude, DashPace * dt);
            // 壁や隅を背にしていたら、壁に沿って脇へ抜ける
            for (var i = 0; i <= 6; i++)
            {
                var clear = at + Quaternion.Euler(0f, (i % 2 == 0 ? -30f : 30f) * ((i + 1) / 2), 0f) * step;
                if (Solid(clear)) continue;
                at = clear;
                return;
            }
        }

        /// <summary>体の向きと進む向きが off 度ずれている時の、歩く速さの割合。least は下限</summary>
        public static float Askew(float off, float least)
        {
            return Mathf.Lerp(1f, least, Mathf.InverseLerp(AskewFrom, AskewTo, off));
        }

        bool Own(Collider c) { return c.transform.IsChildOf(host.transform) || c.transform.IsChildOf(partner.transform); }

        bool Blocked(Vector3 p)
        {
            return Crowded(p) || Solid(p);
        }

        bool Solid(Vector3 p)
        {
            var local = transform.parent.InverseTransformPoint(p);
            foreach (var shun in shuns) if (shun.Contains(new Vector2(local.x, local.z))) return true;
            var n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.35f, p + Vector3.up * 1.0f, Girth, near, ~0, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < n; i++) if (!Own(near[i])) return true;
            return false;
        }

        /// <summary>つなぐ所。相手が遅れたら、その分だけ手も後ろへ付いて行く</summary>
        Vector3 Meet()
        {
            var way = other != null ? Quaternion.Euler(0f, other.transform.eulerAngles.y, 0f) : Way;
            var from = other != null ? other.transform.position : Foot;
            var p = from + way * new Vector3(side * meet.x, meet.y, meet.z);
            if (other != null) return p;
            if (pull > 0f) p = Vector3.Lerp(p, Foot + Lead * new Vector3(side * 0.08f, PullHigh, PullHand), Eased);
            p += Vector3.ClampMagnitude(Flat(at - Post), LetGoGap) * 0.6f;
            return p;
        }

        /// <summary>
        /// 一人の手の置き所。grown は上から包む大きい手。facing はその人から見た相手の側（右が 1）。
        /// 手のひらは相手の側を向き、大人は指を下へ、子どもは前へ向ける
        /// </summary>
        public static HandHold Clasp(Vector3 palm, Quaternion way, bool grown, float facing, float size)
        {
            var fingers = way * (grown ? new Vector3(0f, -0.92f, 0.38f) : new Vector3(0f, -0.10f, 1f)).normalized;
            var back = way * new Vector3(-facing, 0f, 0f);
            return new HandHold
            {
                wrist = palm - fingers * (size * 0.85f) + back * (size * 0.32f),
                fingers = fingers,
                back = back,
                pole = way * new Vector3(-facing * 0.25f, -0.5f, -1f),
                curl = grown ? 1.25f : 0.8f,
                grip = grown ? 0.6f : 0.5f,
                open = 1f,
            };
        }

        void Hold(HandGuide guide, float size, PersonMotion who, bool big, float facing)
        {
            if (link <= 0f)
            {
                guide.Forget();
                return;
            }
            var way = other != null ? Quaternion.Euler(0f, other.transform.eulerAngles.y, 0f) : Facing;
            var palm = Meet();
            if (other == null)
            {
                // 離す途中でも、腕を胴へ通さない
                var frame = who.Body.rotation;
                var from = Quaternion.Inverse(frame) * (palm - who.Body.position);
                if (Crosses(from, side)) palm += frame * new Vector3(-side * AcrossGap - from.x, 0f, 0f);
            }
            var hold = Clasp(palm, way, big, facing, size);
            if (other == null && pull > 0f)
            {
                // 手を引く人の指は、自分から主の方へ伸びる。手のひらの向きは並ぶ時のまま
                var reach = Flat(palm - who.transform.position).normalized + Vector3.down * 0.15f;
                var fingers = Vector3.RotateTowards(hold.fingers, reach.normalized, Mathf.PI * Eased, 0f);
                var back = Vector3.ProjectOnPlane(hold.back, fingers).normalized;
                hold.wrist = palm - fingers * (size * 0.85f) + back * (size * 0.32f);
                hold.fingers = fingers;
                hold.back = back;
                hold.pole = Vector3.Slerp(hold.pole, Vector3.down, Eased);
            }
            guide.Apply(hold, Mathf.SmoothStep(0f, 1f, link));
            Ease(guide);
            guide.Calm(who.transform.rotation, UpperMost, LowerMost, HandMost);
            // 腕が追いつく途中でも、折れの上限は越えさせない
            Ease(guide);
        }

        /// <summary>つないだ腕が一こまに回れる角。上腕、前腕、手首。度</summary>
        const float UpperMost = 25f, LowerMost = 28f, HandMost = 20f;
        /// <summary>前腕に対して手が折れてよい角。度</summary>
        const float WristMost = 45f;

        /// <summary>
        /// 手の折れを WristMost までに抑える。手の向きは主の歩く向きに合わせるので、相手の体が主の方へ回っていると、そのままでは手首が逆に折れる。
        /// 主の腕は相手の手のひらに付いて行くので、手は離れない
        /// </summary>
        static void Ease(HandGuide guide)
        {
            var hand = guide.Hand;
            if (hand == null || hand.parent == null) return;
            Vector3 palm, fingers, back;
            guide.Read(out palm, out fingers, out back);
            var fore = (hand.position - hand.parent.position).normalized;
            if (Vector3.Angle(fore, fingers) <= WristMost) return;
            var to = Vector3.RotateTowards(fore, fingers, WristMost * Mathf.Deg2Rad, 0f);
            hand.rotation = Quaternion.FromToRotation(fingers, to) * hand.rotation;
        }

        /// <summary>相手の今の手のひらの真ん中</summary>
        Vector3 Palm()
        {
            Vector3 palm, fingers, back;
            mine.Read(out palm, out fingers, out back);
            return mine.Hand.position + fingers * (mineSize * 0.85f) - back * (mineSize * 0.32f);
        }

        /// <summary>相手の体が置かれた後に、主の腕を相手の手のひらへ合わせる</summary>
        public void LateUpdate()
        {
            if (!begun || other != null || mine == null) return;
            var show = arm != null && link > 0f;
            if (arm != null && arm.enabled != show) arm.enabled = show;
            var palm = Palm();
            transform.position = link > 0f ? palm : Meet();
            if (!show) return;
            var flip = new Vector3(side, 1f, 1f);
            var way = Facing;
            var baked = way * Vector3.Scale(shoulder, flip);
            var real = Foot + way * new Vector3(side * ShoulderOut, 0f, 0f);
            real.y = partner.Watched.position.y - ShoulderDown;
            var turn = Quaternion.FromToRotation(baked, real - palm) * way;
            // 肩の向きへ回す角は小さく留める。手のひらの向きが相手の手から外れない
            turn = Quaternion.RotateTowards(way, turn, 30f);
            arm.transform.localScale = flip;
            arm.transform.SetPositionAndRotation(palm + way * (Below * (1f - Mathf.SmoothStep(0f, 1f, link))), turn);
        }

        /// <summary>主の肩の、体の真ん中からの離れと、目からの下がり。m</summary>
        const float ShoulderOut = 0.14f, ShoulderDown = 0.24f;
    }
}
