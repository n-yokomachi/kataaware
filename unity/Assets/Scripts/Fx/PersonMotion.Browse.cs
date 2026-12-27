using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 待つ間に卓の上の物と相手の目を行き来して見る動きと、首を横に振る返事。
    /// 組み立てで頭を渡していない人（路地の買い手）でも動くように、首と頭と目のボーンは名前と種類で自分で見つける。
    /// <see cref="head"/> は空のままにする。渡すと、腕を組んだまま話す時の動き（<see cref="Holds"/>）と、
    /// 止まる前に頭から相手へ向く動き（<see cref="Greet"/>）が消える
    /// </summary>
    public sealed partial class PersonMotion
    {
        /// <summary>物を見る間に頭を下げる上限。度。残りは目で見る。これより下げると、見下ろす相手から顔が見えない</summary>
        public const float BrowseDown = 24f;
        /// <summary>物を見る秒の幅と、相手の目を見る秒の幅</summary>
        const float BrowseLeast = 3f, BrowseMost = 5f, BrowseUpLeast = 1.2f, BrowseUpMost = 1.8f;
        static readonly string[] EyeNames = { "LEye", "REye" };

        Transform browseThing, browseNeck, browseMain;
        Vector3 browseAim;
        bool browsing, browseUp, browseFound;
        int browseLeft;
        uint browseState;
        /// <summary>この話の時計（talkClock）まで、物を見ずに相手の目を見る</summary>
        int faceUntil = NoBeat;
        /// <summary>見る先までの、首と頭の残りの角。度</summary>
        float lookGap;
        Transform[] browseEyes = new Transform[0], browseBranches = new Transform[0];
        Vector3[] branchAt = new Vector3[0];
        Quaternion[] branchTurn = new Quaternion[0];
        Quaternion[] browseRest = new Quaternion[0];

        /// <summary>
        /// 待つ間、at と相手の目を3〜5秒おきに交互に見る。null なら相手の目だけを見る。
        /// 相手の目は <see cref="Watch"/> で渡した物で、渡していなければ主のカメラ。歩いている間は前を見る
        /// </summary>
        public void Browse(Transform at)
        {
            browseThing = at;
            if (browsing || body == null) return;
            FindSight();
            browsing = true;
            browseUp = false;
            browseState = BlinkSeed(name, lag) ^ 0x85ebca6bu;
            browseLeft = BrowseTicks(BrowseLeast, BrowseMost);
        }

        /// <summary>待つ間に物と相手の目を見ているか</summary>
        public bool Browsing { get { return browsing; } }

        /// <summary>頭を渡されていない人の、首と目のボーンと、顔の向きを探す</summary>
        void FindSight()
        {
            if (browseFound || head != null || talkSkull == null) return;
            browseFound = true;
            // 据えた形があれば、その形での顔の向きを使う。いまの頭は揺れやうなずきで傾いている
            var k = pose >= 0 ? System.Array.IndexOf(posed, talkSkull) : -1;
            k = k >= 0 ? pose * posed.Length + k : -1;
            browseAim = k >= 0 && k < poses.Length ? Quaternion.Inverse(poses[k]) * Vector3.forward : Quaternion.Inverse(talkSkull.rotation) * body.forward;
            browseNeck = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;
            if (browseNeck != null)
            {
                var branches = new System.Collections.Generic.List<Transform>();
                foreach (Transform t in browseNeck) if (!talkSkull.IsChildOf(t)) branches.Add(t);
                browseBranches = branches.ToArray();
                branchAt = new Vector3[browseBranches.Length];
                branchTurn = new Quaternion[browseBranches.Length];
            }
            if (browseEyes.Length > 0) return;
            browseEyes = new Transform[EyeNames.Length];
            browseRest = new Quaternion[EyeNames.Length];
            foreach (var t in talkSkull.GetComponentsInChildren<Transform>(true))
                for (var i = 0; i < EyeNames.Length; i++)
                    if (browseEyes[i] == null && t.name.EndsWith(EyeNames[i], System.StringComparison.Ordinal))
                    {
                        browseEyes[i] = t;
                        browseRest[i] = t.localRotation;
                    }
        }

        void DropSight()
        {
            browsing = browseFound = false;
            browseThing = null;
            faceUntil = NoBeat;
            lookGap = 0f;
        }

        /// <summary>相手の目</summary>
        Transform Host
        {
            get
            {
                if (gaze != null) return gaze;
                if (browseMain == null && Camera.main != null) browseMain = Camera.main.transform;
                return browseMain;
            }
        }

        int BrowseTicks(float least, float most)
        {
            return Mathf.RoundToInt(Mathf.Lerp(least, most, Roll(ref browseState)) * Fps);
        }

        void TickBrowse(int n)
        {
            if (!browsing) return;
            browseLeft -= n;
            if (browseLeft > 0) return;
            browseUp = !browseUp;
            browseLeft = browseUp ? BrowseTicks(BrowseUpLeast, BrowseUpMost) : BrowseTicks(BrowseLeast, BrowseMost);
        }

        /// <summary>このこまに見る所。見る物が無ければ false。down は頭を下げ切らずに残りを目で見る所</summary>
        bool Sight(out Vector3 at, out bool down)
        {
            at = Vector3.zero;
            down = false;
            if (!Upright) return false;
            if (Reaching)
            {
                at = pinch.position;
                return down = true;
            }
            var faces = talkClock < faceUntil;
            if (!browsing && !faces) return false;
            down = !faces && !browseUp && browseThing != null;
            if (!down && Host == null) return false;
            at = down ? browseThing.position : Host.position;
            return true;
        }

        /// <summary>頭を渡されていない人の首と頭を、いま見る所へ向ける。やめた後は、向けた角が無くなるまで続ける</summary>
        void Browsed(float budget, int span, float swung)
        {
            if (!browseFound || talkSkull == null) return;
            Vector3 at;
            bool down;
            var looks = Sight(out at, out down);
            if (!looks && look.sqrMagnitude < 1e-6f) return;
            if (down) at = Dipped(at, talkSkull.position + body.up * (EyeAbove * body.lossyScale.y), BrowseDown);
            // このボーンの組みでは鎖骨が首の子なので、首を下げると組んだ腕まで倒れて手が腹に沈む。首の外の枝は元の所に残す
            for (var i = 0; i < browseBranches.Length; i++) browseBranches[i].GetPositionAndRotation(out branchAt[i], out branchTurn[i]);
            TurnHead(talkSkull, browseNeck, browseAim, at, looks, budget, span, swung);
            for (var i = 0; i < browseBranches.Length; i++) browseBranches[i].SetPositionAndRotation(branchAt[i], branchTurn[i]);
        }

        /// <summary>from から見た to の下向きの角を most 度までに留めた所</summary>
        public static Vector3 Dipped(Vector3 to, Vector3 from, float most)
        {
            var flat = new Vector2(to.x - from.x, to.z - from.z).magnitude;
            to.y = Mathf.Max(to.y, from.y - Mathf.Tan(most * Mathf.Deg2Rad) * flat);
            return to;
        }

        /// <summary>頭を下げ切れない分は目で見る</summary>
        void BrowseStare()
        {
            if (!browseFound) return;
            Vector3 at;
            bool down;
            var looks = Sight(out at, out down);
            for (var i = 0; i < browseEyes.Length; i++)
            {
                if (browseEyes[i] == null) continue;
                browseEyes[i].localRotation = browseRest[i];
                if (looks) Turn(browseEyes[i], talkSkull.rotation * browseAim, at, 1f);
            }
        }

        // ---- 首を横に振る -----------------------------------------------------------

        /// <summary>首を横に振る片側の角。度</summary>
        public const float ShakeSide = 9.5f;
        /// <summary>一往復のこま数。振り終えた後も相手を見ているこま数。振る前に顔が相手へ向くのを待つこま数の上限</summary>
        public const int ShakeTicks = 5;
        const int ShakeAfter = 6, ShakeWait = 8;
        /// <summary>途中で取りやめたうなずきと首振りを、一こまに戻す上限。度。続けて打つ時の速さはこの内にある</summary>
        const float NodEase = 6f, ShakeEase = 11.5f;

        /// <summary>首を横に振り始めるこまと、振る回数。shook は振り始めたか</summary>
        int shakeStart = NoBeat, shakeTimes;
        bool shook = true;
        float shakeNow, nodNow;

        /// <summary>
        /// delay 秒後に相手の方を見て、首を times 往復だけ横に振る。二往復目からは少し小さい。
        /// 顔が相手へ向くまで振り始めを待つ。<see cref="Nod"/> と重なったら、後から呼んだ方に置き換わる
        /// </summary>
        public void Shake(float delay = 0f, int times = 1)
        {
            FindSight();
            nodTimes = 0;
            shakeTimes = Mathf.Max(1, times);
            shakeStart = talkClock + Mathf.Max(1, Mathf.RoundToInt(delay * Fps));
            shook = false;
        }

        /// <summary>振り始めて ticks こま目の、横への角の割合。正が本人の右</summary>
        public static float Shaking(int ticks, int times)
        {
            if (ticks <= 0 || ticks >= times * ShakeTicks) return 0f;
            return Mathf.Sin(2f * Mathf.PI * ticks / ShakeTicks) * (ticks < ShakeTicks ? 1f : NodAgain);
        }

        /// <summary>首を振る予定を進め、このこまの横の角を決める</summary>
        void TickShake(int n)
        {
            if (!shook)
            {
                if (talkClock >= shakeStart - ShakeWait) faceUntil = Mathf.Max(faceUntil, talkClock + 1);
                // 見る先を替えたこまの残りの角はまだ前の物なので、二こま待ってから読む
                if (talkClock >= shakeStart && (talkClock >= shakeStart + 2 && lookGap < 3f || talkClock >= shakeStart + ShakeWait))
                {
                    shook = true;
                    shakeStart = talkClock - 1;
                    faceUntil = Mathf.Max(faceUntil, shakeStart + shakeTimes * ShakeTicks + ShakeAfter);
                }
            }
            shakeNow = Mathf.MoveTowards(shakeNow, shook ? ShakeSide * Shaking(talkClock - shakeStart, shakeTimes) : 0f, ShakeEase * n);
        }
    }
}
