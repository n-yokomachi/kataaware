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
    /// （A は左、B は右、C は左）。買い手 C には、遊ぶ人が卓に残ったチップの札を読んで 1 枚を選んで渡す（<see cref="Hand"/>）。
    /// 去る時は歩き出すところで持っていったぶんのチップが卓から減り、来た側へ歩いて出ていく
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
        [Tooltip("テーブルの上に並べるチップ。買い手の側から見て左から、場面 1 のメモリハブのリストの順。買い手が持っていった物から消える（MarketSale）")]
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
            Bare();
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
            // 暗転のあいだと、渡すチップを選ぶあいだは進行を止める。台詞のあいだは止めない（送れなくなる）。
            // SceneFlow より先に動くここで止めるので、長いフレームの後でも止めた秒が切れた隙に調べる操作を拾われない
            if (holding || picking) flow.Freeze(0.25f);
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
            Lay(-1);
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
                var chip = MarketSale.Hands(i);
                var reply = chip >= 0 && Labelled(i - 1) ? MarketSale.Reply(lines) : -1;
                Transform offered = null;
                if (reply > 0)
                {
                    // 買い手の頼みまでを読ませ、遊ぶ人がチップを選んで渡してから、私の返事へ続ける
                    flow.Say(Part(lines, 0, reply));
                    yield return Spoken(i, lines, null, 0);
                    yield return Hand(i - 1, chip);
                    offered = chips[chip].transform;
                    flow.Say(Part(lines, reply, lines.Count));
                }
                else flow.Say(lines);
                yield return Spoken(i, lines, MarketSale.PutsSmokes(script, i), MarketSale.Smokes(i), offered);
                // チップを取った手を戻しきるまでは歩き出させない。字幕が無い間なので、歩く間と同じに調べる操作と進行を止めておく
                holding = taking;
                while (taking) yield return null;
                holding = false;
                // 買い手が去る。歩き出すところで、持っていったぶんが卓から減る
                Lay(i);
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
            Bare();
            yield return new WaitForSeconds(blackSeconds);
            yield return Black(false);
            next = -1;
            flow.Say(MarketSale.Closing(script));
            // 締めの文は積んである。読み終えたところで場面が閉じてよい
            flow.Held = false;
            selling = false;
        }

        // ---- チップを選んで渡す ------------------------------------------------

        bool picking;
        bool pressed;

        /// <summary>買い手に渡すチップを、遊ぶ人が卓から選んでいる間か。動作確認から読む</summary>
        public bool Picking { get { return picking; } }

        /// <summary>選んでいる間の、渡すと先へ進むチップの位置。動作確認が目を向ける所</summary>
        public Vector3 PickAt { get; private set; }

        /// <summary>選んでいる間に、目を向けているチップで調べる操作を押した事にする。実際の入力の代わりに動作確認から呼ぶ</summary>
        public void PressInteract() { pressed = true; }

        /// <summary>チップ i の札。案内に「E/」の後ろへ出す字。文面に無ければ null</summary>
        string Label(int i)
        {
            if (script == null) return null;
            var entry = script.Find(AlleyIds.Chip(i));
            return string.IsNullOrEmpty(entry.label) ? null : entry.label;
        }

        /// <summary>after 人目が去った後に卓に残っているチップの全部に、札と物があるか。欠けていれば選ばせずに会話を続けて流す</summary>
        bool Labelled(int after)
        {
            for (var i = 0; i < MarketSale.Chips; i++)
            {
                if (!MarketSale.OnTable(after, i)) continue;
                if (i >= chips.Length || chips[i] == null || Label(i) == null) return false;
            }
            return true;
        }

        /// <summary>lines の from 行目から to 行目の手前まで</summary>
        static List<string> Part(IReadOnlyList<string> lines, int from, int to)
        {
            var part = new List<string>(to - from);
            for (var k = from; k < to; k++) part.Add(lines[k]);
            return part;
        }

        /// <summary>
        /// 買い手に渡すチップ want を、遊ぶ人が卓から選ぶ。卓に残っているのは after 人目が去った後のチップ。
        /// 始めに目を卓のチップへ落とし、残っているチップにピンを立てる。チップへ目を向けると、そのチップが少し持ち上がってピンが大きくなり、
        /// 案内に札が出る。札の字は卓の物に紛れないよう、後ろに暗い帯を敷く（<see cref="HudView.SetPromptPlate"/>）。
        /// 待つ間、買い手は卓のチップと売り手の目を交互に見る（<see cref="PersonMotion.Browse"/>）。
        /// 合うチップで押すと、買い手の前まで差し出して終わる。買い手は差し出されたチップを見て、自分の返事の行で手を伸ばして取る（<see cref="Take"/>）。
        /// 違うチップでは案内の字が震え、チップが差し出しかけた所から卓へ戻り（<see cref="ChipPick.Refused"/>）、買い手が小さく首を横に振る。
        /// チップを狙っている間は買い手の顔が画面の上の縁に切れるので、首を振る間だけ目を少し上げる（<see cref="Refuse"/>、<see cref="Glance"/>）。札は出たまま読み比べられる。何度でも選び直せる。
        /// 選ぶ間は調べる操作を止め（<see cref="Update"/>）、押す操作はここで読む。目を落としきるまでは受けない
        /// （買い手の行を送った一押しで渡さない）
        /// </summary>
        IEnumerator Hand(int after, int want)
        {
            var spots = new Vector3[chips.Length];
            var shown = new bool[chips.Length];
            var lifted = new float[chips.Length];
            var refused = new float[chips.Length];
            var prompts = new string[chips.Length];
            var pin = new int[chips.Length];
            var pinned = new List<Vector3>();
            for (var i = 0; i < chips.Length; i++)
            {
                refused[i] = -1f;
                shown[i] = chips[i] != null && MarketSale.OnTable(after, i);
                if (!shown[i]) continue;
                spots[i] = chips[i].transform.position;
                prompts[i] = HudView.Prompt(Label(i));
                pin[i] = pinned.Count;
                pinned.Add(spots[i]);
            }
            var pins = FindAnyObjectByType<PinMarkers>();
            var buyer = Motion(after + 1);
            var lens = player.Eye.GetComponentInChildren<Camera>();
            Transform browsed = null;
            picking = true;
            PickAt = spots[want];
            // 行を送り終えたフレームには、目の先にある物（露店の看板）の案内がもう出ている。次のフレームからは Update が調べる操作を止めるので、ここで消す
            hud.SetPrompt(null);
            try
            {
                var middle = ChipPick.Middle(spots, shown, spots[want]);
                player.Face(middle);
                if (buyer != null)
                {
                    // 買い手に見させる所。この演出の子に置くので、選んでいる途中で場面が閉じても一緒に消える
                    browsed = new GameObject("ChipsBrowsed").transform;
                    browsed.SetParent(transform, false);
                    browsed.position = middle;
                    buyer.Browse(browsed);
                }
                for (var t = 0f; t < PlayerController.FaceSeconds; t += Time.deltaTime) yield return null;
                if (pins != null) pins.Extra = pinned;
                hud.SetPromptPlate(true);
                pressed = false;
                while (true)
                {
                    var open = ImplantConsole.IsOpen;
                    // 目を上げている間も、狙いは上げる前の向きで決める
                    var look = Quaternion.AngleAxis(player.EyeRaise, player.Eye.right) * player.Eye.forward;
                    var aimed = open ? -1 : ChipPick.Aimed(player.Eye.position, look, spots, shown, ChipPick.Within);
                    Raise(spots, shown, lifted, refused, aimed);
                    if (pins != null) pins.ExtraPick = aimed >= 0 ? pin[aimed] : -1;
                    flow.ActionPrompt = aimed >= 0 ? prompts[aimed] : null;
                    var press = !open && (player.InteractPressed || pressed);
                    pressed = false;
                    if (press && aimed == want) break;
                    // 戻している途中のチップをもう一度押しても、動きは頭からやり直さない
                    if (press && aimed >= 0 && refused[aimed] < 0f)
                    {
                        hud.RefusePrompt();
                        refused[aimed] = 0f;
                        if (buyer != null) Refuse(buyer, after + 1, lens);
                    }
                    Glance();
                    yield return null;
                }
                // このフレームの案内はもう出ている。帯だけが先に消えて札の字が残らないよう、字も一緒に消す
                flow.ActionPrompt = null;
                hud.SetPrompt(null);
                Unpin(pins);
                // 買い手は差し出されるチップを見る。直前の違うチップに首を振っている途中なら取りやめさせる
                // （Nod は Shake を置き換える。回数が 0 なので、うなずきは起きない）。上げていた目も差し出す間に戻す
                if (buyer != null)
                {
                    buyer.Nod(0f, 0);
                    buyer.Browse(chips[want].transform);
                }
                glanceLeft = 0f;
                // 渡すチップを買い手の方へ差し出す。ほかのチップは卓へ下ろす
                var toward = Away(spots[want]);
                var from = lifted[want];
                shown[want] = false;
                for (var t = 0f; t < ChipPick.OfferSeconds; t += Time.deltaTime)
                {
                    Raise(spots, shown, lifted, refused, -1);
                    chips[want].transform.position = ChipPick.Offered(spots[want], from, toward, t);
                    Glance();
                    yield return null;
                }
                Raise(spots, shown, lifted, refused, -1, true);
                chips[want].transform.position = ChipPick.Offered(spots[want], from, toward, ChipPick.OfferSeconds);
            }
            finally
            {
                picking = false;
                glance = glanceLeft = 0f;
                if (player != null) player.EyeRaise = 0f;
                if (flow != null) flow.ActionPrompt = null;
                Unpin(pins);
                // 選び終える前に止められた時は、ここで消す物を買い手に見させたままにしない
                if (buyer != null && shown[want]) buyer.Browse(null);
                if (browsed != null) Destroy(browsed.gameObject);
            }
        }

        /// <summary>違うチップを押した時に、首を振る買い手の顔が見える所まで目を上げる動き。上げている割合（0〜1）、上げたままにする残りの秒、上げる角（度）</summary>
        float glance, glanceLeft, glanceBy;

        /// <summary>
        /// 違うチップを押した時の、who 人目の買い手 buyer の返事。小さく首を横に振る。
        /// その顔が画面に入る所まで目を上げ始める（<see cref="Glance"/>）。もう上げている途中なら、上げる角は替えずに上げておく秒だけ延ばす
        /// </summary>
        void Refuse(PersonMotion buyer, int who, Camera lens)
        {
            buyer.Shake();
            if (glance <= 0f) glanceBy = ChipPick.GlanceNeed(player.Pitch, Gaze.Angles(player.Eye.position, FaceOf(who)).y, lens != null ? lens.fieldOfView : 70f);
            glanceLeft = ChipPick.GlanceUp + ChipPick.GlanceHold;
        }

        /// <summary>
        /// 目を上げる動きの一フレーム分。上げたままにする秒が残っている間は上げ、無くなったら戻す。
        /// 見回しの向きへ上乗せするだけで（<see cref="PlayerController.EyeRaise"/>）、遊ぶ人の向きと狙いは変えない
        /// </summary>
        void Glance()
        {
            glanceLeft -= Time.deltaTime;
            var up = glanceLeft > 0f;
            glance = Mathf.MoveTowards(glance, up ? 1f : 0f, Time.deltaTime / (up ? ChipPick.GlanceUp : ChipPick.GlanceDown));
            player.EyeRaise = glanceBy * Gaze.Ease(glance);
        }

        /// <summary>i 人目の買い手の顔の所。頭のボーンが無ければ、立っている所から 1.55 m 上</summary>
        Vector3 FaceOf(int i)
        {
            var body = buyers[i].GetComponentInChildren<Animator>(true);
            var head = body != null && body.isHuman ? body.GetBoneTransform(HumanBodyBones.Head) : null;
            return head != null ? head.position + Vector3.up * 0.08f : buyers[i].transform.position + Vector3.up * 1.55f;
        }

        /// <summary>買い手が差し出されたチップへ手を伸ばしてから、手を戻しきるまでの間か</summary>
        bool taking;
        /// <summary>買い手の手に付けているチップ。付けていなければ null。続く 4 つは、卓へ戻す時の親と置き方</summary>
        Transform carried;
        Transform carriedHome;
        Vector3 carriedAt, carriedSize;
        Quaternion carriedTurn;

        /// <summary>
        /// 差し出したチップ chip を、買い手 buyer が右手を伸ばして取る（<see cref="PersonMotion.TakeFrom"/>）。
        /// 手が届く手前で、チップを卓の上から手のつまむ所まで動かし（<see cref="ChipPick.Taken"/>）、届いたフレームで手に付ける。
        /// 手を戻す間に、組んだ腕の陰に入る所（<see cref="ChipPick.TakeHide"/>）でチップを伏せ、手が戻りきった所で終わる。
        /// 買い手が手を伸ばせない時と、<see cref="ChipPick.TakeWait"/> 秒の内に届かない時は、チップを卓に残して終わる
        /// </summary>
        IEnumerator Take(PersonMotion buyer, Transform chip)
        {
            taking = true;
            try
            {
                var rest = chip.position;
                if (buyer != null) buyer.Browse(null);
                var pinch = buyer != null ? buyer.TakeFrom(rest) : null;
                if (pinch == null) yield break;
                var left = ChipPick.TakeWait;
                // 待てる間か。秒の上限を過ぎた時と、買い手が伏せられた時は待たない
                bool Going()
                {
                    left -= Time.deltaTime;
                    return left > 0f && pinch != null && buyer.isActiveAndEnabled;
                }
                while (buyer.Taking < 1f)
                {
                    if (!Going())
                    {
                        chip.position = rest;
                        yield break;
                    }
                    chip.position = ChipPick.Taken(rest, pinch.position, buyer.Taking);
                    yield return null;
                }
                chip.position = rest;
                carried = chip;
                carriedHome = chip.parent;
                carriedAt = chip.localPosition;
                carriedTurn = chip.localRotation;
                carriedSize = chip.localScale;
                chip.SetParent(pinch, true);
                chip.position = pinch.position;
                while (carried != null && Going() && buyer.Taking >= ChipPick.TakeHide) yield return null;
                Pocket();
                while (Going() && buyer.Taking > 0f) yield return null;
            }
            finally
            {
                taking = false;
            }
        }

        /// <summary>買い手の手に付けたチップを伏せて、卓の元の親と、押し出した先の置き方へ戻す。付けていなければ何もしない</summary>
        void Pocket()
        {
            if (carried == null) return;
            carried.gameObject.SetActive(false);
            carried.SetParent(carriedHome, false);
            carried.localPosition = carriedAt;
            carried.localRotation = carriedTurn;
            carried.localScale = carriedSize;
            carried = null;
        }

        /// <summary>卓のチップに立てたピンと、案内の字の後ろの帯を片づける</summary>
        void Unpin(PinMarkers pins)
        {
            if (pins != null)
            {
                pins.Extra = null;
                pins.ExtraPick = -1;
            }
            if (hud != null) hud.SetPromptPlate(false);
        }

        /// <summary>売り手の目から卓の上の所 spot へ向かう、水平の単位の向き。卓の向こうの買い手の方</summary>
        Vector3 Away(Vector3 spot)
        {
            var toward = spot - player.Eye.position;
            toward.y = 0f;
            return toward.sqrMagnitude > 1e-6f ? toward.normalized : Vector3.zero;
        }

        /// <summary>
        /// 目を向けたチップ aimed を卓から持ち上げ、ほかを下ろす。lifted は 1 枚ごとの持ち上がり（0〜1）で、ここで進める。
        /// refused は違うチップを押してからの秒（押していなければ負）で、ここで進める。その間のチップは差し出しかけて卓へ戻る動き
        /// （<see cref="ChipPick.Refused"/>）で置き、戻りきったら卓の上から持ち上げ直す。
        /// settle なら途中の物もすぐ卓へ下ろしきる
        /// </summary>
        void Raise(Vector3[] spots, bool[] shown, float[] lifted, float[] refused, int aimed, bool settle = false)
        {
            var step = settle ? 1f : Time.deltaTime / ChipPick.LiftSeconds;
            for (var i = 0; i < chips.Length; i++)
            {
                if (!shown[i]) continue;
                if (refused[i] >= 0f)
                {
                    refused[i] += Time.deltaTime;
                    if (!settle && refused[i] < ChipPick.RefuseSeconds)
                    {
                        chips[i].transform.position = ChipPick.Refused(spots[i], lifted[i], Away(spots[i]), refused[i]);
                        continue;
                    }
                    refused[i] = -1f;
                    lifted[i] = 0f;
                }
                lifted[i] = Mathf.MoveTowards(lifted[i], i == aimed ? 1f : 0f, step);
                chips[i].transform.position = spots[i] + Vector3.up * (ChipPick.Lift * Gaze.Ease(lifted[i]));
            }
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
            Lay(memo.buyer - 1);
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
        /// 行が替わるたびに、buyer 人目の買い手の口と頭を合わせる（<see cref="Voice"/>）。lines はそのやり取りの行。
        /// offered は買い手の前へ差し出してあるチップ（無ければ null）。買い手は自分の行が出た所でそれを取る（<see cref="Take"/>）。
        /// 私の行でチップの中身を聞いてから、返事と一緒に手を伸ばす
        /// </summary>
        IEnumerator Spoken(int buyer, IReadOnlyList<string> lines, string mark, int count, Transform offered = null)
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
                    if (offered != null && shown != null && MarketSale.Own(lines, shown))
                    {
                        StartCoroutine(Take(motion, offered));
                        offered = null;
                    }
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
            // 送りが速くて買い手の行を拾い損ねても、読み終えたところで必ず取らせる
            if (offered != null) StartCoroutine(Take(motion, offered));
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

        /// <summary>テーブルの上のチップを、after 人目が去った後に残っている物だけ見せる。-1 なら並べた時の全部</summary>
        void Lay(int after)
        {
            Pocket();
            for (var i = 0; i < chips.Length; i++)
                if (chips[i] != null) chips[i].SetActive(MarketSale.OnTable(after, i));
        }

        /// <summary>テーブルの上のチップを全部伏せる。並べる前と売り切れた後</summary>
        void Bare()
        {
            Pocket();
            for (var i = 0; i < chips.Length; i++)
                if (chips[i] != null) chips[i].SetActive(false);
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
