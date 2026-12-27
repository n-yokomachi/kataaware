using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面4で、行を全部もう読んだ会話を、主を止めずに流す列。
    ///
    /// 同じ朝を別の人から見る記憶では、会話ひとつが丸ごともう読んだ行になる（動作確認の順に16人を渡ると、もう読んだ69行のうち52行がこの形）。
    /// その会話は相手を選ばせず、済んだ事にして、行だけを薄い帯で順に出す。歩く事も見回す事も止めない。
    /// 読んでいない会話が残る記憶では、行を流し終えるまで潜る板を出さない（DiveDirector の Divable）。
    /// ここは出す順と秒と、流し終えていない会話の数だけを持つ。帯へ出すのと人の動きの合図は <c>DiveDirector.Overhear</c>
    /// </summary>
    public sealed class DiveOverhear
    {
        /// <summary><see cref="Tick"/> の返す値。出ている行はそのまま</summary>
        public const int Same = -1;
        /// <summary><see cref="Tick"/> の返す値。出していた行を出し終えて、続けて出す行が無いので帯を下げる</summary>
        public const int Ended = -2;

        /// <summary>まだ流し始めていない会話。会話ごとに、出す行の名簿の said での番号</summary>
        readonly Queue<int[]> waiting = new Queue<int[]>();
        /// <summary>いま流している会話の行。流していなければ null</summary>
        int[] now;
        /// <summary><see cref="now"/> の中で次に出す行</summary>
        int next;
        /// <summary>行を帯に出しているか</summary>
        bool showing;
        float left;

        /// <summary>行を出しているか、出す行が残っているか</summary>
        public bool Flowing { get { return now != null || waiting.Count > 0; } }

        /// <summary>
        /// 会話を流している途中か。最初の行を出してから最後の行を出し終えるまで。途中の行を待たせて帯を下げている間も true。
        /// 次の会話を待たせている間は false
        /// </summary>
        public bool Busy { get { return now != null; } }

        /// <summary>行を流し終えていない会話の数。最後の行を出し終えた会話から減る</summary>
        public int Open { get { return waiting.Count + (now != null ? 1 : 0); } }

        /// <summary>次に帯へ出す行の番号。無ければ -1。呼び手はこの行を見て、出すのを待たせるかを決める（<see cref="Tick"/> の wait）</summary>
        public int Next { get { return Midway ? now[next] : waiting.Count > 0 ? waiting.Peek()[0] : -1; } }

        /// <summary><see cref="Next"/> の行が、まだ流し始めていない会話の最初の行か</summary>
        public bool Opens { get { return !Midway && waiting.Count > 0; } }

        /// <summary>流している会話に、まだ出していない行が残っているか</summary>
        bool Midway { get { return now != null && next < now.Length; } }

        /// <summary>列へ入れた最後の行の番号。入れていなければ -1。流し終えた時に出ている行は、この番号まで</summary>
        public int Last { get; private set; } = -1;

        /// <summary>
        /// 出た行の数が cue になると来る合図を、まだ帯に出ていない行が持つか。今までに出た行の数は spoken。
        /// 流し終えた時に出ている行の数は <see cref="Last"/> + 1
        /// </summary>
        public bool Holds(int cue, int spoken)
        {
            return Flowing && Comes(cue, spoken, Last + 1);
        }

        /// <summary>出た行の数が spoken から count へ進むと、出た行の数が cue になると来る合図が来るか。もう来た合図と、行を待たない合図（負）は false</summary>
        public static bool Comes(int cue, int spoken, int count)
        {
            return spoken < cue && cue <= count;
        }

        /// <summary>聞いた会話の行で歩き出した人を速く歩かせる倍の上限（<see cref="Pace"/>）</summary>
        public const float FlowPace = 1.5f;

        /// <summary>
        /// 速めた歩きの速さの上限。その人の自然な歩きの速さに対する比。走りの動きに移る速さ（<see cref="PersonMotion.RunEnter"/>）より低く取る。
        /// 人の速さは 1/12 秒のこまごとに測るので、30 fps では測った速さが実の速さの 0.8 倍から 1.2 倍に振れる。
        /// 上限いっぱいで歩く人の測った速さが 1.2 倍に振れても、走りの動きに移らない
        /// </summary>
        public const float FlowStride = 1.3f;

        /// <summary>
        /// 聞いた会話の行で歩き出した人を速く歩かせる倍。speed は速めない時のいまの速さ、natural はその人の自然な歩きの速さ（m/s）。
        /// <see cref="FlowPace"/> 倍まで速めるが、速めた速さが自然な歩きの <see cref="FlowStride"/> 倍を超えない所で止める。
        /// 元からそれより速く歩く人は速めない。ゆっくり歩く人ほど大きく速まる
        /// </summary>
        public static float Pace(float speed, float natural)
        {
            if (speed <= 0f) return FlowPace;
            return Mathf.Clamp(FlowStride * natural / speed, 1f, FlowPace);
        }

        /// <summary>
        /// 会話ひとつ分の行（名簿の said での番号を並びの順に）を列の後ろへ入れる。from より前の番号の行はもう出た行で、入れない
        /// （流している途中で記憶した所から続ける時）。入れる行が無ければ会話も数えない
        /// </summary>
        public void Add(int[] more, int from = 0)
        {
            var skip = 0;
            while (more != null && skip < more.Length && more[skip] < from) skip++;
            if (more == null || skip >= more.Length) return;
            var rest = more;
            if (skip > 0)
            {
                rest = new int[more.Length - skip];
                System.Array.Copy(more, skip, rest, 0, rest.Length);
            }
            waiting.Enqueue(rest);
            Last = rest[rest.Length - 1];
        }

        /// <summary>
        /// 1フレーム分。次の行を出す時はその行の番号を返す。呼び手は行を帯へ出して、出しておく秒を <see cref="Hold"/> で入れる。
        /// 出していた行を出し終えて続けて出す行が無ければ <see cref="Ended"/>、変わらなければ <see cref="Same"/>。
        /// wait の間は、次の行（<see cref="Next"/>）を出さない。出していた行を出し終えたら <see cref="Ended"/> を返して帯を下げさせ、
        /// wait が外れた所で続きの行を出す。会話の途中の行でも、次の会話の最初の行でも同じ
        /// </summary>
        public int Tick(float dt, bool wait = false)
        {
            var over = false;
            if (showing)
            {
                left -= dt;
                if (left > 0f) return Same;
                showing = false;
                if (next >= now.Length) now = null;
                over = true;
            }
            if (wait || !Flowing) return over ? Ended : Same;
            if (now == null)
            {
                now = waiting.Dequeue();
                next = 0;
            }
            showing = true;
            left = 0f;
            return now[next++];
        }

        /// <summary>いま出した行を出しておく秒</summary>
        public void Hold(float seconds)
        {
            left = Mathf.Max(0f, seconds);
        }

        /// <summary>残りを出さずにやめる。まだ出していない行の番号を並びの順に返す</summary>
        public int[] Drop()
        {
            var rest = new List<int>();
            for (var i = next; now != null && i < now.Length; i++) rest.Add(now[i]);
            foreach (var talk in waiting) rest.AddRange(talk);
            Clear();
            return rest.ToArray();
        }

        /// <summary>列を空にする。記憶を替える時</summary>
        public void Clear()
        {
            waiting.Clear();
            now = null;
            next = 0;
            showing = false;
            left = 0f;
            Last = -1;
        }
    }
}
