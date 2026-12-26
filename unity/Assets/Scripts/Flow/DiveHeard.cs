using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面4でこれまでに帯へ出した行。
    ///
    /// 同じ場所と同じ時刻を別の人から見る記憶は同じ行を持つ（十六人を渡ると202行のうち74行）。
    /// もう読んだ行はEで送らせず、薄い帯で流す（<c>DiveDirector.Say</c>）。読んだかどうかは行の文で比べる
    /// </summary>
    public sealed class DiveHeard
    {
        readonly HashSet<string> lines = new HashSet<string>();

        /// <summary>読んだ行の数。同じ文は一つに数える</summary>
        public int Count { get { return lines.Count; } }

        /// <summary>line をもう読んだか</summary>
        public bool Has(string line)
        {
            return !string.IsNullOrEmpty(line) && lines.Contains(line);
        }

        /// <summary>
        /// 名簿の行 said のうち lines の番号の行を、全部もう読んだか。会話ひとつが丸ごと読んだ行かを見る（<see cref="DiveOverhear"/>）。
        /// lines が空なら false
        /// </summary>
        public bool All(Said[] said, int[] lines)
        {
            if (said == null || lines == null || lines.Length == 0) return false;
            for (var i = 0; i < lines.Length; i++)
                if (lines[i] < 0 || lines[i] >= said.Length || !Has(said[lines[i]].line)) return false;
            return true;
        }

        /// <summary>line を読んだことにする。初めて読む行なら true</summary>
        public bool Add(string line)
        {
            return !string.IsNullOrEmpty(line) && lines.Add(line);
        }

        /// <summary>記憶するが残す形。読んだ行の文</summary>
        public string[] Lines()
        {
            var all = new string[lines.Count];
            lines.CopyTo(all);
            return all;
        }

        /// <summary>残した形 saved から読んだ行を戻す。前の中身は残さない</summary>
        public void Restore(string[] saved)
        {
            lines.Clear();
            for (var i = 0; saved != null && i < saved.Length; i++) Add(saved[i]);
        }

        /// <summary>行が出てから読み始めるまでの間。秒</summary>
        public const float Onset = 0.5f;

        /// <summary>
        /// もう読んだ行 line を出しておく秒。字数に perLetter を掛けて <see cref="Onset"/> を加え、least と most の間に収める。
        /// 知っている行を目で確認できるだけの長さで、初めて読む時より短い
        /// </summary>
        public static float Seconds(string line, float perLetter, float least, float most)
        {
            var letters = string.IsNullOrEmpty(line) ? 0 : line.Length;
            return Mathf.Clamp(Onset + perLetter * letters, least, Mathf.Max(least, most));
        }
    }
}
