using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 指す仕草の間、右手の人差し指だけを伸ばし、ほかの指を折る。
    /// 仕草の形（<see cref="PersonMotion.Pose"/>）は腕と手首までで、指は立ちの動きのままなので、体が置かれた後に重ねる
    /// </summary>
    public sealed class PointFinger : GesturePart
    {
        [Tooltip("指す形の番号。ほかの仕草の間は指に触らない")]
        [SerializeField] int pose;

        PersonMotion who;
        HandAim hand;
        System.Action mine, others;
        float strength;

        public override void Clear()
        {
            strength = 0f;
        }

        public override void Place(int spoken, float clock, float weight, float held)
        {
            if (who == null) who = GetComponent<PersonMotion>();
            // 仕草を二つ持つ人では、効いていない方の仕草からも呼ばれる
            if (who.PoseIndex != pose) strength = 0f;
            else if (weight > 0f) strength = weight;
            if (who.Arms == mine && mine != null) return;
            others = who.Arms;
            mine = Reach;
            who.Arms = mine;
        }

        void Reach()
        {
            if (others != null) others();
            if (strength <= 0f) return;
            if (hand.hand == null)
            {
                // 根の x を裏返した模型では、ボーンの名の左右が逆になる
                var an = who.GetComponentInChildren<Animator>(true);
                hand = HandAim.Of(an, an.transform.lossyScale.x >= 0f, true);
            }
            hand.Point(strength);
        }
    }
}
