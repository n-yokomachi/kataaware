using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 次に話す所までの道の、次の曲がり角。大きいピンを立てるのに使う。
    /// 公営住宅では外階段の曲がり角、台所の家では部屋の戸口を先に指す。
    ///
    /// 行き先そのものにピンを立てると、天井の向こうを指す。その向きへ歩くと行き先の真下で行き止まりになり、
    /// 階段に気づけない。台所から廊下への行き先でも、まっすぐ従うと壁で止まる（2026-12-26 の通しの再生の評価）。
    ///
    /// 座標は場所のローカル。階段は半階ごとに折り返し、東の一本で上がり始めて西の一本で上の階へ着く。
    /// 寸法は組み立て（<c>BuildDiveEstate</c>、<c>BuildDiveKitchen</c>）と同じ値にする
    /// </summary>
    public static class DiveWay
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
        /// 台所の家の、台所と廊下を分ける壁と、廊下と居間を分ける壁の真ん中。z
        /// </summary>
        public const float KitchenWall = -0.05f, LoungeWall = -2.8f;
        /// <summary>台所の戸口と居間の戸口の真ん中。x</summary>
        public const float KitchenDoor = 0f, LoungeDoor = -0.3f;
        /// <summary>台所の家の階段の下。段の手前の廊下で、階段の幅の真ん中</summary>
        const float StairX = 1.9f, StairFoot = -0.55f;
        /// <summary>戸口をくぐる前に立つ所の、壁からの隔たり。m</summary>
        const float DoorStep = 0.5f;
        /// <summary>戸口の正面へ来た後に指す、向こう側の所の壁からの隔たり。m。近いとピンが足元に来て画面の下の端に張り付く</summary>
        const float DoorPast = 1.3f;
        /// <summary>戸口の真ん中からこれより横にいる間は、先に戸口の正面へ向かわせる。m</summary>
        const float DoorAside = 0.22f;

        /// <summary>
        /// 足元 foot から行き先 goal へ、次に向かう所。どちらも place の場所のローカル。
        /// 同じ部屋の行き先と、公営住宅の同じ階か下の階への行き先なら goal のまま
        /// </summary>
        public static Vector3 Toward(string place, Vector3 foot, Vector3 goal)
        {
            if (place == DiveIds.Kitchen) return Door(foot, goal);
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

        /// <summary>台所の家。行き先が隣の部屋なら、まず戸口の正面、次に戸口の向こう側を指す</summary>
        static Vector3 Door(Vector3 foot, Vector3 goal)
        {
            // 階段と二階は廊下からしか行けない。下りる時は先に階段の下へ向かわせ、上がる時は廊下に出るまで階段の下を行き先にする
            var above = foot.y > Slack;
            if (above && goal.y > Slack) return goal;
            if (above) return new Vector3(StairX, 0f, StairFoot);
            var climb = goal.y > Slack;
            var from = Room(foot.z);
            var to = climb ? 1 : Room(goal.z);
            if (from == to)
                return climb && Mathf.Abs(foot.x - StairX) > 0.4f ? new Vector3(StairX, 0f, StairFoot) : goal;
            // 台所 0、廊下 1、居間 2。一つずつ通る
            var south = to > from;
            var kitchen = from == 0 || (from == 1 && !south);
            var wall = kitchen ? KitchenWall : LoungeWall;
            var x = kitchen ? KitchenDoor : LoungeDoor;
            var side = Mathf.Abs(foot.x - x) > DoorAside ? 1f : -1f;
            return new Vector3(x, 0f, wall + (south ? 1f : -1f) * side * (side > 0f ? DoorStep : DoorPast));
        }

        static int Room(float z)
        {
            return z > KitchenWall ? 0 : z > LoungeWall ? 1 : 2;
        }
    }
}
