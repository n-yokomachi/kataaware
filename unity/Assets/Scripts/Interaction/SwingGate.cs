using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 調べて開ける戸。村の片割れの家の格子戸（村と庭の設計書 7 節）。
    ///
    /// 目を留めると、ほかの場面の調べる操作と同じ案内（<see cref="HudView.Prompt"/>、<c>E/(左クリック)　開ける</c>）を <see cref="HudView.SetPrompt"/> に出し、
    /// 調べる操作で開く。選び方は <see cref="InteractionPicker.Select"/> で、距離と視線の角度もほかの場面と同じ。
    /// 開くと戸の板（丁番を原点にした子）を y まわりに回し、閉じている間の当たりを切る。開いたままにする。
    /// 開けたら、ほかの場面で調べたときと同じく目を戸へ向け（<see cref="PlayerController.Face"/>）、開き切るまで見回しと歩きを封じる。
    /// 文面（RoomScript の lines）があれば、開き切った後に一ページずつ出し（E で送る）、読み終えるまで封じたままにする（作り込みの設計書 7.2 節）。
    ///
    /// **場面の進行（SceneFlow）には繋がない。** 必須や出来事はまだ入れない（設計書 4 節）。
    /// 場面の流れが入ったら、この案内と SceneFlow の案内がぶつからないよう、どちらかへまとめる。
    ///
    /// **開けたかを記憶する**（<see cref="ISceneMemory"/>、設計書 5 節）。開いている途中で記憶しても開けた後として残し、
    /// 思い出した時は音を出さずに開き切った形に置く
    /// </summary>
    public sealed class SwingGate : MonoBehaviour, ISceneMemory
    {
        [SerializeField] PlayerController player;
        [SerializeField] HudView hud;
        [Tooltip("調べる対象。位置と案内の文（RoomScript の label）を持つ")]
        [SerializeField] Interactable item;
        [Tooltip("戸の板。丁番を原点にした子で、y まわりに回すと開く")]
        [SerializeField] Transform leaf;
        [Tooltip("開いたときの向き（度）。閉じた向きからの回り")]
        [SerializeField] float openYaw = 100f;
        [Tooltip("開き切るまでの秒")]
        [SerializeField] float seconds = 1f;
        [Tooltip("閉じている間だけ効く当たり")]
        [SerializeField] Collider shut;
        [SerializeField] AudioSource source;
        [Tooltip("開ける音。頭から clipLength 秒だけ鳴らす")]
        [SerializeField] AudioClip clip;
        [Tooltip("鳴らす長さ（秒）。0 なら切らずに終わりまで（開けると閉めるが一つに入った音なら、開ける所の長さを入れる）")]
        [SerializeField] float clipLength = 0f;

        readonly List<IInteractable> items = new List<IInteractable>(1);
        readonly HashSet<string> done = new HashSet<string>();
        Quaternion closed = Quaternion.identity;
        bool known;
        bool open;
        float t;
        bool prompting;

        public bool IsOpen { get { return open; } }

        /// <summary>E を受け取る所か。案内を出しているか、開けてから文面を読み終えるまで。ほかの対象は、この間 E と案内を譲る</summary>
        public bool Taking { get { return prompting || (open && page != -1); } }

        void Awake()
        {
            Remember();
            items.Clear();
            if (item != null) items.Add(item);
        }

        void Update()
        {
            if (open)
            {
                if (t < 1f)
                {
                    t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.05f, seconds));
                    Pose(t);
                }
                // 開き切ったら、文面があれば一ページずつ出し（E で送る）、読み終えてから見回しと歩きを返す
                if (t >= 1f) Read(player != null && player.InteractPressed);
                return;
            }
            if (player == null || hud == null || items.Count == 0) return;
            var eye = player.Eye;
            // ほかの対象を読んでいる間（歩きが止まっている間）の E では開けない
            var picked = eye != null && player.CanMove && !player.MoveHeld ? InteractionPicker.Select(eye.position, eye.forward, items, done) : null;
            if (picked != null || prompting)
            {
                hud.SetPrompt(picked != null ? HudView.Prompt(picked.Label) : null);
                prompting = picked != null;
            }
            if (picked != null && player.InteractPressed)
            {
                player.Face(picked.Position);
                player.HoldLook(this);
                player.HoldMove(this);
                Open();
            }
        }

        void OnDisable()
        {
            Release();
        }

        /// <summary>封じた見回しと歩きを返す。歩きは封じを解くだけで、ほかが止めていればそのまま</summary>
        void Release()
        {
            if (player == null) return;
            player.FreeLook(this);
            player.FreeMove(this);
        }

        /// <summary>開けた後の文面のページ。-1 なら出していない（読み終えた・文面が無い・思い出した）、0 からが出しているページ</summary>
        int page = -2;

        /// <summary>開けた後に出す文面。路地で読んでいなければ、記憶の庭を見つける文から始まる</summary>
        readonly List<string> lines = new List<string>();

        /// <summary>開けた後の文面を出しているか。動作確認から読む</summary>
        public bool Reading { get { return page >= 0; } }

        /// <summary>
        /// 開き切った後の一歩。文面（item の lines）があれば一ページ目を出し、press で送る。最後のページを送るか文面が無ければ見回しと歩きを返す。
        /// エディタで撮るときは直に呼ぶ
        /// </summary>
        public void Read(bool press)
        {
            if (page == -2)
            {
                lines.Clear();
                // 記憶の庭を見つける文を路地で読んでいなければ、先に出す
                var sights = FindAnyObjectByType<VillageSights>();
                var garden = sights != null ? sights.TakeGarden() : null;
                if (garden != null) lines.AddRange(garden);
                if (item != null && item.Lines != null) lines.AddRange(item.Lines);
                page = lines.Count > 0 ? 0 : -1;
                if (page == 0) Page(lines[0]);
                else Release();
                return;
            }
            if (page < 0) { Release(); return; }
            if (!press) return;
            page++;
            if (page < lines.Count) { Page(lines[page]); return; }
            page = -1;
            if (hud != null) hud.SetSubtitle(null);
            Release();
        }

        void Page(string line)
        {
            ConsoleLog.Said(line);
            if (hud != null) hud.SetSubtitle(line, SubtitleKind.Line, true);
        }

        /// <summary>開ける。当たりを切り、音を鳴らし、板を回し始める</summary>
        public void Open()
        {
            if (open) return;
            open = true;
            t = 0f;
            page = -2;
            if (shut != null) shut.enabled = false;
            if (hud != null && prompting) hud.SetPrompt(null);
            prompting = false;
            if (source != null && clip != null)
            {
                source.clip = clip;
                source.Play();
                if (clipLength > 0f) source.SetScheduledEndTime(AudioSettings.dspTime + clipLength);
            }
        }

        /// <summary>開き具合（0 で閉じ、1 で開き切る）の形に置く。確かめの道具が play mode に入らずに開いた形を撮るのにも使う</summary>
        public void Pose(float amount)
        {
            if (leaf == null) return;
            Remember();
            var k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(amount));
            leaf.localRotation = closed * Quaternion.Euler(0f, openYaw * k, 0f);
        }

        // ---- 記憶する・思い出す ------------------------------------------------

        /// <summary>残す形。開けたか</summary>
        [System.Serializable]
        public sealed class Memo
        {
            public bool open;
        }

        public string MemoryKey { get { return "gate." + name; } }

        /// <summary>開いている途中でも残してよい（開けた後として残す）</summary>
        public bool Settled { get { return true; } }

        public string Capture()
        {
            return open ? JsonUtility.ToJson(new Memo { open = true }) : null;
        }

        /// <summary>開けた後なら、音を出さずに開き切った形にし、閉じている間のコライダーを切る</summary>
        public void Restore(string data)
        {
            if (string.IsNullOrEmpty(data)) return;
            var memo = JsonUtility.FromJson<Memo>(data);
            if (memo == null || !memo.open) return;
            Set(true);
            prompting = false;
            Release();
        }

        /// <summary>閉じた向きを一度だけ覚える。エディタでは Awake が鳴らないので、使う所で覚える</summary>
        void Remember()
        {
            if (known || leaf == null) return;
            closed = leaf.localRotation;
            known = true;
        }

        /// <summary>エディタで開いた形と閉じた形を行き来する。当たりも合わせる。保存する形は閉じた形</summary>
        public void Set(bool opened)
        {
            Remember();
            open = opened;
            t = opened ? 1f : 0f;
            // 思い出した時と場面 10 の頭から入った時は、開けた後の文面を出さない
            page = -1;
            if (shut != null) shut.enabled = !opened;
            Pose(t);
        }
    }
}
