using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// 場面 4 の段の進行。記憶を一本ずつ流し、目を留めた人の脇に板を出し、
    /// その板から次の人へ渡し、`切断` で自室へ返す。
    ///
    /// 渡り歩きの決まりは <see cref="DiveChain"/> が持っている。
    /// ここはそれを場所・記憶・板・眩暈・色味・会話へ繋ぐだけにしてある。
    ///
    /// **記憶の中でもプレイヤーが歩く。** 鍵打ちで体を運んでいた版は、
    /// 振り向き・見上げ・抱き上げられて回るといった動きが続いて何が起きているか追えず、
    /// 差し戻された（設計書 1・2 節）。鍵打ちは記憶の頭の立ち位置と向きを決めるだけに使い、
    /// 据えたら手を離す。歩く速さだけは借りた体の <see cref="DiveEntry.speed"/> で変える。
    ///
    /// **<see cref="PlayerController"/> より先に動かす。** 記憶を切り替えたフレームに
    /// 前の記憶の入力で歩かれると、据えたはずの立ち位置から動いた所で絵が始まる。
    ///
    /// **記憶は勝手に終わらない。** 会話が尽きたら端末が次の人を選ぶ版は、
    /// 「勝手に他人の記憶に飛んでいる」と差し戻された（設計書 1・2・4 節）。
    /// 記憶から出る道は、人の脇の板の `潜る` と `切断` の二つだけで、どちらも
    /// プレイヤーが選ぶ。そのためここから <see cref="DiveChain.Next"/> は呼ばない。
    /// あちらは最初の一人を決める <see cref="DiveChain"/> の作りの一部として残してある。
    ///
    /// **会話は人を選んで進める。** 一行目（名を呼ぶ声）だけは記憶に入った瞬間に出る（下の「記憶の頭は流す」）。
    /// 二行目からは、次の会話の相手が画面に映っている時に出る `話す` の案内で始め（<see cref="Nearest"/>）、
    /// 一行ずつ E で送る（もう読んだ行は送らなくても流れる、<see cref="Say"/>）。板はその人との会話が済んでから出す。決まりは
    /// <see cref="DiveEntry.Exchanges"/> から <see cref="DiveEntry.MayDive"/> までが持っている。
    /// 次に話す所と潜れる人には、歩ける間はいつもピンを立てる（<see cref="Mark"/>）。
    ///
    /// **E が効くのは三つだけ。** 次の会話の相手への `話す`、話しているあいだの送り、
    /// 板の `潜る` と `切断`。一度の押下はこのうち一つにしか使わない。
    /// `E 次へ` は無い（設計書 2 節）。案内の書式は <see cref="HudView.Prompt"/>。
    ///
    /// **話しているあいだは、相手の顔へ目を向けて見回しと歩きを封じる。** `話す` で始めたら目を相手の顔へ 1 秒かけて回し
    /// （回る角度が大きい時は <see cref="turnRate"/> を超えないように秒を延ばす）、動けば追う（<see cref="PlayerController.Follow"/>）。会話を閉じたら見回しと歩きを返す。
    ///
    /// **記憶の頭は流す。** 記憶に入ると同時に、名を呼ぶ声を E で送る帯に出し、目を声の主（<see cref="DiveEntry.Caller"/>）へ回して追う。
    /// 記憶 0（メイ）で入れた形で（母は三階の手すりから呼ぶので、庭からは行き先が読めない）、全部の記憶へ広げた。
    /// 送ると、最初の会話が声の主とのもので今始められるなら続け（メイは「投げません。いいから上がっておいで」まで）、
    /// そうでなければ帯を閉じて見回しと歩きを返す（<see cref="Answer"/>）。
    /// 母は「いいから上がっておいで」で手すりから身を起こして戸口へ戻る（<see cref="PersonMotion"/> の letsGo）
    ///
    /// **記憶するは、今いる記憶と、そこまで渡った道筋を残す**（設計書 5 節）。区切りは会話と会話の間
    /// （名を呼ぶ声を送る帯も、話している間も、切断の間も無い時）で、そこでは歩ける。そのフレームごとに写しを持ち（<see cref="Keep"/>）、
    /// 話している途中で記憶した時は、その会話を始める前の写しを書く。思い出した時は、道筋を辿り直して `切断` の大きさと眩暈を戻し、
    /// 今いる記憶を名を呼ぶ声を出さずに開いて、記憶の時計・出した行・済んだ会話を当て、人と鳩を残した時刻の所へ置く（<see cref="Restore"/>）
    /// </summary>
    [DefaultExecutionOrder(-15)]
    public sealed class DiveDirector : MonoBehaviour
    {
        [SerializeField] PlayerController player;
        [SerializeField] HudView hud;
        [Tooltip("右上に出す、いま潜っている人の行")]
        [SerializeField] TMP_Text caption;
        [SerializeField] DazeVolume daze;
        [Tooltip("記憶ごとのぼやけと色味を持つ Volume。中身を書き換えるのは HostBody")]
        [SerializeField] Volume volume;
        [SerializeField] HostBody body;
        [SerializeField] HoloPanel panel;
        [Tooltip("足音。場所ごとに床の音を取り替える")]
        [SerializeField] Footsteps feet;
        [SerializeField] DiveRoster roster;
        [Tooltip("五つの場所。DiveIds.Places の並び")]
        [SerializeField] Transform[] places = new Transform[0];
        [Tooltip("場所ごとの空・霞・環境光・日。places と同じ並び。記憶を切り替えるたびに差し替える")]
        [SerializeField] PlaceSky[] skies = new PlaceSky[0];
        [Tooltip("十六の記憶。一覧の番号の並び")]
        [SerializeField] Transform[] takes = new Transform[0];

        [Header("渡り歩き")]
        [Tooltip("`切断` が押せるようになってから、何人渡ると目の疲れと眩暈が出きるか。押せるようになる照合の人数は DiveChain.Goal")]
        [SerializeField] int cutAfter = 6;
        [Tooltip("会話を全部終えた記憶で、まだ名の分からない人の名を端末が入れるまでの、歩ける秒。1人ごと")]
        [SerializeField] float nameAfter = 3f;

        [Header("板")]
        [Tooltip("目の中央からこの角度の内側にいる人だけ拾う。度")]
        [SerializeField] float watchAngle = 20f;
        [Tooltip("目を留めてから板や `話す` の案内が出るまで、別の人へ乗り換えるまで。秒")]
        [SerializeField] float watchSeconds = 0.25f;
        [Tooltip("会話を閉じてから、次の板や `話す` の案内が出るまでに空ける秒。送りの E を重ねて押した指が、次の物まで決めないようにする")]
        [SerializeField] float afterTalk = 0.5f;
        [Tooltip("会話が残っている間、会話を閉じてから潜れる人の板が出るまでに空ける秒。話し終えた相手の板が、次に話す所のピンより先に目に入らないようにする")]
        [SerializeField] float boardAfter = 2.5f;
        [Tooltip("画面の端からこれだけ外へ出るまでは板を消さない。画面の幅・高さに対する割合")]
        [SerializeField] float edgeMargin = 0.08f;

        [Header("足音")]
        [Tooltip("場所ごとの既定の足音。床の当たりに StepGround が付いていれば、Footsteps はそちらで鳴らす")]
        [SerializeField] PlaceSteps[] placeSteps = new PlaceSteps[0];

        [Header("音")]
        [Tooltip("場所ごとの環境音。年寄りの耳の記憶（DiveEntry.muffle が正）では dull を流す")]
        [SerializeField] PlaceSound[] placeSounds = new PlaceSound[0];
        [Tooltip("環境音の大きさ")]
        [SerializeField] float ambienceVolume = 0.35f;
        [Tooltip("渡る音（JackPlug の頭の金属の当たり）")]
        [SerializeField] AudioClip hopSound;
        [SerializeField] float hopVolume = 0.5f;
        [Tooltip("切断の断ち切る音。場面 6 の途切れ（SignalCut）とは別の素材")]
        [SerializeField] AudioClip cutSound;
        [SerializeField] float cutVolume = 0.55f;
        [Tooltip("低い耳鳴り。次の記憶の照合で「切断」が押せるようになり得る所から鳴らす")]
        [SerializeField] AudioClip ringSound;
        [Tooltip("耳鳴りの大きさ。押せるようになる手前と、押せるようになってから")]
        [SerializeField] float ringNear = 0.025f;
        [SerializeField] float ringOn = 0.055f;
        [Tooltip("「切断」が押せるようになった所で鳴らす音の高さと大きさ。渡る音を高くして鳴らす。大きさは渡る音に掛ける割合")]
        [SerializeField] float openPitch = 1.5f;
        [SerializeField] float openVolume = 0.7f;
        [Tooltip("渡る時に角の白い膜を濃くする割合と秒")]
        [SerializeField] float hopHaze = 1.5f;
        [SerializeField] float hopHazeSeconds = 0.2f;

        [Header("会話")]
        [Tooltip("一行目（名を呼ぶ声）を出しておく秒。送らずに消える。相手を探して振り向く間が要る")]
        [SerializeField] float firstSeconds = 9f;
        [Tooltip("〔区切り〕の後の会話を始められる、主の足元から行き先までの横の隔たり。m。最初の会話を相手のそばで始める記憶では、相手までの隔たり")]
        [SerializeField] float reach = 1.6f;
        [Tooltip("行き先と主の足元の高さの差がこれを超えたら、横が近くても着いていない。m。階の違う真上と真下を分ける")]
        [SerializeField] float reachHigh = 1.2f;
        [Tooltip("〔区切り〕の後の会話を、行き先まで歩かなくても始められる、主の足元から相手までの横の隔たり。m。相手が目から見えている時だけ")]
        [SerializeField] float beside = 3f;
        [Tooltip("次の会話を始めないまま、次に話す所へ近づきもしない時間がこの秒だけ続いたら、会話が残っていても誰にでも板を出す")]
        [SerializeField] float diveAfter = 15f;
        [Tooltip("次に話す所へこれだけ近づくたびに、上の秒を数え直す。m")]
        [SerializeField] float headway = 0.5f;
        [Tooltip("歩いて行く先のピンを立てる、床からの高さ。m")]
        [SerializeField] float stopPin = 0.9f;
        [Tooltip("人のピンを立てる、顔からの高さ。m")]
        [SerializeField] float headPin = 0.22f;
        [Tooltip("別の記憶でもう読んだ行はEで送らせずに流す。出しておく秒は1字あたりのこの秒に字数を掛けて決め、下限と上限の間に収める")]
        [SerializeField] float skimPerLetter = 0.075f;
        [SerializeField] float skimLeast = 1.2f;
        [SerializeField] float skimMost = 3f;
        [Tooltip("目を移す行（鳩の群れを見上げる行）を流す時、目が向き終えてから見ている秒。流す秒はこれより短くしない")]
        [SerializeField] float skimLook = 1.2f;
        [SerializeField, Range(0f, 0.06f), Tooltip("電車の揺れ（Said.lurch）で、目を傾ける 1 度あたりに体ごと進む向きへ出る長さ。m。傾きと同じ波で出て戻る。0 なら傾くだけ")]
        float lurchStep = 0.03f;
        [Tooltip("行が流れて替わった後、Eを受けない秒。流れる行を急いで押したEが、替わったばかりのまだ読んでいない行まで送らないようにする")]
        [SerializeField] float skimGuard = 0.3f;

        [Header("振り向き")]
        [Tooltip("記憶の頭で声の主がこの角度より外にいれば、体の向きをこの角度の所まで近づけてから始める。度。声の主が画面の外に残る大きさにする")]
        [SerializeField] float leadTurn = 62f;
        [Tooltip("目を回す速さの上限。度/秒。回る角度が大きい時は回る秒を延ばし、相手が動いてもこの速さを超えて回さない")]
        [SerializeField] float turnRate = 130f;

        [Header("眩暈")]
        [Tooltip("`切断` が押せるようになってから、さらに cutAfter 人渡ったときの眩暈の濃さ")]
        [SerializeField] float dazeMax = 0.8f;
        [Tooltip("会話の間、眩暈のぼかしと二重像を薄める円の半径。話している相手の顔の真ん中からの m。横と縦")]
        [SerializeField] Vector2 clearRadius = new Vector2(0.34f, 0.46f);
        [Tooltip("円の内で薄める割合。1 で素のまま")]
        [SerializeField, Range(0f, 1f)] float clearMost = 0.9f;
        [Tooltip("会話の頭で薄め終えるまでの秒と、会話の後で戻し終えるまでの秒")]
        [SerializeField] float clearIn = 0.4f;
        [SerializeField] float clearOut = 0.5f;
        [Tooltip("円が別の人の顔へ移る秒")]
        [SerializeField] float clearShift = 0.3f;
        [Tooltip("会話の間の目の疲れ（HostBody.Strain）の上限。0.6 なら借りた目のぼけは 10 m より先から始まる")]
        [SerializeField, Range(0f, 1f)] float talkStrain = 0.6f;
        [Tooltip("疲れが出きった時に角の白い膜を濃くする割合")]
        [SerializeField] float wearHaze = 1.2f;

        [Header("切り替え")]
        [Tooltip("場面の頭で黒から明ける秒数")]
        [SerializeField] float openSeconds = 0.6f;
        [Tooltip("記憶の頭から、名前を呼ぶ声が鳴るまでの秒数")]
        [SerializeField] float callAfter = 0.3f;
        [Tooltip("切断を押してから、右上の字を一段ずつ消す間。秒。名の並びと利用者の行の後ろの字、記憶の主の行の順に消える")]
        [SerializeField] float partStep = 0.3f;
        [Tooltip("黒の上に「利用者　『　　』」だけを残しておく秒。この後に自室を読む")]
        [SerializeField] float partHold = 2.2f;
        [Tooltip("切断を押した所で最後のこまが左右に割れきるまで。秒")]
        [SerializeField] float cutSeconds = 0.4f;
        [Tooltip("切断で読むシーン。空なら読まずに黒いまま止まる")]
        [SerializeField] string nextScene = "Rest";
        [Tooltip("立たせるときに床から浮かせる高さ。m。着地ごとに沈み込まないように")]
        [SerializeField] float lift = 0.06f;

        DiveChain chain;
        DiveEntry entry;
        /// <summary>行き止まりか（<see cref="DiveChain.Stranded"/>）。記憶に入る時と照合を終えた時に決める</summary>
        bool stranded;
        /// <summary>照合を進めるなら次に潜る人の番号（<see cref="DiveChain.Toward"/>）。`切断` が押せるようになった後と行き止まりでは -1</summary>
        int toward = -1;
        /// <summary>記憶ごとの、見える人の飛び先（<see cref="Links"/>）。場面の頭で1回組む</summary>
        int[][] links = new int[0][];
        /// <summary>会話を全部終えてから、名の分からない人を残して歩けている秒（<see cref="Identify"/>）</summary>
        float unnamed;
        /// <summary>行き止まりで開いた、場面 3 と同じ 6 行のリスト。開いていなければ null</summary>
        Choice relist;
        readonly ChoicePointer pointer = new ChoicePointer();
        /// <summary>環境音と耳鳴りと渡る音の音源。場面に一つずつ、初めて要る時に作る</summary>
        AudioSource ambience, ring, blip, chime;
        Take take;
        Transform place;
        /// <summary>電車の揺れ（<see cref="Lurch"/>）が始まった時計の値と、出きった時の角。度。揺れていなければ角は 0</summary>
        float lurchAt, lurchSize;
        Mover[] movers = new Mover[0];
        /// <summary>台詞の合図で手から手へ渡る持ち物</summary>
        Handed[] handed = new Handed[0];
        /// <summary>台詞の合図で一度だけする仕草（座る・立つ・イヤホンを押し込む・戸を叩く）</summary>
        Gesture[] gestures = new Gesture[0];
        /// <summary>手をつなぐ二人。主とつなぐ手が合図からつなぎきるまで、次の会話を待たせる（<see cref="Joining"/>）</summary>
        HandInHand[] joins = new HandInHand[0];
        /// <summary>会話を全部終えた記憶。一覧の番号。戻った時は名を呼ぶ声だけを流して板を始めから出す（設計書 3.2 節の 2）</summary>
        readonly System.Collections.Generic.HashSet<int> finished = new System.Collections.Generic.HashSet<int>();
        /// <summary>いまの記憶は、会話を全部終えた後に戻ってきたものか</summary>
        bool replay;
        /// <summary>座って始まる記憶で、歩き出して目の高さを上げ始めた記憶の時計の秒。まだなら負</summary>
        float rose = -1f;
        /// <summary>目の高さを主人公のものから主のものへ動かし始める記憶の時計の秒。動かし終えたか動かさないなら負</summary>
        float wearAt = -1f;
        /// <summary>
        /// 行き先まで来たと数えた会話の番号。来た後で相手の方へ寄って行き先から離れても、話せるままにする。
        /// 離れたら数え直す作りでは、階段の下を行き先にした会話で、台所の相手の目の前に立つと `話す` が出なかった
        /// </summary>
        int came = -1;
        /// <summary>記憶の頭の足元。歩き出したかをここからの隔たりで見る</summary>
        Vector3 startFoot;
        /// <summary>合図を持つ者が動き出した時刻。まだ合図が来ていなければ負</summary>
        float[] cued = new float[0];
        /// <summary>二本目の線に別の合図を持つ者が、二本目を数え始めた時刻。まだなら負</summary>
        float[] cued2 = new float[0];
        /// <summary>動く物ごとの、同じ物に付いた人。鳩など人でない物は null</summary>
        PersonMotion[] walkers = new PersonMotion[0];
        /// <summary>動く物ごとの、聞いた会話の行で歩き出した人か。その人は速く歩かせる（<see cref="Hasten"/>）</summary>
        bool[] hasty = new bool[0];
        CharacterController hull;
        /// <summary>目のカメラ。人が画面に映っているかを見るのに要る</summary>
        Camera lens;
        /// <summary>記憶の頭からの秒</summary>
        float clock;
        bool called;
        /// <summary>
        /// これまでに出した行数。entry.said での番号 + 1 の、いちばん大きいもの。
        /// <see cref="Mover.Cue"/> はこれを見て動き出す
        /// </summary>
        int spoken;
        /// <summary>この記憶の会話。二行目から、相手が同じ行が続く所ごと</summary>
        Exchange[] talks = new Exchange[0];
        /// <summary>済んだ会話の数。会話は並びの順にしか進まないので、これだけで足りる</summary>
        int done;
        /// <summary>話している会話の中で、いま出している行。talks[done].lines での番号。話していなければ -1</summary>
        int line = -1;
        /// <summary>一行目を下げたか。秒が過ぎたときと、会話を始めたときに下げる</summary>
        bool hushed;
        /// <summary>`切断` が押せるようになった所から、右上の照合した人の数を点滅させる秒の残り（<see cref="Flare"/>）</summary>
        float flare;
        /// <summary>板の `切断` を点滅させる秒の残り</summary>
        float flash;
        /// <summary>押せるようになった `切断` を、まだ板で点滅させていない</summary>
        bool unflashed;
        /// <summary>動作確認から入れた E。次の一歩で一度だけ使う</summary>
        bool pending;
        /// <summary>目と相手のあいだを測る光線の当たり。毎フレーム作らない</summary>
        readonly RaycastHit[] hits = new RaycastHit[16];
        /// <summary>いま目を留めている相手。外していれば null</summary>
        Transform aimed;
        /// <summary>板か `話す` の案内を、いま誰に出しているか</summary>
        Transform shown;
        /// <summary>同じ相手を留めている（あるいは外している）秒</summary>
        float dwell;
        int lastStep;
        bool cutting;
        /// <summary>
        /// 記憶の頭で、名を呼ぶ声を E で送る帯に出し、目を声の主（<see cref="DiveEntry.Caller"/>）へ向けている間。
        /// E を押すと、最初の会話がその人とのもので今始められるなら続け、そうでなければ帯を閉じて歩きと見回しを返す
        /// </summary>
        bool leading;
        /// <summary>記憶の頭で名を呼んだ人。いなければ null</summary>
        Transform caller;
        /// <summary>いま出している行が目を向ける先（<see cref="Said.look"/>、鳩の群れ）。向けていなければ null</summary>
        Transform glanced;
        /// <summary>glanced の下の鳩。群れの真ん中を測るのに使う</summary>
        Pigeon[] flock = new Pigeon[0];
        /// <summary>群れの真ん中を追う点。目はこれを追う（<see cref="PlayerController.Follow"/>）。初めて要る時に作り、シーンには残さない</summary>
        Transform flockPoint;
        /// <summary>いま目を向けて見回しを封じている相手。向けていなければ null</summary>
        Transform attending;
        /// <summary>記憶の頭で、声の主へ目を回し始める記憶の時計の秒。場面の頭は暗転から明けるのを待つ</summary>
        float turnAt;
        /// <summary>次に流す記憶の頭で、目を回すのを待つ秒。場面の頭の一度だけ</summary>
        float turnDelay;
        /// <summary>これまでに帯へ出した行。別の記憶でもう読んだ行を流すのに使う</summary>
        readonly DiveHeard heard = new DiveHeard();
        /// <summary>いまの行を次へ送る時を決める時計。もう読んだ行は秒で流す</summary>
        readonly DiveSkim skim = new DiveSkim();
        /// <summary>行を全部もう読んだ会話を、主を止めずに流す列（<see cref="Overhear"/>）</summary>
        readonly DiveOverhear passing = new DiveOverhear();
        /// <summary>聞いた会話の行を、手に載る物を待って止めている秒（<see cref="Handing"/>）</summary>
        float handing;
        /// <summary>手をつなぎに来る人を、次の会話を始めずに待っている秒（<see cref="Joining"/>）</summary>
        float joining;
        /// <summary>いま流している聞いた会話を、相手がまだ歩いている間に流し始めて、相手がまだ着いていないか（<see cref="Waits"/>）</summary>
        bool afoot;
        /// <summary>
        /// 聞いた会話を流して済ませた後で、次の会話をまだ始めていないか。その間の主は前の会話の所に立っているとは限らないので、
        /// 次の会話は相手のそばへ来てから始める（<see cref="Reached"/>）
        /// </summary>
        bool apart;
        /// <summary>いま流している記憶の、一覧での番号</summary>
        int playing = -1;
        /// <summary>いま出している行を話している人。見える人でなければ null</summary>
        PersonMotion talker;
        /// <summary>話している人の顔を追うための物と、そこからのずれ（<see cref="FaceAnchor"/>）</summary>
        Transform talkerFace;
        Vector3 talkerOffset;
        /// <summary>目を向けている先を追うための物と、そこからのずれ</summary>
        Transform attendAim;
        Vector3 attendOffset;
        /// <summary>眩暈を薄める円の濃さ。0 で円なし、1 で <see cref="clearMost"/> まで薄めている</summary>
        float clearing;
        /// <summary>円を合わせている物と、円の真ん中と半径（画面の割合）</summary>
        Transform clearOn;
        Vector2 clearAt = new Vector2(0.5f, 0.5f);
        Vector2 clearSize;
        /// <summary>円が別の顔へ移り始めた所と、移り終えるまでの残り（1 から 0）</summary>
        Vector2 shiftFrom;
        float shifting;
        /// <summary>渡る瞬間に角の白い膜を濃くしている割合。<see cref="Hop"/> が動かす</summary>
        float hopBoost;
        /// <summary>いまの記憶で板が出る人の名前。entry.seen と同じ並び</summary>
        string[] seenNames = new string[0];
        /// <summary>記憶ごとの、名が分かった人（<see cref="DivePeople.Has"/>）。一覧の番号の並び。同じ記憶へ戻っても残る</summary>
        int[] known = new int[0];
        /// <summary>照合を終えた記憶（<see cref="DiveMatch"/>）。一覧の番号を終えた順に持つ。同じ記憶へ戻っても照合し直さない</summary>
        readonly System.Collections.Generic.List<int> matched = new System.Collections.Generic.List<int>();
        /// <summary>いまの記憶の照合の時計。結果が出た後の環境音の引きも持つ</summary>
        readonly DiveMatch match = new DiveMatch();
        /// <summary>照合の途中で別の人へ渡った記憶。一覧の番号を渡った順に持つ。戻ると利用者の行に <see cref="DivePeople.Broken"/> が残っていて、照合を終えると外れる</summary>
        readonly System.Collections.Generic.List<int> dropped = new System.Collections.Generic.List<int>();
        /// <summary>照合の途中で渡る時に、利用者の行の <see cref="DivePeople.Broken"/> を見せておく残りの秒。見せていなければ負</summary>
        float breaking = -1f;
        /// <summary><see cref="breaking"/> の後で渡る先。一覧の番号</summary>
        int breakTo = -1;
        /// <summary>次に話す所と潜れる人に立てるピン（<see cref="Mark"/>）。再生中に初めて要る時に作る</summary>
        DivePins pins;
        readonly System.Collections.Generic.List<DivePins.Spot> spots = new System.Collections.Generic.List<DivePins.Spot>();
        /// <summary>ピンを隠しておく残りの秒（<see cref="PinRest"/>）。照合の結果が出た所と、`切断` が押せるようになった所で入れる</summary>
        float pinRest;
        /// <summary>次の会話を始めないまま、次に話す所へ近づきもせずに歩けた秒（<see cref="diveAfter"/>）。会話を一つ済ませるたびに 0 へ戻す</summary>
        float waited;
        /// <summary>次に話す所へ、これまでにいちばん近づいた時の隔たり（<see cref="Come"/>）。m。会話を一つ済ませるたびに戻す</summary>
        float nearest = float.MaxValue;
        /// <summary>会話を閉じてから歩けた秒（<see cref="afterTalk"/>）</summary>
        float rested;
        /// <summary>この記憶の人の名前。<see cref="Named"/> が初めて読んだ時に入れる。名前は読むたびに文字列が作られる</summary>
        readonly System.Collections.Generic.Dictionary<Transform, string> names = new System.Collections.Generic.Dictionary<Transform, string>();

        /// <summary>いま潜っている人。一覧での番号。動作確認から読む</summary>
        public int Current { get { return chain != null ? chain.Current : -1; } }

        /// <summary>これまでに渡った人数。動作確認から読む</summary>
        public int Hops { get { return chain != null ? chain.Hops : 0; } }

        /// <summary>`切断` が押せるか。動作確認から読む</summary>
        public bool CanCut { get { return chain != null && chain.CanCut; } }

        /// <summary>利用者と照合した人の数。動作確認から読む</summary>
        public int People { get { return chain != null ? chain.People : 0; } }

        /// <summary>いまの記憶の照合が済んだか。照合する人の居ない記憶は済んだ事にする。動作確認から読む</summary>
        public bool Matched { get { return match.Told || seenNames.Length == 0; } }

        /// <summary>いまの記憶の再生位置。秒。動作確認から読む</summary>
        public float Clock { get { return clock; } }

        /// <summary>これまでに出した会話の行数。動作確認から読む</summary>
        public int Spoken { get { return spoken; } }

        /// <summary>
        /// 済んだ会話の数。動作確認から読む。聞いた会話を流している間は、行を流し終えた会話までを数える
        /// （流している会話は、次の相手を選べるようにもう済んだ事にしてある、<see cref="Overhear"/>）。
        /// 動作確認の道具は、行が流れ終わる前に次の記憶へ渡らない
        /// </summary>
        public int Done { get { return done - passing.Open; } }

        /// <summary>行を全部もう読んだ会話を、主を止めずに流している間。動作確認から読む</summary>
        public bool Overhearing { get { return passing.Flowing; } }

        /// <summary>会話を全部終えた後に戻ってきた記憶か。動作確認から読む</summary>
        public bool Replay { get { return replay; } }

        /// <summary>話しているあいだ。動作確認から読む</summary>
        public bool Talking { get { return line >= 0; } }

        /// <summary>記憶の頭で、名を呼ぶ声を送りの帯に出して声の主へ目を向けている間。動作確認から読む</summary>
        public bool Leading { get { return leading; } }

        /// <summary>いま目を向けて見回しを封じている相手。動作確認から読む</summary>
        public Transform Attending { get { return attending; } }

        /// <summary>いま板か `話す` の案内を出している相手。出していなければ null。動作確認から読む</summary>
        public Transform Shown { get { return shown; } }

        /// <summary>
        /// 次の一歩で E を一度押したことにする。再生中の動作確認から呼ぶ
        /// （<see cref="SceneFlow.PressInteract"/> と同じ口）
        /// </summary>
        public void PressInteract() { pending = true; }

        void Awake()
        {
            if (player != null) hull = player.GetComponent<CharacterController>();
            if (player != null && player.Eye != null) lens = player.Eye.GetComponent<Camera>();
            if (lens == null) lens = Camera.main;
            if (player == null || roster == null || roster.Count == 0)
            {
                Debug.LogError("DiveDirector: player か記憶の一覧が未接続", this);
                enabled = false;
            }
        }

        IEnumerator Start()
        {
            // 思い出して来た時は、道筋と今いる記憶を Restore が開いてある。名を呼ぶ声は出さず、黒から明けるだけ
            if (!resumed)
            {
                Ready();
                chain = new DiveChain(roster.Count, DiveIds.Listed, cutAfter, new System.Random(), DiveHandoff.First);
                path.Clear();
                path.Add(chain.Current);
                Shut();
                // 暗転から明けきってから目を回す。黒いうちに回し終えると、行き先を示す動きが見えない
                turnDelay = hud != null ? openSeconds : 0f;
                Play(chain.Current);
            }

            // 場面 3 からは暗転して来る。明けるのはこちらの仕事
            if (hud == null) yield break;
            hud.SetFade(1f);
            yield return hud.FadeTo(0f, openSeconds);
        }

        /// <summary>
        /// 場面の頭の仕度。どれも直列化されないので、組み立てではなくここで掛ける。
        /// 首の制限は解く。記憶の中でも場面 1・2・3 と同じに体ごと回って歩く
        /// </summary>
        void Ready()
        {
            player.CanMove = true;
            player.CanLook = true;
            player.HeadYawLimit = 0f;
            // 見るのは sharedProfile の方。profile は読んだだけで空の写しが出来てしまうので、
            // 繋ぎ忘れていても null にならず、ぼやけも色味も掛からないまま素通りする
            if (volume == null || volume.sharedProfile == null)
                Debug.LogWarning("DiveDirector: Volume に profile が無い。記憶ごとのぼやけと色味が掛からない", this);
            else volume.weight = 1f;
        }

        void OnDisable()
        {
            if (pins != null) pins.Hide();
            if (body != null) body.Clear();
            if (daze != null) daze.Unfocus();
            if (player == null) return;
            Unattend();
            CloseList();
            Steady();
            player.CanLook = true;
            player.Listening = false;
            // 借りた体の速さは場面の外へ持ち出さない
            player.SpeedScale = 1f;
        }

        void Update()
        {
            if (cutting || chain == null || take == null) return;
            // TAB のコンソールを開いている間は、記憶の時計も会話も止める。照合の後に引いた環境音だけは戻す
            if (ImplantConsole.IsOpen) { Lull(Time.unscaledDeltaTime); return; }
            var press = player.InteractPressed || pending;
            pending = false;
            Step(Time.deltaTime, press);
        }

        /// <summary>
        /// 歩いた後の立ち位置と目の向きで、ピンを置いて写しを持つ。PlayerController より先に動くので、Update の終わりでは一フレーム古い
        /// </summary>
        void LateUpdate()
        {
            // 流れる行の窓にピンを重ねない。窓の四角はピンを置く前に渡す
            if (pins != null) pins.Band = hud != null ? hud.PassingBox : new Rect();
            Mark(Time.deltaTime);
            if (ImplantConsole.IsOpen) return;
            Keep();
        }

        /// <summary>
        /// 一フレーム分。press はこのフレームで E が押されたか。
        ///
        /// **一度の E は一つにしか使わない。** 話しているあいだの E は送りにだけ使い、
        /// ここで返す。会話を閉じた E がそのまま板の `潜る` まで決めてしまうと、
        /// 最後の行を読み終えた指で他人の頭へ飛ぶことになる
        /// </summary>
        void Step(float dt, bool press)
        {
            // **速さで時計を倍にしない。** entry.speed が掛かるのは歩く速さだけ。
            // この時計が運ぶのは人と鳩の動き（Mover）と、名前を呼ぶ声の頭だけで、
            // 速さを掛けると設計書の秒数で書かれたその二つが早回しになる
            clock += dt;
            Hasten(dt);
            Drift();
            Yield(dt);
            Wearing();
            Rise();
            Track();
            Sway();
            Voice();
            Lull(dt);
            Clarify(dt);
            Flare(dt);
            // 照合の途中で渡る所。利用者の行の「中断」を見せ終えてから渡る。その間の E は受けない
            if (breaking >= 0f)
            {
                breaking -= dt;
                if (breaking < 0f) Leave(breakTo);
                return;
            }
            // 行き止まりで開いたリスト。相手を選ぶまで、ほかの操作を受けない
            if (relist != null)
            {
                Relist(press);
                return;
            }
            // 記憶の頭の、名を呼ぶ声。目を声の主へ回し、E で送る
            if (leading)
            {
                if (attending == null && clock >= turnAt) Attend(caller, PlayerController.FaceSeconds);
                if (press) Answer();
                return;
            }
            if (Talking)
            {
                // もう読んだ行が流れている間は読む物が無いので、照合を進める
                if (skim.Left > 0f) Collate(dt);
                Converse(skim.Tick(dt, press, skimGuard));
                return;
            }
            Call();
            Overhear(dt);
            Await(dt);
            Come(dt);
            var had = shown;
            var board = Boarded;
            Watch(dt);
            Collate(dt);
            // 板や `話す` が出たそのフレームと、同じ人の板が `話す` へ替わったそのフレームの E は使わない。まだ画面に出ていない物を決めてしまう
            Choose(press && shown == had && Boarded == board);
            // ここで記憶を閉じない。会話を出し切っても、鍵打ちの秒を過ぎても、
            // 場所はそのまま続く。出る道は Choose の `潜る` と `切断` だけ
        }

        // ---- 記憶の切り替え --------------------------------------------------

        /// <summary>五つの場所と十六の記憶をすべて伏せる。開いたときの状態に頼らない</summary>
        void Shut()
        {
            for (var i = 0; i < places.Length; i++)
                if (places[i] != null) places[i].gameObject.SetActive(false);
            for (var i = 0; i < takes.Length; i++)
                if (takes[i] != null) takes[i].gameObject.SetActive(false);
        }

        /// <summary>
        /// i 番の記憶を頭から流す。前の記憶と場所は伏せる。
        /// lead が false なら、記憶の頭の名を呼ぶ声（<see cref="Lead"/>）を流さない（思い出した時）
        /// </summary>
        void Play(int i, bool lead = true)
        {
            if (roster == null || i < 0 || i >= roster.Count) return;
            // 聞いた会話を流している途中で記憶を替える時は、残りの行をログへ残す
            Skip();
            Quiet();
            Steady();
            if (take != null) take.gameObject.SetActive(false);
            if (place != null) place.gameObject.SetActive(false);

            entry = roster[i];
            // 再生せずに撮る道具は Start を通らずにここへ来るので、見える人の飛び先はここでも組む
            if (links.Length != roster.Count) links = Links(roster);
            Steer();
            place = Where(entry.place);
            take = i < takes.Length && takes[i] != null ? takes[i].GetComponent<Take>() : null;
            if (take == null) { Debug.LogWarning("DiveDirector: 記憶 " + i + " が無い", this); return; }

            if (place != null) place.gameObject.SetActive(true);
            else Debug.LogWarning("DiveDirector: 場所が無い " + entry.place, this);
            Sky(entry.place);
            take.gameObject.SetActive(true);
            // 相手をしている人は、主の目の方へ首と頭を向ける（PersonMotion.Watch）
            var eye = player != null ? player.Eye : null;
            foreach (var person in take.GetComponentsInChildren<PersonMotion>(true)) person.Watch(eye);
            // 同じ人へ戻れば頭から流し直す。Mover は有効になった瞬間に開始位置へ戻る
            movers = take.GetComponentsInChildren<Mover>(true);
            moverNames = Names(take.transform, movers);
            handed = take.GetComponentsInChildren<Handed>(true);
            gestures = take.GetComponentsInChildren<Gesture>(true);
            joins = take.GetComponentsInChildren<HandInHand>(true);
            handing = joining = 0f;
            cued = new float[movers.Length];
            cued2 = new float[movers.Length];
            walkers = new PersonMotion[movers.Length];
            hasty = new bool[movers.Length];
            for (var m = 0; m < cued.Length; m++)
            {
                cued[m] = -1f;
                cued2[m] = -1f;
                walkers[m] = movers[m] != null ? movers[m].GetComponent<PersonMotion>() : null;
            }

            if (body != null) body.Apply(entry);
            RowShade.Under(caption);
            // この場面はどの記憶も他人の頭の中なので台詞を記憶の中の窓で出す。再生せずに撮る道具もここを通る
            if (hud != null) hud.SetMemory(true);
            // コンソールの頭の行は「潜行中」と、この記憶の日時と場所
            ImplantConsole.SetPlace(ConsolePlace.Dive(entry.row, entry.place));
            Wear();
            Deepen();

            // 床の音は場所ごとに変える（既定の音。部屋の中や小径など、床の当たりに StepGround があればそちらが勝つ）
            if (feet != null) feet.Use(StepsFor(entry.place, placeSteps));

            clock = 0f;
            called = false;
            aimed = null;
            shown = null;
            dwell = 0f;
            lastStep = 0;
            spoken = 0;
            talks = DiveEntry.Exchanges(entry.said);
            // 会話を全部終えた記憶へ戻ったら、名を呼ぶ声だけを流し、会話は済んだことにして板を始めから出す（設計書 3.2 節の 2）。
            // 会話を頭から流し直していた頃は、道を戻っただけで十行を読み直すことになった。済んだ会話はコンソールのログで読める
            replay = finished.Contains(i);
            done = replay ? talks.Length : 0;
            if (DiveEntry.AllDone(talks, done)) finished.Add(i);
            line = -1;
            skim.Clear();
            passing.Clear();
            apart = afoot = false;
            if (player != null) player.Listening = false;
            playing = i;
            seenNames = DivePeople.Names(entry.seen);
            if (known.Length != roster.Count) known = new int[roster.Count];
            match.Reset(matched.Contains(i));
            breaking = -1f;
            unnamed = 0f;
            Recount();
            rested = afterTalk;
            names.Clear();
            Roll();
            hushed = false;
            pending = false;
            leading = false;
            caller = null;
            glanced = null;
            Unattend();
            // 板は人を避けて置くので、奥の人の板が手前の人の頭の横に出る事がある。板と相手を線でつないで誰の板かを見せる
            if (panel != null) { panel.Hide(); panel.Avoid(take.People); panel.Tether(); panel.PromptLow(); }
            if (hud != null) { hud.SetSubtitle(null); hud.SetPrompt(null); }
            // 首は溜めた向きを体へ渡して正面へ戻す。前の記憶で振り向いたままだと、
            // 次の記憶が始まった瞬間に壁を見ていることになる
            player.ReleaseHead();
            player.HeadYawLimit = 0f;
            player.Pitch = 0f;
            player.SpeedScale = entry.speed;
            Stand();
            // 会話を終えた記憶で、最後の会話が階の違う所なら、そこから始める
            var up = replay && Upstairs();
            if (up) lead = false;
            startFoot = player.transform.position;
            rose = -1f;
            // 借りた体に入った所。目を主人公の高さから主の高さへ動かす。暗転が明けてから始める。思い出した時は主の高さから
            wearAt = lead ? turnDelay : -1f;
            if (lead) player.EyeHeight = OwnHeight(entry.standHeight > 0f);
            came = -1;
            if (up) called = hushed = true;
            player.CanMove = true;
            Tune();
            Hear();
            if (lead) Lead();
            // 戻った記憶では、人は台詞の合図をみな受けた形で動く（通りすがりの人も会話の終わりの所へ歩いてくる）
            if (replay && entry.said != null) spoken = Mathf.Max(spoken, entry.said.Length);
        }

        /// <summary>記憶の頭で、目の高さを主人公のものから主のものへ動かしきる秒</summary>
        public const float WearSeconds = 1.1f;
        /// <summary>主人公が椅子に座った時の目の高さ。m。場面 3 と 5 の椅子と同じ</summary>
        public const float OwnSeatedHeight = 1.1f;

        /// <summary>主人公の目の高さ。座って始まる記憶には座った高さから入る</summary>
        public static float OwnHeight(bool seated)
        {
            return seated ? OwnSeatedHeight : PlayerController.StandingEyeHeight;
        }

        /// <summary>借りた体に入ってから since 秒の目の高さ。主人公の高さから主の高さへ</summary>
        public static float WearHeight(DiveEntry entry, float since)
        {
            var k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / WearSeconds));
            return Mathf.Lerp(OwnHeight(entry.standHeight > 0f), entry.eyeHeight, k);
        }

        /// <summary>
        /// 記憶の頭で、目が主人公の高さから主の高さへ下がるか上がる。他人の体との差をここで見せる。
        /// 背の近い主なら少ししか動かない。場面 6 の片割れの記憶ではまったく動かず、場面 7 の「ギャップがなかった」はその事を言う。
        /// 座った主が歩き出したら <see cref="Rise"/> に譲る
        /// </summary>
        void Wearing()
        {
            if (wearAt < 0f || player == null) return;
            if (rose >= 0f) { wearAt = -1f; return; }
            var since = clock - wearAt;
            if (since < 0f) return;
            player.EyeHeight = WearHeight(entry, since);
            if (since >= WearSeconds) wearAt = -1f;
        }

        /// <summary>座って始まる記憶で、目の高さを立った高さへ上げきる秒（設計書 3.2 節の 7）</summary>
        public const float RiseSeconds = 0.8f;
        /// <summary>座って始まる記憶で、記憶の頭の足元からこれだけ離れたら歩き出したとみなす。m</summary>
        public const float RiseAfter = 0.2f;

        /// <summary>歩いてくる人の足元と主の足元を、これより近づけない。m</summary>
        public const float YieldRadius = 0.55f;

        /// <summary>
        /// 立ち止まっている次の会話の相手の足元と主の足元を、これより近づけない。m。
        /// 手を差し出しに寄る人（0.7 m から）よりは内。手をつないで脇に並ぶ人（0.45 m から）はよけない。
        /// 0.35 m では、目が前へ出ている分だけ相手の顔が目のすぐ脇に来て、向き直っても体が画面を塞いだ
        /// </summary>
        public const float StandRadius = 0.5f;

        /// <summary>
        /// 立ち止まっている次の会話の相手の足元と主の足元が、横にこれより近ければ、相手が画面に映っていなくても `話す` の案内を出す。m。
        /// 話し終えた相手が主のすぐ脇や背中へ歩いて来て止まると、向いている方には誰も居らず、何も出ない。話し始めれば目が相手の方へ回る
        /// </summary>
        public const float NearRadius = 1f;

        /// <summary>よける速さ。m/秒</summary>
        const float YieldSpeed = 2.2f;

        /// <summary>
        /// 人の立つ所と主の足元が近すぎる時に、主を離す。
        ///
        /// **歩いてくる人の行く手に主が立っていたら、主を横へよけさせる。**
        /// 人は当たりを持たないので、よけないと主の体の中で立ち止まり、顔が目の後ろへ回って `話す` が出ない（記憶 15 の夫は座る椅子が決まっている）。
        /// **立ち止まっている次の会話の相手にも、重なる所までは入れない。** 相手と同じ所に立つと、顔が目の真上か後ろへ回って `話す` が出ず、
        /// 次に話す所のピンも真上を指したままになる（ダニエルの記憶の母。2026-12-25 の再生の評価）。次の相手のほかの立っている人は通り抜けられる
        /// （机の列のあいだの生徒）。手をつないで脇に並んでいる相手はよけない。会話と名を呼ぶ声の間も、立っている相手からは動かさない。
        /// 背中が壁で離れられない時は、壁に沿って横へ出す。
        /// 座ったままの主は動かさない
        /// </summary>
        void Yield(float dt)
        {
            if (hull == null || !hull.enabled || take == null) return;
            if (entry.standHeight > 0f && rose < 0f) return;
            var next = Talking || leading ? null : Partner(done);
            var people = take.People;
            for (var i = 0; i < people.Length; i++)
            {
                var who = people[i];
                if (who == null || !who.gameObject.activeInHierarchy) continue;
                var radius = Walking(who) ? YieldRadius : who == next && !Led(who) ? StandRadius : 0f;
                var from = player.transform.position;
                var step = Aside(from, who.position, who.right, radius, YieldSpeed * dt);
                if (step == Vector3.zero) continue;
                hull.Move(step);
                // 背中が壁なら、離れる向きへは動けない。壁に沿って横へ出す
                var moved = player.transform.position - from;
                moved.y = 0f;
                if (moved.magnitude < step.magnitude * 0.5f) hull.Move(Vector3.Cross(Vector3.up, step));
            }
        }

        /// <summary>主と手をつないで並んでいる人か。主の脇に付いて来るので、よけると並ぶ所が逃げる</summary>
        static bool Led(Transform who)
        {
            var motion = who.GetComponent<PersonMotion>();
            return motion != null && motion.Led;
        }

        /// <summary>
        /// 足元 foot が、at に立つ人から横に radius m の内にある時に、離れる向きへ動かす分。most m までで、radius の外へは出さない。
        /// 離れているか、高さが 1 m を超えて違う（階の違う真上と真下）なら動かさない。ちょうど重なっている時は、その人の右手 right へ出す
        /// </summary>
        public static Vector3 Aside(Vector3 foot, Vector3 at, Vector3 right, float radius, float most)
        {
            var away = foot - at;
            if (radius <= 0f || Mathf.Abs(away.y) > 1f) return Vector3.zero;
            away.y = 0f;
            var gap = away.magnitude;
            if (gap >= radius) return Vector3.zero;
            if (gap < 1e-3f) { away = right; away.y = 0f; }
            return away.normalized * Mathf.Min(radius - gap, most);
        }

        /// <summary>
        /// 座って始まる記憶（<see cref="DiveEntry.standHeight"/> を持つ記憶）で、歩き出したら目の高さを立った高さへ上げる。
        /// 座った目の高さのまま部屋を歩くと、椅子の背より低い目で床を這って見えた
        /// </summary>
        void Rise()
        {
            if (entry.standHeight <= 0f || player == null) return;
            if (rose < 0f)
            {
                var d = player.transform.position - startFoot;
                d.y = 0f;
                if (d.magnitude < RiseAfter) return;
                rose = clock;
            }
            player.EyeHeight = RiseHeight(entry.eyeHeight, entry.standHeight, clock - rose);
        }

        /// <summary>歩き出してから since 秒の目の高さ。<see cref="RiseSeconds"/> で座った高さから立った高さへ</summary>
        public static float RiseHeight(float seated, float standing, float since)
        {
            return Mathf.Lerp(seated, standing, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / RiseSeconds)));
        }

        /// <summary>
        /// 記憶の曲（音楽の設計書 5 節）。`切断` が押せるようになるまでは前半の曲（<see cref="MusicCue.Dive"/>）、
        /// 押せるようになった照合の終わりから Parkside（<see cref="MusicCue.DiveLate"/>）へクロスフェードする（<see cref="Count"/>）。
        /// **人を渡っても頭へ戻さない。** 同じ曲なら <see cref="MusicBed"/> は何もしない。
        /// 次の記憶の照合で `切断` が押せるようになり得る所（<see cref="Readies"/>）まで来たら、Parkside を先に読んでおく（Web で渡る時に展開を待たない）
        /// </summary>
        void Tune()
        {
            if (chain == null || !Application.isPlaying) return;
            MusicBed.Play(Music(chain.CanCut));
            if (Readies(chain.People, chain.Target)) MusicBed.Warm(MusicCue.DiveLate);
        }

        /// <summary>
        /// 記憶の音。場所の環境音（年寄りの耳なら詰まった音）を輪で流し、同じ音なら頭へ戻さない。
        /// 耳鳴りは、次の記憶の照合で「切断」が押せるようになり得る所（<see cref="Readies"/>）から小さく、押せるようになって一段上げる（設計書 2026-12-14 の 3.2 節の 9・11）
        /// </summary>
        void Hear()
        {
            if (!Application.isPlaying) return;
            var clip = SoundFor(entry.place, entry.muffle, placeSounds);
            if (ambience == null) ambience = Source("Ambience", true);
            if (ambience.clip != clip)
            {
                ambience.Stop();
                ambience.clip = clip;
                if (clip != null) ambience.Play();
            }
            ambience.volume = ambienceVolume * match.Gain;
            if (ring == null) ring = Source("Ring", true);
            var level = chain != null ? RingLevel(chain.CanCut, chain.People, chain.Target, ringNear, ringOn) : 0f;
            ring.volume = level;
            if (level > 0f && ringSound != null && !ring.isPlaying) { ring.clip = ringSound; ring.Play(); }
            if (level <= 0f && ring.isPlaying) ring.Stop();
        }

        /// <summary>主の頭の中で鳴る音源。距離で薄れない</summary>
        AudioSource Source(string name, bool loop)
        {
            var go = new GameObject("Dive" + name);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = loop;
            a.spatialBlend = 0f;
            return a;
        }

        /// <summary>渡る瞬間。ジャックを挿す金属の短い音を鳴らし、角の白い膜を少しのあいだ濃くして戻す</summary>
        IEnumerator Hop()
        {
            if (Application.isPlaying && hopSound != null)
            {
                if (blip == null) blip = Source("Blip", false);
                blip.PlayOneShot(hopSound, hopVolume);
            }
            if (hud == null || hopHazeSeconds <= 0f) yield break;
            for (var t = 0f; t < hopHazeSeconds; t += Time.deltaTime)
            {
                // 頭で一気に濃くして、残りで戻す
                var k = 1f - Mathf.Clamp01(t / hopHazeSeconds);
                hopBoost = hopHaze * k;
                Veiling();
                yield return null;
            }
            hopBoost = 0f;
            Veiling();
        }

        /// <summary>
        /// 角の白い膜の濃さを入れる。渡る瞬間の分（<see cref="hopBoost"/>）と、渡り歩いた疲れの分（<see cref="wearHaze"/>）を合わせる。
        /// 疲れの分は <see cref="DiveChain.Past"/> で上がるので、`切断` が押せるようになるまでは出ない
        /// </summary>
        void Veiling()
        {
            if (hud != null) hud.HazeBoost(hopBoost + (chain != null ? chain.Past * wearHaze : 0f));
        }

        /// <summary>`切断` が押せるかで決まる、記憶の曲</summary>
        public static MusicCue Music(bool canCut)
        {
            return canCut ? MusicCue.DiveLate : MusicCue.Dive;
        }

        /// <summary>後半の曲を先に読んでおくか。まだ押せず、次の記憶の照合で押せるようになるかも知れない所。people は照合した人の数、goal は押せるようになる数</summary>
        public static bool Readies(int people, int goal)
        {
            return people < goal && people + DiveChain.Reach >= goal;
        }

        /// <summary>
        /// 記憶の頭を流す。どの記憶でも、名を呼ぶ声を E で送る帯に出し、目を声の主（<see cref="DiveEntry.Caller"/>）へ回して追う。
        /// そのあいだ見回しと歩きは封じる。送ると <see cref="Answer"/>。
        ///
        /// **一行目を薄い帯（<see cref="HudView.SetPassing"/>）で出さない。** 薄い帯は、声の主をプレイヤーが探して振り向くあいだ
        /// 勝手に消える行として作った。ここでは目を声の主へ向けてあるので、ふつうの会話と同じく E で送らせる。
        /// **別の記憶でもう読んだ行でも、ここではEで送る。** 目が声の主へ向き終える前に行が消えないようにし、
        /// 見回しと歩きが戻る時をプレイヤーが決める。読んだ事にはするので（<see cref="Read"/>）、この先の会話で同じ行は流れる。
        /// 記憶 0 の母で入れた形を、「メイの時と同じように、記憶に潜った時最初に話しかけてきた人に視線を合わせるようにして」
        /// （オーナー、2026-09-27）で全部の記憶へ広げた
        /// </summary>
        void Lead()
        {
            var who = take != null ? take.Person(DiveEntry.Caller(entry)) : null;
            if (who == null || entry.said == null || entry.said.Length == 0) return;
            caller = who;
            leading = true;
            hushed = true;
            spoken = 1;
            Read(0);
            ConsoleLog.Said(entry.said[0].line);
            if (hud != null) hud.SetSubtitle(entry.said[0].line, SubtitleKind.Line, true);
            Settle(who);
            // 見回しと歩きは頭から封じる。目を回し始めるのは暗転が明けてから（Step）
            player.HoldLook(this);
            player.HoldMove(this);
            turnAt = turnDelay;
            turnDelay = 0f;
            // 目が声の主へ向き終える前に話し終えると、口の動きが一度も見えない。向き終えるまでの秒を足す
            Speak(0, 0f, turnAt + PlayerController.FaceSeconds);
            if (turnAt <= 0f) Attend(who, PlayerController.FaceSeconds);
        }

        /// <summary>
        /// 記憶の頭の名を呼ぶ声を E で送った。
        ///
        /// **最初の会話がその人とのもので、いま始められるなら、そのまま続ける**（記憶 0 のメイ、「えーなにー？」へ）。
        /// 名を呼んだ人へ主が答える形の記憶はこちら。
        /// **そうでなければ帯を閉じて、見回しと歩きを返す。** 最初の会話の相手が名を呼んだ人と違う記憶（記憶 2 のアルベルトは
        /// 妻に呼ばれて孫娘に声を掛ける）、相手がまだ歩いてくる記憶（記憶 13 の先生、記憶 15 の夫）、相手のいる所まで歩いてから
        /// 話す記憶（記憶 8 のジョルジョは居間まで入ってから）。最初の会話は、これまでどおり相手を選んで `話す` で始める（設計書 7 節）
        /// </summary>
        void Answer()
        {
            leading = false;
            var first = Partner(0);
            if (!DiveEntry.AllDone(talks, done) && first != null && first == caller && Ready(first) && !Told(done)) { Begin(first); return; }
            Quiet();
            if (hud != null) hud.SetSubtitle(null);
            Unattend();
            Drop();
            rested = 0f;
        }

        /// <summary>
        /// 記憶の頭の続きで、その人との最初の会話をいま始めてよいか。話せる相手で（<see cref="Talkable"/>）、目から見えていて、
        /// 合図の来た線をまだ歩き出していなくはない（歩き出す前でも、歩いている途中でもない）。
        /// 動き出す行はもう出たのにまだ歩き出していない人（記憶 13 の先生は一行目で机の列を歩いてくる）と話し始めると、
        /// 近づいてくる前に会話が始まる
        /// </summary>
        bool Ready(Transform who)
        {
            // 壁の向こうにいる人とは続けない。相手のいる所まで歩いてから、選んで話す（記憶 8 のジョルジョの妻は居間にいる）
            return Talkable(who) && Visible(who) && !Leaving(who);
        }

        /// <summary>
        /// その人が、動き出す合図はもう来たのに、まだ歩き出していないか。合図から歩き出すまでには間がある
        /// （<see cref="Mover.At"/>。二本目に別の合図を持つ者の二本目は <see cref="Mover.NextAt"/>）
        /// </summary>
        bool Leaving(Transform who)
        {
            for (var i = 0; i < movers.Length; i++)
            {
                if (movers[i] == null || movers[i].transform != who) continue;
                // 二本目の合図の行をすぐに送ると、歩き出す前に会話が閉じる（記憶 12 の母は最後の行で玄関へ向かう）
                if (movers[i].Returns && cued2[i] >= 0f && clock - cued2[i] < movers[i].NextAt) return true;
                // 合図がまだ来ていない人は、会話の中の行で動き出す（記憶 0 の母は「いいから上がっておいで」で身を起こす）
                if (movers[i].Cue >= 0 && cued[i] < 0f) continue;
                var t = movers[i].Cue < 0 ? clock : clock - cued[i];
                if (t < movers[i].At) return true;
            }
            return false;
        }

        /// <summary>k 番目の会話の相手。いなければ null</summary>
        Transform Partner(int k)
        {
            if (take == null || talks == null || k < 0 || k >= talks.Length) return null;
            return take.Person(talks[k].partner);
        }

        /// <summary>
        /// who の顔へ seconds 秒かけて目を回し、そのあとも追う。見回しと歩きは封じる。
        /// 目の回る速さは <see cref="turnRate"/> までで、回る角度が大きい時は秒が延びる。回るのにかける秒を返す。
        /// 同じ相手をもう追っていれば、そのまま追い続けて0を返す
        /// </summary>
        float Attend(Transform who, float seconds)
        {
            if (who == null) return 0f;
            player.HoldLook(this);
            player.HoldMove(this);
            if (attending == who && player.Facing) return 0f;
            attending = who;
            // 群れの真ん中を追う点は、顔ではなくその点そのものへ向ける
            var offset = Vector3.zero;
            var aim = who == flockPoint ? who : FaceAnchor(who, out offset);
            attendAim = aim;
            attendOffset = offset;
            // 大きく回る時は秒が延びる。1秒のままだと途中の絵が目で追えない
            return player.Follow(aim, offset, seconds, turnRate);
        }

        /// <summary>
        /// 記憶の頭の体の向きを、声の主 who から <see cref="leadTurn"/> 度の所まで近づける。
        ///
        /// 鍵打ちの先頭の向きのまま始めると、声の主まで150〜170度を回る記憶がある。回る角度が大きいと、
        /// 速さの上限（<see cref="turnRate"/>）で秒を延ばしても途中の絵を目で追いにくい。
        /// 声の主は画面の外に残したまま（声は画面の外から来る）、回る角度を減らす
        /// </summary>
        void Settle(Transform who)
        {
            Vector3 offset;
            var aim = FaceAnchor(who, out offset);
            // 左右の向きは主の足元から測る
            var toward = Gaze.Angles(player.transform.position, aim.position + offset).x;
            player.Yaw = Gaze.Near(player.Yaw, toward, leadTurn);
        }

        /// <summary>相手を追うのをやめ、見回しと歩きを返す（封じを解くだけ。切断の間のように CanMove を下げていればそのまま）</summary>
        void Unattend()
        {
            if (player == null) return;
            if (attending != null) player.StopFacing();
            attending = null;
            player.FreeLook(this);
            player.FreeMove(this);
        }

        /// <summary>場所ごとの既定の足音の一行。場所の id（<see cref="DiveIds"/>）と、その場所で鳴らす組</summary>
        [System.Serializable]
        public struct PlaceSteps
        {
            public string place;
            public AudioClip[] clips;
        }

        /// <summary>場所ごとの環境音の一行。場所の id と、ふつうの耳の音と、年寄りの耳の音（詰まった音を素材の側で作った物）</summary>
        [System.Serializable]
        public struct PlaceSound
        {
            public string place;
            public AudioClip clip;
            public AudioClip dull;
        }

        /// <summary>
        /// 場所 place で、耳の詰まり muffle の体が聞く環境音。年寄りの耳（muffle が正）は dull があればそちら。表に無ければ null。
        ///
        /// **耳の詰まりを素材で作る。** Web の書き出しでは音の効果（<see cref="AudioLowPassFilter"/>）が掛からない
        /// （Unity のマニュアル「Audio in Web」）。<see cref="HostBody"/> の低域通過はエディタとデスクトップでだけ効く
        /// </summary>
        public static AudioClip SoundFor(string place, float muffle, PlaceSound[] table)
        {
            if (table == null) return null;
            foreach (var row in table)
                if (row.place == place) return muffle > 0f && row.dull != null ? row.dull : row.clip;
            return null;
        }

        /// <summary>
        /// 耳鳴りの大きさ。`切断` が押せるなら on（open）。押せる手前（次の記憶の照合で押せるようになるかも知れない所、<see cref="Readies"/>）で near、それより前は 0
        /// </summary>
        public static float RingLevel(bool open, int people, int goal, float near, float on)
        {
            if (open) return on;
            return Readies(people, goal) ? near : 0f;
        }

        /// <summary>場所の既定の足音。表に無い場所は空（Footsteps はそのとき何も鳴らさない。見直しが気づく）</summary>
        public static AudioClip[] StepsFor(string place, PlaceSteps[] table)
        {
            if (table != null)
                foreach (var row in table)
                    if (row.place == place) return row.clips ?? new AudioClip[0];
            return new AudioClip[0];
        }

        /// <summary>
        /// 空・霞・環境光・日を、場所の分へ差し替える。場所ごとに時刻が違うので、
        /// 開口の向こうと見上げた先の色も、日の当たらない面の色も変わる。
        ///
        /// **一揃いで差し替える。** 五つの場所がそれぞれの時刻の空の絵と霞を持つ。
        /// 霞だけ差し替え忘れると、教室の昼の白い霞が電車の夕暮れの車内まで掛かる（<see cref="PlaceSky"/>）
        /// </summary>
        void Sky(string id)
        {
            var which = System.Array.IndexOf(DiveIds.Places, id);
            if (which < 0 || which >= skies.Length) return;
            skies[which].Apply(Camera.main);
        }

        /// <summary>id の場所。一覧の並びで探す</summary>
        Transform Where(string id)
        {
            var which = System.Array.IndexOf(DiveIds.Places, id);
            return which >= 0 && which < places.Length ? places[which] : null;
        }

        // ---- 主の体 ----------------------------------------------------------

        /// <summary>
        /// 記憶の頭の立ち位置と向きへ据える。
        ///
        /// **使うのは鍵打ちの先頭だけ。** 残りと <see cref="HostPath"/> はもう読まないが、
        /// <see cref="Take.Keys"/> は <see cref="Mover"/> の秒と揃えて書かれていて、
        /// 場所を作り直すときの下敷きになるので消さずに置いてある。
        ///
        /// **当たりを一度切ってから動かす。** 入れたまま置き直すと床や壁に押し出されて、
        /// 狙った立ち位置から数十センチずれる（<c>BuildAlley.Place</c>・<c>BuildDrive.Rig</c> と同じ手）。
        /// 目の高さは記憶の頭で <see cref="Wearing"/> が主の高さへ動かす
        /// </summary>
        void Stand()
        {
            if (take == null) return;
            var keys = take.Keys;
            if (keys == null || keys.Length == 0) return;
            var key = keys[0];
            var turn = place != null ? place.eulerAngles.y + key.yaw : key.yaw;
            var foot = place != null ? place.TransformPoint(key.position) : key.position;

            if (hull != null) hull.enabled = false;
            player.transform.position = foot + Vector3.up * lift;
            player.transform.rotation = Quaternion.Euler(0f, turn, 0f);
            if (hull != null) hull.enabled = true;
        }

        /// <summary>これより高さの違う所は、階が違うとみなす。m</summary>
        const float Storey = 2f;

        /// <summary>
        /// 主を、最後の〔区切り〕の会話を始めた所（<see cref="Take.Stop"/>）へ置き直して、その会話の相手の方を向かせる。
        /// 記憶の頭と階が違う時だけで、置き直したら true。
        /// 会話を終えたメイの記憶へ戻るたびに、一階から三階まで上り直さないと母に潜れなかった（2026-12-25 の再生の評価）。
        /// もう三階に居るので、「上がっておいで」と呼ぶ声は流さない
        /// </summary>
        bool Upstairs()
        {
            for (var k = talks.Length - 1; k >= 0; k--)
            {
                Vector3 foot;
                if (!talks[k].Cut || !take.Stop(talks[k].stop, out foot)) continue;
                if (place != null) foot = place.TransformPoint(foot);
                if (Mathf.Abs(foot.y - player.transform.position.y) < Storey) return false;
                var way = Partner(k) != null ? Partner(k).position - foot : Vector3.zero;
                way.y = 0f;
                if (hull != null) hull.enabled = false;
                player.transform.position = foot + Vector3.up * lift;
                if (way.sqrMagnitude > 1e-4f) player.transform.rotation = Quaternion.LookRotation(way);
                if (hull != null) hull.enabled = true;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 人と鳩を進める。<see cref="Mover"/> は自分の時計を持たないので、
        /// ここが渡さないと始まりの位置に止まったままになる
        /// </summary>
        void Drift()
        {
            for (var i = 0; i < movers.Length; i++)
            {
                if (movers[i] == null) continue;
                // 二本目に別の合図を持つ者は、その行が出てから二本目を数え始める（記憶 10 の孫息子）
                if (movers[i].NextCue >= 0 && cued2[i] < 0f && spoken >= movers[i].NextCue)
                {
                    cued2[i] = clock;
                    hasty[i] = passing.Flowing && walkers[i] != null;
                }
                var after = After(i);
                // 合図を持たない者は記憶の時計で動く。鳩の飛び立ちのように、
                // 会話と関わりなく起きる出来事はこちら
                if (movers[i].Cue < 0) { movers[i].Play(clock, after); continue; }
                if (cued[i] < 0f)
                {
                    if (spoken < movers[i].Cue) { movers[i].Play(0f, after); continue; }
                    cued[i] = clock;
                    hasty[i] = passing.Flowing && walkers[i] != null;
                }
                movers[i].Play(clock - cued[i], after);
            }
            for (var i = 0; i < handed.Length; i++)
                if (handed[i] != null) handed[i].Show(spoken);
            for (var i = 0; i < gestures.Length; i++)
            {
                if (gestures[i] == null) continue;
                gestures[i].Hurry = passing.Flowing ? Hurry(gestures[i]) : 1f;
                gestures[i].Show(spoken, clock);
            }
        }

        /// <summary>
        /// 聞いた会話が流れている間に主のそばへ寄る人の、寄る速さへ掛ける倍。寄らない仕草は 1。
        /// 歩き出した人を速める時（<see cref="Hasten"/>）と同じ上限で、寄る途中のいちばん速い所が
        /// その人の自然な歩きの <see cref="DiveOverhear.FlowStride"/> 倍を超えない所まで。元からそれを超える人は速めない
        /// </summary>
        static float Hurry(Gesture gesture)
        {
            var walker = gesture.Near > 0f ? gesture.GetComponent<PersonMotion>() : null;
            return walker != null ? DiveOverhear.Pace(Gesture.PaceTop, walker.Natural) : 1f;
        }

        /// <summary>i 番目の動く物の、二本目の線の合図からの秒。合図がまだなら負（<see cref="Mover.Play(float, float)"/> の after）</summary>
        float After(int i)
        {
            return cued2[i] < 0f ? -1f : clock - cued2[i];
        }

        /// <summary>歩いている人のいまの速さを、線の上のこの秒だけ前と先の所から測る（<see cref="Speed"/>）</summary>
        const float Glimpse = 0.1f;

        /// <summary>
        /// 聞いた会話を流している間に合図が来て歩き出した人（<see cref="hasty"/>）を、歩いている間だけ速く進める（<see cref="DiveOverhear.Pace"/>）。
        /// 知っている会話が流れる間に、歩いて行く人を待つ秒を縮める。相手を選んで読む会話で歩き出した人と、鳩は速めない。
        /// 合図の秒（<see cref="cued"/>）を前へずらして進める。歩き出すまでの間、歩き終えた後、歩く途中の一度きりの動き（<see cref="PersonMotion.Acting"/>）の間は進めない。
        /// 走っている人も速めない。合図の秒は 0 より前へはずらさない（負はまだ合図が来ていない印）
        /// </summary>
        void Hasten(float dt)
        {
            for (var i = 0; i < movers.Length; i++)
            {
                if (movers[i] == null || !hasty[i] || cued[i] < 0f || walkers[i].Acting) continue;
                if (walkers[i].Current == PersonMotion.Gait.Run || !movers[i].Moving(clock - cued[i], After(i))) continue;
                var gain = dt * (DiveOverhear.Pace(Speed(i), walkers[i].Natural) - 1f);
                cued[i] = Mathf.Max(0f, cued[i] - gain);
                if (cued2[i] >= 0f) cued2[i] = Mathf.Max(0f, cued2[i] - gain);
            }
        }

        /// <summary>
        /// i 番目の動く物が、速めない時にいま線の上を進む速さ。m/s。線の上の <see cref="Glimpse"/> 秒前と先の所までの隔たりの大きい方から測る。
        /// 歩き出しと歩き終わりで低く測ると、速めすぎて走りの動きに移る
        /// </summary>
        float Speed(int i)
        {
            var here = Along(i, 0f);
            var step = Mathf.Max(Flat(Along(i, Glimpse) - here), Flat(here - Along(i, -Glimpse)));
            return step / Glimpse;
        }

        /// <summary>i 番目の動く物の、いまから ahead 秒先（負なら前）の線の上の所。ワールド</summary>
        Vector3 Along(int i, float ahead)
        {
            var mover = movers[i];
            var t = clock - cued[i] + ahead;
            var after = After(i);
            var at = mover.NextCue < 0 ? mover.Where(t) : mover.Where(t, after < 0f ? after : Mathf.Max(0f, after + ahead));
            var parent = mover.transform.parent;
            return parent != null ? parent.TransformPoint(at) : at;
        }

        /// <summary>床に沿った長さ。人の歩く速さは高さの差を入れずに測る（<see cref="PersonMotion.Step"/>）</summary>
        static float Flat(Vector3 step)
        {
            step.y = 0f;
            return step.magnitude;
        }

        /// <summary>
        /// その人がいま線の上を歩いているか。合図がまだ来ていない者は、始まりの位置に立っている
        /// </summary>
        bool Walking(Transform who)
        {
            for (var i = 0; i < movers.Length; i++)
            {
                if (movers[i] == null || movers[i].transform != who) continue;
                if (movers[i].Cue < 0) return movers[i].Moving(clock, After(i));
                if (cued[i] < 0f) return false;
                return movers[i].Moving(clock - cued[i], After(i));
            }
            return false;
        }

        /// <summary>
        /// 次の会話を始められる所まで来ているか。
        ///
        /// **相手が歩いているあいだと、歩き出す間際は始めない。** 降りてくる息子や戻ってくる孫、机の列を歩いてくる先生に、
        /// 着く前から話しかけられてしまう（設計書 7 節の「先生が机の列を歩いて近づいてから」）。
        /// **〔区切り〕の後の会話は、主が体を動かしてから次を話す所**（設計書 7 節）。三階まで駆け上がる、池の縁まで歩く、
        /// 玄関で靴を履く。主の足元が行き先（<see cref="Take.Stop"/>）の近くに来るまで始めない。
        /// **相手がすぐそば（<see cref="beside"/>）に居て目から見えていれば、行き先まで歩かなくても始められる。** 手をつないだ孫や目の前の祖母に
        /// 目を留めても何も出ないと、話しかけられない理由が分からない（2026-12-25 の再生の評価）。歩く形が残るのは、
        /// 相手が離れているか壁の向こうに居る会話だけ（三階の母、池の縁へ歩いて行った祖父、机の列の先の生徒、階段の下の父、戸口の向こうの妻）。
        /// **最初の会話を相手のそばまで歩いてからにする記憶**（<see cref="DiveEntry.approach"/>、記憶 8 のジョルジョは居間まで入ってから）も、
        /// 最初の会話は相手のそばに来るまで始めない
        /// </summary>
        bool Arrived(Transform who)
        {
            if (DiveEntry.AllDone(talks, done)) return false;
            if (who == null) return false;
            // 着いた後は、相手までの隔たりで近づいたかを見る（Come）。行き先までの隔たりは持ち越さない
            if (came != done && Reached(who)) { came = done; nearest = float.MaxValue; }
            // 歩き出す合図の来た相手は、歩き出す前の一瞬も数えない。`話す` が出てすぐ消える（記憶 15 の夫）
            return came == done && !Holding(who);
        }

        /// <summary>
        /// いま、次の会話を始められる所に立っているか。行き先の近くか、立ち止まっている相手のそば。
        /// 〔区切り〕の後の会話で相手のそばを数えるのは、相手が目から見えている時だけ。壁の向こうの相手なら、行き先のピンを残す。
        /// **歩いている相手と、これから歩き出す相手（<see cref="Leaving"/>）のそばは数えない。** 会話を閉じた時に、
        /// これから池の縁へ歩いて行く祖父がまだそばに居る。そこで着いた事にすると、祖父が歩いている間はピンが行き先を指さない
        /// </summary>
        bool Reached(Transform who)
        {
            // 聞いた会話を流して済ませた後の会話も、〔区切り〕の後の会話と同じに見る。主は前の会話の所まで歩いていない
            var cut = talks[done].Cut || apart;
            if (!cut && !(done == 0 && entry.approach)) return true;
            var foot = player.transform.position;
            Vector3 goal;
            if (Bound(out goal) && Beside(foot, goal, reach, reachHigh)) return true;
            if (Walking(who) || Leaving(who) || Stirring(who)) return false;
            return Beside(foot, who.position, cut ? beside : reach, reachHigh) && (!cut || Visible(who));
        }

        /// <summary>
        /// 次の会話を始める行き先へ、まだ着いていないか。着いていなければ stop に行き先を返す。
        /// 着いた後と、行き先を持たない会話では false で、その時に向かう先は相手
        /// </summary>
        bool Heading(out Vector3 stop)
        {
            stop = Vector3.zero;
            return came != done && Bound(out stop);
        }

        /// <summary>板を待つ秒（<see cref="waited"/>）を数え直す</summary>
        void Recount()
        {
            waited = 0f;
            nearest = float.MaxValue;
        }

        /// <summary>画面の脇に板が出ているか。`話す` の案内だけの間は false</summary>
        bool Boarded { get { return panel != null && panel.Showing; } }

        /// <summary>
        /// 足元 foot が at から横に span m の内で、高さの差も high m の内か。
        /// 高さも見るのは、階の違う真上と真下を分けるため（公営住宅の三階の母は、一階の主の真上に居ても、そばには居ない）
        /// </summary>
        public static bool Beside(Vector3 foot, Vector3 at, float span, float high)
        {
            var flat = new Vector2(foot.x - at.x, foot.z - at.z);
            return flat.magnitude <= span && Mathf.Abs(foot.y - at.y) <= high;
        }

        /// <summary>
        /// 次の会話を始める所に主が着いたかを見直す（<see cref="Reached"/>）。一度着いた会話は、その後に離れても着いたままにする。
        /// 次の会話を始めないまま歩けた秒も数える。長く続くと、会話が残っていても板が出る（<see cref="diveAfter"/>、<see cref="Divable"/>）。
        /// **次に話す所へ近づいている間は数え直す。** 三階まで駆け上がる途中で板が出ると、会話を聞かずに渡れてしまう。
        /// 板を出すのは、立ち止まっているか、別の方へ歩いている時だけ。
        /// **数え直すのは、主が歩いて近づいた時だけ。** 相手が歩いて近づいた分と、着いて測る先が行き先から相手へ替わった時は数え直さない
        /// （<see cref="DiveEntry.Nearer"/>）。降りてきた息子がそばに着いた時に数え直すと、会話を閉じてから 15 秒たっても板が出ない。
        /// **一度板を出したら、会話を一つ済ませるまで数え直さない。** 出た板へ歩いて行く向きが次に話す所と同じだと、近づいた所で板が消えてしまう
        /// </summary>
        void Come(float dt)
        {
            if (DiveEntry.AllDone(talks, done)) return;
            // 聞いた会話が流れている間は数えない。流れ終わるまで次の相手と話せない事があり（Stirring）、その間に板が出ると読んでいない会話を飛ばして渡れてしまう
            if (!passing.Flowing) waited += dt;
            var who = Partner(done);
            if (who == null) return;
            Arrived(who);
            if (waited >= diveAfter) return;
            Vector3 goal;
            var bound = Heading(out goal);
            if (!bound) goal = who.position;
            var far = Vector3.Distance(player.transform.position, goal);
            // 歩いてくる相手までの隔たりは、主が立ち止まっていても縮む。その間は隔たりを覚え直すだけにする
            if (DiveEntry.Nearer(ref nearest, far, headway, !bound && Walking(who))) waited = 0f;
        }

        /// <summary>
        /// 次の会話が〔区切り〕の後の会話で、行き先（<see cref="Take.Stop"/>）を持っていれば、その床の点をワールドで返す。
        /// 持っていなければ false で、その会話は相手のそばで始める
        /// </summary>
        bool Bound(out Vector3 goal)
        {
            goal = Vector3.zero;
            if (DiveEntry.AllDone(talks, done) || !talks[done].Cut || !take.Stop(talks[done].stop, out goal)) return false;
            if (place != null) goal = place.TransformPoint(goal);
            return true;
        }

        /// <summary>
        /// 名前を呼ぶ声。音源はまだ無いので、たいていは何も鳴らずに過ぎる。
        /// 声は借りた体の内側で聞こえるものなので、耳の位置から鳴らす
        /// </summary>
        void Voice()
        {
            if (called || take.Call == null || clock < callAfter) return;
            called = true;
            AudioSource.PlayClipAtPoint(take.Call, player.Eye != null ? player.Eye.position : transform.position);
        }

        // ---- 会話 ------------------------------------------------------------
        //
        // 設計書 7 節。**独白は無い。** 顔は見せないので、誰が喋っているかは声の向きと
        // 一行に含まれた名前でしか伝わらない。
        // Dive.unity に SceneFlow は無いので、HudView を直に触る

        /// <summary>
        /// 一行目。名を呼ぶ声で、記憶に入った瞬間に出て、<see cref="firstSeconds"/> で消える。送らない。
        ///
        /// **帯は薄く細いまま。** E で送る字幕（場面 1・2・3・8 と同じ帯）と同じ画にすると、
        /// 勝手に消える行まで送り待ちに見える（<see cref="HudView.SetPassing"/>）
        /// </summary>
        void Call()
        {
            if (hushed) return;
            var calling = DiveEntry.Calling(entry.said, clock, firstSeconds);
            if (calling == null) { Hush(); return; }
            if (spoken > 0) return;
            spoken = 1;
            Read(0);
            ConsoleLog.Said(calling);
            if (hud != null) hud.SetPassing(calling);
        }

        /// <summary>一行目を下げる。一度下げたら、その記憶のあいだは出し直さない</summary>
        void Hush()
        {
            if (hushed) return;
            hushed = true;
            if (hud != null) hud.SetPassing(null);
        }

        /// <summary>
        /// 次の会話を始める。話しているあいだは歩けない。
        /// 目は相手 who の顔へ回して追い、見回しと歩きは封じる（閉じたら返す、<see cref="Attend"/>）。
        /// 封じている間は足を止めて体の速さも 0 に戻すので、足音も止まる
        /// </summary>
        void Begin(Transform who)
        {
            leading = false;
            if (DiveEntry.AllDone(talks, done)) return;
            Hush();
            Skip();
            Drop();
            apart = false;
            line = 0;
            Attend(who, PlayerController.FaceSeconds);
            Say();
        }

        /// <summary>
        /// いまの会話を済んだ事にする。板を待つ秒を数え直し、次の会話を始める所にもう居るかを見直す（ピンは同じフレームの後で置かれる、<see cref="Mark"/>）。
        /// これで全部済んだ記憶は、戻った時に会話を流さない（<see cref="finished"/>）
        /// </summary>
        void Close()
        {
            done++;
            Recount();
            Arrived(Partner(done));
            if (DiveEntry.AllDone(talks, done) && chain != null) finished.Add(chain.Current);
        }

        /// <summary>k 番目の会話の行を、全部もう読んだか。読んでいない行が1つでもあれば false</summary>
        bool Told(int k)
        {
            return talks != null && k >= 0 && k < talks.Length && heard.All(entry.said, talks[k].lines);
        }

        /// <summary>
        /// 次の会話の行を全部もう読んでいたら、その会話は済んだ事にして、行だけを薄い帯で順に流す（<see cref="DiveOverhear"/>）。
        /// 読んでいない行が1つでも混ざる会話は、これまでどおり相手を選んで `話す` で始める。
        ///
        /// **主を止めない。** 相手を選ばせず、目も歩きも封じない。行の持つ目の先（<see cref="Said.look"/>）へも目を回さない。
        /// 流れている間も、次に話す所のピン、目を留めて名を入れる事、照合はみなできる。
        /// 同じ朝を別の人から見る記憶で、知っている会話が終わるまで相手の顔を見たまま待つ事が無くなる（8人目から先は、読む物の無い会話が続いていた。2026-12-24 の再生の評価）。
        /// **会話が全部済んだ記憶では、板は行が流れ終わるのを待たずに出す。** 一度最後まで読んだ会話は、もう流した会話と数える（会話を全部終えた記憶へ戻った時と同じ）。
        /// 読んでいない会話が残っている記憶では、流している会話の相手の板は、その行を流し終えてから出す（<see cref="Divable"/>）。
        /// 〔区切り〕の後の会話でも、主が行き先まで歩くのを待たずに流す。相手が歩いている間も流し始め、仕草や持ち物の合図を持つ行だけ、相手が着くのを待つ（<see cref="Waits"/>）。
        /// 人の動きの合図、話し手の口、電車の揺れは、行が帯に出た時に出す（<see cref="Pass"/>）。もう一方の人の側から見る受け渡しは、行と揃って見える。
        /// 会話を流している間は、会話の終わりを待って動く人（差し出した手を下ろす、手をつなぐ）を待たせておく（<see cref="PlayerController.Listening"/>）。
        /// 流れている途中で次の会話を始めたら、残りの行は出さない（<see cref="Skip"/>）。人の動きや持ち物の合図を持つ行が残っている間は、次の会話を始められない（<see cref="Stirring"/>）。
        /// 記憶の頭の名を呼ぶ声が出ている間は始めない
        /// </summary>
        void Overhear(float dt)
        {
            if (!hushed) return;
            var before = done;
            while (!DiveEntry.AllDone(talks, done) && Told(done))
            {
                passing.Add(talks[done].lines);
                apart = true;
                Close();
            }
            // 会話が済むと、板を出せる人と話せる人が変わる。出ている板と狙いを取り直す
            if (done != before) Drop();
            var open = passing.Open;
            var at = Handing(dt) ? DiveOverhear.Same : passing.Tick(dt, Waits());
            if (at == DiveOverhear.Ended) Still();
            else if (at >= 0) Pass(at);
            // 読んでいない会話が残る記憶では、聞いた会話を流し終えた所からも、板を出すまでの間（boardAfter）を数える。読む会話を閉じた所と同じ
            if (passing.Open < open && !DiveEntry.AllDone(talks, done)) rested = 0f;
            player.Listening = passing.Busy;
        }

        /// <summary>聞いた会話の行を、寄って来る人と手に載る物を待って止めておく秒の上限。主が逃げ回って相手が寄りきれない時は、待たずに流す</summary>
        public const float HandWait = 8f;
        /// <summary>手をつなぎに来る人を、次の会話を始めずに待つ秒の上限。主が歩き回って相手が追いつけない時は、待たずに話せる</summary>
        public const float JoinWait = 4f;

        /// <summary>
        /// 聞いた会話の、いま出ている行を出したままにするか。合図の行は出たのに、相手がまだ主のそばへ寄って手を出しきっていない間
        /// （<see cref="Gesture.Coming"/>）と、渡す物がまだ手に載っていない間（<see cref="Handed.Reaching"/>）。
        /// 相手を選んで始めた会話は E で送るので、手を出すのを見てから送れる。
        /// 秒で流す会話は待たないと、祖父が石を載せた手を出しきる前に行が終わり、石が一度も見えないまま手をつなぐ（2026-12-25 の再生）
        /// </summary>
        bool Handing(float dt)
        {
            var waits = false;
            if (passing.Busy)
            {
                foreach (var g in gestures)
                    if (g != null && g.isActiveAndEnabled && g.Coming(spoken)) { waits = true; break; }
                foreach (var h in handed)
                    if (!waits && h != null && h.isActiveAndEnabled && h.Reaching(spoken)) { waits = true; break; }
            }
            handing = waits ? handing + dt : 0f;
            return waits && handing < HandWait;
        }

        /// <summary>
        /// 合図の行は出たのに、まだ主と手をつなぎきっていない人が居るか（<see cref="HandInHand.Pending"/>）。
        /// then を渡すと、出た行の数が then になってもまだ手をつないだままの人だけを数える。その行で手を離す人は数えない
        /// </summary>
        bool Unjoined(int then = -1)
        {
            foreach (var j in joins)
                if (j != null && j.isActiveAndEnabled && j.Pending(spoken) && (then < 0 || j.Pending(then))) return true;
            return false;
        }

        /// <summary>
        /// 手をつなぎに来る人を待つ秒を数える。会話と会話の間だけ数える。会話を流している間は、途中の行を待たせて帯を下げている間も、
        /// 相手は会話の終わりを待って動かない。待つ人が居なくなれば 0 へ戻す
        /// </summary>
        void Await(float dt)
        {
            if (!Unjoined()) joining = 0f;
            else if (!passing.Busy) joining += dt;
        }

        /// <summary>
        /// 手をつなぎに来る人を待っている間か。その間は次の会話を始めない（<see cref="Holding"/>）。
        /// 手をつなぐ人は会話の行が消えてから動き出すので、流している聞いた会話の最後の行が出ている間に次の会話を始めると、
        /// 主が動けなくなって手をつなげないまま、次の会話の「手つないでるだけ」の行が出る（2026-12-25 の再生）。
        /// 待つのは <see cref="JoinWait"/> 秒まで。then を渡すと、出た行の数が then になっても手をつないだままの人だけを待つ（<see cref="Unjoined"/>）
        /// </summary>
        bool Joining(int then = -1)
        {
            return joining < JoinWait && Unjoined(then);
        }

        /// <summary>
        /// 次の会話を、相手 who がそばに居ても、まだ始めさせない間か。相手が歩いている間と歩き出す間際、
        /// 流している聞いた会話の合図を待っている間（<see cref="Stirring"/>）、手をつなぎに来る人を待っている間（<see cref="Joining"/>）。
        /// その間、次に話す所のピンは薄い（<see cref="Mark"/>）
        /// </summary>
        bool Holding(Transform who)
        {
            return Walking(who) || Leaving(who) || Stirring() || Joining();
        }

        /// <summary>
        /// 聞いた会話の次に出す行（<see cref="DiveOverhear.Next"/>）を、出さずに待たせるか。
        ///
        /// **会話の最初の行は、手をつなぎに来る人がつなぎきるまで待つ**（<see cref="Joining"/>）。手をつなぐ人は会話の行が消えてから動き出すので、
        /// 聞いた会話を続けて流すと、手をつなぐ前に祖母との会話の「手つないでるだけ」の行が出る。
        /// 待つのは、その会話が始まっても手をつないだままの人だけ。最初の行で手を離す人（池の縁で向き合う孫）は待たない。
        ///
        /// **相手が歩いている間に流し始めた会話は、相手が着いていないと出せない合図を持つ行で、相手が着くのを待つ**（<see cref="Cues"/>）。
        /// 池の縁へ歩いて行く祖父が着く前に「手出して」の行を出すと、歩いている途中の祖父が手を差し出しに戻ってくる。
        /// そのほかの行は、相手が歩いている間も流す。歩いて行く人を、行も出さずに待つ秒を作らない。
        /// 相手が着いた後の行と、相手が着いてから流し始めた会話の行は待たない。相手が着いていないかは、呼ばれるたびに <see cref="afoot"/> へ決め直す
        /// </summary>
        bool Waits()
        {
            var at = passing.Next;
            if (at < 0) return false;
            if (passing.Opens && Joining(at + 1)) return true;
            var who = take.Person(entry.said[at].partner);
            var away = who != null && (Walking(who) || Leaving(who));
            if (passing.Opens) afoot = away;
            else if (!away) afoot = false;
            return afoot && Cues(at + 1, who);
        }

        /// <summary>
        /// 出た行の数が count になると、歩いている相手 who が着いていないと出せない合図が来るか。
        /// 人の仕草と持ち物の合図、who をもう一度歩かせる合図。鳩やほかの人が動き出すだけの行は false。
        /// 出ていく人が歩きを止めずに振り返る仕草（<see cref="Midstride"/>）の行は false。着くのを待つと、立ち止まった後に振り返る
        /// </summary>
        bool Cues(int count, Transform who)
        {
            for (var i = 0; i < movers.Length; i++)
            {
                if (movers[i] == null || movers[i].transform != who) continue;
                if (DiveOverhear.Comes(movers[i].Cue, spoken, count) || DiveOverhear.Comes(movers[i].NextCue, spoken, count)) return true;
            }
            for (var i = 0; i < gestures.Length; i++)
                if (gestures[i] != null && !Midstride(gestures[i]) && DiveOverhear.Comes(gestures[i].Cue, spoken, count)) return true;
            for (var i = 0; i < handed.Length; i++)
                if (handed[i] != null && DiveOverhear.Comes(handed[i].Cue, spoken, count)) return true;
            return false;
        }

        /// <summary>
        /// 歩いている途中に出す仕草か。背を向けて出ていく人が主を一度振り返る仕草（<see cref="LooksBack"/>）は、歩きを止めずに出す。
        /// リンダの記憶のダニエルは、玄関へ歩きながら「いってきます」で振り返る
        /// </summary>
        static bool Midstride(Gesture gesture)
        {
            return gesture.GetComponent<LooksBack>() != null;
        }

        /// <summary>
        /// 聞いた会話の at 行目を薄い帯に出す。人の動きの合図、話し手の口、電車の揺れは <see cref="Say"/> と同じに出す。
        /// 目は主の物のままで、行の持つ目の先（<see cref="Said.look"/>）へは回さない
        /// </summary>
        void Pass(int at)
        {
            var said = entry.said[at];
            Utter(at);
            if (hud != null) hud.SetPassing(said.line);
            if (said.lurch > 0f) Lurch(said.lurch);
            var seconds = Skim(said, 0f);
            passing.Hold(seconds);
            Speak(at, seconds);
        }

        /// <summary>
        /// 流している途中の聞いた会話をやめる。残りの行は帯へ出さずに、読んだ事にしてコンソールのログへ残し、合図を最後の行まで進める。
        /// 次の会話を `話す` で始めた時と、行き止まりのリストを開いた時と、別の記憶へ渡る時と、切断の時。
        /// `話す` で始められるのは合図を持つ行が残っていない時（<see cref="Stirring"/>）なので、人と持ち物はもう会話の後の形になっている。
        /// ほかの時は合図が一度に来るが、その記憶から離れる
        /// </summary>
        void Skip()
        {
            if (!passing.Flowing) return;
            foreach (var at in passing.Drop()) Utter(at);
            Still();
        }

        /// <summary>
        /// at 行目を出した事にする。人の動きの合図（<see cref="spoken"/>）を進め、読んだ行に入れて話し手の名を右上の並びへ入れ、コンソールのログへ残す。
        /// この行をもう読んでいたなら true
        /// </summary>
        bool Utter(int at)
        {
            spoken = Mathf.Max(spoken, at + 1);
            var again = Read(at);
            ConsoleLog.Said(entry.said[at].line);
            return again;
        }

        /// <summary>
        /// 聞いた会話の帯を下げて、話し手の口を止める。会話の終わりを待って動く人も動き出す。
        /// 会話の途中の行を待たせて下げた時は、呼び手（<see cref="Overhear"/>）が <see cref="PlayerController.Listening"/> を入れ直すので、その人はまだ動かない
        /// </summary>
        void Still()
        {
            Quiet();
            if (hud != null) hud.SetPassing(null);
            player.Listening = false;
        }

        /// <summary>
        /// 流している聞いた会話の、まだ帯に出ていない行が、人の動きや持ち物の合図を持つか。持つ間は次の会話を始めない。
        /// 合図の行が出る前に次の会話を始めると、残りの行の合図が一度に来る。池の縁へ歩く祖父と、手を差し出しに来る祖父と、
        /// 手をつなぎに来る祖父が重なり、祖母との会話の「手つないでるだけ」の行で手がつながっていない。
        /// 合図を持たない行だけが残っていれば、次の会話を始めて、残りの行を出さずに済ませられる（<see cref="Skip"/>）。
        /// who を渡すと、その人が歩き出す合図だけを見る。その行が出るまでは始まりの所に立っているので、
        /// そこで着いた事にすると、歩いて行った先まで行かずに話せてしまう（<see cref="Reached"/>）
        /// </summary>
        bool Stirring(Transform who = null)
        {
            if (!passing.Flowing) return false;
            for (var i = 0; i < movers.Length; i++)
            {
                if (movers[i] == null || who != null && movers[i].transform != who) continue;
                if (passing.Holds(movers[i].Cue, spoken) || passing.Holds(movers[i].NextCue, spoken)) return true;
            }
            if (who != null) return false;
            for (var i = 0; i < gestures.Length; i++)
                if (gestures[i] != null && passing.Holds(gestures[i].Cue, spoken)) return true;
            for (var i = 0; i < handed.Length; i++)
                if (handed[i] != null && passing.Holds(handed[i].Cue, spoken)) return true;
            return false;
        }

        /// <summary>
        /// いまの行を帯に出す。場面1・2・3・8と同じ帯で、Eで送るまで出しておく。
        ///
        /// **もう読んだ行は、送らせずに流す。** 同じ場所と同じ時刻を別の人から見る記憶は同じ行を持つ
        /// （十六人を渡ると202行のうち74行が重なる）。同じ会話をEで送り直させない。
        /// 記憶の頭の名を呼ぶ声だけは、もう読んだ行でもEで送る（<see cref="Lead"/>）。
        /// もう読んだ行は薄い帯（<see cref="HudView.SetPassing"/>）に出して <see cref="Skim"/> 秒で次へ進める（<see cref="DiveSkim"/>）。Eを押せばすぐ進む。
        /// 人の動きの合図（<see cref="spoken"/>）と目を移す先は、流す行でも同じに出す
        /// </summary>
        void Say()
        {
            var at = talks[done].lines[line];
            var said = entry.said[at];
            var again = Utter(at);
            if (hud != null)
            {
                if (again) hud.SetPassing(said.line);
                else hud.SetSubtitle(said.line, SubtitleKind.Line, true);
            }
            var turn = Glance(said.look);
            if (said.lurch > 0f) Lurch(said.lurch);
            skim.Show(again ? Skim(said, turn) : 0f);
            Speak(at, skim.Left);
        }

        /// <summary>電車の揺れで目が出きるまでの秒と、戻るまでの秒</summary>
        public const float LurchOut = 0.25f, LurchBack = 0.8f;

        /// <summary>電車の揺れの波。<see cref="LurchOut"/> 秒で出きり、保たずに <see cref="LurchBack"/> 秒で戻る</summary>
        static readonly EchoPulse Jolt = new EchoPulse(1f, LurchOut, 0f, LurchBack);

        /// <summary>
        /// 行が持つ揺れ（<see cref="Said.lurch"/>）を始める。主の目を乗り物の進む向き（Take のローカルの +z）へ degrees 度だけ傾け、
        /// 体ごと同じ向きへ少し出す（<see cref="lurchStep"/>。先に物があれば手前で止める、<see cref="LurchRoom"/>）。
        /// 見回しの向きへ上乗せするだけで（<see cref="PlayerController.EyeTilt"/>、<see cref="PlayerController.EyeOffset"/>）、目を留めている相手は変わらない
        /// </summary>
        void Lurch(float degrees)
        {
            lurchSize = degrees;
            lurchAt = clock;
        }

        /// <summary>揺れを途中でやめて、目の傾きと位置を元へ返す。記憶を替える時と場面を離れる時</summary>
        void Steady()
        {
            lurchSize = 0f;
            if (player == null) return;
            player.EyeTilt = Vector2.zero;
            player.EyeOffset = Vector3.zero;
        }

        /// <summary>
        /// 揺れの 1 フレーム分。出きって戻ったら目の傾きと位置を元へ返して終わる。
        /// 向きは毎フレーム取り直すので、揺れている間に目が相手の方へ回っても、揺れる先は乗り物の進む向きのまま
        /// </summary>
        void Sway()
        {
            if (lurchSize <= 0f) return;
            var t = clock - lurchAt;
            var size = lurchSize * Lurched(t);
            if (t >= Jolt.Length) lurchSize = 0f;
            var way = take != null ? take.transform.forward : Vector3.zero;
            var body = player.transform.rotation;
            player.EyeTilt = LurchTilt(way, Quaternion.Euler(0f, player.Yaw, 0f) * Vector3.forward, size);
            var rest = player.Eye.position - body * player.EyeOffset;
            player.EyeOffset = LurchStep(way, body, Mathf.Min(size * lurchStep, LurchRoom(rest, way, lurchSize * lurchStep)));
        }

        /// <summary>目を出す先に壁や人がある時に、目との間に残す長さ。m。画面の手前の切れ目（near の面の角まで 0.14 m）が物へ入らない長さ</summary>
        public const float LurchKeep = 0.2f;

        /// <summary>
        /// 目の元の位置 from から way の向き（水平の成分）へ meters m 出す時に、出せる長さ。
        /// 先に壁や人があれば <see cref="LurchKeep"/> を残して手前で止める。壁や相手のすぐ前に立っていても、物の中が見えない
        /// </summary>
        public static float LurchRoom(Vector3 from, Vector3 way, float meters)
        {
            way.y = 0f;
            RaycastHit hit;
            if (way.sqrMagnitude < 1e-6f || !Physics.Raycast(from, way.normalized, out hit, meters + LurchKeep,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return meters;
            return Mathf.Max(0f, hit.distance - LurchKeep);
        }

        /// <summary>
        /// 揺れ始めてから t 秒の時の揺れの割合。0〜1。<see cref="LurchOut"/> 秒で出きり、<see cref="LurchBack"/> 秒で戻って終わる。
        /// **戻る時に行き過ぎない。** 揺れ返すと眩暈に見える。場面 4 の早い所で眩暈に見える動きは使わない
        /// </summary>
        public static float Lurched(float t)
        {
            return Mathf.Clamp01(Jolt.At(t));
        }

        /// <summary>
        /// 目を way の向き（水平の成分）へ degrees 度だけ揺らす時の、目の向きへ上乗せする傾き。x が上下（正が下）、y が左右（正が右）。
        /// way が目の横なら左右へ、目の前なら下へ、目の後ろなら上へ傾く。forward は傾きを乗せる前の目の向き
        /// </summary>
        public static Vector2 LurchTilt(Vector3 way, Vector3 forward, float degrees)
        {
            way.y = 0f;
            forward.y = 0f;
            if (way.sqrMagnitude < 1e-6f || forward.sqrMagnitude < 1e-6f) return Vector2.zero;
            way.Normalize();
            forward.Normalize();
            var right = new Vector3(forward.z, 0f, -forward.x);
            return new Vector2(Vector3.Dot(way, forward), Vector3.Dot(way, right)) * degrees;
        }

        /// <summary>
        /// 目を way の向き（水平の成分）へ meters m だけ出す時の、目の位置へ上乗せする分（<see cref="PlayerController.EyeOffset"/>）。
        /// 体（body）から見た向きで返す
        /// </summary>
        public static Vector3 LurchStep(Vector3 way, Quaternion body, float meters)
        {
            way.y = 0f;
            if (way.sqrMagnitude < 1e-6f) return Vector3.zero;
            return Quaternion.Inverse(body) * way.normalized * meters;
        }

        /// <summary>行を話す秒。台詞の1字あたりと、下限と上限</summary>
        const float SpeakPerLetter = 0.14f, SpeakLeast = 0.8f, SpeakMost = 5f;

        /// <summary>
        /// at 行目の話し手の口と頭と手を動かす。主の行なら、会話の相手が半分ほどの行でうなずく。
        /// pass は流す行を出しておく秒。Eで送る行なら 0。more は話す秒へ足す秒
        /// </summary>
        void Speak(int at, float pass, float more = 0f)
        {
            Quiet();
            string name, words;
            Speech.Split(entry.said[at].line, out name, out words);
            var seconds = Mathf.Clamp(words.Length * SpeakPerLetter, SpeakLeast, SpeakMost);
            if (pass > 0f) seconds = Mathf.Min(seconds, pass);
            seconds += Mathf.Max(0f, more);
            var i = DiveEntry.Speaker(entry.seen, entry.said[at].line);
            var who = i < 0 ? Listener(at) : take.Person(entry.seen[i].name);
            var motion = who != null && who.gameObject.activeInHierarchy ? who.GetComponent<PersonMotion>() : null;
            if (motion == null) return;
            if (i >= 0)
            {
                talker = motion;
                talkerFace = FaceAnchor(who, out talkerOffset);
                motion.Speak(seconds);
            }
            else if (unchecked((uint)at * 2654435761u) >> 31 == 0u) motion.Nod(seconds * 0.6f, 1);
        }

        /// <summary>
        /// 主の at 行目を聞いている人。その行を交わしている相手（<see cref="Said.partner"/>）。行が相手を持たなければ、いまの会話の相手。
        /// 聞いた会話を流している間は、いまの会話の番号（<see cref="done"/>）がもう先へ進んでいるので、行から引く
        /// </summary>
        Transform Listener(int at)
        {
            var name = entry.said[at].partner;
            var who = take != null && !string.IsNullOrEmpty(name) ? take.Person(name) : null;
            return who != null ? who : Partner(done);
        }

        /// <summary>前の行の話し手を黙らせる</summary>
        void Quiet()
        {
            if (talker != null) talker.Hush();
            talker = null;
        }

        /// <summary>
        /// もう読んだ行 said を流す時に出しておく秒。
        /// 目を移す行は、目が向き終える秒 turn の後に <see cref="skimLook"/> 秒は見ていられるようにする。
        /// 動きを見せる行（<see cref="Said.hold"/>）は、その動きが済むまで残す
        /// </summary>
        float Skim(Said said, float turn)
        {
            var seconds = DiveHeard.Seconds(said.line, skimPerLetter, skimLeast, skimMost);
            if (turn > 0f) seconds = Mathf.Max(seconds, turn + skimLook);
            return Mathf.Max(seconds, said.hold);
        }

        /// <summary>
        /// at 行目を読んだことにして、その話し手の名を右上の並びへ入れる。この行をもう読んでいたなら true
        /// </summary>
        bool Read(int at)
        {
            var text = entry.said[at].line;
            var again = !heard.Add(text);
            Know(DiveEntry.Speaker(entry.seen, text));
            return again;
        }

        /// <summary>見える人の i 番目の名が分かった。右上の並びに名を入れる</summary>
        void Know(int i)
        {
            if (i < 0 || i >= seenNames.Length || i >= DivePeople.Most || DivePeople.Has(known[playing], i)) return;
            known[playing] |= 1 << i;
            unnamed = 0f;
            Roll();
        }

        /// <summary>
        /// 右上の字を書く。一行目は記憶の主の行、二行目はこの記憶で板が出る人の名の並び、三行目は利用者の行（<see cref="DivePeople"/>）
        /// </summary>
        void Roll()
        {
            if (caption == null) return;
            caption.text = DivePeople.Caption(entry.row, seenNames, known[playing], Dived(), match.At, Result(), Tally());
            Point();
        }

        /// <summary>
        /// 利用者の行の後ろに付ける字。照合を終えた記憶では何回目に終えた照合かと結果（<see cref="DivePeople.Verdict"/>）。
        /// 照合の途中で渡る所と、途中で渡った記憶へ戻って照合が名へ進むまでは <see cref="DivePeople.Broken"/>。それ以外は付けない
        /// </summary>
        string Result()
        {
            if (match.Told) return DivePeople.Verdict(matched.IndexOf(playing) + 1);
            // 渡る瞬間は白くして目に入るようにする
            if (breaking >= 0f) return DivePeople.Lit + DivePeople.Broken + DivePeople.Unlit;
            if (dropped.Contains(playing) && match.At < 0) return DivePeople.Broken;
            return null;
        }

        /// <summary>
        /// 利用者の行のいちばん後ろに出す、照合した人の数（<see cref="DivePeople.Tally"/>）。
        /// `切断` が押せるようになった所の点滅の間は白くする（<see cref="Flare"/>）
        /// </summary>
        string Tally()
        {
            if (chain == null) return null;
            var tally = DivePeople.Tally(chain.People, chain.Target, chain.CanCut);
            return Flaring(flare) ? DivePeople.Lit + tally + DivePeople.Unlit : tally;
        }

        /// <summary>いまの記憶で板が出る人の中でもう頭を借りた人（<see cref="DivePeople.Has"/>）</summary>
        int Dived()
        {
            var dived = 0;
            for (var i = 0; i < seenNames.Length && i < DivePeople.Most; i++)
                if (chain != null && chain.Visited(entry.seen[i].target)) dived |= 1 << i;
            return dived;
        }

        /// <summary>
        /// 利用者の行の空の名にカーソルを出す。場面1と3の走査条件で点滅していた空の名と同じ物。
        /// 照合の結果が出たら消す。人の並びの無い記憶には利用者の行が無いので出さない。エディタで撮る時はシーンに物を残さないよう作らない
        /// </summary>
        void Point()
        {
            Point(!match.Told && breaking < 0f);
        }

        /// <summary>show なら利用者の行の空の名にカーソルを出し、そうでなければ消す。人の並びの無い記憶では出さない</summary>
        void Point(bool show)
        {
            if (!Application.isPlaying) return;
            var cursor = TextCursor.On(caption);
            if (cursor == null) return;
            if (show && seenNames.Length > 0) cursor.AfterLast(RowDrain.Open);
            else cursor.Hide();
        }

        /// <summary>
        /// この記憶にいる人の全員の名が右上の並びに入ると端末が名を頭から順に利用者と照合する（<see cref="DiveMatch"/>）。
        /// 結果が出ると利用者の行のカーソルが消えて、何回目に終えた照合かと結果が付き、環境音が少し引く。コンソールのログにも同じ回数が残る。
        /// 初めて読む行を出している間は進めない。照合の途中で話し始めると白くなった名のまま止まり、その行を送ると続きから進む。
        /// もう読んだ行が流れている間は進める。同じ朝を別の人から見る記憶では、聞いた会話が流れる間に照合が済む。
        /// 最初の照合だけは、その記憶の会話を全部終えるまで始めない。会話の字幕を読んでいる間に右上で済んでしまうと見逃す。
        /// 照合を終えるたびに次の照合は速くなる（<see cref="DiveMatch.Pace"/>）。同じ見せ方が続くので短く済ませる。
        /// 名が揃う前に別の人へ潜った記憶は照合しないままになる。照合の途中で潜ると中断になる（<see cref="Break"/>）。照合を終えた記憶では何もしない
        /// </summary>
        void Collate(float dt)
        {
            if (match.Told) return;
            if (!match.Running)
            {
                if (!DivePeople.All(seenNames.Length, known[playing] | Dived())) { Identify(dt); return; }
                if (matched.Count == 0 && !DiveEntry.AllDone(talks, done)) return;
                match.Begin(seenNames.Length);
            }
            var before = match.At;
            if (match.Tick(dt * DiveMatch.Pace(matched.Count)))
            {
                matched.Add(playing);
                dropped.Remove(playing);
                ConsoleLog.Reported(DivePeople.Matching, DivePeople.Report(matched.Count, seenNames));
                pinRest = PinRest;
                Count();
                // 出ている板の「未照合」の数も、いま照合した人の分だけ減る
                if (panel != null && shown != null && Divable(shown)) panel.Note(Waiting(Target(shown)));
            }
            else if (match.At == before) return;
            Roll();
        }

        /// <summary>
        /// 会話を全部終えた記憶で、まだ名の分からない人が残ったまま歩ける時間が <see cref="nameAfter"/> 秒続くと、端末がその人の名を1人入れる。
        /// 目を留めれば名はすぐ入る。目を留めないまま待っていても、名が揃わずに照合が始まらないままにはならない。
        /// **会話を終える前は入れない。** 目を留めて名を知る所が無くなる
        /// </summary>
        void Identify(float dt)
        {
            if (seenNames.Length == 0 || !DiveEntry.AllDone(talks, done)) return;
            unnamed += dt;
            if (unnamed < nameAfter) return;
            var who = DivePeople.Missing(seenNames.Length, known[playing] | Dived());
            if (who >= 0) Know(who);
        }

        /// <summary>
        /// `切断` が押せるようになった所の音。渡る音（ジャックの金属の当たり）を高くして小さく鳴らす。
        /// 渡る音とは別の音源で鳴らすので、渡る音の高さは変わらない
        /// </summary>
        void Chime()
        {
            if (!Application.isPlaying || hopSound == null) return;
            if (chime == null) chime = Source("Chime", false);
            chime.pitch = openPitch;
            chime.PlayOneShot(hopSound, hopVolume * openVolume);
        }

        /// <summary>`切断` が押せるようになった所で字を点滅させる秒と、点いて消える一回りの秒</summary>
        public const float FlareSeconds = 1.2f, FlarePeriod = 0.4f;

        /// <summary>
        /// 照合の結果が右上の行に出た所と、`切断` が押せるようになった所で、ピンを隠しておく秒。
        /// その間は右上の字へ目が行くようにする（シナリオの担当の頼み）
        /// </summary>
        public const float PinRest = 1.5f;

        /// <summary>点滅の残りが left 秒の時に点いているか。点いた所から始まり、一回りの前の半分で点く</summary>
        public static bool Flaring(float left)
        {
            return left > 0f && Mathf.Repeat(FlareSeconds - left, FlarePeriod) < FlarePeriod * 0.5f;
        }

        /// <summary>
        /// `切断` が押せるようになった瞬間を見せる。右上の照合した人の数を <see cref="FlareSeconds"/> 秒のあいだ白く点滅させる。
        /// 板の二行目の `切断` も同じだけ点滅させる。板が出ていなければ、次に出た時に点滅させる。
        /// `切断` は照合のたびに少しずつ大きくなるので、大きさだけでは押せるようになった事に気づかない
        /// </summary>
        void Flare(float dt)
        {
            if (flare > 0f)
            {
                var lit = Flaring(flare);
                flare = Mathf.Max(0f, flare - dt);
                if (Flaring(flare) != lit) Roll();
            }
            if (panel == null) return;
            if (unflashed && panel.Showing && panel.Ready && !panel.IsLocked)
            {
                unflashed = false;
                flash = FlareSeconds;
            }
            // 板が出ていない間は進めない。目を外した間に点滅が済んでしまわない
            if (flash <= 0f || !panel.Showing) return;
            flash = Mathf.Max(0f, flash - dt);
            panel.Flash(Flaring(flash));
        }

        /// <summary>
        /// 照合を終えた記憶が増えた所。照合した人の数を数え直して `切断` の大きさへ渡す（<see cref="DiveChain.Collated"/>）。
        /// この照合で `切断` が押せるようになったら、曲と耳鳴りがその場で後半へ替わる（<see cref="Tune"/>、<see cref="Hear"/>）。
        /// 照合が増える先がもう無ければ、板の案内はリストになる（<see cref="DiveChain.Stranded"/>）
        /// </summary>
        void Count()
        {
            if (chain == null) return;
            var people = Counted();
            var shut = !chain.CanCut;
            chain.Settle(people.Count);
            if (shut && chain.CanCut) Open();
            Steer();
            Tune();
            Hear();
        }

        /// <summary>行き止まりかと、照合の進む人を数え直す。記憶に入った時と、照合を終えた時</summary>
        void Steer()
        {
            stranded = false;
            toward = -1;
            if (chain == null || chain.CanCut) return;
            var people = Counted();
            stranded = chain.Stranded(links, people);
            if (!stranded) toward = DiveChain.Toward(chain.Current, links, people);
        }

        /// <summary>`切断` が押せるようになった所。右上の字と板の `切断` を点滅させて（<see cref="Flare"/>）、音を鳴らす</summary>
        void Open()
        {
            flare = FlareSeconds;
            unflashed = true;
            pinRest = PinRest;
            Chime();
        }

        /// <summary>利用者と照合した人。照合を終えた記憶に居た人で、一覧の番号（<see cref="DiveChain.Checked"/>）</summary>
        System.Collections.Generic.HashSet<int> Counted()
        {
            return DiveChain.Checked(links, matched);
        }

        /// <summary>照合の途中で渡る時に、利用者の行の <see cref="DivePeople.Broken"/> を見せておく秒</summary>
        public const float BreakBeat = 0.5f;

        /// <summary>
        /// 照合の途中で別の人へ潜った。利用者の行に <see cref="DivePeople.Broken"/> を付けて <see cref="BreakBeat"/> 秒だけ見せてから to へ渡る。
        /// コンソールのログにも、照合していた名と中断を残す。終えた照合ではないので回数は数えない。
        /// 急いで渡り続けると照合が済まないままになる。それを渡る瞬間に分かるようにする。
        /// 名が揃ってから最初の名が白くなるまでの間（<see cref="DiveMatch.Settle"/>）に渡った時も中断にする。端末はもう照合を始めている
        /// </summary>
        void Break(int to)
        {
            Skip();
            Abandon();
            breaking = BreakBeat;
            breakTo = to;
            Drop();
            Roll();
        }

        /// <summary>いまの照合が途中なら、中断としてログに残して覚える。途中でなければ何もしない</summary>
        void Abandon()
        {
            if (!match.Running) return;
            if (!dropped.Contains(playing)) dropped.Add(playing);
            ConsoleLog.Reported(DivePeople.Matching, DivePeople.Dropped(seenNames));
        }

        /// <summary>
        /// 一覧の target 番の人の板に出す「未照合　N人」。その人の記憶にいる人のうち、まだ照合していない人の数（<see cref="DiveChain.Fresh"/>）。
        /// 潜る相手を選ぶ手がかりになる。その記憶の照合を終えると、右上の照合した人の数がこの数だけ増える。
        /// 0人でも出す。行が無いと、増えないのか、まだ分からないのかを板から読めない
        /// </summary>
        string Waiting(int target)
        {
            return DivePeople.Waiting(DiveChain.Fresh(target, links, Counted()), true);
        }

        /// <summary>照合の結果が出た後の環境音。少し引いてからゆっくり戻す（<see cref="DiveMatch.Gain"/>）。会話の間もコンソールを開いている間も進める</summary>
        void Lull(float dt)
        {
            if (!match.Hushing) return;
            match.Fade(dt);
            if (ambience != null) ambience.volume = ambienceVolume * match.Gain;
        }

        /// <summary>照合した人の名。照合を終えた記憶の順に並べる。同じ名は1回だけ入れる</summary>
        string[] MatchedNames()
        {
            var names = new System.Collections.Generic.List<string>();
            foreach (var m in matched) DivePeople.Gather(names, DivePeople.Names(roster[m].seen));
            return names.ToArray();
        }

        /// <summary>
        /// 行が目を向ける先（<see cref="Said.look"/>）へ、相手の顔から目を移す。空なら相手の顔へ戻す。
        ///
        /// **「見て！　鳩がいっせいに飛んだ」では群れを見上げて追う**（記憶 2・3）。話している間は相手の顔に目が留まるので、
        /// 鳩が空へ散る所を見られなかった（2026-09-27）。この行が出たら目を 1 秒かけて群れの真ん中へ上げ、飛ぶのに付いて追い、
        /// 次の行で相手の顔へ戻す。群れはこの行で飛び立つ（鳩の Mover の合図）。
        /// 目を移した時は、向き終えるまでの秒を返す。移さなければ0。
        ///
        /// **行き先が人なら、その顔へ向けて追う。** 「おや。誰か上がってくるぞ」では、話している老人から階段の口の娘へ目を移す（記憶 1）
        ///
        /// **「うわっ！　全部こっち来た」では空から足元へ降りてくる群れを追う**（記憶 10）。相手の顔を見たままだと、寄ってくる鳩が画に入らない。
        /// 行が出た瞬間は群れがまだ空の向こうで見えないので、追う点を今見ている先に置いて待つ。足元の群れは <see cref="FlockSteepest"/> 度より深くは見下ろさない
        /// </summary>
        float Glance(string what)
        {
            var group = string.IsNullOrEmpty(what) || take == null ? null : take.transform.Find(what);
            if (group == null)
            {
                if (glanced == null) return 0f;
                glanced = null;
                var who = Partner(done);
                if (who != null) Attend(who, PlayerController.FaceSeconds);
                return 0f;
            }
            glanced = group;
            if (group.GetComponent<PersonMotion>() != null)
            {
                flock = new Pigeon[0];
                return Attend(group, PlayerController.FaceSeconds);
            }
            flock = group.GetComponentsInChildren<Pigeon>(true);
            if (flockPoint == null)
            {
                var go = new GameObject("DiveFlockPoint");
                go.hideFlags = HideFlags.HideAndDontSave;
                flockPoint = go.transform;
            }
            // 鳩が1羽も見えていなければ、見え始めるまで今見ている先を追う。前の記憶で追った所へ目が飛ばない
            var eye = player.Eye;
            if (eye != null) flockPoint.position = eye.position + eye.forward * FlockAhead;
            Track();
            return Attend(flockPoint, PlayerController.FaceSeconds);
        }

        /// <summary>群れが見えるまで追う点を置く、目の前の距離。m</summary>
        const float FlockAhead = 3f;

        /// <summary>群れを見下ろす角のいちばん深い所。度。足元の輪の真ん中を真下に近い角で見ると、輪の手前の鳩と降りてくる鳩が画から出る</summary>
        public const float FlockSteepest = 50f;

        /// <summary>
        /// 目 eye から点 point を見下ろす角が steepest 度より深ければ、点を目から水平に遠ざけてその角で見える所へ動かす。高さは変えない。
        /// 点が目の真下にあって向きが決まらない時は ahead の向きへ動かす。見上げる点と浅く見下ろす点はそのまま返す
        /// </summary>
        public static Vector3 Shallow(Vector3 eye, Vector3 point, Vector3 ahead, float steepest)
        {
            var drop = eye.y - point.y;
            if (drop <= 0f) return point;
            var least = drop / Mathf.Tan(Mathf.Clamp(steepest, 1f, 89f) * Mathf.Deg2Rad);
            var flat = new Vector3(point.x - eye.x, 0f, point.z - eye.z);
            var reach = flat.magnitude;
            if (reach >= least) return point;
            if (reach < 1e-3f)
            {
                flat = new Vector3(ahead.x, 0f, ahead.z);
                reach = flat.magnitude;
                if (reach < 1e-4f) return point;
            }
            flat *= least / reach;
            return new Vector3(eye.x + flat.x, point.y, eye.z + flat.z);
        }

        /// <summary>
        /// 群れの真ん中を追う点を、まだ見えている鳩の真ん中へ置く。みな消えたら（<see cref="Pigeon.Gone"/>）最後の所に留める。
        /// 鳩が無ければ群れの子の真ん中
        /// </summary>
        void Track()
        {
            if (glanced == null || flockPoint == null || attending == glanced) return;
            var sum = Vector3.zero;
            var n = 0;
            for (var i = 0; i < flock.Length; i++)
            {
                var bird = flock[i];
                if (bird == null || bird.Gone || !bird.gameObject.activeInHierarchy) continue;
                sum += bird.transform.position;
                n++;
            }
            if (flock.Length == 0)
                foreach (Transform child in glanced) { sum += child.position; n++; }
            if (n == 0) return;
            var eye = player.Eye;
            flockPoint.position = eye != null ? Shallow(eye.position, sum / n, eye.forward, FlockSteepest) : sum / n;
        }

        void OnDestroy()
        {
            if (flockPoint == null) return;
            if (Application.isPlaying) Destroy(flockPoint.gameObject);
            else DestroyImmediate(flockPoint.gameObject);
        }

        /// <summary>
        /// 話しているあいだ。E で一行ずつ送り、最後の行を送ったら会話を閉じる。
        ///
        /// **閉じたら目の留めを解く。** 閉じたその場で板を出すと、送りの E を重ねて押した
        /// 指がそのまま `潜る` を決める。板も次の `話す` も、<see cref="afterTalk"/> 秒が過ぎて、目を留め直して <see cref="watchSeconds"/> 待ってから出す。
        /// 会話が残っている間の板は、<see cref="boardAfter"/> 秒が過ぎてから
        /// </summary>
        void Converse(bool press)
        {
            if (!press) return;
            line++;
            if (line < talks[done].lines.Length) { Say(); return; }
            line = -1;
            skim.Clear();
            Close();
            rested = 0f;
            Quiet();
            glanced = null;
            if (hud != null) hud.SetSubtitle(null);
            Unattend();
            Drop();
        }

        /// <summary>
        /// `切断` が押せるようになった後は、新しい人へ渡るたびに眩暈を一段濃くする。
        ///
        /// **`切断` が押せるようになるまでは掛けない。** 早くから画が二重にぶれると、記憶の中の物が見えない。
        /// 目の疲れ（<see cref="Wear"/>）と同じく <see cref="DiveChain.Past"/> で上げる。
        /// 押せるようになったその瞬間もまだ 0、そこから先で cutAfter 人渡るあいだに
        /// <see cref="dazeMax"/> まで上がる
        /// </summary>
        void Deepen()
        {
            if (daze == null) return;
            var step = Dizziness(chain, dazeMax);
            daze.Hold(step, step);
        }

        /// <summary>いまの人数での眩暈の濃さ。0 から most。動作確認とテストから読む</summary>
        public static float Dizziness(DiveChain chain, float most)
        {
            return chain != null ? chain.Past * most : 0f;
        }

        // ---- 板 --------------------------------------------------------------

        /// <summary>
        /// 目を留めた相手の脇に板を出す。一つの記憶に人が何人いても、
        /// 出るのは一人だけ。
        ///
        /// **一度出た板は、中央から外れたくらいでは消さない。** 目の中央から外れて
        /// 半秒で消していた頃は、歩きながら人を画面の中央に留め続けられず、
        /// 近づくだけで消えていた（オーナーの差し戻し）。消えるのは、
        /// その人が画面からも目を留める角からも外れたとき（<see cref="Held"/>）と、別の人がもっと中央へ来たときの二つだけ
        /// </summary>
        void Watch(float dt)
        {
            if (panel == null) return;
            panel.KeepOff(CaptionBox(caption));
            // 板の二行目の左の字。行き止まりの間は「リストを見る」で、画面の下の案内（Guide）と同じ字になる
            panel.Offer(stranded ? ListLabel : HoloPanel.Dive);
            if (shown != null && (!(OnScreen(shown) || AtHand(shown)) || !Offers(shown) || !Visible(shown))) Drop();

            rested += dt;
            var who = Nearest();
            // もっと中央に近い人が現れなければ、狙いは出ている人のまま
            if (who == null) who = shown;
            if (who != aimed) { aimed = who; dwell = 0f; }
            else dwell += dt;

            // 出すのも、別の人へ乗り換えるのも、同じだけ目を留めてから。会話を閉じた直後は afterTalk 秒が過ぎてから。
            // 会話が残っている間の板は boardAfter 秒が過ぎてから。話し終えた相手は目の真ん中に居るので、すぐに板を出すと、
            // 画面の端にある次に話す所のピンより板の方が目立つ
            var rest = aimed != null && !Talkable(aimed) && !DiveEntry.AllDone(talks, done) ? Mathf.Max(afterTalk, boardAfter) : afterTalk;
            var fresh = aimed != null && aimed != shown && dwell >= watchSeconds && rested >= rest;
            if (fresh)
            {
                shown = aimed;
                lastStep = 0;
                Know(Index(shown));
            }
            if (shown == null) return;
            // 板は潜ってよい人にだけ出す。次の会話の相手には、画面の下の `話す` の案内だけ。
            // 板を出している間に、その人が次の会話を始められる相手に替わる事もある（主が行き先に着いた時）
            if (!Divable(shown))
            {
                if (panel.Showing) panel.Hide();
                if (hud != null) hud.SetPromptLow(HudView.Prompt(TalkLabel));
                return;
            }
            if (fresh || !panel.Showing) panel.Show(shown, entry.row, Row(Target(shown)), Waiting(Target(shown)));
            panel.Grow(chain.CutSize);
            Guide();
        }

        /// <summary>
        /// 歩ける間、次に話す所と潜れる人にピンを立てる（<see cref="DivePins"/>）。歩いた後の目の向きで置くので <see cref="LateUpdate"/> から呼ぶ。
        ///
        /// **次に何をすればよいかを、いつも画面に出しておく。** 次の会話の相手は1人に決まっていて、〔区切り〕の後の会話は
        /// 行き先まで歩かないと始まらない。ピンが無いと、誰を見ても何も出ない時に、待つのか歩くのかが分からない。
        /// 次の会話が行き先まで歩いてから始まる物で、まだ着いていなければ行き先に立てる（最初の会話を相手のそばで始める記憶では相手に立てる）。
        /// 着いていれば相手の頭の上に立て、相手がまだ歩いている間は薄くする。`話す` の案内を出している相手には立てない。
        /// 15 秒待って次の相手に板が出た時は、立てたままにする（板の上へ上げる）。潜れる人の小さいピンは、板を出している人には立てない。
        /// 出ている板と画面の下の案内の字に重なるピンは、潜れる人のピンなら出さず、次に話す所のピンならその上へ上げる
        /// （<see cref="DivePins.Covered"/>、<see cref="DivePins.Raise"/>）。
        /// 潜れる人には小さいピンを立てる。会話が残っている間は薄くして、次に話す所のピンだけを目立たせる
        /// （次の会話を始めないまま <see cref="diveAfter"/> 秒歩いた後は、濃くする）。会話を全部終えた後は、見える人のみなに立つ。
        /// 照合の結果が出るまでは薄く、結果が出たら、照合の進む人（<see cref="DiveChain.Toward"/>）のピンだけを大きくする。
        ///
        /// 会話の間、記憶の頭で名を呼ばれている間、リスト、渡る所、コンソール、切断の間は消す。
        /// 照合の結果が出た所と `切断` が押せるようになった所でも <see cref="PinRest"/> 秒消す。人の顔と右上の字から目が離れないようにする
        /// </summary>
        void Mark(float dt)
        {
            var open = ImplantConsole.IsOpen;
            if (!open) pinRest = Mathf.Max(0f, pinRest - dt);
            if (open || pinRest > 0f || cutting || chain == null || take == null || hud == null || lens == null
                || relist != null || breaking >= 0f || Talking || leading)
            {
                if (pins != null) pins.Hide();
                return;
            }
            if (pins == null) pins = DivePins.Make(hud.transform);
            spots.Clear();
            var next = Partner(done);
            // 次に話す所のピンを頭の上に立てた人。行き先に立てた時と、立てなかった時は null
            Transform led = null;
            Vector3 stop;
            if (next != null && Heading(out stop))
                spots.Add(new DivePins.Spot { at = Way(stop) + Vector3.up * stopPin, lead = true });
            // 次の相手に `話す` の案内が出ていれば、案内が次にする事を伝えるので立てない。15 秒待って出た板なら立てたままにする。
            // 板だけになると、会話の残っている相手なのに潜るしか無いように見える
            // すぐそばに居て画面に映っていない相手（AtHand）なら、案内が出ていても居る向きを指しておく
            else if (next != null && (next != shown || !Talkable(next) || !OnScreen(next)))
            {
                led = next;
                // まだ話せない相手のピンは薄くする。着いているのに話せない時と、次の会話をまだ始めさせない間（Holding）
                var held = came == done || Holding(next);
                spots.Add(new DivePins.Spot { at = Guide(next), lead = true, faint = held && !Talkable(next) });
            }
            // 照合の結果が出るまでは薄いまま。結果を待たずに潜ると、その記憶の人は照合した数に入らない
            var early = next != null ? waited < diveAfter : !match.Told && !chain.CanCut;
            var people = take.People;
            for (var i = 0; i < people.Length; i++)
            {
                var who = people[i];
                if (who == null || who == shown || who == led || !who.gameObject.activeInHierarchy || !Divable(who)) continue;
                var pull = !early && next == null && toward >= 0 && Target(who) == toward;
                spots.Add(new DivePins.Spot { at = pull ? Guide(who) : Above(who), faint = early, pull = pull });
            }
            pins.Show(lens, spots, CaptionBox(caption), panel != null ? panel.Box : new Rect(), CaptionBox(hud.PromptShown));
        }

        /// <summary>行き先 stop が上の階なら、そこへ上がる階段の次の曲がり角（<see cref="DiveWay"/>）。同じ階なら stop のまま。ワールド</summary>
        Vector3 Way(Vector3 stop)
        {
            var foot = player.transform.position - Vector3.up * lift;
            if (place == null) return DiveWay.Toward(entry.place, foot, stop);
            return place.TransformPoint(DiveWay.Toward(entry.place, place.InverseTransformPoint(foot), place.InverseTransformPoint(stop)));
        }

        /// <summary>
        /// その人の所へ向かわせるピンの先。ふだんは頭の上。台所の家で、間に戸口か階段があれば、そこを先に指す。
        /// 見えているかどうかでは替えない。手すりの隙間や戸口の枠のそばで見え隠れするたびに、ピンが二か所を行き来する。
        /// 壁の向こうの頭を指すと、まっすぐ従った時に戸口の端で止まる（記憶 6 の廊下のダニエル、2026-12-27 の再生の評価）
        /// </summary>
        Vector3 Guide(Transform who)
        {
            if (entry.place != DiveIds.Kitchen) return Above(who);
            var way = Way(who.position);
            return (way - who.position).sqrMagnitude < 0.01f ? Above(who) : way + Vector3.up * stopPin;
        }

        /// <summary>その人のピンの先が指す所。顔の少し上</summary>
        Vector3 Above(Transform who)
        {
            Vector3 face, chest, hips;
            Aims(who, out face, out chest, out hips);
            return face + Vector3.up * headPin;
        }

        /// <summary>
        /// 字が画面の上で占める四角。画面の割合。字が無ければ幅も高さも 0。右上の行の字と画面の下の案内の字に使う。
        /// 板は右上の行に掛けない（<see cref="HoloPanel.KeepOff"/>）。板が行に重なると、端末の緑どうしでどちらも読めない。
        /// ピンは案内の字に重ねない（<see cref="Mark"/>）
        /// </summary>
        public static Rect CaptionBox(TMP_Text text)
        {
            if (text == null || string.IsNullOrEmpty(text.text) || text.canvas == null) return new Rect();
            var bounds = text.textBounds;
            if (bounds.size.x <= 0f || bounds.size.y <= 0f) return new Rect();
            var root = (RectTransform)text.canvas.rootCanvas.transform;
            var whole = root.rect;
            if (whole.width <= 0f || whole.height <= 0f) return new Rect();
            var min = root.InverseTransformPoint(text.transform.TransformPoint(bounds.min));
            var max = root.InverseTransformPoint(text.transform.TransformPoint(bounds.max));
            return Rect.MinMaxRect((min.x - whole.xMin) / whole.width, (min.y - whole.yMin) / whole.height,
                (max.x - whole.xMin) / whole.width, (max.y - whole.yMin) / whole.height);
        }

        /// <summary>
        /// その人の脇に板を出してよいか（<see cref="DiveEntry.MayDive"/>）。会話の相手なら、その人との会話が済んだあと。
        /// 会話を持たない人なら、この記憶の会話が全部済んだあと。
        /// 次の会話を始めないまま <see cref="diveAfter"/> 秒歩いた後は、会話が残っていても出す。
        /// 読んでいない会話が残っている記憶では、聞いた会話は行を流し終えてから済んだと数える（<see cref="Done"/>）。
        /// 流している間に板を出すと、読んでいない会話を残したまま E で潜れる。
        /// 全部の会話が済んだ記憶では、流している間も板を出す
        /// </summary>
        bool Divable(Transform who)
        {
            var settled = DiveEntry.AllDone(talks, done) ? done : Done;
            return who != null && DiveEntry.MayDive(talks, settled, Named(who), came == done, waited >= diveAfter);
        }

        /// <summary>
        /// その人と次の会話を始められるか。会話は並びの順にしか始められない。
        /// 〔区切り〕の後の会話は、行き先まで来てから（<see cref="Arrived"/>）
        /// </summary>
        bool Talkable(Transform who)
        {
            return who != null && DiveEntry.CanTalk(talks, done, Named(who)) && Arrived(who);
        }

        /// <summary>その人の名前。毎フレーム何度も読むので、記憶ごとに一度だけ読んで持つ</summary>
        string Named(Transform who)
        {
            string name;
            if (!names.TryGetValue(who, out name)) names[who] = name = who.name;
            return name;
        }

        /// <summary>
        /// 目を留める甲斐のある人か。板が出るか、`話す` の案内が出るか。
        /// どちらでもない人（まだ順の来ない会話の相手、会話が残っているあいだの会話を持たない人）は
        /// 狙いに入れない。入れると、その人が次の相手より中央に来ただけで何も出なくなる
        /// </summary>
        bool Offers(Transform who)
        {
            return Divable(who) || Talkable(who);
        }

        /// <summary>
        /// 渡り歩いた分だけ目を疲れさせ、画面の角を白く曇らせる。
        ///
        /// **`切断` が押せるようになるまでは素のまま。** 借りた目の出来を早くから出すと、
        /// 何を見ればよいのか分からない。<see cref="DiveChain.Past"/> は
        /// `切断` が押せるようになるまで 0 で、そこから先で上がる。帰る口が開いてもなお
        /// 潜り続けたぶんだけ目が利かなくなる。
        ///
        /// 角の白い膜だけは最初から出しておく。あれは目の出来ではなく、
        /// 他人の記憶の中にいること自体の見え方だから
        /// </summary>
        void Wear()
        {
            Strain();
            if (hud != null) hud.SetHaze(1f);
            Veiling();
        }

        /// <summary>いまの目の疲れ（<see cref="Strained"/>）を体へ渡す</summary>
        void Strain()
        {
            if (body != null) body.Strain = Strained(chain.Past, clearing, talkStrain);
        }

        /// <summary>
        /// 体へ渡す目の疲れ。渡り歩いた分 past を、会話の間（clearing が 1）は ceiling までに抑える。
        /// 疲れが出きると（1）年寄りの目は 1.6 m 先からぼけ始めて、向かい合って話す相手の顔が溶ける
        /// </summary>
        public static float Strained(float past, float clearing, float ceiling)
        {
            return Mathf.Min(past, Mathf.Lerp(1f, ceiling, Mathf.Clamp01(clearing)));
        }

        /// <summary>
        /// 会話の間、話している相手の顔のまわりだけ眩暈のぼかしと二重像を薄めて、目の疲れのぼやけを相手の顔より遠くへ下げる。
        ///
        /// 眩暈が深い所では、画面の全体に掛かるぼかしと二重像で相手の口も表情も読めなくなる。疲れは円の外のぼかしと二重像、
        /// 画面の漂い、角の白い膜（<see cref="Veiling"/>）で見せる。円は、行を話している人が画面の内にいればその顔に、
        /// いなければ目を向けている先に合わせる。記憶の頭で声の主へ目を向けている間も同じに合わせる。
        /// 話し手が替わった時は <see cref="clearShift"/> 秒で円を次の顔へ移す
        /// </summary>
        void Clarify(float dt)
        {
            if (daze == null || lens == null) return;
            Vector3 view;
            var on = Focal(out view);
            var was = clearing;
            clearing = Mathf.MoveTowards(clearing, on != null ? 1f : 0f, dt / Mathf.Max(1e-3f, on != null ? clearIn : clearOut));
            if (on != null)
            {
                var at = new Vector2(view.x, view.y);
                if (was <= 0f) shifting = 0f;
                else if (on != clearOn) { shiftFrom = clearAt; shifting = 1f; }
                clearOn = on;
                shifting = Mathf.MoveTowards(shifting, 0f, dt / Mathf.Max(1e-3f, clearShift));
                clearAt = Vector2.Lerp(at, shiftFrom, Mathf.SmoothStep(0f, 1f, shifting));
                clearSize = clearRadius * Mathf.Min(1f, DazeVolume.Apparent(1f, view.z, lens.fieldOfView));
            }
            daze.Focus(clearAt, clearSize, lens.aspect, clearing * clearMost);
            if (!Mathf.Approximately(was, clearing)) Strain();
        }

        /// <summary>
        /// 円を合わせる物と、その画面の上の所（xy は画面の割合、z は目からの奥行き）。会話と、記憶の頭で声の主へ目を向けている間だけ返す。
        /// 目の後ろにある時と、その間でない時は null
        /// </summary>
        Transform Focal(out Vector3 view)
        {
            view = default(Vector3);
            if (!Talking && !leading) return null;
            if (talker != null && talkerFace != null)
            {
                view = lens.WorldToViewportPoint(talkerFace.position + talkerOffset);
                if (view.z > 0f && view.x >= 0f && view.x <= 1f && view.y >= 0f && view.y <= 1f) return talkerFace;
            }
            if (attending == null || attendAim == null) return null;
            view = lens.WorldToViewportPoint(attendAim.position + attendOffset);
            return view.z > 0f ? attendAim : null;
        }

        /// <summary>板と、画面の下の案内をまとめて下げる</summary>
        void Drop()
        {
            shown = null;
            aimed = null;
            dwell = 0f;
            if (panel != null) panel.Hide();
            if (hud != null) hud.SetPrompt(null);
        }

        /// <summary>
        /// 一度出た板と案内を残してよいか。消してよいかは、これだけで決める
        /// </summary>
        bool OnScreen(Transform who)
        {
            return Framed(who, edgeMargin);
        }

        /// <summary>その人が画面に映っているか（<see cref="Held"/>）。画面の縁から margin だけ外へ出るまでは映っていることにする</summary>
        bool Framed(Transform who, float margin)
        {
            if (who == null || !who.gameObject.activeInHierarchy) return false;
            if (lens == null) return true;
            return Held(lens, player.Eye, who, margin, player.PitchDown, watchAngle);
        }

        /// <summary>
        /// その人の板と案内を残してよいか。顔・胸・腰のどれかが画面に映っている間は残す。
        /// 端でふつりと消えないように、画面の縁から margin だけ外へ出るまでは映っていることにする。
        ///
        /// **目を留めたことになる角（within）の内側にいる間も残す。** 手をつないだ子どもは主のすぐ脇に付くので、
        /// いちばん下まで見下ろしても顔・胸・腰が画面の下へ外れる。拾う側（<see cref="Nearest"/>）は見下ろせる限り（down）で
        /// 測った角で拾うので、映っているかだけで消すと、拾った次のフレームに消えて、`話す` が半秒ごとに 1 フレームしか出ない
        /// </summary>
        public static bool Held(Camera lens, Transform eye, Transform who, float margin, float down, float within)
        {
            Vector3 face, chest, hips;
            Aims(who, out face, out chest, out hips);
            if (InView(lens, face, margin) || InView(lens, chest, margin) || InView(lens, hips, margin)) return true;
            return eye != null && Apart(eye, who, down) < within;
        }

        static bool InView(Camera lens, Vector3 point, float margin)
        {
            var at = lens.WorldToViewportPoint(point);
            if (at.z <= 0f) return false;
            return at.x >= -margin && at.x <= 1f + margin
                && at.y >= -margin && at.y <= 1f + margin;
        }

        /// <summary>顔の真ん中。頭の骨（首の付け根寄りにある）からこれだけ上。m</summary>
        const float FaceAbove = 0.07f;

        /// <summary>
        /// その人の顔・胸・腰。目を留めたかを測る所と、見えているかの光線を撃つ所。
        ///
        /// **骨から取る。** 足元から決まった高さ（1.2 m）や、体の広がり（骨つきのレンダラーの広がりは腰の骨に付いて回る）で
        /// 測っていた頃は、形を据えた人の顔が測る所から外れた。記憶 0 の母は三階の手すりから身を乗り出していて、
        /// 顔は足元の 1.2 m 上より手すりの外へ 0.4 m 出ている。三階のデッキで母のそばまで行くと、母の顔を見ても
        /// 測る所から 12 度より外れ、`話す` が出なかった（2026-09-27）。
        /// 骨の無い人（Humanoid でない）は、体の広がりから取る
        /// </summary>
        public static void Aims(Transform who, out Vector3 face, out Vector3 chest, out Vector3 hips)
        {
            var an = who.GetComponentInChildren<Animator>();
            if (an != null && an.isHuman)
            {
                var head = an.GetBoneTransform(HumanBodyBones.Head);
                var upper = an.GetBoneTransform(HumanBodyBones.UpperChest);
                if (upper == null) upper = an.GetBoneTransform(HumanBodyBones.Chest);
                if (upper == null) upper = an.GetBoneTransform(HumanBodyBones.Spine);
                var pelvis = an.GetBoneTransform(HumanBodyBones.Hips);
                if (head != null && upper != null && pelvis != null)
                {
                    face = head.position + Vector3.up * FaceAbove;
                    chest = upper.position;
                    hips = pelvis.position;
                    return;
                }
            }
            Body(who, out face, out chest);
            hips = who.position + Vector3.up * 0.9f;
        }

        /// <summary>
        /// 目の中央にいちばん近い人。誰も角の内側にいなければ null。すぐそばの次の会話の相手（<see cref="AtHand"/>）がいれば、その人を先にする。
        ///
        /// **次の会話の相手は、画面に映っていれば角の外でも拾う。** 話せる相手は一つの記憶にいつも1人なので、映っていれば誰と話すのかは決まる。
        /// 中央の狭い角に留めた時だけ `話す` が出る形は、いつ話しかけられるのかが読めなかった（オーナーの差し戻し）。
        /// 潜れる人の板は、角の内側に留めた時だけ出す。人の多い記憶で、見回すたびに板が行き来しないようにする
        ///
        /// **いま板が出ている人より中央に近い人しか返さない。** 二人が並んで立つ記憶で、
        /// 首を少し振るたびに板が行き来すると、どちらの脇に出ているのか読めなくなる。
        ///
        /// **壁の向こうの人は返さない。** 目の向きとの角度だけで拾っていた頃は、
        /// 廊下の壁越しに隣の部屋の人まで狙えた（設計書 7 節）。<see cref="Visible"/> を見る
        /// </summary>
        Transform Nearest()
        {
            var eye = player.Eye;
            if (eye == null || take == null) return null;
            // すぐそばに来た次の会話の相手を、奥に居る人の板より先にする。話し終えた相手は目の真ん中に残るので、角だけで選ぶと、
            // 会話が残っているのに潜る板だけが出る（記憶 12 でリンダが脇に来た時の、奥のマーク）。
            // 板を待つ秒（diveAfter）が過ぎた後は角で選ぶ。脇の相手と話さずに、奥の人へ潜ることもできる
            var next = Partner(done);
            if (waited < diveAfter && AtHand(next) && Visible(next)) return next;
            Transform best = null;
            var closest = shown != null ? Apart(eye, shown, player.PitchDown) : float.MaxValue;
            var people = take.People;
            for (var i = 0; i < people.Length; i++)
            {
                var who = people[i];
                if (who == null || !who.gameObject.activeInHierarchy) continue;
                if (!Offers(who)) continue;
                var apart = Apart(eye, who, player.PitchDown);
                if (apart >= closest) continue;
                if (apart >= watchAngle && !(Talkable(who) && Framed(who, 0f)) && !AtHand(who)) continue;
                // 光線は、ここまで残った人にだけ撃つ
                if (!Visible(who)) continue;
                closest = apart;
                best = who;
            }
            return best;
        }

        /// <summary>
        /// 次の会話の相手が、手の届く所（<see cref="NearRadius"/>）に立ち止まっているか。画面に映っていなくても `話す` を出す。
        /// 手をつないで脇を歩く人は数えない。歩いている間ずっと案内が出たままになる
        /// </summary>
        bool AtHand(Transform who)
        {
            return who != null && Talkable(who) && !Led(who) && Beside(player.transform.position, who.position, NearRadius, reachHigh);
        }

        /// <summary>
        /// 目からその人が見えているか。頭と胸のどちらかへ遮る物無しに届けば見えている。
        /// 片方だけにすると、腰の高さの手すりや、頭の高さの垂れ壁の下から覗く人を落とす
        /// </summary>
        bool Visible(Transform who)
        {
            var eye = player.Eye;
            if (eye == null || who == null) return true;
            Vector3 face, chest, hips;
            Aims(who, out face, out chest, out hips);
            return (Blocking(eye.position, face, who) == null && !Behind(eye.position, face, who))
                || (Blocking(eye.position, chest, who) == null && !Behind(eye.position, chest, who));
        }

        /// <summary>人の体を遮る筒の太さ。m。肩の幅の半分より細くして、腕の脇から覗く奥の人は落とさない</summary>
        public const float BodyRadius = 0.14f;

        /// <summary>
        /// 目から to までの間に、ほかの人の体が立っているか（設計書 3.2 節の 6）。人は当たりを持たないので、
        /// 体を腰から顔までの筒と見て測る。記憶 16 で夫の胸に奥の人の板が出ていたのは、夫の体を光線が抜けていたから
        /// </summary>
        bool Behind(Vector3 from, Vector3 to, Transform who)
        {
            if (take == null) return false;
            var people = take.People;
            for (var i = 0; i < people.Length; i++)
            {
                var other = people[i];
                if (other == null || other == who || !other.gameObject.activeInHierarchy) continue;
                Vector3 face, chest, hips;
                Aims(other, out face, out chest, out hips);
                if (Crosses(from, to, hips, face, BodyRadius)) return true;
            }
            return false;
        }

        /// <summary>
        /// 線分 from→to が、a→b を芯とする太さ radius の筒を、to の手前で通るか。
        /// 芯どうしのいちばん近い所の隔たりで見る。to のすぐそば（終わりの 5%）は数えない（相手の脇に立つ人の肩で、相手自身を落とさない）
        /// </summary>
        public static bool Crosses(Vector3 from, Vector3 to, Vector3 a, Vector3 b, float radius)
        {
            var d1 = to - from;
            var d2 = b - a;
            var r = from - a;
            var aa = Vector3.Dot(d1, d1);
            var ee = Vector3.Dot(d2, d2);
            if (aa < 1e-6f) return false;
            var f = Vector3.Dot(d2, r);
            float s, t;
            if (ee < 1e-6f)
            {
                t = 0f;
                s = Mathf.Clamp01(-Vector3.Dot(d1, r) / aa);
            }
            else
            {
                var c = Vector3.Dot(d1, r);
                var bb = Vector3.Dot(d1, d2);
                var den = aa * ee - bb * bb;
                s = den > 1e-8f ? Mathf.Clamp01((bb * f - c * ee) / den) : 0f;
                t = (bb * s + f) / ee;
                if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / aa); }
                else if (t > 1f) { t = 1f; s = Mathf.Clamp01((bb - c) / aa); }
            }
            if (s <= 0f || s >= 0.95f) return false;
            var gap = (from + d1 * s) - (a + d2 * t);
            return gap.sqrMagnitude < radius * radius;
        }

        /// <summary>
        /// 目の中央から、その人の顔・胸・腰のうちいちばん近い所までの角。度。
        /// 顔だけで測ると、そばに立つ子どもの目（1.0 m）から大人の顔は見上げないと入らない。胸や腰を見ていても留めたことにする
        /// </summary>
        static float Apart(Transform eye, Transform who, float down)
        {
            Vector3 face, chest, hips;
            Aims(who, out face, out chest, out hips);
            var least = 180f;
            least = Mathf.Min(least, Angle(eye, face, down));
            least = Mathf.Min(least, Angle(eye, chest, down));
            least = Mathf.Min(least, Angle(eye, hips, down));
            return least;
        }

        static float Angle(Transform eye, Vector3 at, float down)
        {
            var toward = at - eye.position;
            if (toward.sqrMagnitude < 1e-4f) return 180f;
            return Vector3.Angle(eye.forward, Within(toward, down));
        }

        /// <summary>
        /// 向き toward を、下を向ける限り down（度）より下へは行かないように持ち上げる。
        /// すぐ足元の子どもの顔は、大人の目からは見下ろせる限りより下にある。そのまま測ると、
        /// いちばん下まで見下ろしても目を留めたことにならず、半歩下がるまで `話す` も板も出ない
        /// </summary>
        public static Vector3 Within(Vector3 toward, float down)
        {
            var flat = new Vector3(toward.x, 0f, toward.z);
            var across = flat.magnitude;
            if (across < 1e-3f) return toward;
            var lowest = -Mathf.Tan(Mathf.Clamp(down, 0f, 89f) * Mathf.Deg2Rad) * across;
            return toward.y < lowest ? new Vector3(toward.x, lowest, toward.z) : toward;
        }

        /// <summary>
        /// 話す相手の顔を追うための、付いていく物とそこからのずれ。頭の骨があればそれ（顔はその少し上）、
        /// 無ければ人の根と、根から見た顔の高さ
        /// </summary>
        static Transform FaceAnchor(Transform who, out Vector3 offset)
        {
            var an = who.GetComponentInChildren<Animator>();
            var head = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head != null)
            {
                offset = Vector3.up * FaceAbove;
                return head;
            }
            Vector3 face, chest, hips;
            Aims(who, out face, out chest, out hips);
            offset = face - who.position;
            return who;
        }

        /// <summary>
        /// from から to までを遮る物。無ければ null。
        ///
        /// 除くのは、相手自身・プレイヤーの <see cref="CharacterController"/>・トリガー・
        /// 絵を持たない当たり（地面の端の見えない仕切りや、台や机の見立ての箱）。
        /// 見えない物は目を遮らない。当たりを持たない家具も遮らないが、それでよい。
        ///
        /// **行きと帰りの二度撃つ。** 壁の当たりは面を焼いた mesh なので、裏から撃つと
        /// 抜けてしまう。どちら向きに張った面でも、どちらかの向きで当たる
        /// </summary>
        Collider Blocking(Vector3 from, Vector3 to, Transform who)
        {
            var hit = Blocking1(from, to, who);
            return hit != null ? hit : Blocking1(to, from, who);
        }

        Collider Blocking1(Vector3 from, Vector3 to, Transform who)
        {
            var toward = to - from;
            var far = toward.magnitude;
            if (far < 1e-3f) return null;
            var n = Physics.RaycastNonAlloc(from, toward / far, hits, far,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.isTrigger) continue;
                if (c == hull) continue;
                if (who != null && c.transform.IsChildOf(who)) continue;
                if (c.GetComponent<Renderer>() == null) continue;
                return c;
            }
            return null;
        }

        /// <summary>
        /// 骨の無い人の頭と胸。体の大きさで測る。背丈は模型と縮尺でまちまちで、
        /// 高さを決め打ちにすると、子どもでは頭の上の何も無い所を狙うことになる。
        /// 骨のある人は骨から取る（<see cref="Aims"/>）
        /// </summary>
        static void Body(Transform who, out Vector3 head, out Vector3 chest)
        {
            var shape = who.GetComponentInChildren<Renderer>();
            if (shape == null)
            {
                head = who.position + Vector3.up * 1.2f;
                chest = who.position + Vector3.up * 0.9f;
                return;
            }
            var box = shape.bounds;
            head = new Vector3(box.center.x, box.max.y - box.size.y * 0.08f, box.center.z);
            chest = new Vector3(box.center.x, box.min.y + box.size.y * 0.70f, box.center.z);
        }

        // ---- 画面の下の案内 --------------------------------------------------

        /// <summary>案内の鍵の後ろに続く、潜る先の言い方</summary>
        const string DiveLabel = "この人の記憶へ潜る";

        /// <summary>もう頭を借りた人の板での言い方。同じ記憶が頭から流れると先に分かる</summary>
        const string AgainLabel = "この人の記憶へもう一度潜る";

        /// <summary>行き止まりの時の板での言い方。E でリストが開く。場面 3 のモニターの対象の名と同じ言葉</summary>
        public const string ListLabel = "リストを見る";

        /// <summary>次の会話の相手に目を留めたときの、案内の鍵の後ろに続く言い方</summary>
        const string TalkLabel = "話す";

        /// <summary>選んでいない方に付ける余白。<see cref="Choice.Cursor"/> と同じ幅</summary>
        const string Blank = "　　";

        /// <summary>
        /// 上下とホイールで選べることを言い添える。<see cref="Choice"/> の二択は左右で動かすので、
        /// 印だけ倣っても軸までは伝わらない
        /// </summary>
        public const string Axis = "（↑↓ かホイールで選ぶ）";

        /// <summary>
        /// 板が出ているあいだ、画面の下に案内（`E/(左クリック)　○○`、<see cref="HudView.Prompt"/>）を出す。
        ///
        /// **潜るのはプレイヤーが決めることだと、この一行で伝える。** 板の二行目だけでは
        /// 「自分が選んでいるのかどうか分からない」と差し戻された。調べられるものに
        /// 近づくと案内が出るのは場面 1・2・3・8 で通した決まりなので、
        /// 同じ場所・同じ書式に載せる。
        ///
        /// 会話の `話す` は <see cref="Watch"/> が出す。話しているあいだは案内を出さない。
        /// 場面 1・2・3・8 と同じく、帯の右下の送りの印が「E で送る」の合図になる
        ///
        /// 案内は字幕の帯のすぐ上まで下げて出す（<see cref="HudView.SetPromptLow"/>）。話す相手も潜る相手も画面の真ん中に居るので、
        /// ふだんの高さでは字が口に重なる
        /// </summary>
        void Guide()
        {
            if (hud == null || panel == null || chain == null) return;
            var label = stranded ? ListLabel : chain.Visited(Target(shown)) ? AgainLabel : DiveLabel;
            if (!chain.CanCut) { hud.SetPromptLow(HudView.Prompt(label)); return; }
            var dive = (panel.Index == 0 ? Choice.Cursor : Blank) + label;
            var cut = (panel.Index == 1 ? Choice.Cursor : Blank) + HoloPanel.Cut;
            hud.SetPromptLow(HudView.Prompt(dive + Blank + cut + "　" + Axis));
        }

        /// <summary>その人が見える人（entry.seen）の何番目か。居なければ -1</summary>
        int Index(Transform who)
        {
            if (who == null) return -1;
            var seen = entry.seen;
            if (seen == null) return -1;
            var name = Named(who);
            for (var i = 0; i < seen.Length; i++)
                if (seen[i].name == name) return i;
            return -1;
        }

        /// <summary>その人の飛び先。一覧に無ければ -1</summary>
        int Target(Transform who)
        {
            var i = Index(who);
            return i < 0 ? -1 : entry.seen[i].target;
        }

        /// <summary>一覧の i 番の行。範囲の外なら空</summary>
        string Row(int i)
        {
            return roster != null && i >= 0 && i < roster.Count ? roster[i].row : "";
        }

        // ---- 選ぶ ------------------------------------------------------------

        /// <summary>
        /// 板が出ているあいだの入力。上下の矢印かホイールで `潜る` と `切断` を選び、E か左クリックで決める。
        /// 人は視線で選ぶので、SceneFlow の二択と違ってカーソルは出さない。
        ///
        /// **左右（<see cref="PlayerController.ChoiceStep"/>）は使わない。**
        /// あれは Move の x をそのまま読むので、記憶の中を歩くようになった今は
        /// 横へ一歩動くたびに選びが入れ替わる。設計書 3 節の「上下（マウスの車輪、
        /// または矢印）」がそのまま <see cref="PlayerController.LogStep"/> にあるので、そちらを読む。
        ///
        /// 左クリックは E と同じ調べる操作（<see cref="PlayerController.InteractPressed"/>）で来る。
        /// 一度の押しは、話している間なら送り（<see cref="Converse"/>）、`話す` の案内の相手なら話し始め、
        /// 板が出ていれば決める、のどれか一つにしか使わない（<see cref="Step"/>）
        ///
        /// 板ではなく `話す` の案内を出している相手なら、E で会話を始める。
        /// どちらも出ていなければ E は何もしない
        /// </summary>
        void Choose(bool press)
        {
            if (panel == null || shown == null) return;
            if (!Divable(shown))
            {
                if (press && Talkable(shown)) Begin(shown);
                return;
            }
            var pick = Pick(panel.Index, player.LogStep, ref lastStep);
            if (pick != panel.Index)
            {
                panel.Select(pick);
                // 案内は Watch が毎フレーム出しているが、選んだ手応えを一フレーム遅らせない
                Guide();
            }
            if (!press) return;
            if (panel.Index == 1 && chain.CanCut) { Cut(); return; }
            if (stranded) { OpenList(); return; }
            var target = Target(shown);
            if (target < 0) return;
            if (match.Running) Break(target);
            else Leave(target);
        }

        // ---- 行き止まりのリスト ------------------------------------------------

        /// <summary>記憶ごとの、見える人の飛び先。一覧の並びのまま</summary>
        public static int[][] Links(DiveRoster roster)
        {
            var all = new int[roster != null ? roster.Count : 0][];
            for (var i = 0; i < all.Length; i++)
            {
                var seen = roster[i].seen;
                all[i] = new int[seen != null ? seen.Length : 0];
                for (var k = 0; k < all[i].Length; k++) all[i][k] = seen[k].target;
            }
            return all;
        }

        /// <summary>行き止まりで開くリストの行。場面 3 のモニターの列（<see cref="DiveIds.Listed"/>）と同じ 6 人で、右上の行と同じ字</summary>
        public static string[] ListRows(DiveRoster roster)
        {
            var rows = new string[DiveIds.Listed.Length];
            for (var i = 0; i < rows.Length; i++) rows[i] = roster[DiveIds.Listed[i]].row;
            return rows;
        }

        /// <summary>
        /// 行き止まりで開くリストの行の後ろに小さく出す字（<see cref="DivePeople.RowNote"/>）。<see cref="ListRows"/> と同じ並び。
        /// もう頭を借りた人の行には印（<see cref="DivePeople.Been"/>）。その人の記憶を通って先へ行けるので、印の付いた行も選べる。
        /// まだ照合していない人の居る記憶の行には「未照合　N人」。people はもう照合した人（<see cref="DiveChain.Checked"/>）
        /// </summary>
        public static string[] ListNotes(DiveChain chain, int[][] links, System.Collections.Generic.ICollection<int> people)
        {
            var notes = new string[DiveIds.Listed.Length];
            for (var i = 0; i < notes.Length; i++)
            {
                var at = DiveIds.Listed[i];
                notes[i] = DivePeople.RowNote(DiveChain.Fresh(at, links, people), chain != null && chain.Visited(at));
            }
            return notes;
        }

        /// <summary>
        /// 行き止まりのリストを開いた時に選んでおく行。その人の記憶から、まだ照合していない人の居る記憶までがいちばん近い行。
        /// 同じ近さなら上の行。people はもう照合した人（<see cref="DiveChain.Checked"/>）。どの行からも着けなければ一番上。
        /// E を続けて押しただけで、照合の増えない記憶へ戻らない
        /// </summary>
        public static int FirstNew(int[][] links, System.Collections.Generic.ICollection<int> people)
        {
            return Mathf.Max(0, DiveChain.Nearest(DiveIds.Listed, links, people));
        }

        /// <summary>
        /// 行き止まりの板で E を押した所。場面 3 の「潜る」と同じ問いを出す。初めに選んでおくのは、照合していない人の居る記憶へいちばん近い行（<see cref="FirstNew"/>）。板と案内は伏せる。
        /// 出している間はカーソルを出して、見回しと歩きを止める（<see cref="PlayerController.Pointing"/>）
        /// </summary>
        void OpenList()
        {
            // リストは選ぶまで閉じない。聞いた会話を流している途中なら、ここでやめる
            Skip();
            var people = Counted();
            relist = Choice.Rows(HoloPanel.Dive, ListRows(roster), ListNotes(chain, links, people));
            relist.Hover(FirstNew(links, people));
            relist.Hold(player.ChoiceRowStep);
            pointer.Reset();
            if (panel != null) panel.Hide();
            if (hud != null)
            {
                hud.SetPrompt(null);
                hud.SetChoice(relist);
            }
            player.Pointing = true;
        }

        /// <summary>
        /// リストを出している間。選び方は場面 3 と同じ（<see cref="SceneFlow"/>）。前後の入力か上下の矢印かホイールで行を選び、E で決めてその人の記憶へ渡る。
        /// マウスでは行に入ると選び、行の上で押して離すと決める
        /// </summary>
        void Relist(bool press)
        {
            relist.Tilt(player.ChoiceRowStep);
            if (hud != null)
            {
                if (pointer.Drive(relist, hud.ChoiceAt(player.Pointer), player.PointerPressed, player.PointerReleased)) press = true;
                hud.SetChoice(relist);
            }
            if (!press) return;
            var target = DiveIds.Listed[relist.Index];
            ConsoleLog.Picked(relist.Question, roster[target].row);
            CloseList();
            if (match.Running) Break(target);
            else Leave(target);
        }

        void CloseList()
        {
            if (relist == null) return;
            relist = null;
            pointer.Reset();
            if (hud != null) hud.SetChoice(null);
            if (player != null) player.Pointing = false;
        }

        /// <summary>
        /// 一覧の target 番の人へ渡って、その記憶を頭から流す。
        /// 照合した人の増えないまま続けて渡って `切断` が押せるようになった時（<see cref="DiveChain.Most"/>）は、渡った先の記憶の頭で知らせる
        /// </summary>
        void Leave(int target)
        {
            var shut = !chain.CanCut;
            chain.Hop(target);
            path.Add(chain.Current);
            StartCoroutine(Hop());
            Play(chain.Current);
            if (!shut || !chain.CanCut) return;
            Open();
            // 右上の字は Play がもう書いた。点滅の最初の点いた形へ書き直す
            Roll();
        }

        /// <summary>
        /// 上下の送り一段で、板の選びがどこへ移るか。logStep は <see cref="PlayerController.LogStep"/>
        /// （上の矢印・ホイールを奥へで 1、下の矢印・ホイールを手前へで -1）。上が `潜る`（0）、下が `切断`（1）。
        /// 送りが続けて来ても、動かすのは来はじめの一度だけ（last に前のフレームの送りを持つ）。
        /// 一刻みが数フレームに割れて届くホイールでも、一段ぶんしか動かない
        /// </summary>
        public static int Pick(int index, int logStep, ref int last)
        {
            var moved = logStep != 0 && logStep != last;
            last = logStep;
            if (!moved) return index;
            return logStep > 0 ? 0 : 1;
        }

        // ---- 切断 ------------------------------------------------------------

        /// <summary>
        /// ケーブルを抜く。`切断` が押せるようになってから渡った人数を場面 5 へ持ち越す（明けの眩暈の濃さになる）。
        /// 記憶の主の行は持ち越さない。主の行はここで消え、空の名を見せるのはこの終わりの一度だけにする
        /// </summary>
        void Cut()
        {
            if (cutting) return;
            cutting = true;
            // 聞いた会話を流している途中なら、帯を下げて残りの行をログへ残す
            Skip();
            // 右上に出ている結果の字を覚えておく。照合の途中で押すと、この後の中断で字が替わる
            parted = Result();
            Abandon();
            DiveHandoff.Hops = chain.Beyond;
            DiveHandoff.FromDive = true;
            DiveHandoff.KeepMatches(matched.Count, MatchedNames());
            // 曲は押した所で切る。自室の曲は場面 5 が頭から流す
            MusicBed.FadeOut(MusicBed.Snap);
            StartCoroutine(Cutting());
        }

        /// <summary>
        /// 押した所で音と絵を断ち切り、黒の上に右上の字だけを残す。字は一段ずつ消えて「利用者　『　　』」だけになり（<see cref="Parting"/>）、
        /// 音の無いまま <see cref="partHold"/> 秒置いてから場面 5 を読む
        /// </summary>
        IEnumerator Cutting()
        {
            if (panel != null) panel.Hide();
            // 抜けるあいだは歩きも見回しも受け付けない。視線はもう主のものではない
            player.CanMove = false;
            player.CanLook = false;
            if (hud != null)
            {
                hud.SetPrompt(null);
                hud.SetSubtitle(null);
            }
            // 断ち切る音は場面を読み替えても鳴り残る（場面 3 の潜る音と同じく、場面の外の音源で鳴らす）
            Linger(cutSound, cutVolume);
            if (ambience != null) ambience.Stop();
            if (ring != null) ring.Stop();
            if (body != null) body.Hush();
            // **最後のこまを左右に割る**（設計書 3 節の「縦の筋が入って左右へ割れる」、2026-12-14 の 3.2 節の 10）。
            // 案内と帯を下ろしたこまが、真ん中の縦の筋から左右へ開く。割れ目の奥は黒。右上の字は端末の字なので、割れずに黒の上へ残る
            Point(false);
            if (hud != null) StartCoroutine(hud.TearScreen(cutSeconds, caption));
            yield return Parting();
            // 借りた体の色味とぼやけ、角の白い膜は、自室が出る前に落とす
            if (body != null) body.Clear();
            if (hud != null) hud.SetHaze(0f);
            if (volume != null) volume.weight = 0f;
            if (!SceneExit.Continues(nextScene))
            {
                Debug.LogWarning("DiveDirector: 切断の行き先が空。黒いまま止まる", this);
                yield break;
            }
            SceneManager.LoadScene(SceneExit.Target(nextScene));
        }

        /// <summary>`切断` を押した後に右上の字を消す段の数（<see cref="DivePeople.Parting"/>）</summary>
        public const int PartSteps = 2;
        /// <summary>`切断` を押した時に利用者の行に出ていた結果の字（<see cref="Result"/>）</summary>
        string parted;

        /// <summary>
        /// `切断` を押した後の右上の字。<see cref="partStep"/> 秒ごとに一段ずつ消し（名の並びと利用者の行の後ろの字、記憶の主の行の順）、
        /// 「利用者　『　　』」とカーソルだけを <see cref="partHold"/> 秒残す。名の無いまま抜けた事を、ほかの字も絵も音も無い画で見せる。
        /// 消し終えた所でカーソルを出す。照合の結果が出てから消えていたカーソルが、名の空いたままの所へ戻る
        /// </summary>
        IEnumerator Parting()
        {
            for (var gone = 1; gone <= PartSteps; gone++)
            {
                yield return new WaitForSeconds(partStep);
                if (caption != null) caption.text = DivePeople.Parting(entry.row, seenNames, known[playing], Dived(), parted, Tally(), gone);
                Point(gone >= PartSteps);
            }
            yield return new WaitForSeconds(partHold);
        }

        // ---- 記憶する・思い出す（設計書 5 節） ------------------------------------

        public const string MemoryKey = "dive.chain";

        /// <summary>場面を読み替えても鳴り終えるまで残る音。鳴らし終えたら自分で消える</summary>
        static void Linger(AudioClip clip, float volume)
        {
            if (clip == null || !Application.isPlaying) return;
            var go = new GameObject("DiveCutSound");
            DontDestroyOnLoad(go);
            var a = go.AddComponent<AudioSource>();
            a.spatialBlend = 0f;
            a.PlayOneShot(clip, volume);
            Destroy(go, clip.length + 0.1f);
        }

        /// <summary>残す形。渡った道筋と、今いる記憶の進み</summary>
        [System.Serializable]
        public sealed class Memo
        {
            /// <summary>頭を借りた順の一覧。先頭は最初の一人。同じ人へ戻った時も並べる。最後が今いる記憶</summary>
            public int[] path = new int[0];
            /// <summary>記憶の頭からの秒</summary>
            public float clock;
            /// <summary>これまでに出した行数（<see cref="Spoken"/>）</summary>
            public int spoken;
            /// <summary>済んだ会話の数（<see cref="done"/>）。流している途中の聞いた会話も数える。その残りの行は spoken から先</summary>
            public int talked;
            /// <summary>聞いた会話を流して済ませた後で、次の会話をまだ始めていないか（<see cref="apart"/>）</summary>
            public bool apart;
            /// <summary>合図を持つ者が動き出した記憶の時計の秒。人ごと、まだなら負</summary>
            public float[] cued = new float[0];
            /// <summary>二本目の合図を数え始めた秒。人ごと、まだなら負</summary>
            public float[] cued2 = new float[0];
            /// <summary>cued・cued2 の並びの、動く物の名前（記憶の下の道筋。<see cref="Names"/>）。思い出した時はこれで合わせる</summary>
            public string[] names = new string[0];
            /// <summary>会話を全部終えた記憶（<see cref="finished"/>）。一覧の番号</summary>
            public int[] finished = new int[0];
            /// <summary>これまでに帯へ出した行の文（<see cref="DiveHeard.Lines"/>）</summary>
            public string[] heard = new string[0];
            /// <summary>記憶ごとの、名が分かった人（<see cref="DivePeople.Has"/>）。一覧の番号の並び</summary>
            public int[] known = new int[0];
            /// <summary>照合を終えた記憶（<see cref="matched"/>）。一覧の番号を終えた順に持つ</summary>
            public int[] matched = new int[0];
            /// <summary>照合の途中で別の人へ渡った記憶（<see cref="dropped"/>）。一覧の番号を渡った順に持つ</summary>
            public int[] dropped = new int[0];
            /// <summary>`切断` が押せるようになった時の渡った人数（<see cref="DiveChain.Opened"/>）。まだ押せなければ -1</summary>
            public int opened = -1;
            /// <summary>照合した人が増えないまま続けて渡った回数（<see cref="DiveChain.Barren"/>）</summary>
            public int barren;
        }

        /// <summary>movers の並びの名前。記憶の下の道筋（<see cref="Names"/>）</summary>
        string[] moverNames = new string[0];

        /// <summary>
        /// 動く物の名前。記憶（root）の下の道筋（「Doves/Pigeon3」）で、同じ道筋が二つあれば二つ目から「#1」を付ける。
        /// 記憶するは合図の秒をこの名前と並べて残し、思い出した時は名前で当てる（<see cref="Match"/>）
        /// </summary>
        public static string[] Names(Transform root, Mover[] all)
        {
            var names = new string[all.Length];
            var seen = new System.Collections.Generic.Dictionary<string, int>();
            for (var i = 0; i < all.Length; i++)
            {
                var path = "";
                for (var t = all[i] != null ? all[i].transform : null; t != null && t != root; t = t.parent)
                    path = path.Length == 0 ? t.name : t.name + "/" + path;
                int n;
                seen.TryGetValue(path, out n);
                seen[path] = n + 1;
                names[i] = n == 0 ? path : path + "#" + n;
            }
            return names;
        }

        /// <summary>
        /// 残した合図の秒 saved（名前 savedNames の並び）を、今の並び（名前 nowNames）の into へ名前で当てる。合わない物は触らない。
        ///
        /// **数が合わなくても捨てない。** 並びの番号で当てていた頃は、記憶を組み直して動く物の数が変わると（公園の記憶に鳩を足した、
        /// 2026-09-27）全部を捨て、残した時刻の所にいるはずの人が動き出す前の所へ戻った。
        /// 名前を持たない古い写しは、数が同じ時だけ並びのまま当てる
        /// </summary>
        public static void Match(string[] savedNames, float[] saved, string[] nowNames, float[] into)
        {
            if (saved == null || into == null) return;
            if (savedNames == null || savedNames.Length != saved.Length || nowNames == null || nowNames.Length != into.Length)
            {
                if (saved.Length == into.Length) System.Array.Copy(saved, into, into.Length);
                return;
            }
            var at = new System.Collections.Generic.Dictionary<string, int>();
            for (var i = 0; i < savedNames.Length; i++)
                if (savedNames[i] != null && !at.ContainsKey(savedNames[i])) at[savedNames[i]] = i;
            for (var j = 0; j < nowNames.Length; j++)
            {
                int i;
                if (nowNames[j] != null && at.TryGetValue(nowNames[j], out i)) into[j] = saved[i];
            }
        }

        /// <summary>頭を借りた順。最初の一人から、板で渡った先を足していく</summary>
        readonly System.Collections.Generic.List<int> path = new System.Collections.Generic.List<int>();
        /// <summary>直近の会話と会話の間の、立ち位置と向き。まだ一度も来ていなければ null</summary>
        SceneMemo keptPose;
        /// <summary>そのときの道筋と記憶の進み</summary>
        readonly Memo keptChain = new Memo();
        bool resumed;

        /// <summary>頭を借りた順（動作確認から読む）</summary>
        public System.Collections.Generic.IReadOnlyList<int> Path { get { return path; } }

        /// <summary>
        /// 道筋 trail を頭から辿り直した渡り歩き。先頭は最初の一人（場面 3 のリストで選んだ相手）、二つ目から板で渡った先。
        /// 同じ人へ戻っても人数は増えないので、`切断` の大きさも目の疲れも、渡った時と同じになる。
        /// into があれば、辿り直した順をそこへ書く
        /// </summary>
        public static DiveChain Retrace(int count, int span, int[] trail, System.Collections.Generic.List<int> into)
        {
            var c = new DiveChain(count, DiveIds.Listed, span, new System.Random(), trail != null && trail.Length > 0 ? trail[0] : -1);
            if (into != null)
            {
                into.Clear();
                into.Add(c.Current);
            }
            if (trail == null) return c;
            for (var k = 1; k < trail.Length; k++)
            {
                c.Follow(trail[k]);
                if (into != null) into.Add(c.Current);
            }
            return c;
        }

        /// <summary>
        /// いまが自由に動ける所か。会話と会話の間で、名を呼ぶ声を送る帯も、話している間も、切断の間も無い時。
        /// 板を出していても、`話す` の案内を出していても、歩けるので区切りにしてよい
        /// </summary>
        public bool Calm
        {
            get { return chain != null && take != null && !leading && !Talking && !cutting; }
        }

        /// <summary>自由に動けるフレームごとに、立ち位置と向き、道筋と記憶の進みを写す。配列は長さが同じなら使い回す</summary>
        void Keep()
        {
            if (!Calm) return;
            if (keptPose == null) keptPose = new SceneMemo();
            SceneMemory.Hold(player, keptPose);
            Write(keptChain);
        }

        /// <summary>いまの道筋と記憶の進みを into へ写す</summary>
        void Write(Memo into)
        {
            if (into.path == null || into.path.Length != path.Count) into.path = path.ToArray();
            into.clock = clock;
            into.spoken = spoken;
            into.talked = done;
            into.apart = apart;
            if (into.cued == null || into.cued.Length != cued.Length) into.cued = new float[cued.Length];
            System.Array.Copy(cued, into.cued, cued.Length);
            if (into.cued2 == null || into.cued2.Length != cued2.Length) into.cued2 = new float[cued2.Length];
            System.Array.Copy(cued2, into.cued2, cued2.Length);
            if (into.names == null || into.names.Length != moverNames.Length) into.names = new string[moverNames.Length];
            System.Array.Copy(moverNames, into.names, moverNames.Length);
            if (into.finished == null || into.finished.Length != finished.Count)
            {
                into.finished = new int[finished.Count];
                finished.CopyTo(into.finished);
            }
            // 読んだ行は増えるだけなので、数が同じなら中身も同じ
            if (into.heard == null || into.heard.Length != heard.Count) into.heard = heard.Lines();
            if (into.known == null || into.known.Length != known.Length) into.known = new int[known.Length];
            System.Array.Copy(known, into.known, known.Length);
            // 照合を終えた記憶は増えるだけなので数が同じなら中身も同じ
            if (into.matched == null || into.matched.Length != matched.Count) into.matched = matched.ToArray();
            // 途中で渡った記憶は照合を終えると外れるので、中身を比べる
            if (!Same(into.dropped, dropped)) into.dropped = dropped.ToArray();
            into.opened = chain != null ? chain.Opened : -1;
            into.barren = chain != null ? chain.Barren : 0;
        }

        /// <summary>残した並び kept が now と同じ中身か</summary>
        public static bool Same(int[] kept, System.Collections.Generic.List<int> now)
        {
            if (kept == null || kept.Length != now.Count) return false;
            for (var i = 0; i < kept.Length; i++)
                if (kept[i] != now[i]) return false;
            return true;
        }

        /// <summary>
        /// 残した番号の並び from を into へ戻す。0〜count-1 に無い番号、二度目の番号、without にある番号は捨てる
        /// </summary>
        public static void Refill(System.Collections.Generic.List<int> into, int[] from, int count, System.Collections.Generic.List<int> without = null)
        {
            into.Clear();
            if (from == null) return;
            foreach (var n in from)
                if (n >= 0 && n < count && !into.Contains(n) && (without == null || !without.Contains(n))) into.Add(n);
        }

        /// <summary>
        /// 記憶するが書く状態。いま自由に動けるならその場で取り、話している途中なら、その会話を始める前の写し。
        /// 場面に入ってからまだ一度も自由に動ける所へ来ていなければ（記憶の頭の名を呼ぶ声を送る前か、そのまま続けた最初の会話の途中）null（場面の頭を書く）
        /// </summary>
        public SceneMemo Kept()
        {
            if (Calm) Keep();
            if (keptPose == null) return null;
            var memo = new SceneMemo
            {
                at = keptPose.at,
                turn = keptPose.turn,
                headLimit = keptPose.headLimit,
                head = keptPose.head,
                pitch = keptPose.pitch,
                eye = keptPose.eye,
                moves = true,
                parts = new[] { new MemoPart(MemoryKey, JsonUtility.ToJson(keptChain)) },
            };
            return memo;
        }

        /// <summary>
        /// 思い出した時に当てる。シーンを読んだ直後、Start の前に呼ぶ（<see cref="SceneMemory.Resume"/>）。
        /// 道筋を頭から辿り直し（`切断` の大きさ・目の疲れ・眩暈が渡った人数に戻る）、今いる記憶を名を呼ぶ声を出さずに開き、
        /// 記憶の時計・出した行・済んだ会話・合図を当てて人と鳩をその時刻の所へ置き、残した立ち位置で歩ける形にする。
        /// 一行目（名を呼ぶ声）はもう出た扱い。黒から明けるのは Start
        /// </summary>
        public void Restore(SceneMemo memo)
        {
            if (memo == null || player == null || roster == null || roster.Count == 0) return;
            var data = memo.Part(MemoryKey);
            var m = string.IsNullOrEmpty(data) ? null : JsonUtility.FromJson<Memo>(data);
            if (m == null || m.path == null || m.path.Length == 0) return;
            resumed = true;
            if (hull == null) hull = player.GetComponent<CharacterController>();
            if (lens == null && player.Eye != null) lens = player.Eye.GetComponent<Camera>();
            Ready();
            links = Links(roster);
            chain = Retrace(roster.Count, cutAfter, m.path, path);
            finished.Clear();
            if (m.finished != null) foreach (var f in m.finished) finished.Add(f);
            heard.Restore(m.heard);
            known = new int[roster.Count];
            if (m.known != null) System.Array.Copy(m.known, known, Mathf.Min(m.known.Length, known.Length));
            Refill(matched, m.matched, roster.Count);
            // 照合を終えた記憶は、途中で渡った記憶に数えない
            Refill(dropped, m.dropped, roster.Count, matched);
            // `切断` の大きさは照合した人の数で、目の疲れと眩暈は押せるようになった時からの人数で戻る
            chain.Collated(Counted().Count, m.opened);
            chain.Reopen(m.opened, m.barren);
            Shut();
            turnDelay = 0f;
            Play(chain.Current, false);
            if (take == null) return;
            clock = Mathf.Max(0f, m.clock);
            spoken = Mathf.Max(0, m.spoken);
            done = Mathf.Clamp(m.talked, 0, talks.Length);
            // 聞いた会話を流している途中で残した写しは、済んだ会話の行がまだ出きっていない。残りの行を続きから流す。
            // 最後の会話を流している途中の写しは、会話を全部終えた記憶に数えてあっても（Close）、行が残っている。
            // 行を出し終えた記憶は、出た行の数が最後まで進んでいるので何も入らない
            for (var k = 0; k < done; k++) passing.Add(talks[k].lines, spoken);
            apart = m.apart;
            called = true;
            hushed = true;
            // 動く物は名前で合わせる。記憶を組み直して数が変わっても（鳩を足した、など）、合う物には当たる
            Match(m.names, m.cued, moverNames, cued);
            Match(m.names, m.cued2, moverNames, cued2);
            for (var g = 0; g < gestures.Length; g++)
                if (gestures[g] != null) gestures[g].Resume(spoken, clock);
            // 人を置く前に、主を残した立ち位置へ置く。主のそばへ寄る人（Gesture.Approach）は、最初に置いた時の主の所から寄る先を決める。
            // 行が残っていれば、会話はまだ終わっていない。会話の終わりを待って動く人を、ここで動かさない
            SceneMemory.Place(player, memo);
            player.Listening = passing.Flowing;
            Drift();
            // 座って始まる記憶で、もう歩き出した所なら立った目の高さから
            if (entry.standHeight > 0f)
            {
                var d = memo.at - startFoot;
                d.y = 0f;
                if (d.magnitude >= RiseAfter) rose = clock - RiseSeconds;
            }
            // 手すりから身を起こす母のような、動き出してから据えた形を解く人は、解き終えた形から
            foreach (var person in take.GetComponentsInChildren<PersonMotion>(true)) person.SkipLetGo();
            player.CanMove = true;
            keptPose = null;
            Keep();
        }
    }
}
