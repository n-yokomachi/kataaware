using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面10で名を呼ばれた所の右上の行を頭から1字ずつ出す文字列。
    /// 行は右揃えなのでまだ出していない字も透明にして入れておく（<see cref="RowDrain.Hide"/>）。省くと字が増えるたびに行の頭が動く
    /// </summary>
    public static class RowType
    {
        /// <summary>出し始めてからt秒で出ている字の数。seconds秒で全部出る。空白も1字として数える</summary>
        public static int Shown(float t, float seconds, int length)
        {
            if (t < 0f || length <= 0) return 0;
            if (seconds <= 0f || t >= seconds) return length;
            return Mathf.Clamp(Mathf.FloorToInt(length * t / seconds) + 1, 1, length);
        }

        /// <summary>行rowを頭からshown字まで出した形。残りの字は透明にする。全部出たらタグの無いrowそのもの</summary>
        public static string Upto(string row, int shown)
        {
            if (string.IsNullOrEmpty(row)) return string.Empty;
            if (shown >= row.Length) return row;
            if (shown <= 0) return RowDrain.Hide + row;
            return row.Substring(0, shown) + RowDrain.Hide + row.Substring(shown);
        }
    }
}
