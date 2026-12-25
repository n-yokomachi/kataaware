using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 手のひらを物の面（門の柱）に付けたままにする。形（<see cref="PersonMotion.Pose"/>）は体から見た腕の向きなので、
    /// 立ったまま体をひねると手が面から離れる。体が置かれた後に、手首を面の所へ寄せ直す。
    /// 仕草は同じ物の部品を全部呼ぶので、人とは別の物に付ける
    /// </summary>
    public sealed class PalmRest : GesturePart
    {
        [SerializeField] PersonMotion who;
        [Tooltip("手首の所と、指・手の甲・肘の向き。人の親のローカル")]
        [SerializeField] Vector3 wrist, fingers, back, pole;

        HandGuide guide;
        System.Action mine, others;
        float strength;

        public override void Clear()
        {
            strength = 0f;
        }

        public override void Place(int spoken, float clock, float weight, float held)
        {
            strength = weight;
            if (who == null || who.Arms == mine && mine != null) return;
            // 反対の手をつなぐ部品（HandInHand）が先に腕を使っていれば、それも続けて呼ぶ
            others = who.Arms;
            mine = Rest;
            who.Arms = mine;
        }

        void Rest()
        {
            if (others != null) others();
            if (strength <= 0f) return;
            if (guide == null) guide = new HandGuide(who.GetComponentInChildren<Animator>(true), true);
            var from = who.transform.parent;
            guide.Apply(new HandHold
            {
                wrist = from.TransformPoint(wrist),
                fingers = from.TransformDirection(fingers),
                back = from.TransformDirection(back),
                pole = from.TransformDirection(pole),
                curl = 0.1f,
                grip = 0.1f,
                open = 1f,
            }, strength);
        }
    }
}
