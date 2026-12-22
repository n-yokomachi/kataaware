using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 対象に反応できる立ち位置の範囲。名前がEchoFromで始まるTransformを1辺1mの箱とみなして位置と向きと拡大率で範囲を決める。
    /// 高さは見ない。<see cref="MemoryEcho"/>が使う
    /// </summary>
    public static class EchoFrom
    {
        /// <summary>箱のローカル座標で表した点localが上から見て箱の内にあるか</summary>
        public static bool Inside(Vector3 local)
        {
            return Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.z) <= 0.5f;
        }
    }
}
