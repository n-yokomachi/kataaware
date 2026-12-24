using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 電車の揺れでよろける人。同じ物に付いた <see cref="Gesture"/> の合図で、<see cref="who"/> の上体を進む向きへ傾けて戻す。
    /// 仕草は同じ物の部品を全部呼ぶので、人とは別の物に付ける。
    /// step があれば、その分だけ進む向きへ一歩踏み出して留まる
    /// </summary>
    public sealed class TrainJolt : GesturePart
    {
        [SerializeField] PersonMotion who;
        [Tooltip("上体を傾ける度")]
        [SerializeField] float lean = 5f;
        [Tooltip("電車の進む向き。人の親のローカル")]
        [SerializeField] Vector3 toward = Vector3.forward;
        [Tooltip("踏み出す長さ。m。0 なら足は動かさない")]
        [SerializeField] float step;

        /// <summary>一歩を踏み出しきるまでの秒</summary>
        public const float StepSeconds = 0.4f;

        float began = -1f;
        Vector3 home;

        public override void Clear()
        {
            if (began >= 0f && who != null) who.Jolt(0f, Vector3.zero);
            began = -1f;
        }

        public override void Place(int spoken, float clock, float weight, float held)
        {
            if (who == null || began < 0f && weight <= 0f) return;
            if (began < 0f)
            {
                began = clock;
                home = who.transform.localPosition;
            }
            var t = clock - began;
            var root = who.transform;
            var way = root.parent != null ? root.parent.TransformDirection(toward) : toward;
            who.Jolt(lean * PersonMotion.JoltShare(t), way);
            if (step <= 0f) return;
            if (t >= StepSeconds + 0.2f) return;
            who.KeepFacing = t < StepSeconds;
            root.localPosition = home + toward.normalized * (step * Mathf.SmoothStep(0f, 1f, t / StepSeconds));
        }
    }
}
