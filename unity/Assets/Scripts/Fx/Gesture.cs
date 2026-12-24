using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 記憶の中の人の、台詞の合図で一度だけする仕草。形（<see cref="PersonMotion.Pose"/>）を掛けるか、
    /// もう一つの構え（<see cref="PersonMotion.Shift"/>、座る・立つ）へ移る。音を添えられる（戸を叩く音）。
    ///
    /// **会話を閉じた後に目を引く動き**（設計書 3.2 節の 5）。通りすがりの人は会話を全部終えた後に板が出るので、
    /// その時に一つ動いて目を引く。イヤホンを耳に押し込む、新聞を畳んで立つ、戸を叩く。
    ///
    /// <see cref="Mover"/>・<see cref="Handed"/> と同じく自分の時計を持たない。出た行数と記憶の時計を DiveDirector から渡してもらう。
    /// 合図の行が出た時刻を覚えて、そこから数える
    /// </summary>
    public sealed class Gesture : MonoBehaviour
    {
        [Tooltip("何行目の台詞が出たら数え始めるか。これだけの行数が出たら。0 なら記憶の頭から")]
        [SerializeField] int cue;
        [Tooltip("記憶の時計でこの秒より前には数え始めない（歩いてきて着く前に戸を叩かない）")]
        [SerializeField] float notBefore;
        [Tooltip("合図から動き出すまでの秒")]
        [SerializeField] float at;
        [Tooltip("形や構えへ移りきるまでの秒")]
        [SerializeField] float rise = 0.5f;
        [Tooltip("移りきってから戻り始めるまでの秒。0 以下なら戻らない")]
        [SerializeField] float hold;
        [Tooltip("掛ける形の番号（PersonMotion の poses の並び）。-1 なら形を掛けない")]
        [SerializeField] int pose = -1;
        [Tooltip("もう一つの構えへ移る（座る・立つ）")]
        [SerializeField] bool shifts;
        [Tooltip("添える音。無ければ鳴らさない")]
        [SerializeField] AudioClip sound;
        [Tooltip("音を鳴らす秒（合図から）。打つ回数ぶん、gap 秒ずつずらして鳴らす")]
        [SerializeField] float soundAt;
        [SerializeField] int strikes = 1;
        [SerializeField] float gap = 0.35f;
        [SerializeField] float volume = 0.5f;
        [Tooltip("形へ移りきった後に、手を引いて打ち直す回数（戸を叩く）。0 なら打たない")]
        [SerializeField] int raps;
        [Tooltip("最初に打つ秒（合図から）と、打つ間の秒。音の中の打つ時刻に合わせる")]
        [SerializeField] float rapAt;
        [SerializeField] float rapGap = 0.37f;
        [Tooltip("打つ前に手を引く深さ。形の効きから引く割合")]
        [SerializeField] float rapDepth = 0.2f;

        /// <summary>打つ前に手を引き始める秒。人のこま（<see cref="PersonMotion.Tick"/>）二つより少し長くして、引いたこまが必ず一つ入るようにする</summary>
        public const float RapBack = 0.2f;

        PersonMotion motion;
        AudioSource source;
        /// <summary>合図が来た記憶の時計の秒。まだなら負</summary>
        float started = -1f;
        /// <summary>前に置いた時の合図からの秒。音を一度だけ鳴らすのに使う</summary>
        float last = -1f;
        bool quiet;

        public int Cue { get { return cue; } }
        public float At { get { return at; } }
        public float Rise { get { return rise; } }
        public float Hold { get { return hold; } }
        public int PoseIndex { get { return pose; } }
        public bool Shifts { get { return shifts; } }
        public AudioClip Sound { get { return sound; } }

        /// <summary>移りきった所を過ぎたか。手を出しきってから物を手に現す（<see cref="Handed"/>）</summary>
        public bool Reached { get { return started >= 0f && last >= at + rise; } }

        void OnEnable()
        {
            started = -1f;
            last = -1f;
            quiet = false;
            if (motion == null) motion = GetComponent<PersonMotion>();
            Apply(0f);
        }

        /// <summary>
        /// 合図からの秒 t での効き。動き出す前は 0、rise 秒で 1 へ上がり、hold が正なら hold 秒の後に rise 秒で 0 へ戻る
        /// </summary>
        public static float Weight(float t, float at, float rise, float hold)
        {
            if (t < at) return 0f;
            var up = rise > 0f ? Mathf.Clamp01((t - at) / rise) : 1f;
            if (hold <= 0f) return Mathf.SmoothStep(0f, 1f, up);
            var down = t - at - rise - hold;
            if (down <= 0f) return Mathf.SmoothStep(0f, 1f, up);
            return Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(rise > 0f ? down / rise : 1f));
        }

        /// <summary>
        /// 戸を叩く手の引き。0〜1。count 回、first 秒から gap 秒おきに打つ。打つ時刻の <see cref="RapBack"/> 秒前から引き始め、
        /// 打つ時刻に 0 へ戻る。引くのはゆっくり、打つのは速い
        /// </summary>
        public static float Rap(float t, float first, float gap, int count)
        {
            for (var k = 0; k < count; k++)
            {
                var u = (t - (first + k * gap) + RapBack) / RapBack;
                if (u <= 0f || u >= 1f) continue;
                return u < 0.6f ? Mathf.SmoothStep(0f, 1f, u / 0.6f) : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.6f) / 0.4f);
            }
            return 0f;
        }

        /// <summary>音を鳴らす k 打目の秒（合図から）</summary>
        public float Strike(int k)
        {
            return soundAt + k * gap;
        }

        /// <summary>
        /// 出た行数 spoken と記憶の時計 clock を渡して置き直す。
        /// silent なら音を鳴らさずに今の所まで進める（思い出した時。もう鳴ったはずの音をやり直さない）
        /// </summary>
        public void Show(int spoken, float clock, bool silent = false)
        {
            if (started < 0f)
            {
                if (spoken < cue) { Apply(0f); return; }
                started = Mathf.Max(clock, notBefore);
            }
            var t = clock - started;
            if (t < 0f) { Apply(0f); return; }
            Apply(Weight(t, at, rise, hold) * (1f - rapDepth * Rap(t, rapAt, rapGap, raps)));
            if (silent) quiet = true;
            Ring(t, quiet);
            quiet = false;
            last = t;
        }

        /// <summary>思い出した時に合図の時刻を当てる。合図の行がもう出ていて、時刻が分からなければ終わった所から</summary>
        public void Resume(int spoken, float clock)
        {
            if (spoken < cue) return;
            started = clock - (at + rise + Mathf.Max(0f, hold) + rise + Strike(Mathf.Max(1, strikes)) + 1f);
            last = clock - started;
        }

        void Apply(float w)
        {
            // エディタで撮る時は OnEnable が回らないので、ここで引く
            if (motion == null) motion = GetComponent<PersonMotion>();
            if (motion == null) return;
            if (pose >= 0) motion.Pose(w > 0f ? pose : -1, w);
            if (shifts) motion.Shift(w);
        }

        void Ring(float t, bool silent)
        {
            if (sound == null || !Application.isPlaying) return;
            for (var k = 0; k < strikes; k++)
            {
                var s = Strike(k);
                if (last >= s || t < s) continue;
                if (silent) continue;
                if (source == null)
                {
                    source = gameObject.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 1f;
                    source.minDistance = 1.5f;
                    source.maxDistance = 25f;
                    source.rolloffMode = AudioRolloffMode.Linear;
                }
                source.PlayOneShot(sound, volume);
            }
        }
    }
}
