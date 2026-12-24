using UnityEngine;

namespace HalfAware
{
    /// <summary>同じ物に付いた <see cref="Gesture"/> の合図と効きで動く部品。自分の時計は持たない</summary>
    public abstract class GesturePart : MonoBehaviour
    {
        /// <summary>頭から流し直す</summary>
        public abstract void Clear();

        /// <summary>合図の後に毎回呼ばれる。weight は仕草の効き（0〜1）、held は効きが上がりきってからの秒で、まだなら負</summary>
        public abstract void Place(int spoken, float clock, float weight, float held);
    }
}
