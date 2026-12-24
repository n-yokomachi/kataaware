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
    /// other があれば主ではなくその人と手をつなぐ。二人とも立ち位置は変えない。
    ///
    /// この部品の物の位置は、つないだ手の所にある。行の目の行き先に使う
    /// </summary>
    public sealed class HandInHand : GesturePart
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
        [Tooltip("歩き出したら手に無い事にする物")]
        [SerializeField] Renderer stowed;

        /// <summary>並んで歩く速さの上限と、速さの変わり方。主の歩き（1.4 m/s）に付いて行ける</summary>
        const float PaceMost = 1.6f, PaceGain = 5f;
        /// <summary>手をつなぐ・離すのにかける秒</summary>
        const float LinkSeconds = 0.4f;
        /// <summary>居る所からこれより遅れたら手を離し、これより近づいたらつなぐ。m</summary>
        const float LetGoGap = 0.55f, TakeGap = 0.22f;
        /// <summary>まだ手をつないでいない人が主の前から脇へ回る時に、並ぶ所より外へ膨らむ長さ。m</summary>
        const float Around = 0.3f;
        /// <summary>主がこれより大きく向きを変えて歩き出したら、近い方の脇へ付き直す。度</summary>
        const float AboutTurn = 100f;
        /// <summary>立てるかを見る体の太さ（半径）。m</summary>
        const float Girth = 0.14f;
        static readonly Vector3 Below = new Vector3(0f, -0.35f, -0.25f);
        static readonly Collider[] near = new Collider[16];

        bool begun, ended, wants, turned;
        float was, link, pace, side, heading;
        Vector3 at, footWas, stride;
        PlayerController host;
        HandGuide mine, theirs;
        float mineSize, theirsSize;

        /// <summary>手をつないでいる強さ。0〜1</summary>
        public float Link { get { return link; } }
        /// <summary>相手の手のひらと、つなぐ所の隔たり。m</summary>
        public float Miss { get { return mine == null ? 0f : Vector3.Distance(Palm(), Meet()); } }
        /// <summary>主の歩く向き。度</summary>
        public float Heading { get { return heading; } }
        /// <summary>主から見た相手の居る所。x 右、z 前</summary>
        public Vector3 Offset { get { return host == null ? Vector3.zero : Quaternion.Inverse(Way) * (partner.transform.position - Foot); } }
        /// <summary>並び始めたか</summary>
        public bool Begun { get { return begun; } }

        /// <summary>会話が終わり、主が歩けるか</summary>
        public static bool Free(PersonMotion who)
        {
            var eye = who != null ? who.Watched : null;
            var player = eye != null ? eye.GetComponentInParent<PlayerController>() : null;
            return player != null && player.CanMove && !player.MoveHeld;
        }

        public override void Clear()
        {
            begun = ended = wants = turned = false;
            link = pace = 0f;
            if (arm != null) arm.enabled = false;
            if (partner != null) { partner.Arms = null; partner.Led = false; }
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
            wants = !ended && !turned && (wants ? Gap < LetGoGap : Gap < TakeGap);
            link = Mathf.MoveTowards(link, wants ? 1f : 0f, dt / LinkSeconds);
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
                side = (Quaternion.Euler(0f, -heading, 0f) * (at - Foot)).x < 0f ? -1f : 1f;
                if (Blocked(Spot(side, ahead)) && !Blocked(Spot(-side, ahead))) side = -side;
                partner.Led = true;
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
            partner.Arms = () => Hold(mine, mineSize, partner, grown, -side);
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
        float Gap { get { return Vector3.Distance(Flat(at), Flat(Spot(side, ahead))); } }
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void Walk(float dt)
        {
            if (ended)
            {
                // 離した所に留まり、主の方を向く
                partner.Led = false;
                partner.transform.position = at;
                var face = Flat(partner.Watched.position - at);
                if (face.sqrMagnitude > 1e-4f) partner.transform.rotation = Quaternion.LookRotation(face);
                return;
            }
            var foot = Foot;
            if (dt > 0f) stride = Vector3.Lerp(stride, Flat(foot - footWas) / dt, 1f - Mathf.Exp(-dt / 0.12f));
            footWas = foot;
            if (stride.magnitude > 0.35f)
            {
                var going = Mathf.Atan2(stride.x, stride.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(heading, going)) > AboutTurn)
                {
                    // 主が引き返した。前を横切らずに、いま居る側の脇へ付き直し、そちらの手でつなぐ
                    heading = going;
                    turned = true;
                }
                else heading = Mathf.MoveTowardsAngle(heading, going, 150f * dt);
            }
            if (turned && link <= 0f)
            {
                turned = false;
                side = (Quaternion.Inverse(Way) * (at - foot)).x < 0f ? -1f : 1f;
                mine = Guide(partner, side < 0f, out mineSize);
            }
            // 並ぶ所が塞がっていれば半歩後ろ、そこも塞がっていれば真後ろへ
            var goal = Spot(side, ahead);
            if (Blocked(goal)) goal = Spot(side * 0.9f, -0.3f);
            if (Blocked(goal)) goal = Spot(0f, -0.55f);
            if (Blocked(goal)) goal = at;
            // 主の真ん前に居たら、まず脇へ大きくよける。目のすぐ前を横切ると、体が画面を塞ぐ
            var from = Quaternion.Inverse(Way) * (at - foot);
            var wide = beside + (link > 0f ? 0.1f : Around);
            if (from.z > (link > 0f ? 0.1f : 0.3f) && Mathf.Abs(from.x) < wide - 0.1f)
                goal = foot + Way * new Vector3((from.x < 0f ? -1f : 1f) * wide, 0f, from.z);
            var left = Flat(goal - at);
            var far = left.magnitude;
            pace = Mathf.MoveTowards(pace, far > 1e-3f ? Mathf.Min(PaceMost, stride.magnitude + far * 5f) : 0f, PaceGain * dt);
            var next = far > 1e-4f ? at + left / far * Mathf.Min(far, pace * dt) : at;
            // 主の体は避けて回る
            var off = Flat(next - foot);
            if (off.magnitude < beside && off.sqrMagnitude > 1e-6f) next = foot + off.normalized * beside;
            if (!Blocked(next) || Blocked(at)) at = next;
            RaycastHit floor;
            if (Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out floor, 1.3f, ~0, QueryTriggerInteraction.Ignore) && !Own(floor.collider)) at.y = floor.point.y;
            partner.transform.SetPositionAndRotation(at, Way);
        }

        bool Own(Collider c) { return c.transform.IsChildOf(host.transform) || c.transform.IsChildOf(partner.transform); }

        bool Blocked(Vector3 p)
        {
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
            if (other == null) p += Vector3.ClampMagnitude(Flat(at - Spot(side, ahead)), LetGoGap) * 0.6f;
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
            if (link <= 0f) return;
            var way = Quaternion.Euler(0f, other != null ? other.transform.eulerAngles.y : heading, 0f);
            guide.Apply(Clasp(Meet(), way, big, facing, size), Mathf.SmoothStep(0f, 1f, link));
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
            var baked = Way * Vector3.Scale(shoulder, flip);
            var real = Foot + Way * new Vector3(side * ShoulderOut, 0f, 0f);
            real.y = partner.Watched.position.y - ShoulderDown;
            var turn = Quaternion.FromToRotation(baked, real - palm) * Way;
            // 肩の向きへ回す角は小さく留める。手のひらの向きが相手の手から外れない
            turn = Quaternion.RotateTowards(Way, turn, 30f);
            arm.transform.localScale = flip;
            arm.transform.SetPositionAndRotation(palm + Way * (Below * (1f - Mathf.SmoothStep(0f, 1f, link))), turn);
        }

        /// <summary>主の肩の、体の真ん中からの離れと、目からの下がり。m</summary>
        const float ShoulderOut = 0.14f, ShoulderDown = 0.24f;
    }
}
