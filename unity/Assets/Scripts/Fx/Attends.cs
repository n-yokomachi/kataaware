using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 眠っていた人が、合図の行から主へ顔を向ける。同じ物に付いた <see cref="Gesture"/> の合図で、<see cref="who"/> が主を見るかを切り替える。
    /// 仕草は同じ物の部品を全部呼ぶので、人とは別の物に付ける
    /// </summary>
    public sealed class Attends : GesturePart
    {
        [SerializeField] PersonMotion who;

        bool on;

        public override void Clear()
        {
            if (on && who != null) who.Attends = false;
            on = false;
        }

        public override void Place(int spoken, float clock, float weight, float held)
        {
            if (on || weight <= 0f || who == null) return;
            on = true;
            who.Attends = true;
        }
    }
}
