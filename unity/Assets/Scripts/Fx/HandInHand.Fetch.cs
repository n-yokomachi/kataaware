using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 主が行き先から離れ続けた時の動き。相手は手を離し、主の前へ回り込んで立ち止まり、
    /// 主の脇を抜けて行き先の手前へ先に行き、主を向いて待つ。主がこちらを見ていれば手招きする
    /// </summary>
    public sealed partial class HandInHand
    {
        /// <summary>手をつないでからいちばん近づいた時より、行き先からこれだけ遠くなったら前へ回り込む。m</summary>
        public const float StrayMost = 1.2f;
        /// <summary>主が行き先の方へ歩かないままこの秒たったら、前へ回り込む。立ち止まっている主は長く待つ</summary>
        public const float PullMost = 4f;
        /// <summary>違う方へ歩いている間の、秒の進み方。歩く主は 4 秒で 5 m 余り離れて、園の外へ出る</summary>
        const float StrayRate = 3.5f;
        /// <summary>進む向きと行き先への向きの差がこの度を越えたら、行き先の方へ歩いているとはみなさない</summary>
        const float LostTurn = 60f;
        /// <summary>立ち止まる所の、主の足元から前への長さ。m</summary>
        /// <remarks>1.2 m では、背の低い子どもの頭が目の 31 度下になり、主が前を見ていると画面の下へ外れる</remarks>
        const float FrontOut = 1.7f;
        /// <summary>主の前で立ち止まる秒と、主が歩いてきてこれより近づいたら待たずに脇を抜ける長さ。初めの 1 秒余りは振り返るのに使う</summary>
        const float FrontSeconds = 2.6f, FrontClose = 1f;
        /// <summary>主が歩いて近づいてきても、顔を見せるために前に居続ける秒と、それでも脇を抜ける長さ。秒と m</summary>
        const float FrontLeast = 1.5f, FrontTouch = 0.6f;
        /// <summary>立つ所を、主の足元からの長さの短い方へどこまで探すか。m</summary>
        const float FrontNear = 0.7f;
        /// <summary>正面が塞がっている時に、主の進む向きから左右へずらして探す角。度。初めの二つより外は目の端に掛かるので後に見る</summary>
        static readonly float[] FrontAsides = { 0f, 30f, 60f };
        /// <summary>回り込む途中でも、主の前のこの角と長さの内へ出たら、そこで振り返る。度と m</summary>
        const float FrontTurn = 32f, FrontMeet = 1.35f;
        /// <summary>着いた主が、行き先から離れる方へこの秒歩き続けて、これより遠くなったら、通り過ぎたとみなす。秒と m</summary>
        const float ByMost = 0.4f, ByFar = 1.5f;
        /// <summary>先に行って待つ間に、主の目がこの秒こちらを向かなければ、もう一度前へ回り込む</summary>
        const float UnseenMost = 6f;
        /// <summary>主が歩き続けるか向きを変えたら、主を向いたまま前へ付いて下がる速さ。m/s。ずれがこの度の内で、離れが足りていれば動かない</summary>
        const float FrontPace = 1.5f, FrontSlack = 12f;
        /// <summary>主の前へ出てから振り返るまでの速さの上限（m/s）と、振り返る前に緩めながら進む長さ、主を向いて踏み替え始める残り（m）。走ったまま一度に止まると、両足が一緒に床を滑る</summary>
        const float FrontSlow = 2.4f, FrontCoast = 0.45f, FrontStop = 0.12f;
        /// <summary>行き先の近くとみなす長さ（着く長さの外へ）と、そこで違う方へ歩く間の秒の進み方。通り過ぎると主はすぐ園の外へ向かう。m</summary>
        const float NearGoal = 1.5f, NearRate = 10f;
        /// <summary>歩いている主の進む線が、行き先からこれより横へ外れていれば、着いたとはみなさない。m</summary>
        public const float MissMost = 1f;
        /// <summary>回り込む・先に行く時の速さの上限。m/s。子どもの走りの速さ</summary>
        const float DashPace = 3.4f;
        /// <summary>主の体をよけて抜ける横の長さ。m。並んで歩く人がいて狭ければ、その人の外を回る</summary>
        static readonly float[] Skirts = { 0.65f, 1.15f, -0.65f, -1.15f };
        /// <summary>ほかの人の足元からこれより近い所には立たない。m</summary>
        const float Elbow = 0.45f;
        /// <summary>手招きの間隔と、一度の手招きの秒。主の目がこの度の内でこちらを向いている間だけ招く</summary>
        const float BeckonEvery = 2f, BeckonSeconds = 1.3f, BeckonSees = 25f;

        enum Fetch { None, Round, Front, Ahead, Wait }

        Fetch fetch;
        float nearest = -1f, lost, fetchFor, beckon, passed, unseen;
        Vector3 fetchTo;
        /// <summary>主の前へ出て、振り返る前に歩みを緩めているか</summary>
        bool brakes;
        HandGuide waves;
        PersonMotion[] others = new PersonMotion[0];

        /// <summary>前へ回り込んでいるか、先に行って待っているか</summary>
        public bool Fetching { get { return fetch != Fetch.None; } }

        /// <summary>いちばん近づいた時の行き先までの長さ nearest、今の長さ now、行き先の方へ歩かない秒 lost から、前へ回り込むか</summary>
        public static bool Fetches(float nearest, float now, float lost)
        {
            return nearest >= 0f && now > nearest + StrayMost || lost > PullMost;
        }

        /// <summary>手招きの頭から t 秒での、手の上がり（0〜1）</summary>
        public static float Beckoning(float t)
        {
            return t <= 0f || t >= BeckonSeconds ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Min(t, BeckonSeconds - t) / 0.35f);
        }

        void FreshFetch()
        {
            fetch = Fetch.None;
            nearest = -1f;
            lost = fetchFor = beckon = passed = unseen = 0f;
        }

        void MeetOthers()
        {
            var found = new List<PersonMotion>();
            foreach (var who in transform.parent.GetComponentsInChildren<PersonMotion>(true))
                if (who != partner) found.Add(who);
            others = found.ToArray();
            waves = new HandGuide(partner.GetComponentInChildren<Animator>(true), true);
        }

        /// <summary>同じ記憶のいちばん近い人までの長さと、その人の所</summary>
        float Nearest(Vector3 p, out Vector3 whose)
        {
            var least = float.MaxValue;
            whose = p;
            foreach (var who in others)
            {
                if (who == null || !who.isActiveAndEnabled) continue;
                var far = Flat(who.transform.position - p).magnitude;
                if (far >= least) continue;
                least = far;
                whose = who.transform.position;
            }
            return least;
        }

        bool Crowded(Vector3 p)
        {
            Vector3 whose;
            return Nearest(p, out whose) < Elbow;
        }

        /// <summary>居る所から next へ動いてよいか。ほかの人が寄ってきて近くなった時は、離れる側へだけ動ける</summary>
        bool Passes(Vector3 next)
        {
            if (Solid(at)) return true;
            if (Solid(next)) return false;
            // 主の体も、近過ぎる時は離れる側へだけ動ける
            var off = Flat(next - Foot).magnitude;
            if (off < beside - 0.01f && off <= Flat(at - Foot).magnitude) return false;
            Vector3 whose;
            var far = Nearest(next, out whose);
            return far >= Elbow || far > Nearest(at, out whose);
        }

        /// <summary>行く所 to。ほかの人が近過ぎれば、その人から離れる所</summary>
        Vector3 Aloof(Vector3 to)
        {
            Vector3 whose;
            if (Nearest(at, out whose) >= Elbow || Flat(to - at).magnitude > Elbow) return to;
            var off = Flat(at - whose);
            var clear = whose + (off.sqrMagnitude > 1e-4f ? off.normalized : Way * Vector3.right) * (Elbow + 0.05f);
            clear.y = at.y;
            return Solid(clear) ? to : clear;
        }

        /// <summary>手をつないでいる間に、前へ回り込み始めるかを見る。way は主から行き先</summary>
        void Strays(Vector3 way, float dt)
        {
            var far = way.magnitude;
            if (link >= 1f || nearest >= 0f) nearest = nearest < 0f ? far : Mathf.Min(nearest, far);
            var strolls = stride.magnitude > Strolls;
            if (nearest < 0f || strolls && Vector3.Angle(stride, way) < LostTurn) lost = 0f;
            else lost += strolls ? dt * (far < arrive + NearGoal ? NearRate : StrayRate) : dt;
            if (Fetches(nearest, far, lost)) Round();
        }

        void Round()
        {
            fetch = Fetch.Round;
            fetchFor = passed = unseen = 0f;
            pulls = false;
            partner.KeepFacing = false;
        }

        /// <summary>行き先の内に入った主が、着いたとみなせるか。立ち止まるか、歩く線が行き先の近くを通る時だけ</summary>
        public static bool Settles(Vector3 stride, Vector3 way)
        {
            stride.y = way.y = 0f;
            if (stride.magnitude <= Strolls || way.magnitude < 0.5f) return true;
            var on = stride.normalized;
            return Vector3.Dot(on, way) > 0f && Vector3.ProjectOnPlane(way, on).magnitude < MissMost;
        }

        /// <summary>着いた後に行き先から離れる方へ歩いた秒 passed と、行き先までの長さ far から、通り過ぎたとみなすか</summary>
        public static bool WalksBy(float passed, float far)
        {
            return passed > ByMost && far > ByFar;
        }

        /// <summary>着いた主が、行き先に止まらずに通り過ぎていくか。way は主から行き先</summary>
        bool Leaves(Vector3 way, float dt)
        {
            passed = Astray(stride, way) ? passed + dt : 0f;
            return WalksBy(passed, way.magnitude);
        }

        /// <summary>主が進む向き。立ち止まっていれば目の向き</summary>
        Vector3 Onward()
        {
            var on = stride.magnitude > Strolls ? stride : Flat(partner.Watched.forward);
            return on.sqrMagnitude > 1e-6f ? on.normalized : Way * Vector3.forward;
        }

        /// <summary>
        /// 主の足元 foot から進む向き way の前で、相手が立てる所。正面の遠い方から探し、塞がっていれば左右の斜め前、それも駄目なら近い所を見る。
        /// side は先に見る側（右が 1、左が -1）。どこも塞がっていれば false
        /// </summary>
        public static bool Stands(Vector3 foot, Vector3 way, float far, float side, System.Func<Vector3, bool> blocked, out Vector3 spot)
        {
            foreach (var most in new[] { FrontAsides[1], FrontAsides[2] })
                foreach (var close in new[] { false, true })
                    foreach (var aside in FrontAsides)
                    {
                        if (aside > most || most > FrontAsides[1] && aside < most) continue;
                        for (var turn = 1; turn >= (aside > 0f ? -1 : 1); turn -= 2)
                            for (var length = far; length > FrontNear - 0.01f; length -= 0.25f)
                            {
                                if (length < FrontClose != close) continue;
                                spot = foot + Quaternion.Euler(0f, aside * side * turn, 0f) * way * length;
                                if (!blocked(spot)) return true;
                            }
                    }
            spot = foot;
            return false;
        }

        /// <summary>主の前の立つ所。どこも塞がっていれば今の所</summary>
        Vector3 Clear(Vector3 foot, Vector3 way, float far)
        {
            Vector3 spot;
            var right = new Vector3(way.z, 0f, -way.x);
            return Stands(foot, way, far, Vector3.Dot(at - foot, right) < 0f ? -1f : 1f, Blocked, out spot) ? spot : at;
        }

        void Fetched(Vector3 foot, Vector3 end, float dt)
        {
            partner.LookBack = 0f;
            fetchFor += dt;
            var speed = stride.magnitude;
            if (fetch == Fetch.Round)
            {
                var front = Clear(foot, Onward(), FrontOut);
                // 主の前の半分へ出たら、走りをゆるめる
                var fore = Vector3.Dot(Flat(at - foot), Onward()) > 0.3f;
                Go(Past(front, foot), foot, speed, fore ? FrontSlow : DashPace, dt);
                // 主の前へ出たら、真ん前まで行き切る前に振り返る。歩き続ける主は待っていてくれない
                var gap = Flat(at - foot);
                var ahead = gap.magnitude > FrontMeet && Vector3.Angle(gap, Onward()) < FrontTurn;
                if (ahead || Flat(front - at).magnitude < 0.25f || fetchFor > 4f)
                {
                    fetch = Fetch.Front;
                    fetchFor = 0f;
                    brakes = true;
                    fetchTo = Vector3.MoveTowards(at, front, FrontCoast);
                }
            }
            else if (fetch == Fetch.Front)
            {
                brakes &= Flat(fetchTo - at).magnitude > FrontStop && fetchFor < 1f;
                partner.KeepFacing = !brakes;
                var apart = Flat(at - foot);
                var close = apart.magnitude < FrontOut - 0.1f && speed > Strolls;
                if (brakes) Go(fetchTo, foot, 0f, FrontSlow, dt);
                else Go(close || Vector3.Angle(apart, Onward()) > FrontSlack ? Clear(foot, Onward(), Mathf.Max(apart.magnitude, FrontOut)) : at, foot, 0f, FrontPace, dt);
                var left = Flat(at - foot).magnitude;
                if (fetchFor > FrontSeconds || left < (fetchFor > FrontLeast ? FrontClose : FrontTouch))
                {
                    fetch = Fetch.Ahead;
                    partner.KeepFacing = false;
                    var back = Flat(end - foot);
                    var turn = back.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(back) : Lead;
                    fetchTo = Waiting(end - turn * Vector3.forward * arrive, turn);
                }
            }
            else
            {
                Go(Past(fetchTo, foot), foot, 0f, DashPace, dt);
                if (fetch == Fetch.Ahead && Flat(fetchTo - at).magnitude < 0.05f) { fetch = Fetch.Wait; beckon = 0f; }
            }
            if (fetch == Fetch.Wait)
            {
                var eye = partner.Watched;
                var seen = Vector3.Angle(eye.forward, partner.HeadAt - eye.position) < BeckonSees;
                // 途中で目が外れても、上げた手は下ろし終える
                if (beckon > 0f || seen) beckon += dt;
                if (beckon >= BeckonEvery) beckon = 0f;
                unseen = seen ? 0f : unseen + dt;
                if (unseen > UnseenMost) Round();
            }
            var face = Flat(partner.Watched.position - at);
            var looks = face.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(face) : Way;
            partner.transform.SetPositionAndRotation(at, looks);
        }

        /// <summary>
        /// from から to への道が whom から clear m の内を通るなら、よける側（道の右が 1、左が -1）。通らなければ 0。
        /// whom が道の右にいれば左を通る。right は道の右の向き
        /// </summary>
        public static float Skirting(Vector3 from, Vector3 to, Vector3 whom, float clear, out Vector3 right)
        {
            right = Vector3.zero;
            var way = Flat(to - from);
            var far = way.magnitude;
            if (far < 0.05f) return 0f;
            way /= far;
            var off = Flat(whom - from);
            var along = Vector3.Dot(off, way);
            if (along <= 0f || along >= far) return 0f;
            right = new Vector3(way.z, 0f, -way.x);
            var aslant = Vector3.Dot(off, right);
            if (Mathf.Abs(aslant) >= clear) return 0f;
            return aslant >= 0f ? -1f : 1f;
        }

        /// <summary>居る所から to までの道に主の体が掛かるなら、主の脇の点を先に通る。wide は脇へ離れる長さで、渡さなければ <see cref="Skirts"/> の初め</summary>
        Vector3 Past(Vector3 to, Vector3 foot, float wide = 0f)
        {
            var grow = wide > 0f ? wide / Skirts[0] : 1f;
            Vector3 right;
            var side = Skirting(at, to, foot, Skirts[0] * grow - 0.05f, out right);
            if (side == 0f) return to;
            // 塞がっていれば外側、それも塞がっていれば反対
            foreach (var aside in Skirts)
            {
                var pass = foot + right * (side * aside * grow);
                if (!Blocked(pass) && !Blocked(Vector3.Lerp(at, pass, 0.5f))) return pass;
            }
            return to;
        }

        /// <summary>片手を上げて招く。手のひらを自分へ向け、指を二度曲げる</summary>
        void Beckon()
        {
            var w = fetch == Fetch.Wait && !arrived ? Beckoning(beckon) : 0f;
            if (w <= 0f || waves == null) return;
            var way = Quaternion.Euler(0f, partner.Body.eulerAngles.y, 0f);
            var high = partner.HeadAt.y - at.y;
            waves.Apply(new HandHold
            {
                wrist = at + way * new Vector3(0.20f, 0.97f, 0.20f) * high,
                fingers = way * new Vector3(0.05f, 1f, 0.15f).normalized,
                back = way * Vector3.forward,
                pole = way * new Vector3(0.6f, -1f, 0f),
                curl = 0.2f + 0.9f * Mathf.Abs(Mathf.Sin((beckon - 0.35f) / 0.6f * 2f * Mathf.PI * 0.5f)),
                grip = 0.2f,
                open = 1f,
            }, w);
        }
    }
}
