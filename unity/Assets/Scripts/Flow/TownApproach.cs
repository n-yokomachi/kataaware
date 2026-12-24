using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 朝の道の終わりで村へ近づく所。村の入口（教会の塔と白い屋根の家と村の名の札）を停める目当てにする。
    ///
    /// 入口は独白を送り切った所で霧の奥へ置く（<see cref="Place"/>）。そこから先は走った分だけ近づく。
    /// 入口が停める案内の距離へ入ると案内を出す（<see cref="Near"/>）。
    /// 入口の前まで来ても走っていたら車が自分でブレーキを掛けて入口の前で停まる（<see cref="Halt"/>）。入口を通り過ぎる事は無い。
    ///
    /// ここは距離から順を決めるだけを受け持つ。物を置くのは <see cref="DriveWorld.Stand"/>、車を動かすのと案内を書くのは <see cref="DriveDirector"/>。
    /// MonoBehaviour の外に出してあるのはテストで丸ごと確認するため
    /// </summary>
    public sealed class TownApproach
    {
        /// <summary>入口の区切りの頭の距離。m。帯に入ってから走った距離と同じ所から測る。置いていなければ無限大</summary>
        public float At { get; private set; } = float.PositiveInfinity;

        /// <summary>入口を置いたか</summary>
        public bool Placed { get { return !float.IsPositiveInfinity(At); } }

        /// <summary>車が自分で停まり始めたか</summary>
        public bool Halting { get; private set; }

        /// <summary>入口を置く前の形へ戻す</summary>
        public void Reset()
        {
            At = float.PositiveInfinity;
            Halting = false;
        }

        /// <summary>
        /// 入口を置く距離。m。今の距離 from から ahead m以上先で、最後の曲がりの終わり bendEnd から straight m以上先。
        /// 霧の奥に置けて、曲がりを抜けた後の真っ直ぐな道の脇に来る所になる。曲がらない道では bendEnd に負の無限大を渡す
        /// </summary>
        public static float Site(float from, float ahead, float bendEnd, float straight)
        {
            return Mathf.Max(from + ahead, bendEnd + straight);
        }

        /// <summary>
        /// 曲がりの繰り返しを終える時に <see cref="RoadBend.Close"/> へ渡す距離。m。
        /// 入口までの距離の下限 ahead と入口の手前の真っ直ぐな道の下限 straight と、曲がりの始まりから次の曲がりの始まりまでの距離 pitch から決める。
        /// この距離を渡すと、最後の曲がりの終わりは今の距離からこの距離以上先に来て、超える分は pitch より短い。
        /// 入口までの距離が ahead を超える分と、真っ直ぐな道が straight を超える分は、どちらも pitch の半分までに収まる
        /// </summary>
        public static float BendLead(float ahead, float straight, float pitch)
        {
            return Mathf.Max(0f, ahead - straight - pitch * 0.5f);
        }

        /// <summary>z が span の x と y の間にあるか。端も含む</summary>
        public static bool Within(float z, Vector2 span)
        {
            return z >= span.x && z <= span.y;
        }

        /// <summary>入口を距離 at の所に置いた事にする。at は帯に入ってから走った距離と同じ所から測る</summary>
        public void Place(float at)
        {
            At = at;
            Halting = false;
        }

        /// <summary>入口の区切りの頭が車の何m先にあるか。travelled は帯に入ってから走った距離。置いていなければ無限大</summary>
        public float Ahead(float travelled)
        {
            return At - travelled;
        }

        /// <summary>停める案内を出す所か。入口の区切りの頭が span の間に来ている時</summary>
        public bool Near(float travelled, Vector2 span)
        {
            return Within(Ahead(travelled), span);
        }

        /// <summary>
        /// 車が自分で停まる番か。入口の区切りの頭が stopAt m先に来る所で停まれるように始める。
        /// 今の速さ speed（m/s）から減速 brake（m/s²）で止まるまでに走る距離だけ手前で始まる。一度始めたら置き直すまで続ける。置く前は始まらない
        /// </summary>
        public bool Halt(float travelled, float speed, float stopAt, float brake)
        {
            if (Halting) return true;
            var room = brake > 0f ? speed * speed / (2f * brake) : 0f;
            Halting = Ahead(travelled) <= stopAt + room;
            return Halting;
        }
    }
}
