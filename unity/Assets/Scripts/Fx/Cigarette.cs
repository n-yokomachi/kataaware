using System;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 一本吸い終わるまでの音と煙。SmokeBeats の時刻表どおりに、
    /// ジッポ（開く・点く・閉じる）→ 点いた瞬間に煙草に火が移った音 → 吸う息 → 吐く息、を決めた回数だけ並べる。
    /// ジッポの音と火が移った音が鳴りきってから最初の吸う息までには、向き直す間（turn）を挟める（場面 1）。
    /// 場面 1 は火を点けたまま、向き直す手前で時刻表を止めておける（hold。煙草を取った 1 ページを送るまで。<see cref="Release"/> で進める）。
    /// 煙は火が点いたところから立ちはじめ、吐く息に合わせてひと吹き足す。
    /// 場面 1・5・8 が同じ仕組みを使う（同じ主人公の同じジッポ）。
    ///
    /// **場面5と場面7は押している間だけ吸う。** 場面5は <see cref="Light"/> に0を渡して火が移る所までを時刻表で進める。
    /// 場面7は火の点いた吸いさしなので時刻表を使わない。どちらも <see cref="OpenHold"/> の後に <see cref="DrawIn"/> で吸い始めて
    /// <see cref="LetOut"/> で吐く。長さは <see cref="SmokeHold"/> が決める。
    /// 途中で音量を下げて止めるのでこの間の吸う音と吐く音は専用の音源で鳴らす。<see cref="voice"/> はほかの音と共用なので音量を変えない
    /// </summary>
    [DefaultExecutionOrder(15)]
    public sealed class Cigarette : MonoBehaviour
    {
        [SerializeField] SmokePuffs puffs;
        [Tooltip("ジッポと息を鳴らす。口元に置く")]
        [SerializeField] AudioSource voice;
        [Tooltip("ジッポの音（Zippo.wav）。開く・点く・閉じるが一つに入っている。点く時刻は SmokeBeats.StrikeInZippo")]
        [SerializeField] AudioClip zippo;
        [Tooltip("煙草に火が移った音（CigaretteLit.wav）。ジッポが点いた瞬間から鳴らす")]
        [SerializeField] AudioClip lit;
        [SerializeField] AudioClip drag;
        [SerializeField] AudioClip blow;

        float elapsed = -1f;
        int drags;
        /// <summary>ジッポの音と火が移った音が鳴りきってから吸い始めるまでに挟む、向き直す間。秒</summary>
        float turn;
        int nextDrag;
        int nextBlow;
        bool opened;
        bool caught;
        /// <summary>向き直す手前で時刻表を止めておくか</summary>
        bool held;

        /// <summary>押している間だけ吸う一服の段。無し、手を口元へ運んでいる、吸っている、肺に留めている、吐いている、次を吸えるまでの間</summary>
        enum Breath { None, Lift, In, Keep, Out, Gap }

        /// <summary>押している間だけ吸う操作を受けているか</summary>
        bool open;
        Breath breath;
        /// <summary>今の段に入ってからの秒</summary>
        float since;
        /// <summary>今の一口で吸った秒</summary>
        float taken;
        /// <summary>今の一口を吐く長さ。秒</summary>
        float blowLength;
        bool letGo;
        /// <summary>吸う音を止め始めてからの秒。止めていなければ負</summary>
        float fading = -1f;
        AudioSource drawVoice;
        AudioSource blowVoice;
        /// <summary>コンソールを開いている間の吸う音と吐く音を止めているか</summary>
        bool hushed;
        /// <summary>指に挟んだ煙草の火の芯と縁。無ければ明るさを変えない</summary>
        Renderer ember;
        Renderer emberEdge;
        /// <summary>火の強まり。0は吸っていない時で1はいちばん強まった時</summary>
        float heat;
        MaterialPropertyBlock block;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        /// <summary>吸い始めてから火が強まりきるまでの秒と吸い終えてから戻りきるまでの秒。色と同じく映り込みの煙草（<see cref="MirrorSmoking"/>）と揃える</summary>
        const float EmberRise = 0.4f;
        const float EmberFall = 0.8f;

        /// <summary>吐き始めるたびに知らせる。何服目かを渡す。0 から数える</summary>
        public event Action<int> Blew;

        /// <summary>吸っている最中か。押している間だけ吸う一服では吸い始めてから吐き終わるまで。動作確認から読む</summary>
        public bool Smoking { get { return elapsed >= 0f || Breathing; } }

        /// <summary>いま <see cref="DrawIn"/> で吸い始められるか</summary>
        public bool CanDraw { get { return open && elapsed < 0f && breath == Breath.None; } }

        /// <summary><see cref="DrawIn"/> の一口の途中か。煙草を口元へ運び始めてから吐き終わるまで</summary>
        public bool Breathing { get { return Drawing || breath == Breath.Keep || breath == Breath.Out; } }

        /// <summary>吐いている間か吐き終わって次をまだ吸えない間か</summary>
        public bool Exhaling { get { return breath == Breath.Out || breath == Breath.Gap; } }

        /// <summary><see cref="DrawIn"/> で煙草を口元へ運んでから吸い終わるまでの間か。肺に留めている間と吐いている間は含めない。煙草を口元へ運ぶ手（<see cref="SmokeArm"/>）が読む</summary>
        public bool Drawing { get { return breath == Breath.Lift || breath == Breath.In; } }

        /// <summary><see cref="OpenHold"/> の後に <see cref="DrawIn"/> で吸った秒の合計</summary>
        public float Drawn { get; private set; }

        /// <summary>これまでに吐いた回数。動作確認から読む</summary>
        public int Blows { get { return nextBlow; } }

        /// <summary>火を点けてからの秒。吸っていなければ -1。動作確認から読む</summary>
        public float Elapsed { get { return elapsed; } }

        /// <summary>向き直す手前で時刻表を止めているか（止める所に届いていなくても、止める約束なら true）。動作確認から読む</summary>
        public bool Held { get { return held; } }

        void Awake()
        {
            // Web: どの音も先読みしない設定。展開を始めておく。
            // 火を点けてから最初の音（ジッポ）まで 0.3 秒しかなく、鳴らす時に読み込むと鳴り出しが遅れる（SoundLoad）
            SoundLoad.Warm(zippo, lit, drag, blow);
        }

        /// <summary>
        /// 火を点ける。drags 服ぶん吸う。turn はジッポの音と火が移った音が鳴りきってから吸い始めるまでに挟む、向き直す間（秒）。
        /// hold なら、向き直す手前（<see cref="SmokeBeats.TurnAt"/>）で時刻表を止め、<see cref="Release"/> を待つ
        /// </summary>
        public void Light(int drags, float turn = 0f, bool hold = false)
        {
            Quit();
            this.drags = Mathf.Max(0, drags);
            this.turn = Mathf.Max(0f, turn);
            held = hold;
            elapsed = 0f;
            nextDrag = 0;
            nextBlow = 0;
            opened = false;
            caught = false;
        }

        /// <summary>
        /// 吸い終えた後も煙を立て続ける（場面 1。モニターを済ませるまで）。<see cref="Light"/> の後に呼ぶ。
        /// 吸い終えたら、口元の煙から hand（右手の指先の骨）の一筋に替わる
        /// </summary>
        public void Linger(Transform hand = null)
        {
            if (puffs != null) puffs.Linger(hand);
        }

        /// <summary>吸い終えた後の、指先から一筋の煙が立っている形で始める（場面 1 を思い出した時）。音は鳴らさない</summary>
        public void Smolder(Transform hand = null)
        {
            if (puffs != null) puffs.Smolder(hand);
        }

        /// <summary>立ち続けていた煙を seconds 秒で細くして止める</summary>
        public void Snuff(float seconds)
        {
            if (puffs != null) puffs.Fade(seconds);
        }

        /// <summary>向き直す手前で止めていた時刻表を進める。止める所に届く前に呼べば、止めずに進む</summary>
        public void Release()
        {
            held = false;
        }

        // ---- 押している間だけ吸う（場面5と場面7） ----------------------------------

        /// <summary>
        /// 押している間だけ吸う操作を受け始める。吸った合計を0に戻す。口元の煙は <see cref="CloseHold"/> まで立て続ける。
        /// heldは指に挟んだ煙草。吸っている間に火を明るくする。nullなら明るさを変えない
        /// </summary>
        public void OpenHold(GameObject held = null)
        {
            Quit();
            open = true;
            ember = Part(held, "Ember");
            emberEdge = Part(held, "EmberEdge");
        }

        /// <summary>操作を受けるのを終える。吸っている途中なら吐いて終わる。口元の煙は時刻表の一服と同じ間を置いて止まる</summary>
        public void CloseHold()
        {
            if (!open) return;
            LetOut();
            open = false;
            if (puffs != null && !puffs.Lingering) puffs.Extend(SmokeBeats.TailSeconds);
        }

        /// <summary>吸い始める。吸えない間（<see cref="CanDraw"/> が false）は何もしない</summary>
        public void DrawIn()
        {
            if (!CanDraw) return;
            Enter(Breath.Lift);
            taken = 0f;
            letGo = false;
        }

        /// <summary>
        /// 吸うのをやめて吐く。最短（<see cref="SmokeHold.ShortestDrag"/>）に届いていなければ届いた所で吐く。吸っていなければ何もしない
        /// </summary>
        public void LetOut()
        {
            if (Drawing) letGo = true;
        }

        /// <summary>押している間だけ吸う一服を1フレーム進める。操作を受けておらず何も残っていなければ何もしない</summary>
        void TickHold(float dt)
        {
            // 場面7の煙は指先から立ち続けている（Lingering）ので延ばさない
            if (open && puffs != null && !puffs.Lingering) puffs.Extend(dt);
            if (fading >= 0f)
            {
                fading += dt;
                if (drawVoice != null && voice != null) drawVoice.volume = voice.volume * SmokeHold.DragGain(fading);
                if (fading >= SmokeHold.DragFade)
                {
                    fading = -1f;
                    if (drawVoice != null) drawVoice.Stop();
                }
            }
            Heat(dt);
            if (breath == Breath.None) return;
            since += dt;
            switch (breath)
            {
                case Breath.Lift:
                    if (since < SmokeHold.Lift) break;
                    Enter(Breath.In);
                    fading = -1f;
                    if (drawVoice == null) drawVoice = Copy(voice);
                    PlayFrom(drawVoice, drag);
                    break;
                case Breath.In:
                    var now = Mathf.Min(since, SmokeHold.LongestDrag);
                    Drawn += now - taken;
                    taken = now;
                    if (since >= SmokeHold.LongestDrag) Enter(Breath.Keep);
                    else if (letGo && since >= SmokeHold.ShortestDrag)
                    {
                        fading = 0f;
                        Exhale();
                    }
                    break;
                case Breath.Keep:
                    if (since >= SmokeBeats.HoldSeconds) Exhale();
                    break;
                case Breath.Out:
                    if (blowVoice != null && voice != null) blowVoice.volume = voice.volume * SmokeHold.BlowGain(since, blowLength);
                    if (since < blowLength) break;
                    if (blowVoice != null && blowLength < SmokeBeats.BlowSeconds) blowVoice.Stop();
                    Enter(Breath.Gap);
                    break;
                case Breath.Gap:
                    if (since >= SmokeHold.Gap) Enter(Breath.None);
                    break;
            }
        }

        void Enter(Breath next)
        {
            breath = next;
            since = 0f;
        }

        void Exhale()
        {
            Enter(Breath.Out);
            blowLength = SmokeHold.BlowLength(SmokeHold.DragLength(taken));
            if (blowVoice == null) blowVoice = Copy(voice);
            PlayFrom(blowVoice, blow);
            if (puffs != null) puffs.Blow(blowLength);
            var i = nextBlow;
            nextBlow++;
            if (Blew != null) Blew(i);
        }

        /// <summary>
        /// コンソールを開いている間は秒が止まる。長さを決めて鳴らしている吸う音と吐く音も止めておく。閉じた所から続きを鳴らす
        /// </summary>
        void HushWithConsole()
        {
            var console = ImplantConsole.IsOpen;
            if (console == hushed) return;
            hushed = console;
            Pause(drawVoice, console);
            Pause(blowVoice, console);
        }

        static void Pause(AudioSource source, bool pause)
        {
            if (source == null) return;
            if (pause) source.Pause();
            else source.UnPause();
        }

        /// <summary>押している間だけ吸う一服をその場でやめて音と火の明るさを戻す</summary>
        void Quit()
        {
            open = false;
            breath = Breath.None;
            letGo = false;
            fading = -1f;
            Drawn = 0f;
            if (drawVoice != null) drawVoice.Stop();
            if (blowVoice != null) blowVoice.Stop();
            heat = 0f;
            Paint(0f);
        }

        /// <summary>
        /// 音量を下げて止めるための音源を共用の音源と同じ設定で作る。
        /// PlayOneShotで重ねた音は一つだけを止められない。共用の音源の音量を下げるとほかの音も小さくなる
        /// </summary>
        static AudioSource Copy(AudioSource from)
        {
            if (from == null) return null;
            var to = from.gameObject.AddComponent<AudioSource>();
            to.playOnAwake = false;
            to.loop = false;
            to.outputAudioMixerGroup = from.outputAudioMixerGroup;
            to.volume = from.volume;
            to.pitch = from.pitch;
            to.panStereo = from.panStereo;
            to.spatialBlend = from.spatialBlend;
            to.priority = from.priority;
            to.bypassEffects = from.bypassEffects;
            to.bypassListenerEffects = from.bypassListenerEffects;
            to.bypassReverbZones = from.bypassReverbZones;
            return to;
        }

        /// <summary>clipを頭から共用の音源と同じ音量で鳴らす</summary>
        void PlayFrom(AudioSource source, AudioClip clip)
        {
            if (source == null || clip == null) return;
            source.clip = clip;
            source.volume = voice.volume;
            source.Play();
        }

        static Renderer Part(GameObject held, string name)
        {
            var part = held != null ? held.transform.Find(name) : null;
            return part != null ? part.GetComponent<Renderer>() : null;
        }

        /// <summary>吸っている間は火を強める。吸い終えたら戻す</summary>
        void Heat(float dt)
        {
            var to = breath == Breath.In ? 1f : 0f;
            if (Mathf.Approximately(heat, to)) return;
            heat = Mathf.MoveTowards(heat, to, dt / (to > heat ? EmberRise : EmberFall));
            Paint(Mathf.SmoothStep(0f, 1f, heat));
        }

        /// <summary>火の色を hot（0〜1）の強さにする。0ならマテリアルの色に戻す</summary>
        void Paint(float hot)
        {
            Paint(ember, MirrorSmoking.EmberHot, hot);
            // 縁は吸っていない時に芯と同じマテリアルの色へ戻る。強まった時だけ映り込みの煙草の縁と同じ暗い橙にする
            var edge = MirrorSmoking.EmberHot * 0.55f;
            edge.a = 1f;
            Paint(emberEdge, edge, hot);
        }

        void Paint(Renderer part, Color full, float hot)
        {
            if (part == null) return;
            if (hot <= 0f)
            {
                part.SetPropertyBlock(null);
                return;
            }
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, Color.Lerp(MirrorSmoking.EmberDim, full, hot));
            part.SetPropertyBlock(block);
        }

        /// <summary>途中で止める</summary>
        public void Stop()
        {
            Quit();
            elapsed = -1f;
            held = false;
            if (puffs != null) puffs.Cancel();
        }

        void Update()
        {
            HushWithConsole();
            TickHold(Time.deltaTime);
            if (elapsed < 0f) return;
            float stalled;
            elapsed = SmokeBeats.Advance(elapsed, Time.deltaTime, held, out stalled);
            // 止めた分だけ煙を延ばす。吸い終わる所で煙も尽きるように
            if (stalled > 0f && puffs != null) puffs.Extend(stalled);
            if (!opened && elapsed >= SmokeBeats.ZippoAt)
            {
                opened = true;
                Play(zippo);
            }
            // ジッポに火が点いた瞬間に、煙草に火が移る。煙もここから
            if (!caught && elapsed >= SmokeBeats.LitAt)
            {
                caught = true;
                Play(lit);
                if (puffs != null) puffs.Begin(SmokeBeats.Total(drags, turn));
            }
            if (nextDrag < drags && elapsed >= SmokeBeats.DragAt(nextDrag, drags, turn))
            {
                nextDrag++;
                Play(drag);
            }
            if (nextBlow < drags && elapsed >= SmokeBeats.BlowAt(nextBlow, drags, turn))
            {
                var i = nextBlow;
                nextBlow++;
                Play(blow);
                if (puffs != null) puffs.Blow();
                if (Blew != null) Blew(i);
            }
            if (elapsed < SmokeBeats.Total(drags, turn)) return;
            elapsed = -1f;
        }

        void Play(AudioClip clip)
        {
            if (voice == null || clip == null) return;
            voice.PlayOneShot(clip);
        }
    }
}
