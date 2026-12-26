using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面 2 の演出。看板の読み順と、チップを置いてからの売り買いを持つ。
    ///
    /// 看板と地の文の対応は固定。i 番目の板に i 番目の段が紐づく。
    /// 板はシナリオの順に南から北へ並べてあるので、歩いた順に読めば書かれた順に流れる。
    /// テーブルで「はい」を選ぶと、
    /// 暗転して露店の内側へ回り、買い手が順に来る。買い手は主人公の視界の左右の外から足音と一緒に歩いて入ってきて、
    /// 卓の向こうで止まり、主人公の方を向いて話す（<see cref="BuyerWalk"/>、オーナー、2026-09-30）。入ってくる側は一人ずつ替える
    /// （A は左、B は右、C は左）。去る時は歩き出すところで持っていったぶんのチップが卓から減り、来た側へ歩いて出ていく
    /// （次の買い手は反対の側から来るので擦れ違わない）。最後の買い手が出ていったら暗転して、残りのチップも無くなり
    /// （締めの「30分後には売り切れた」）、締めの独白へ。台詞は文面のアセットから引く（<see cref="MarketSale"/>）。
    ///
    /// 場面を閉じる判定は SceneFlow が持っている。止め方は二つ使い分ける。
    /// 売り買いのあいだは通して `flow.Held` で閉じるのを押さえ、暗転のあいだだけ
    /// `flow.Freeze` で操作も止める。Freeze は字幕送りまで止めてしまうので、
    /// 台詞のあいだに使うと読み進められなくなる。
    ///
    /// **売り買いの途中は、買い手と買い手の間を区切りにする**（<see cref="ISceneMemory"/>、設計書 5 節）。
    /// 売り買いの間は歩けず、字幕か暗転がずっと続くので、自由に動けるフレームが無い。
    /// 次の買い手を出す直前に <see cref="SceneFlow.Checkpoint"/> で写しを取り、思い出した時は
    /// 露店の内側に立ち、卓のチップと煙草をその買い手が来る前の数にして、その買い手が卓の向こうの止まる所に
    /// 立った形で始める（歩き出しからはやり直さない）
    /// </summary>
    [DefaultExecutionOrder(-5)]
    public sealed class AlleyDirector : MonoBehaviour, ISceneMemory
    {
        [SerializeField] SceneFlow flow;
        [SerializeField] HudView hud;
        [SerializeField] PlayerController player;
        [Tooltip("看板の段と売り買いの台詞を引く文面のアセット（台詞の原稿から写した物。HalfAware/Apply the scenario (alley)）")]
        [SerializeField] RoomScript script;

        [Header("売り買い")]
        [Tooltip("チップを置いたあと立つ場所。露店の内側、テーブルの向こう")]
        [SerializeField] Transform sellSpot;
        [Tooltip("露店の内側へ回ったときの始まりの見下ろし。度（正で下を向く）。卓の上のチップと品物、卓の向こうに立つ買い手が目に入る角度")]
        [SerializeField] float sellPitch = 8f;
        [Tooltip("テーブルの上に並べるチップ。左から順に消える")]
        [SerializeField] GameObject[] chips = new GameObject[0];
        [Tooltip("卓の向こうに立つ買い手。自分の番だけ出す。BuyerWalk を持っていれば視界の外から歩いてくる")]
        [SerializeField] GameObject[] buyers = new GameObject[0];
        [Tooltip("買い手 B が置いていく煙草。その行で順に出る")]
        [SerializeField] GameObject[] smokes = new GameObject[0];
        [Tooltip("暗転にかける秒数")]
        [SerializeField] float fadeSeconds = 1.0f;
        [Tooltip("暗転したまま置く秒数")]
        [SerializeField] float blackSeconds = 0.5f;
        [Tooltip("買い手が出ていってから、次の買い手が歩き出すまでの秒")]
        [SerializeField] float betweenSeconds = 0.4f;

        bool selling;
        /// <summary>思い出して来た。冒頭の独白を出さない</summary>
        bool resumed;
        /// <summary>暗転しているあいだと、買い手が歩いてくる・出ていくあいだだけ立てる。ここで場面が閉じるのを止める</summary>
        bool holding;

        void Awake()
        {
            if (flow == null || hud == null || player == null)
            {
                Debug.LogError("AlleyDirector: flow か hud か player が未接続", this);
                enabled = false;
                return;
            }
            Show(0);
            ShowBuyer(-1);
            ShowSmokes(0);
            flow.Examined += Examined;
        }

        /// <summary>
        /// 冒頭の独白（原稿の「冒頭」、<see cref="AlleyIds.Opening"/>）。黒から明けきってから出す。今は原稿に行が無いので何も出さない。
        /// 思い出して来た時は出さない（売り買いの途中なら <see cref="Restore"/> が売り買いを続ける）
        /// </summary>
        IEnumerator Start()
        {
            if (resumed || script == null) yield break;
            var opening = script.Find(AlleyIds.Opening);
            if (opening.id == null || opening.Lines.Count == 0) yield break;
            for (var t = 0f; t < SceneFlow.FadeInSeconds; t += Time.deltaTime) yield return null;
            if (!resumed && !selling) flow.Say(opening.Lines);
        }

        void OnDestroy()
        {
            if (flow == null) return;
            flow.Examined -= Examined;
            // 売り買いの途中で消えたときに、場面を閉じられないまま置き去りにしない
            if (selling) flow.Held = false;
        }

        void Update()
        {
            // 暗転のあいだは進行を止める。台詞のあいだは止めない（送れなくなる）
            if (holding) flow.Freeze(0.25f);
        }

        void Examined(IInteractable item)
        {
            if (item == null) return;
            if (item.Id == AlleyIds.Table)
            {
                if (!selling) StartCoroutine(Sell());
                return;
            }
            ShowPlate(item.Id);
            // 板と地の文は 1 対 1。街路名の板なら街路名の段が出る
            var which = AlleyIds.SignNumber(item.Id);
            if (which < 0) return;
            if (script == null) { Debug.LogWarning("AlleyDirector: 文面が未接続", this); return; }
            var page = script.Find(AlleyIds.Page(which));
            if (page.id == null) { Debug.LogWarning("AlleyDirector: 段が文面に無い: " + AlleyIds.Page(which), this); return; }
            flow.Say(page.Lines);
        }

        /// <summary>
        /// 訳が画面の真ん中の枠に出る看板を調べた時に、訳の枠が読んでいる看板を隠さないように、看板の板を枠の上に見せる。
        /// 調べる所は板から読む側へ引き出してあるので、板はシーンから名前で探す
        /// </summary>
        void ShowPlate(string id)
        {
            var path = AlleyIds.PlateOf(id);
            if (path == null) return;
            var plate = GameObject.Find(path);
            var face = plate != null ? plate.GetComponent<Renderer>() : null;
            if (face == null) { Debug.LogWarning("AlleyDirector: 看板の板がシーンに無い: " + path, this); return; }
            flow.ShowAbove(face.bounds);
        }

        /// <summary>
        /// チップを置いてから売り切れるまで。
        /// 台詞のあいだは止めず、暗転のあいだだけ止める
        /// </summary>
        IEnumerator Sell()
        {
            selling = true;
            player.CanMove = false;
            // テーブルは場面 2 の唯一の必須なので、「はい」を選んだ時点で場面は「済んだ」ことになる。
            // 押さえておかないと、買い手ひとりぶんの台詞を読み終えた次の 1 フレームで場面が閉じる
            flow.Held = true;

            // 露店の内側へ回る。切り替わったように見せる
            yield return Black(true);
            Seat();
            Show(MarketSale.Chips);
            yield return new WaitForSeconds(blackSeconds);
            yield return Black(false);
            yield return Buyers(0, false);
        }

        /// <summary>
        /// from 人目の買い手から売り切れるまで。買い手を出す直前を区切りにして写しを取る（思い出すとそこから続く）。
        /// standing なら from 人目はもう止まる所に立っている（思い出した時）
        /// </summary>
        IEnumerator Buyers(int from, bool standing)
        {
            for (var i = from; i < MarketSale.Count; i++)
            {
                next = i;
                flow.Checkpoint();
                if (!(standing && i == from)) yield return Arrive(i);
                var lines = MarketSale.Lines(script, i);
                flow.Say(lines);
                yield return Spoken(i, lines, MarketSale.PutsSmokes(script, i), MarketSale.Smokes(i));
                // 買い手が去る。歩き出すところで、持っていったぶんが卓から減る
                Show(MarketSale.Left(i));
                yield return Depart(i);
                if (i < MarketSale.Count - 1)
                    for (var t = 0f; t < betweenSeconds; t += Time.deltaTime)
                    {
                        flow.Freeze(0.25f);
                        yield return null;
                    }
            }

            // 締めの「30分後には売り切れた」。暗転のあいだに残りも無くなる
            yield return Black(true);
            Show(0);
            yield return new WaitForSeconds(blackSeconds);
            yield return Black(false);
            next = -1;
            flow.Say(MarketSale.Closing(script));
            // 締めの文は積んである。読み終えたところで場面が閉じてよい
            flow.Held = false;
            selling = false;
        }

        // ---- 記憶する・思い出す ------------------------------------------------

        /// <summary>売り買いの途中で、次に来る買い手。売り買いの外なら -1</summary>
        int next = -1;

        /// <summary>残す形。次に来る買い手（売り買いの外なら -1）</summary>
        [System.Serializable]
        public sealed class Memo
        {
            public int buyer = -1;
        }

        public string MemoryKey { get { return "alley.sale"; } }

        /// <summary>売り買いの間は自由に動ける所ではない（区切りは <see cref="Buyers"/> が自分で取る）</summary>
        public bool Settled { get { return !selling; } }

        public string Capture()
        {
            return selling && next >= 0 ? JsonUtility.ToJson(new Memo { buyer = next }) : null;
        }

        /// <summary>
        /// 売り買いの途中なら、暗転も音も無しに露店の内側へ立たせ、卓をその買い手が来る前の形にして、
        /// その買い手を卓の向こうの止まる所に立ち姿で立たせる。黒から明けきってから台詞を出す
        /// </summary>
        public void Restore(string data)
        {
            // 思い出して来た（売り買いの外でも）。冒頭の独白はもう済んでいる
            resumed = true;
            if (string.IsNullOrEmpty(data)) return;
            var memo = JsonUtility.FromJson<Memo>(data);
            if (memo == null || memo.buyer < 0 || memo.buyer >= MarketSale.Count) return;
            selling = true;
            next = memo.buyer;
            player.CanMove = false;
            flow.Held = true;
            Seat();
            Show(MarketSale.Left(memo.buyer - 1));
            ShowSmokes(MarketSale.SmokesBefore(memo.buyer));
            // その買い手は卓の向こうの止まる所に立った形で始める（歩き出しの途中からはやり直さない）
            ShowBuyer(memo.buyer);
            var walk = Walker(memo.buyer);
            if (walk != null) walk.Stand();
            if (Application.isPlaying) StartCoroutine(Resume(memo.buyer));
        }

        /// <summary>黒から明けきるのを待ってから、その買い手の台詞から続ける。待つ間は調べさせない</summary>
        IEnumerator Resume(int from)
        {
            for (var t = 0f; t < SceneFlow.FadeInSeconds; t += Time.deltaTime)
            {
                flow.Freeze(0.25f);
                yield return null;
            }
            yield return Buyers(from, true);
        }

        /// <summary>
        /// 字幕を読み終えるまで待つ。積んだ次のフレームから見る。
        /// mark の行が出たところで卓に煙草を出す。
        /// 送りが速くて拾い損ねても、読み終えたところで必ず出す。
        /// 行が替わるたびに、buyer 人目の買い手の口と頭を合わせる（<see cref="Voice"/>）。lines はそのやり取りの行
        /// </summary>
        IEnumerator Spoken(int buyer, IReadOnlyList<string> lines, string mark, int count)
        {
            var waiting = mark != null && count > 0;
            var motion = Motion(buyer);
            string shown = null;
            yield return null;
            while (flow.Talking)
            {
                if (flow.CurrentLine != shown)
                {
                    shown = flow.CurrentLine;
                    Voice(motion, lines, shown);
                }
                if (waiting && flow.CurrentLine == mark)
                {
                    ShowSmokes(count);
                    waiting = false;
                }
                yield return null;
            }
            // 口を開けたまま歩き出さない
            if (motion != null) motion.Hush();
            if (waiting) ShowSmokes(count);
        }

        /// <summary>
        /// 出ている行 now に買い手を合わせる。まず黙らせ、買い手の行なら話させる。
        /// 主人公の行なら、半分ほどの行でうなずかせる
        /// </summary>
        static void Voice(PersonMotion motion, IReadOnlyList<string> lines, string now)
        {
            if (motion == null) return;
            motion.Hush();
            if (now == null || !motion.gameObject.activeInHierarchy) return;
            var seconds = Speech.TalkSeconds(now);
            if (MarketSale.Own(lines, now)) motion.Speak(seconds);
            else if (Nods(now)) motion.Nod(seconds * 0.6f, 1);
        }

        /// <summary>その行でうなずくか。字のコードの合計の偶奇で決め、同じ行ならいつも同じになる</summary>
        static bool Nods(string line)
        {
            var sum = 0;
            foreach (var c in line) sum += c;
            return (sum & 1) == 0;
        }

        /// <summary>
        /// i 人目の買い手が視界の外から歩いてきて、止まる所で止まる（<see cref="BuyerWalk"/>）。
        /// 歩く間は字幕が無いので、調べる操作と進行を止めておく（卓の上の物を拾わせない）。BuyerWalk が無ければ、その場に出すだけ
        /// </summary>
        IEnumerator Arrive(int i)
        {
            var walk = Walker(i);
            if (walk == null)
            {
                ShowBuyer(i);
                yield break;
            }
            ShowBuyer(-1);
            holding = true;
            try
            {
                yield return walk.Enter();
            }
            finally
            {
                holding = false;
            }
        }

        /// <summary>i 人目の買い手が来た側へ歩いて出ていき、伏せる。BuyerWalk が無ければ、その場で伏せる</summary>
        IEnumerator Depart(int i)
        {
            var walk = Walker(i);
            if (walk == null)
            {
                ShowBuyer(-1);
                yield break;
            }
            holding = true;
            try
            {
                yield return walk.Leave();
            }
            finally
            {
                holding = false;
            }
            ShowBuyer(-1);
        }

        BuyerWalk Walker(int i)
        {
            return i >= 0 && i < buyers.Length && buyers[i] != null ? buyers[i].GetComponent<BuyerWalk>() : null;
        }

        PersonMotion Motion(int i)
        {
            return i >= 0 && i < buyers.Length && buyers[i] != null ? buyers[i].GetComponentInChildren<PersonMotion>(true) : null;
        }

        /// <summary>暗転と、そこから明けるの両方。あいだは進行を止めておく</summary>
        IEnumerator Black(bool dark)
        {
            holding = true;
            flow.Freeze(fadeSeconds + blackSeconds + 0.5f);
            yield return hud.FadeTo(dark ? 1f : 0f, fadeSeconds);
            if (!dark) holding = false;
        }

        /// <summary>
        /// 露店の内側、テーブルの向こうへ立たせる。
        /// 水平のままだと卓の上のチップが視界の下の縁に掛かって切れるので、少し見下ろして始める（<see cref="sellPitch"/>）
        /// </summary>
        void Seat()
        {
            if (sellSpot == null) return;
            player.transform.position = sellSpot.position;
            player.Yaw = sellSpot.eulerAngles.y;
            player.Pitch = sellPitch;
        }

        /// <summary>テーブルの上のチップを left 枚だけ見せる</summary>
        void Show(int left)
        {
            for (var i = 0; i < chips.Length; i++)
                if (chips[i] != null) chips[i].SetActive(i < left);
        }

        /// <summary>i 人目の買い手だけ立たせる。-1 で誰も出さない</summary>
        void ShowBuyer(int which)
        {
            for (var i = 0; i < buyers.Length; i++)
                if (buyers[i] != null) buyers[i].SetActive(i == which);
        }

        /// <summary>卓の上の煙草を count 個見せる</summary>
        void ShowSmokes(int count)
        {
            for (var i = 0; i < smokes.Length; i++)
                if (smokes[i] != null) smokes[i].SetActive(i < count);
        }
    }
}
