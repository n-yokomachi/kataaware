using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 記憶の主の手。主の体は描かないので、物を受け取る所だけ、主の模型の腕を形のまま焼いた物を画面の下から出す。
    ///
    /// **自分の時計を持たない。** 同じ物に付いた <see cref="Gesture"/> が効きを渡す。
    /// 原点は手のひらの真ん中。効きが上がる間に下から上がってきて相手の手の物の所で受け取り、受け取ったら主の体の前へ引く。
    /// 物（Arm のほかの子）は、受け取り終えた所で現れる
    /// </summary>
    public sealed class HostHand : GesturePart
    {
        [Tooltip("腕の皮。原点が手のひらの真ん中、+z が主の前")]
        [SerializeField] Renderer arm;
        [Tooltip("受け取る物。受け取り終えたら見せる")]
        [SerializeField] Renderer item;
        [Tooltip("主の目を知っている人（PersonMotion.Watched）")]
        [SerializeField] PersonMotion partner;
        [Tooltip("相手の手の物の所。ここで受け取る")]
        [SerializeField] Transform meet;
        [Tooltip("主の目から見た、受け取った後の手のひらの所。x 右、y 上、z 前")]
        [SerializeField] Vector3 rest = new Vector3(0.05f, -0.45f, 0.36f);
        [Tooltip("この行数が出たら、手を目の方へ少し上げる。0 なら上げない")]
        [SerializeField] int liftCue;
        [SerializeField] Vector3 lift = new Vector3(0f, 0.10f, -0.02f);

        /// <summary>上がる前の手の所。体の前の下で、画面の外</summary>
        static readonly Vector3 Below = new Vector3(0.04f, -0.40f, -0.22f);
        /// <summary>受け取る所が体から遠くても、腕が届く所までしか出さない。m</summary>
        const float ReachMost = 0.26f;
        /// <summary>受け取ってから引き終わるまで、上げ終わるまでの秒</summary>
        const float DrawSeconds = 0.6f;

        bool met;
        Vector3 eye, met0;
        Quaternion turn;
        float lifted = -1f;

        /// <summary>頭から流し直す</summary>
        public override void Clear()
        {
            met = false;
            lifted = -1f;
            Show(false, false);
        }

        /// <summary>
        /// 効き weight（0 で画面の外、1 で上がりきった）で置く。held は上がりきってからの秒で、まだなら負
        /// </summary>
        public override void Place(int spoken, float clock, float weight, float held)
        {
            var from = partner != null ? partner.Watched : null;
            if (weight <= 0f || from == null) { Show(false, false); return; }
            if (!met)
            {
                met = true;
                eye = from.position;
                var ahead = (meet != null ? meet.position : partner.transform.position) - eye;
                ahead.y = 0f;
                turn = ahead.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(ahead) : Quaternion.identity;
            }
            var own = eye + turn * rest;
            if (held < 0f || met0 == Vector3.zero) met0 = meet != null ? own + Vector3.ClampMagnitude(meet.position - own, ReachMost) : own;
            if (liftCue > 0 && spoken >= liftCue && lifted < 0f) lifted = clock;
            var drawn = held < 0f ? 0f : Mathf.SmoothStep(0f, 1f, held / DrawSeconds);
            var up = lifted < 0f ? 0f : Mathf.SmoothStep(0f, 1f, (clock - lifted) / DrawSeconds);
            var at = Vector3.Lerp(met0, own, drawn) + turn * (lift * up);
            transform.SetPositionAndRotation(at + turn * (Below * (1f - weight)), turn);
            Show(true, held >= 0f);
        }

        void Show(bool on, bool with)
        {
            if (arm != null) arm.enabled = on;
            if (item != null) item.enabled = on && with;
        }
    }
}
