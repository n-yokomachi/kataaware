using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// 冒頭の回想（docs/scenario/00-prologue.md）。タイトルの「はじめる」から入り、終わると場面 1 の黒と呼吸へ続く。
    /// 「思い出す」では通らない。操作は受けず、二度目からだけ飛ばせる。
    ///
    /// 絵は秒だけで決まる（<see cref="Apply"/>）。カットは切り替えの瞬間に全部入れ替え、暗転も重ねも挟まない。
    /// コンソールを開いている間は、段取りと音を止める
    /// </summary>
    [DefaultExecutionOrder(-15)]
    public sealed class PrologueDirector : MonoBehaviour
    {
        /// <summary>音を鳴らすきっかけ。回想の秒で決める</summary>
        [Serializable]
        public sealed class Cue
        {
            public string name;
            public AudioClip clip;
            [Tooltip("鳴らす秒と止める秒。回想の頭から")]
            public float from;
            public float to;
            [Range(0f, 1f)] public float volume = 1f;
            [Tooltip("大きくなりきるまでと、消えきるまでの秒")]
            public float rise;
            public float fall;
            public bool loop;
            public float pitch = 1f;
            [NonSerialized] public AudioSource voice;

            /// <summary>秒 at の大きさ。0 なら鳴っていない</summary>
            public float Level(float at)
            {
                if (at < from || at >= to) return 0f;
                var up = rise > 0f ? Mathf.Clamp01((at - from) / rise) : 1f;
                var down = fall > 0f ? Mathf.Clamp01((to - at) / fall) : 1f;
                return volume * up * down;
            }
        }

        [SerializeField] PrologueShot[] shots = new PrologueShot[0];
        [SerializeField] Camera eye;
        [SerializeField] Light sun;
        [SerializeField] HudView hud;
        [SerializeField] Cue[] cues = new Cue[0];
        [Tooltip("飛ばすのに押し続ける秒")]
        [SerializeField] float skipHold = 0.6f;
        [Tooltip("飛ばす案内を出しておく秒")]
        [SerializeField] float skipShow = 4f;

        /// <summary>場面の境を越えて鳴らす音の名</summary>
        public const string LastBreath = "Night";

        static readonly int LostId = Shader.PropertyToID(LostColor.GlobalName);

        float clock;
        int shot = -1;
        bool swapped;
        bool paused;
        bool leaving;
        /// <summary>先に読み始めた場面 1</summary>
        AsyncOperation ahead;
        bool skippable;
        float pressing;
        string said;
        string asked;

        /// <summary>回想の秒</summary>
        public float Clock { get { return clock; } }
        public PrologueShot[] Shots { get { return shots; } }
        public Camera Eye { get { return eye; } }
        public Cue[] Cues { get { return cues; } }

        /// <summary>組み立てが書く</summary>
        public void Wire(PrologueShot[] shots, Camera eye, Light sun, HudView hud, Cue[] cues)
        {
            this.shots = shots;
            this.eye = eye;
            this.sun = sun;
            this.hud = hud;
            this.cues = cues;
        }

        void Awake()
        {
            skippable = PrologueBeats.Seen;
            foreach (var c in cues)
            {
                if (c.clip == null) continue;
                SoundLoad.Warm(c.clip);
                var go = new GameObject("Voice " + c.name);
                go.transform.SetParent(transform, false);
                c.voice = go.AddComponent<AudioSource>();
                c.voice.clip = c.clip;
                c.voice.playOnAwake = false;
                c.voice.spatialBlend = 0f;
                c.voice.loop = c.loop;
                c.voice.pitch = c.pitch;
                c.voice.volume = 0f;
            }
            if (hud != null) hud.SetFade(1f);
            Apply(0f);
        }

        void Start()
        {
            MusicBed.Stop();
            if (hud != null) hud.SetMemory(true);
        }

        void Update()
        {
            if (leaving || Hold()) return;
            // 読み込みの直後の長いフレームで、頭のカットを飛ばさない
            clock += Mathf.Min(Time.deltaTime, 0.1f);
            if (clock >= PrologueBeats.Total)
            {
                Leave();
                return;
            }
            if (skippable && Skip())
            {
                Leave();
                return;
            }
            // 人と名が消えるカットから場面 1 を読み始める。終わってから読むと、黒い画面が何秒も固まって見える
            if (ahead == null && clock >= PrologueBeats.From(PrologueCut.Fading))
            {
                ahead = SceneManager.LoadSceneAsync(StageMap.SceneOf(StageMap.First));
                if (ahead != null) ahead.allowSceneActivation = false;
            }
            Apply(clock);
            Sound(clock);
        }

        void Leave()
        {
            leaving = true;
            PrologueBeats.MarkSeen();
            if (hud != null)
            {
                hud.SetSubtitle(null);
                hud.SetPrompt(null);
                hud.SetFade(1f);
            }
            Carry();
            if (ahead != null) ahead.allowSceneActivation = true;
            else SceneManager.LoadScene(StageMap.SceneOf(StageMap.First));
        }

        /// <summary>最後の息だけは場面の境を越えて鳴らし、場面 1 の息へ重ねる。読み込みの間が無音の黒にならない</summary>
        void Carry()
        {
            foreach (var c in cues)
            {
                if (c.voice == null || c.name != LastBreath) continue;
                c.voice.volume = c.volume;
                if (!c.voice.isPlaying) c.voice.Play();
                c.voice.gameObject.AddComponent<CarriedVoice>().Go();
                c.voice = null;
            }
        }

        /// <summary>E か左クリックを押し続けたら飛ばす。押した時だけ案内を出す</summary>
        bool Skip()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            var down = (keys != null && keys.eKey.isPressed) || (mouse != null && mouse.leftButton.isPressed)
                || (pad != null && pad.buttonSouth.isPressed);
            pressing = down ? pressing + Time.deltaTime : 0f;
            Ask(clock < skipShow || down ? "E/(左クリック) 長押し　飛ばす" : null);
            return pressing >= skipHold;
        }

        void Ask(string text)
        {
            if (hud == null || text == asked) return;
            asked = text;
            if (text != null) hud.SetPromptLow(text);
            else hud.SetPrompt(null);
        }

        bool Hold()
        {
            var open = ImplantConsole.IsOpen;
            if (open == paused) return open;
            paused = open;
            foreach (var c in cues)
            {
                if (c.voice == null) continue;
                if (open) c.voice.Pause();
                else c.voice.UnPause();
            }
            return open;
        }

        /// <summary>回想の秒 at の絵にする。エディタで撮る時にも呼ぶ</summary>
        public void Apply(float at)
        {
            if (shots.Length == 0 || eye == null) return;
            float local;
            var cut = PrologueBeats.At(at, out local);
            var which = Mathf.Min((int)cut, shots.Length - 1);
            var s = shots[which];
            var swap = local >= s.swapAt;
            if (which != shot || swap != swapped) Set(which, swap);
            Vector3 place;
            Quaternion turn;
            float fov;
            var length = PrologueBeats.Length(cut);
            s.Eye(local, length, out place, out turn, out fov);
            eye.transform.SetPositionAndRotation(place, turn);
            eye.fieldOfView = fov;
            var t = local + s.carried;
            for (var i = 0; i < s.slides.Length; i++) s.slides[i].Put(PrologueBeats.Tick(s.held >= 0f ? s.held : t, 0f));
            for (var i = 0; i < s.cast.Length; i++) if (s.cast[i] != null) s.cast[i].Pose(t, s.held);
            for (var i = 0; i < s.dust.Length; i++) if (s.dust[i] != null) s.dust[i].Pose(t, eye.transform);
            for (var i = 0; i < s.swarms.Length; i++) if (s.swarms[i] != null) s.swarms[i].Pose(t, eye.transform);
            Shader.SetGlobalFloat(LostId, Mathf.Lerp(s.lostFrom, s.lostTo, length > 0f ? local / length : 1f));
            if (hud == null) return;
            hud.SetFade(PrologueBeats.Cover(at));
            var text = PrologueBeats.Subtitle(cut, local);
            if (text == said) return;
            said = text;
            hud.SetSubtitle(text, SubtitleKind.Line, false);
        }

        void Set(int which, bool swap)
        {
            var s = shots[which];
            if (which != shot)
            {
                // 続くカットでも出す物は、伏せてから起こし直さない
                for (var i = 0; i < shots.Length; i++)
                {
                    if (i == which) continue;
                    foreach (var go in shots[i].show)
                        if (go != null && go.activeSelf && Array.IndexOf(s.show, go) < 0) go.SetActive(false);
                }
                // 同じ体を次のカットの役へ渡す。前の役の動きの入れ物を残すと、二つが同じ体を取り合う
                if (shot >= 0)
                    foreach (var a in shots[shot].cast)
                        if (a != null && Array.IndexOf(s.cast, a) < 0) a.Close();
                foreach (var go in s.show) if (go != null && !go.activeSelf) go.SetActive(true);
            }
            if (swap && s.turns) s.skyAfter.Apply(sun, eye);
            else s.sky.Apply(sun, eye);
            foreach (var go in s.swapOff) if (go != null) go.SetActive(!swap);
            foreach (var go in s.swapOn) if (go != null) go.SetActive(swap);
            shot = which;
            swapped = swap;
        }

        void Sound(float at)
        {
            foreach (var c in cues)
            {
                if (c.voice == null) continue;
                var level = c.Level(at);
                c.voice.volume = level;
                var on = at >= c.from && at < c.to;
                if (on && !c.voice.isPlaying && (c.loop || at - c.from < 0.15f)) c.voice.Play();
                else if (!on && c.voice.isPlaying) c.voice.Stop();
            }
        }

        /// <summary>エディタで撮った後に、動きと群れのメッシュを捨てる</summary>
        public void Drop()
        {
            foreach (var s in shots)
            {
                foreach (var a in s.cast) if (a != null) a.Close();
                foreach (var w in s.swarms) if (w != null) w.Drop();
                foreach (var d in s.dust) if (d != null) d.Drop();
            }
            shot = -1;
            Shader.SetGlobalFloat(LostId, 0f);
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat(LostId, 0f);
        }
    }
}
