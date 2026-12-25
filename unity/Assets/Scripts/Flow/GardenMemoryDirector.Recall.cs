using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面 10 の途中で、同じ庭の記憶を片割れの手首からもう一度、最後まで見る所。進めるのは <see cref="FamilyDirector"/>。
    /// この部品は朝の村では無効のままなので、<see cref="RecallStep"/> と <see cref="Mouth"/> を呼び手が毎フレーム呼ぶ。
    ///
    /// 場面 6 と同じ椅子・同じ女性・同じ水・同じ歩きの線を使い、違う所だけをここに持つ。
    /// - 名を呼ぶ声は途切れず、口が動く間も周りの音は下がらない
    /// - 前の晩に途切れた隔たり（<see cref="CutDistance"/>）で音が一度細り、切れずに戻る。女性はそのまま歩き終える
    /// - 歩き終えた女性の顔から影が外れる（<see cref="Lit"/>）
    /// </summary>
    public sealed partial class GardenMemoryDirector
    {
        [Header("もう一度見る（場面 10）")]
        [Tooltip("影が外れた時の、女性の色の明るさ（色に掛ける）")]
        [SerializeField, Range(0f, 1f)] float shadeLit = 0.95f;
        [Tooltip("影が外れた時の、顔を照らす灯りの強さと広がり（度）と、置く所（顔から見上げる目の方へ、上へ、画面の右へ。m）。目より高くから当てると、額だけが白く飛んで眼窩と口の中が黒く落ちる")]
        [SerializeField] float litIntensity = 1.15f;
        [SerializeField] float litAngle = 62f;
        [SerializeField] float litAhead = 0.7f;
        [SerializeField] float litAbove = 0.08f;
        [SerializeField] float litAside = 0.12f;
        [Tooltip("影が外れた時の、顔を照らす灯りの色。口元だけを照らす夕日の色のままだと、顔が橙の一色になって肌も髪も見分けられない")]
        [SerializeField] Color litColor = new Color(1f, 0.80f, 0.62f);
        [Tooltip("影が外れた女性の、ほほえんで開いた口。度")]
        [SerializeField] float litOpen = 1f;
        [Tooltip("目の前に立った女性の板を、顔からどれだけ左へ離すか（目から見た角。度）と、板の大きさ")]
        [SerializeField] float boardAside = 25f;
        [SerializeField] float boardSpan = 0.45f;
        [Tooltip("前の晩に途切れた隔たりを越えた所で、細りきった音を戻すまでの秒と、戻す秒")]
        [SerializeField] float recallHold = 0.35f;
        [SerializeField] float recallBack = 1.0f;

        /// <summary>顔の影の外れ具合。0 で場面 6 のまま、1 で外れきる</summary>
        float lit;
        /// <summary>主の方へ向いてからの秒。まだなら負</summary>
        float callClock = -1f;
        /// <summary>向いてから口が動き出すまでと、口が動いている秒</summary>
        float callWait, callSeconds;
        /// <summary>花の方へ向き直って水を撒いているか</summary>
        bool working;
        bool crossed;
        float crossClock;
        ThinBeats crossing;

        /// <summary>口元の灯りの、組み立てた時の色</summary>
        Color mouthTint;

        /// <summary>片割れと、影の外れた女性がほほえむ顔の番号（<see cref="PersonMotion.Mood"/>）。片割れの表情の並び（<see cref="ReunionDirector.SpeakMood"/> まで）の次</summary>
        public const int SmileMood = 5;

        /// <summary>
        /// 椅子に座って、目の前に立つ人の顔を見上げる時に、狙いを顔から下げる長さ。m。
        /// 顔を画面の真ん中に据えると上の半分が空だけになるので、顔が上の三分の一に来るように下を見る。戻った朝の片割れの顔も同じ高さに来る
        /// </summary>
        public const float SeatedDrop = 0.2f;

        /// <summary>主の足元と体の向き（目がここから前へ eyeLead、上へ <see cref="SeatEyeHeight"/> に来る）。場面 10 の主人公が同じ椅子に座るために読む</summary>
        public Transform SeatSpot { get { return seat; } }

        public float SeatEyeHeight { get { return seatEyeHeight; } }

        /// <summary>主の椅子と、夕日の方へ回した向き（度）。場面 10 で片割れが手で回す</summary>
        public Transform HostSeat { get { return turnedChair; } }

        public float HostSeatYaw { get { return turnedChairYaw; } }

        /// <summary>主の深く吸う息の大きさ</summary>
        public float BreathVolume { get { return breathVolume; } }

        /// <summary>潜る所と戻る所の、途切れの音</summary>
        public AudioClip Glitch { get { return glitch; } }

        /// <summary>もう一度見ている女性の人の動き。表情を掛けるために読む</summary>
        public PersonMotion WomanMotion { get { return womanMotion; } }

        /// <summary>もう一度見ている女性の顔の真ん中。目を向ける先に使う</summary>
        public Vector3 WomanFace { get { return head != null ? head.position + Vector3.up * 0.07f : woman.transform.position + Vector3.up * 1.55f; } }

        /// <summary>顔の影の外れ具合（0〜1）</summary>
        public float Lit { get { return lit; } set { lit = Mathf.Clamp01(value); } }

        /// <summary>女性が歩き終えて、主の前に立っているか</summary>
        public bool Arrived { get { return Walking && WalkClock >= woman.Until; } }

        /// <summary>前の晩に途切れた隔たりを越えたか</summary>
        public bool Crossed { get { return crossed; } }

        /// <summary>
        /// もう一度見る所を始める。時刻を夕方にし、主を椅子に据え、女性に水を撒かせる。画面が黒い間に呼ぶ。
        /// 見回しは返す（歩けない）
        /// </summary>
        public void BeginRecall()
        {
            Wake();
            beat = Beat.Recall;
            lit = 0f;
            callClock = -1f;
            working = false;
            crossed = false;
            crossClock = 0f;
            crossing = new ThinBeats(thinSeconds, recallHold, recallBack);
            if (mouthLight != null) mouthTint = mouthLight.color;
            Open();
            Unattend();
        }

        /// <summary>
        /// 夕方の庭を起こして読み込みを済ませる・戻す。画面を絵が覆っている間に、起こして一こま描かせてから戻す。
        /// 初めて起こす所で画が止まるのを、もう一度見る所の頭に出さない
        /// </summary>
        public void WarmRecall(bool on)
        {
            if (beat != Beat.Off) return;
            if (memory != null) memory.SetActive(on);
            if (hour != null) hour.Set(on ? VillageHour.Hour.Evening : VillageHour.Hour.Morning);
        }

        /// <summary>一フレーム分</summary>
        public void RecallStep(float dt)
        {
            if (beat != Beat.Recall || woman == null) return;
            clock += dt;
            if (callClock >= 0f) callClock += dt;
            if (working)
            {
                garden += dt;
                Woman(dt);
                if (Arrived) woman.transform.rotation = Quaternion.Euler(0f, TowardHost(), 0f);
            }
            else
            {
                var called = callClock >= 0f;
                woman.Play(0f);
                woman.transform.rotation = Quaternion.Euler(0f, called ? TowardHost() : flowerYaw, 0f);
                Spray(!called);
                Water(!called, false);
            }
            if (!crossed && Walking && Apart <= cutDistance) crossed = true;
            if (crossed && crossClock < crossing.End)
            {
                crossClock += dt;
                SetDuck(crossClock < crossing.End ? crossing.Level(crossClock) : 1f);
            }
            // 影が外れるのに合わせてほほえむ。続けて同じ所に立つ片割れと同じ笑みにして、二人が同じ顔だと分かるようにする。
            // 満面の笑み（FamilyDirector.JoyMood）は、見上げる目からだと前歯の数本だけが見え、口の両脇が黒く抜けた
            if (womanMotion != null) womanMotion.Mood(SmileMood, Gaze.Ease(lit));
            Board();
            Shadow();
        }

        /// <summary>主の方を向いて名を呼ぶ。口は wait 秒後から seconds 秒動く</summary>
        public void RecallCall(float wait, float seconds)
        {
            callWait = Mathf.Max(0f, wait);
            callClock = 0f;
            callSeconds = seconds;
            Attend();
        }

        /// <summary>呼び終えて花の方へ向き直り、水を撒く</summary>
        public void RecallWork()
        {
            working = true;
            garden = 0f;
            noticeAt = -1f;
            stopped = false;
        }

        /// <summary>水を止めてホースを置き、歩いてくる。水を撒き直す前に呼ばれても、少し撒いてから止める</summary>
        public void RecallCome()
        {
            if (!working) RecallWork();
            noticeAt = Mathf.Max(garden, sprayAt + 1f);
        }

        /// <summary>女性の板を出す。locked なら二行目に「防壁あり」、そうでなければ二行目は空</summary>
        public void RecallBoard(string row, bool locked)
        {
            if (panel == null || woman == null) return;
            panel.Prefer(-1f);
            panel.Show(woman.transform, GardenMemory.Row, row);
            panel.Lock(locked ? HoloPanel.Locked : "　");
            Board();
        }

        /// <summary>目の前に立った女性の板を、顔の左に据える。肩の脇へ任せると、近すぎて板が顔に掛かる</summary>
        void Board()
        {
            if (panel == null || !panel.Showing || !Arrived || head == null || player == null) return;
            var eye = player.Eye.position;
            panel.Pin(eye + Quaternion.Euler(0f, -boardAside, 0f) * (head.position + Vector3.up * 0.07f - eye), boardSpan);
        }

        public void RecallBoardOff() { Drop(); }

        /// <summary>もう一度見ている間に、名を呼ぶ口が動いているか</summary>
        bool RecallSpeaking { get { return beat == Beat.Recall && callClock >= callWait && callClock < callWait + callSeconds; } }

        /// <summary>影の外れた顔を照らす。口元の灯りを顔全体へ広げて、見上げる目の少し上の脇から当てる</summary>
        void FaceLit(Vector3 eye, Vector3 top)
        {
            var toEye = eye - top;
            toEye = toEye.sqrMagnitude > 1e-6f ? toEye.normalized : Vector3.forward;
            var aside = Vector3.Cross(toEye, Vector3.up).normalized;
            var aim = Vector3.Lerp(MouthPoint(), top, lit);
            var from = Vector3.Lerp(mouthLight.transform.position, top + toEye * litAhead + Vector3.up * litAbove + aside * litAside, lit);
            mouthLight.transform.SetPositionAndRotation(from, Quaternion.LookRotation(aim - from));
            mouthLight.spotAngle = Mathf.Lerp(20f, litAngle, lit);
            mouthLight.innerSpotAngle = mouthLight.spotAngle * 0.5f;
            mouthLight.intensity = Mathf.Lerp(mouthLight.intensity, litIntensity, lit);
            mouthLight.color = Color.Lerp(mouthTint, litColor, lit);
            mouthLight.enabled = true;
        }

        /// <summary>
        /// もう一度見る所を終える。場面 6 の物を伏せ、時刻と格子戸と画面を朝の形へ戻す。椅子は回したまま（片割れが回した向き）。
        /// 右上の行と、主人公の置き場は呼び手が戻す
        /// </summary>
        public void EndRecall()
        {
            if (beat != Beat.Recall) return;
            Drop();
            Unattend();
            Spray(false);
            if (spray != null) spray.Clear(true);
            if (water != null) water.Stop();
            if (steps != null) steps.Stop();
            if (noise != null) noise.Stop();
            SetDuck(1f);
            lit = 0f;
            if (mouthLight != null) mouthLight.color = mouthTint;
            if (memory != null) memory.SetActive(false);
            if (hour != null) hour.Set(VillageHour.Hour.Morning);
            for (var i = 0; i < morningOnly.Length; i++)
                if (morningOnly[i] != null) morningOnly[i].enabled = true;
            if (hud != null) { hud.SetMemory(false); hud.SetHaze(0f); hud.SetPrompt(null); }
            if (player != null) player.EyeOffset = Vector3.zero;
            beat = Beat.Off;
        }
    }
}
