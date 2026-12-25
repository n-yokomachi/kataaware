using System;
using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// エンディングの景色の帯（シナリオ設計 13.1.1）。帯ごとに景色・時刻（空と光）・走り・入る秒を持つ。
    /// 場面 8 と同じく暗転を挟まずに切り替える（<see cref="EndingDirector"/> が明けてからの秒で DriveWorld の沿道と空を差し替える）。
    ///
    /// **並びは組み立ての表（BuildEndingLand.Route）、入る秒は <see cref="EndingBeats.BandFrom"/> の一か所。** ここは場面に書き込まれた値で、
    /// 帯を外すなら表の行を消して組み直す（残りの帯が同じ長さに分け直される）
    /// </summary>
    [Serializable]
    public sealed class EndingBand
    {
        [Tooltip("景色の名。確かめ用")]
        public string name;
        [Tooltip("この帯へ替わる秒（明け始めてから）。帯は秒の小さい順に並べる。最初の帯は 0")]
        public float from;
        [Tooltip("走る速さ。m/s")]
        public float speed = 9f;
        [Tooltip("路面の粗さ。1 が舗装")]
        public float rough = 1f;
        [Tooltip("空と光（時刻）。前照灯の強さ（beam）もここ")]
        public DriveSky sky;

        /// <summary>明けてからの秒 ride に出している帯の番号。from が ride を越えない最後の帯（明ける前は 0）。帯が無ければ -1</summary>
        public static int At(IList<EndingBand> bands, float ride)
        {
            if (bands == null || bands.Count == 0) return -1;
            var at = 0;
            for (var i = 1; i < bands.Count; i++)
                if (bands[i] != null && ride >= bands[i].from) at = i;
            return at;
        }
    }
}
