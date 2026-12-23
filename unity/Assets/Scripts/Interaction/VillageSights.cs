using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 村の朝（場面 9）の任意の調べる対象。村の名の札、窓の開いた家（家並み）、路地から見える白いパラソル（作り込みの設計書 7.2 節）。
    /// 近づくと一度だけ鳴る朝の暮らしの音（遠くの教会の鐘、別の庭の犬）もここで鳴らす。
    ///
    /// 目を留めると、ほかの場面と同じ案内（<see cref="HudView.Prompt"/>）を出し、調べると目を対象へ向けて、文面（村の <see cref="RoomScript"/> の lines）を一ページずつ出す。
    /// E で送り、最後のページを送ると見回しと歩きを返す。文面が並び（看板の印 <see cref="ListFormat.SignMark"/> の付いたページ）なら画面の真ん中の枠に出る。
    /// 何度でも読める。ただし記憶の庭を見つける文（<see cref="GardenId"/>）だけは一度きりで、格子戸を開けた後は読めない。
    /// 庭に入った後で「唐突に見覚えのある庭が現れた」が出ると順番が逆になる。読まずに格子戸を開けた時は、格子戸がこの文を先に出す（<see cref="TakeGarden"/>）。
    /// 場面の進行（必須）には繋がない。選び方は格子戸（<see cref="SwingGate"/>）と同じ。
    ///
    /// 文面の無い対象は組み立てが置かないので、ここでは数に入れない（原稿で独白を外せば対象ごと消える）。
    /// 場面 10 を流している間（<see cref="ReunionHandoff.Active"/>）は何もしない
    /// </summary>
    public sealed class VillageSights : MonoBehaviour, ISceneMemory
    {
        /// <summary>記憶の庭を見つける文を持つ対象（路地から見える白いパラソル）の id</summary>
        public const string GardenId = "village.parasol";

        [SerializeField] PlayerController player;
        [SerializeField] HudView hud;
        [Tooltip("任意の調べる対象。位置と案内の文と文面（RoomScript の label と lines）を持つ")]
        [SerializeField] Interactable[] items = new Interactable[0];

        /// <summary>近づくと一度だけ鳴らす音。遠くの教会の鐘、別の庭の犬</summary>
        [System.Serializable]
        public sealed class Cue
        {
            public AudioSource source;
            [Tooltip("足元がここから（上から見て）radius の内に入ると鳴らす")]
            public Vector3 at;
            public float radius = 4f;
        }

        [Tooltip("近づくと一度だけ鳴らす音（朝の暮らし）")]
        [SerializeField] Cue[] cues = new Cue[0];

        bool[] played = new bool[0];
        readonly List<IInteractable> list = new List<IInteractable>();
        /// <summary>調べた物を選び直せるようにするため、済んだ物は渡さない</summary>
        static readonly HashSet<string> None = new HashSet<string>();
        /// <summary>記憶の庭を見つける文を出したか。路地で読んでも格子戸が出しても立つ</summary>
        bool gardenSeen;
        /// <summary>庭を見つける対象を選べる物から外したか</summary>
        bool gardenClosed;
        IInteractable reading;
        int page;
        bool prompting;
        bool pending;

        /// <summary>読んでいる対象。読んでいなければ null。動作確認から読む</summary>
        public IInteractable Reading { get { return reading; } }

        /// <summary>出しているページの番号</summary>
        public int Page { get { return page; } }

        /// <summary>次の一歩で E を一度押したことにする。動作確認から呼ぶ</summary>
        public void PressInteract() { pending = true; }

        void Awake()
        {
            // 場面 6（夕方の庭の記憶）で入った時は何もしない
            if (GardenHandoff.Pending || GardenHandoff.Active) { enabled = false; return; }
            Collect();
            gates = FindObjectsByType<SwingGate>(FindObjectsSortMode.None);
            reunion = FindAnyObjectByType<ReunionDirector>();
        }

        SwingGate[] gates = new SwingGate[0];
        ReunionDirector reunion;

        /// <summary>
        /// 進むのに要る対象（格子戸とテーブル）が E を受け取る所か。奥のパラソルと格子戸のように二つが同時に狙える所では、
        /// 一度の E で両方が動いて、読み終えた文がもう一度出た。任意の対象の側が譲る
        /// </summary>
        bool Yields()
        {
            foreach (var g in gates) if (g != null && g.Taking) return true;
            return reunion != null && reunion.Taking;
        }

        /// <summary>鳴らした音の数。動作確認から読む</summary>
        public int Played
        {
            get { var n = 0; foreach (var p in played) if (p) n++; return n; }
        }

        /// <summary>足元が音の場所に近づいたら、その音を一度だけ鳴らす</summary>
        void Listen()
        {
            if (played.Length != cues.Length) played = new bool[cues.Length];
            var at = player.transform.position;
            for (var i = 0; i < cues.Length; i++)
            {
                var c = cues[i];
                if (played[i] || c == null || c.source == null) continue;
                if (new Vector2(at.x - c.at.x, at.z - c.at.z).magnitude > c.radius) continue;
                played[i] = true;
                if (c.source.clip != null && Application.isPlaying) c.source.Play();
            }
        }

        /// <summary>
        /// 記憶の庭を見つける文を、まだ読んでいなければ渡して読んだことにする。読んでいれば null。格子戸が開けた後の文の前に出す
        /// </summary>
        public IReadOnlyList<string> TakeGarden()
        {
            if (gardenSeen) return null;
            gardenSeen = true;
            foreach (var i in items)
                if (i != null && i.Id == GardenId && i.Lines.Count > 0) return i.Lines;
            return null;
        }

        void Collect()
        {
            list.Clear();
            foreach (var i in items)
                if (i != null && i.Lines.Count > 0 && !(gardenClosed && i.Id == GardenId)) list.Add(i);
        }

        /// <summary>
        /// 庭を見つける文を読んだか格子戸を開けたら、その対象を選べる物から外す。
        /// 読んだ印は立てない。開いた格子戸がこの後で <see cref="TakeGarden"/> を呼び、まだ出していない文を先に出す
        /// </summary>
        void CloseGarden()
        {
            if (gardenClosed) return;
            var over = gardenSeen;
            foreach (var g in gates) if (g != null && g.IsOpen) over = true;
            if (!over) return;
            gardenClosed = true;
            Collect();
        }

        void OnDisable()
        {
            if (reading != null) Finish();
        }

        void Update()
        {
            if (ImplantConsole.IsOpen) return;
            var press = (player != null && player.InteractPressed) || pending;
            pending = false;
            Step(press);
        }

        /// <summary>一フレーム分。press はこのフレームで E が押されたか。エディタで撮るときは直に呼ぶ</summary>
        public void Step(bool press)
        {
            if (player == null || hud == null) return;
            if (list.Count == 0 && items.Length > 0) Collect();
            if (!ReunionHandoff.Active) Listen();
            if (reading != null)
            {
                if (!press) return;
                page++;
                if (page < reading.Lines.Count) Show();
                else Finish();
                return;
            }
            if (ReunionHandoff.Active)
            {
                if (prompting) hud.SetPrompt(null);
                prompting = false;
                return;
            }
            CloseGarden();
            if (Yields())
            {
                // 案内は譲った相手が書き換えるので、消さずに手を離す
                prompting = false;
                return;
            }
            var eye = player.Eye;
            var picked = eye != null && player.CanMove && !player.MoveHeld ? InteractionPicker.Select(eye.position, eye.forward, list, None) : null;
            if (picked != null || prompting)
            {
                hud.SetPrompt(picked != null ? HudView.Prompt(picked.Label) : null);
                prompting = picked != null;
            }
            if (picked != null && press) Read(picked);
        }

        /// <summary>読み始める。目を対象へ向け、見回しと歩きを封じて、一ページ目を出す</summary>
        public void Read(IInteractable item)
        {
            if (item == null || item.Lines.Count == 0) return;
            reading = item;
            if (item.Id == GardenId) gardenSeen = true;
            page = 0;
            if (prompting) hud.SetPrompt(null);
            prompting = false;
            if (player != null)
            {
                player.Face(item.Position);
                player.HoldLook(this);
                player.HoldMove(this);
            }
            ConsoleLog.Said(item.Lines[0]);
            Show();
        }

        void Show()
        {
            var line = reading.Lines[page];
            if (page > 0) ConsoleLog.Said(line);
            if (hud != null) hud.SetSubtitle(line, SubtitleKind.Line, true);
        }

        void Finish()
        {
            reading = null;
            page = 0;
            if (hud != null) hud.SetSubtitle(null);
            if (player == null) return;
            player.StopFacing();
            player.FreeLook(this);
            player.FreeMove(this);
        }

        // ---- 記憶する・思い出す ------------------------------------------------

        public string MemoryKey { get { return "village.sights"; } }

        /// <summary>任意の文を読んでいる途中でも記憶してよい</summary>
        public bool Settled { get { return true; } }

        /// <summary>庭を見つける文を出した後なら残す。思い出した後にもう一度出さない</summary>
        public string Capture() { return gardenSeen ? GardenId : null; }

        public void Restore(string data) { if (data == GardenId) gardenSeen = true; }
    }
}
