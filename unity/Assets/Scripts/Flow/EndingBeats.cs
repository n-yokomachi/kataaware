using System;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// エンディング（シナリオ設計 13 節）の段取りの秒。絵に依らない計算だけを持ち、EndingDirector が音と画面へ繋ぐ。
    ///
    /// 秒は二つの時計で持つ。
    /// <list type="bullet">
    /// <item>**場面の時計**: 場面を読んだ所から。黒のあいだ（鍵の音）だけ使う。鍵の音の展開を待った分は進まない</item>
    /// <item>**走りの時計**: 明け始めた所から。目・景色の切り替え・クレジット・終わりのフェードをすべてこちらで数える。
    /// コンソールを開いている間は進まない</item>
    /// </list>
    /// **値はどれも仮置き。** 組み立て（BuildEnding）が書き、オーナーが Inspector で詰める
    /// </summary>
    [Serializable]
    public sealed class EndingBeats
    {
        [Header("黒のあいだ（場面の時計）")]
        [Tooltip("場面の頭から、イグニッションの音を鳴らすまで。秒。黒のまま音の無い間")]
        public float ignitionAt = 0f;
        [Tooltip("イグニッションの素材を、頭から何秒の所から鳴らすか。頭の 3.8 秒は鍵束と鍵を差す音なので飛ばす")]
        public float ignitionFrom = 3.8f;
        [Tooltip("イグニッションを鳴らしてから明け始めるまで。秒。走行音もここから鳴らし始める。" +
            "Ignition.wav は 4.0 秒で鍵が回り、5.3〜6.2 秒でエンジンが吹き上がる。吹き上がりは明けていく絵に重ねる")]
        public float openAfter = 1.0f;
        [Tooltip("明けてから、イグニッションの残りを消しきるまで。秒")]
        public float ignitionFade = 2.5f;

        [Header("走りの時計（明け始めてからの秒）")]
        [Tooltip("黒から明けきるまで。秒")]
        public float openFade = 1.5f;
        [Tooltip("目が助手席の片割れへ向き始める秒（明けてから 5 秒）")]
        public float glanceAt = 5.0f;
        [Tooltip("目を回す秒。PlayerController.Face と同じ 1 秒のなめらかな回り")]
        public float glanceTurn = PlayerController.FaceSeconds;
        [Tooltip("片割れの方を向いたまま留まる秒")]
        public float glanceHold = 2.2f;
        [Tooltip("クレジットが画面の下の縁から入り始める秒。目が前へ戻った後。景色が一つ目から二つ目へ替わるのも同じ時")]
        public float creditsFrom = 10.5f;
        [Tooltip("クレジットの最後の行が流す所の真ん中に着く秒。最後の景色（夜の湖）が入るのと同じ時。そこで止まり、フェードアウトまで留まる。" +
            "一行は下の縁から上の縁まで約 12 秒で抜ける")]
        public float creditsTo = 50.5f;
        [Tooltip("フェードアウトを始める秒")]
        public float fadeOutFrom = 58.5f;
        [Tooltip("黒になりきる秒。走行音も一緒に消える")]
        public float fadeOutTo = 61.5f;
        [Tooltip("黒になりきってから、タイトルの画面へ戻るまで。秒")]
        public float titleAfter = 1.5f;

        /// <summary>明け始める場面の秒</summary>
        public float OpenAt { get { return ignitionAt + openAfter; } }

        /// <summary>
        /// count 個の景色の which 番（0 から）へ替わる秒。一つ目は頭から、二つ目はクレジットと一緒に入り、
        /// 残りはフェードアウトまでを同じ長さに分ける。最後の景色だけは、黒になりきるまでの分だけ長い
        /// </summary>
        public float BandFrom(int which, int count)
        {
            if (which <= 0 || count < 2) return 0f;
            return creditsFrom + (fadeOutFrom - creditsFrom) * (which - 1) / (count - 1);
        }

        /// <summary>走行音の大きさの割合。明けた時から鳴り、終わりの黒と一緒に消える</summary>
        public float Road(float ride)
        {
            if (ride < 0f) return 0f;
            return ride < fadeOutFrom ? 1f : 1f - Cover(ride);
        }

        /// <summary>
        /// 画面を覆う黒の濃さ。明ける前は黒、openFade 秒で明け、fadeOutFrom から fadeOutTo でまた黒へ
        /// </summary>
        public float Cover(float ride)
        {
            if (ride < 0f) return 1f;
            if (ride >= fadeOutTo) return 1f;
            if (ride >= fadeOutFrom)
                return fadeOutTo > fadeOutFrom ? Mathf.Clamp01((ride - fadeOutFrom) / (fadeOutTo - fadeOutFrom)) : 1f;
            if (openFade <= 0f) return 0f;
            return 1f - Mathf.Clamp01(ride / openFade);
        }

        /// <summary>
        /// 目が片割れへ向いている割合。0 は前、1 は片割れ。回るあいだは PlayerController.Face と同じなめらかさ（<see cref="Gaze.Ease"/>）
        /// </summary>
        public float Glance(float ride)
        {
            var t = ride - glanceAt;
            if (t <= 0f) return 0f;
            if (t < glanceTurn) return Gaze.Ease(t / glanceTurn);
            t -= glanceTurn;
            if (t < glanceHold) return 1f;
            t -= glanceHold;
            if (t < glanceTurn) return 1f - Gaze.Ease(t / glanceTurn);
            return 0f;
        }

        /// <summary>目が前へ戻りきる秒</summary>
        public float GlanceEnd { get { return glanceAt + glanceTurn * 2f + glanceHold; } }

        /// <summary>クレジットの流れの割合。0 は最初の行が画面の下の縁、1 は最後の行が流す所の真ん中</summary>
        public float Roll(float ride)
        {
            if (creditsTo <= creditsFrom) return ride >= creditsFrom ? 1f : 0f;
            return Mathf.Clamp01((ride - creditsFrom) / (creditsTo - creditsFrom));
        }

        /// <summary>クレジットを出しているか（入り始めてから、黒になりきるまで）</summary>
        public bool Rolling(float ride)
        {
            return ride >= creditsFrom && ride < fadeOutTo;
        }

        /// <summary>タイトルの画面へ戻る秒</summary>
        public float EndAt { get { return fadeOutTo + titleAfter; } }

        /// <summary>終わったか</summary>
        public bool Finished(float ride)
        {
            return ride >= EndAt;
        }

        /// <summary>イグニッションの残りの大きさの割合。明けてから ignitionFade 秒で消える</summary>
        public float IgnitionTail(float ride)
        {
            if (ride <= 0f) return 1f;
            if (ignitionFade <= 0f) return 0f;
            return 1f - Mathf.Clamp01(ride / ignitionFade);
        }
    }
}
