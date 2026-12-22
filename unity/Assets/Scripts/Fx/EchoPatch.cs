using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 近づくと反応する植え込みの広がり。上から見た点で持つ。<see cref="MemoryEcho"/>が使う。
    ///
    /// 村の植え込みは離れた株をまとめて1つのメッシュに焼いてある。メッシュのboundsの中心はどの株からも離れている。
    /// 頂点の位置を点として使って離れた株の集まりごとに分ける
    /// </summary>
    public static class EchoPatch
    {
        /// <summary>点を間引く目の大きさ。m</summary>
        const float Cell = 0.25f;

        /// <summary>頂点を上から見た点にして<see cref="Cell"/>の目ごとに1つだけ残す</summary>
        public static List<Vector2> Thin(IReadOnlyList<Vector3> points)
        {
            var seen = new HashSet<Vector2Int>();
            var kept = new List<Vector2>();
            for (var i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (seen.Add(new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell))))
                    kept.Add(new Vector2(p.x, p.z));
            }
            return kept;
        }

        /// <summary>間がlink以内の点をつないでつながった集まりごとに分ける</summary>
        public static List<List<Vector2>> Split(IReadOnlyList<Vector2> points, float link)
        {
            var groups = new List<List<Vector2>>();
            var left = new List<Vector2>(points);
            while (left.Count > 0)
            {
                var group = new List<Vector2> { left[left.Count - 1] };
                left.RemoveAt(left.Count - 1);
                for (var i = 0; i < group.Count; i++)
                    for (var j = left.Count - 1; j >= 0; j--)
                    {
                        if ((left[j] - group[i]).sqrMagnitude > link * link) continue;
                        group.Add(left[j]);
                        left.RemoveAt(j);
                    }
                groups.Add(group);
            }
            return groups;
        }

        /// <summary>足元footが上から見てどれかの点からradius以内にあるか</summary>
        public static bool Near(IReadOnlyList<Vector2> points, Vector3 foot, float radius)
        {
            var at = new Vector2(foot.x, foot.z);
            for (var i = 0; i < points.Count; i++)
                if ((points[i] - at).sqrMagnitude <= radius * radius) return true;
            return false;
        }
    }
}
