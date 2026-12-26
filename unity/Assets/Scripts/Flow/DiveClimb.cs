using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 公営住宅の外階段を上がる道。次に話す所が上の階にある間、大きいピンを階段の次の曲がり角に立てるのに使う。
    ///
    /// 行き先そのものにピンを立てると、天井の向こうを指す。その向きへ歩くと行き先の真下で行き止まりになり、
    /// 階段に気づけない（2026-12-26 の通しの再生の評価）。
    ///
    /// 座標は場所のローカル。階段は半階ごとに折り返し、東の一本で上がり始めて西の一本で上の階へ着く。
    /// 寸法は組み立て（<c>BuildDiveEstate</c>）と同じ値にする
    /// </summary>
    public static class DiveClimb
    {
        /// <summary>階の高さ。m</summary>
        public const float Storey = 2.8f;
        /// <summary>折り返しの踊り場の、階の床からの高さ。m</summary>
        public const float Turn = Storey * 0.5f;
        /// <summary>東の一本と西の一本の真ん中。x</summary>
        public const float East = 0.65f, West = -0.65f;
        /// <summary>階の床の踊り場で、段の手前に立つ所。z</summary>
        public const float Foot = -13.3f;
        /// <summary>折り返しの踊り場で、段を上がりきった所。z</summary>
        public const float Bend = -10.3f;
        /// <summary>段の一段目が終わる所。z。これより北の一階は階段の裏と庭</summary>
        const float FirstStep = -12.3f;
        /// <summary>庭から階段の口へ回る所。階段の塔のすぐ東。x</summary>
        public const float Side = 1.8f;
        /// <summary>折り返しの踊り場の南の縁。z</summary>
        const float BendEdge = -10.9f;
        /// <summary>上の階への行き先とみなす高さの差。m。最後の段を上がる途中からは行き先を直に指す</summary>
        public const float Above = 1f;
        /// <summary>床と踊り場の高さのゆとり。m</summary>
        const float Slack = 0.2f;

        /// <summary>
        /// 足元 foot から行き先 goal へ、次に向かう所。どちらも place の場所のローカル。
        /// 階段の無い場所と、同じ階か下の階への行き先なら goal のまま
        /// </summary>
        public static Vector3 Toward(string place, Vector3 foot, Vector3 goal)
        {
            if (place != DiveIds.Estate || goal.y - foot.y < Above) return goal;
            var floor = Mathf.Max(0f, Mathf.Floor((foot.y + Slack) / Storey)) * Storey;
            var up = foot.y - floor;
            // 東の一本の口に立っているか、段を上がっている途中
            var inEast = foot.x > 0f && foot.x < 1.3f && foot.z > Foot - 0.6f && foot.z < FirstStep;
            if (up < Slack && !inEast)
            {
                // 庭から来た時は、階段の裏を抜けられない。東の脇を南へ回ってから階段の口へ向かわせる
                if (floor <= 0f && foot.z > Foot + 0.3f) return new Vector3(Side, floor, Foot);
                return new Vector3(East, floor, Foot);
            }
            if (up < Turn - Slack || (up <= Turn + Slack && foot.z < BendEdge && foot.x > 0f)) return new Vector3(East, floor + Turn, Bend);
            // 折り返しの踊り場。先に西へ回り込ませる
            if (up <= Turn + Slack && foot.x > -0.1f) return new Vector3(West, floor + Turn, Bend);
            return new Vector3(West, floor + Storey, Foot);
        }
    }
}
