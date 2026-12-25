using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 背を向けて出ていく人が、歩きを止めずに主の方を一度振り返る。同じ物に付いた <see cref="Gesture"/> の合図で始まる。
    /// 仕草は同じ物の部品を全部呼ぶので、人とは別の物に付ける
    /// </summary>
    public sealed class LooksBack : GesturePart
    {
        [SerializeField] PersonMotion who;
        [Tooltip("振り返る角。度")]
        [SerializeField] float turn = 85f;
        [Tooltip("回り始めてから戻し始めるまでの秒")]
        [SerializeField] float hold = 0.8f;

        float began = -1f;

        /// <summary>体の向きから主への角 to（度。右が正）へ、most を上限に振り返る角</summary>
        public static float Share(float to, float most)
        {
            return Mathf.Clamp(Mathf.DeltaAngle(0f, to), -most, most);
        }

        public override void Clear()
        {
            if (began >= 0f && who != null) who.TurnBack = 0f;
            began = -1f;
        }

        public override void Place(int spoken, float clock, float weight, float held)
        {
            if (who == null || who.Watched == null || who.Body == null || began < 0f && weight <= 0f) return;
            if (began < 0f)
            {
                began = clock;
                var way = who.Watched.position - who.Body.position;
                who.TurnBack = Share(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg - who.Body.eulerAngles.y, turn);
            }
            else if (clock - began >= hold) who.TurnBack = 0f;
        }
    }
}
