using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面 8 の演出。ガレージで乗り込ませ、以降は帯を順に送る。
    ///
    /// 帯が終わる条件は、その帯のきっかけの対象を調べて独白を送り切ったことだけ。
    /// 経過時間でも走行距離でも進まないので、調べなければいつまでも走っていられる。
    /// 段取りそのものは BandClock が持っていて、ここはそれを
    /// SceneFlow・HudView・DriveWorld に繋ぐだけにしてある。
    ///
    /// 黒へは切り替えで入り、明けるときだけフェードする。
    /// 場面 1 のドアを閉める暗転と同じ扱い。
    ///
    /// **手動で運転する帯**（<see cref="drivenBand"/>。朝靄の未舗装路）だけは作りが違う。
    /// 前の帯からは暗転の切り替えではなく仮眠の一連で替わる。前の帯の独白を送り切ると車が路肩へ動いて停まる（<see cref="PullOver"/>）。
    /// エンジンが止まった後に瞼が閉じて開く。その間に景色が替わる（<see cref="NapBlink"/>）。目を開けた先では車は停まったままで文は出さない。
    /// Wでエンジンを掛けて（<see cref="ColdStart"/>）走り出した所で仮眠の段（<see cref="DriveIds.Morning"/>）を出す。
    /// 帯の間は W・S・A・D で車を動かす（<see cref="ManualDrive"/>）。独白を送り切ると家が道の先から現れ、
    /// 家が見える所でブレーキを踏んだまま止まり続けると村へ着く一連へ移る。余韻の秒では終わらないので、停めなければいつまでも走っていられる。
    ///
    /// 最後の景色だけは明けない。車を止める音 → 間 → ドアを閉める音 → 待つ、と音だけで運んでから、場面を閉じるのを許す。
    /// 自分で停めた時は、停めた景色を見せたままハンドブレーキを引く所から鳴らし、エンジンの音が消えてから黒へ切り替える。
    /// 手動で運転しない帯で終わる時は、余韻が明けた所で黒へ切り替えて、止まる所から鳴らす。
    /// 村（Village）への切り替えは SceneFlow の nextScene が受け持ち、暗転を挟まない（SceneExit.FadesOut）。
    /// 段取りそのものは ArrivalClock が持つ
    ///
    /// **曲**（音楽の設計書 5 節）は、メモリーチップを調べて独白の一行目が出たフレームからフェードインし（<see cref="MusicCue.Drive"/>）、
    /// 最後の暗転に入ったら消し始めて、ドアを閉める音が鳴るのと同じ瞬間に 0 で止める（<see cref="MusicBed"/>）。
    ///
    /// 時間帯（空・霧・日射し）も帯ごとに持っていて、Dress が黒のあいだに差し替える。
    /// RenderSettings はシーンにひとつしか無いので、組み立てで一度置くだけでは
    /// 全部の帯が同じ時間帯になり、朝の小麦畑まで夜のまま出る。
    ///
    /// 帯の並びは Awake で写し取る。秒数は bands から毎フレーム直に読むので、
    /// 再生しながら Inspector で触れば効く。ただし配列の長さを再生中に変えると、
    /// route の数え方（Count・IsLast・BandOf）は古いまま取り残される。
    ///
    /// **記憶するは、走っている帯を残す**（<see cref="ISceneMemory"/>、設計書 5 節）。区切りは、その帯を走っていて
    /// きっかけの対象をまだ調べていない間（帯の時計が Running で、字幕も止まりも無い間）。独白・余韻・暗転・仮眠の一連の途中に記憶した時と、仮眠から覚めて仮眠の段を出すまでの間に記憶した時は、
    /// その帯のきっかけを調べる前へ戻る。手動で運転する帯は、速さと道の上の位置を残さず帯の頭の形から始める。思い出した時は、乗り込みの一連（ドア・イグニッション）を出さずに運転席に座った形にし、
    /// その帯を頭から並べて走らせる。ガレージにいる間は、ほかの場面と同じく立ち位置と調べ済みの物だけを残す
    /// </summary>
    [DefaultExecutionOrder(-5)]
    public sealed class DriveDirector : MonoBehaviour, ISceneMemory
    {
        [SerializeField] SceneFlow flow;
        [SerializeField] HudView hud;
        [SerializeField] PlayerController player;
        [Tooltip("帯の段を引く文面のアセット")]
        [SerializeField] RoomScript script;
        [SerializeField] DriveWorld world;

        [Header("ガレージ")]
        [Tooltip("乗り込んだら伏せる。ガレージの建物ごと")]
        [SerializeField] GameObject garage;
        [Tooltip("運転席。乗り込んだらここへ立たせる")]
        [SerializeField] Transform seat;
        [Tooltip("ガレージでだけ調べられる対象。乗り込んだら伏せる。" +
            "伏せないと走っている車の後ろにピンが浮いたまま残る")]
        [SerializeField] GameObject garageOnly;

        [Header("雨")]
        [Tooltip("風防に付く水とワイパー。雨の景色でだけ出す")]
        [SerializeField] GameObject rainRig;

        [Header("煙草")]
        [Tooltip("火を点けて一服する一連。場面 1 と同じ仕組みを使い回す")]
        [SerializeField] Cigarette cigarette;
        [Tooltip("煙。一服のあとも暗転まで出し続ける")]
        [SerializeField] SmokePuffs smoke;
        [Tooltip("くわえた煙草。火の先だけが画面の下の縁に見える。暗転までくわえている")]
        [SerializeField] LipCigarette lips;
        [Tooltip("何服吸うか")]
        [SerializeField] int drags = 1;
        [Tooltip("窓が下りきってから吐き始めるまで。秒")]
        [SerializeField] float beforeExhale = 0.35f;
        [Tooltip("吐き終わってから独白が出るまで。秒")]
        [SerializeField] float afterSmoke = 0.8f;

        [Header("家")]
        [Tooltip("小麦畑の農家。独白を送り切るまで伏せておく。" +
            "環の区切りごとに 1 つあるので配列になる。帯の直下にまとめられない" +
            "（DriveWorld が帯の子の数を環の枠の数に使うため、区切り以外を混ぜると環がずれる）")]
        [SerializeField] GameObject[] crofts = new GameObject[0];
        [Tooltip("農家が現れてよい、いちばん手前の z。m。" +
            "これより遠い区切りが回ってきたときだけ出す。道の先は 110 m")]
        [SerializeField] float croftFrom = 88f;
        [Tooltip("村の入口（教会の塔と白い屋根の家と村の名の札）の入れ物。小麦畑の区切りの1つの下にある。停める目当てになる。" +
            "独白を送り切るまで伏せておく。送り切った所で区切りから外して霧の奥へ置く。無ければ農家の前で停める")]
        [SerializeField] GameObject landmark;

        /// <summary>農家を出してよいか。独白を送り切ったところで立つ</summary>
        bool croftsDue;
        /// <summary>村の入口を置いた所と、停める案内と自分で停まる所の順。入口を置けた道でだけ使う</summary>
        readonly TownApproach approach = new TownApproach();
        [Tooltip("ガレージの床を歩く足音。乗り込んだら止める")]
        [SerializeField] Footsteps feet;

        [Header("乗り込み")]
        [Tooltip("ドア・イグニッション・動き出しと走行音")]
        [SerializeField] DriveSound sound;
        [Tooltip("運転席のドアの板。乗り込みで開いて閉める")]
        [SerializeField] CarDoor carDoor;
        [Tooltip("目をドアへ向け、板の退く先から外れるまで。秒")]
        [SerializeField] float doorFace = 0.7f;
        [Tooltip("板が開ききるまで。秒。この間、目は据えたまま開くところを見ている")]
        [SerializeField] float doorSwing = 0.9f;
        [Tooltip("板が開ききってから目が動き出すまで。秒")]
        [SerializeField] float doorHold = 0.45f;
        [Tooltip("戸口をくぐって運転席まで目を運ぶ秒数")]
        [SerializeField] float seatMove = 1.5f;
        [Tooltip("車内を正面に置いたまま待つ秒数")]
        [SerializeField] float sitHold = 0.6f;
        [Tooltip("車内からドアへ向き直るまで。秒")]
        [SerializeField] float doorLook = 0.55f;
        [Tooltip("板が閉まりきるまで。秒。閉まったところで音が鳴る")]
        [SerializeField] float doorShut = 0.45f;
        [Tooltip("閉めてから前を向ききるまで。秒")]
        [SerializeField] float faceFront = 0.7f;
        [Tooltip("前を向いてからイグニッションまで。秒")]
        [SerializeField] float shutHold = 0.5f;
        [Tooltip("板の面から空ける隙間。m。**板は目の高さを薙いで開く。** " +
            "迫ってきた面がこの隙間より近づくぶんだけ、蝶番から遠ざかる向きに退く")]
        [SerializeField] float doorClear = 0.25f;
        [Tooltip("板のいちばん外へ出る点までの、蝶番からの距離。m。面から測った値")]
        [SerializeField] float doorReach = 1.65f;
        [Tooltip("戸口の通り道。座席から運転席側へ出す距離。m。回り込む曲線の制御点になる")]
        [SerializeField] float doorGate = 0.75f;
        [Tooltip("戸口の後ろと前の縁。車から見た z。通り道はこの間に収める")]
        [SerializeField] Vector2 doorMouth = new Vector2(-0.50f, 0.75f);
        [Tooltip("目を向けるドアの取っ手。蝶番から見た座。板と一緒に動く")]
        [SerializeField] Vector3 doorMark = new Vector3(-0.05f, 1.13f, -0.84f);
        [Tooltip("目を向ける車内。運転席から見た座。計器盤の助手席寄り")]
        [SerializeField] Vector3 cabinMark = new Vector3(-0.36f, -0.22f, 0.60f);
        [Tooltip("イグニッションを鳴らし終えてから黒へ切り替わるまで。秒。" +
            "0 なら鳴らし終えた時点で黒へ落ちる。この間だけエンジンの震えと" +
            "止まったままの音が入るので、0 のときはどちらも出さない")]
        [SerializeField] float ignitionHold = 0f;
        [Tooltip("エンジンだけ掛かっているときの震え。走行中の粗さ 1.0 に対する割合")]
        [SerializeField] float idleRough = 0.70f;
        [Tooltip("イグニッションを鳴らし始めてから車体が震え出すまで。秒。" +
            "鍵を回し切ってエンジンが掛かるところに合わせる")]
        [SerializeField] float shakeAt = 5f;
        [Tooltip("座ってから左右に振れる角度。度。片側の値。90 で前方 180 度")]
        [SerializeField] float seatedYawLimit = 90f;
        // **秒数はここの既定が正。** 組み立て（BuildDrive.Wire）は DriveDirector を
        // 作り直すので、シーンで触った値は次の組み直しで既定へ戻る。変えるならここを変える

        [Tooltip("黒のまま置く秒数。**0 なら暗転を挟まず、鍵の音が鳴り終わったその場で走り出す。** " +
            "0 より大きいときは、黒へ落ちるのは鳴らし終えるこの秒数前になり、" +
            "黒が明けるのと鍵の音が鳴り終わるのが同じ瞬間になる")]
        [SerializeField] float pullHold = 0f;
        [Tooltip("黒から一つ目の景色へ浮かび上がる秒数。**0 なら一瞬で切り替わる。** " +
            "景色どうしの切り替えがフェード無しなので、場面の頭もそれに揃えてある")]
        [SerializeField] float pullFade = 0f;

        [Header("村へ")]
        [Tooltip("最後の景色の余韻が明けて黒へ切り替えてから、走行音と麦の風を下げきるまで。秒。" +
            "止まる音（CarStopHandbrake）の中で車が止まりきるのが 5.7 秒あたり。両端を緩めて下げる")]
        [SerializeField] float settleSeconds = 5.7f;
        [Tooltip("止まる音が鳴り終わってから、ドアを閉める音を鳴らすまで。秒。0 なら鳴り終わったその場で閉める")]
        [SerializeField] float doorGap = 0.6f;
        [Tooltip("ドアを閉める音を鳴らしてから、村へ切り替えるまで。秒。黒のまま待ち、切り替えは暗転を挟まない")]
        [SerializeField] float villageHold = 2f;
        [Tooltip("自分で停めた時に、ブレーキを踏んだまま止まってからハンドブレーキを引くまで。秒")]
        [SerializeField] float haltHold = 0.6f;
        [Tooltip("自分で停めた時に、ハンドブレーキを引く音を鳴らし始めてから黒へ切り替えるまで。秒。" +
            "停めた景色を見せたまま、エンジンの音が消えるのを待つ。素材の残り（DriveSound.HandbrakeSeconds）より長くはならない")]
        [SerializeField] float parkedHold = 3.4f;
        [Tooltip("家が見えると読む区切りの位置。m。x が手前で y が奥。農家の乗った区切りの頭の z がこの間にあれば、停めると村へ着く")]
        [SerializeField] Vector2 villageSpan = new Vector2(-30f, 55f);
        [Tooltip("村の入口の前で停める案内を出す距離。m。x が手前で y が奥。入口の区切りの頭がこの間にあれば、停めると村へ着く。" +
            "奥の端の145 m先では塔と家並みが靄の中に見えている。上限の速さで踏んだまま走っても、車が自分で停まり始めるまで案内を5秒より長く読める")]
        [SerializeField] Vector2 landmarkSpan = new Vector2(10f, 145f);
        [Tooltip("独白を送り切った所から村の入口までの距離の下限。m。霧は1 mごとに0.0058の濃さで掛かるので、290 m先の物は19%しか見えない。" +
            "これより近くに置くと、置いた時に入口が急に現れたように見える。遠くに置くと、独白の後に木だけの道が長く続く")]
        [SerializeField] float landmarkAhead = 290f;
        [Tooltip("最後の曲がりの終わりから村の入口までの真っ直ぐな道の長さの下限。m。車が自分で停まり始める所（上限の速さで入口の73 m手前）より長くする。" +
            "停める案内は曲がりの終わりの45 m手前から出る事がある")]
        [SerializeField] float landmarkStraight = 100f;
        [Tooltip("村の入口の前まで来ても走っていた時に車が自分で停まる所。入口の区切りの頭までの距離。m。" +
            "55 m手前で停まると塔と家が前の窓に収まる。30 m手前では塔の先が天井とルームミラーに隠れる")]
        [SerializeField] float landmarkStop = 55f;
        [Tooltip("車が自分で停まる時のブレーキの強さ。踏みきった時を1とする")]
        [SerializeField, Range(0.2f, 1f)] float landmarkBrake = 0.8f;

        [Header("仮眠の瞼（手動で運転する帯へ替わる所）")]
        [Tooltip("瞼が落ちかけるのにかける秒")]
        [SerializeField] float napDroop = 1.0f;
        [Tooltip("落ちかけた時の黒の濃さ")]
        [SerializeField, Range(0f, 1f)] float napHeavy = 0.7f;
        [Tooltip("持ち直すのにかける秒")]
        [SerializeField] float napLift = 0.5f;
        [Tooltip("持ち直した時の黒の濃さ")]
        [SerializeField, Range(0f, 1f)] float napLight = 0.3f;
        [Tooltip("閉じきるのにかける秒")]
        [SerializeField] float napShut = 1.3f;
        [Tooltip("黒のまま置く秒。真ん中で景色を入れ替える")]
        [SerializeField] float napDark = 2.0f;
        [Tooltip("開ききるのにかける秒。開いた先では車が停まっていてエンジンも止まっている")]
        [SerializeField] float napOpen = 2.8f;

        [Header("仮眠の前に停める（前の帯の独白を送り切った所から）")]
        [Tooltip("車が速さを落とし始めてから路肩に停まるまで。秒")]
        [SerializeField] float napSlow = 6f;
        [Tooltip("路肩へ動く量。m。左へ動く。車体の左が街灯の柱（舗装の縁から1.1m外）に届かない量にする")]
        [SerializeField] float napShoulder = 1.4f;
        [Tooltip("停まってからエンジンが止まりきるまで。秒")]
        [SerializeField] float napKill = 3f;
        [Tooltip("停まってから瞼が落ち始めるまで。秒")]
        [SerializeField] float napDoze = 1.2f;
        [Tooltip("瞼が落ち始めてから寝息が上がりきるまで。秒")]
        [SerializeField] float breathRise = 1.5f;

        [Header("仮眠から覚める")]
        [Tooltip("エンジンが掛かった後に、掛け直す音の素材に入っているエンジンの音を絞りきるまでの秒")]
        [SerializeField] float starterFade = 1.5f;
        [Tooltip("エンジンが掛かってから朝の鳥の声を消しきるまで。秒")]
        [SerializeField] float dawnFade = 2.5f;
        [Tooltip("エンジンを掛けて走り出した後に仮眠の段を出すまでに走る距離。m")]
        [SerializeField] float morningAfter = 6f;

        [Header("手動の運転")]
        [Tooltip("アクセルを踏み続けた時の速さの上限。帯の速さの何倍か")]
        [SerializeField] float topRate = 1.25f;
        [Tooltip("アクセルもブレーキも踏まない時に落ち着く速さ。m/s")]
        [SerializeField] float creepSpeed = 2.5f;
        [Tooltip("アクセルの加速。m/s²")]
        [SerializeField] float gasAccel = 2.4f;
        [Tooltip("ブレーキの減速。m/s²")]
        [SerializeField] float brakeDecel = 6.5f;
        [Tooltip("何も踏まない時に速さが落ちる速さ。m/s²")]
        [SerializeField] float coastDecel = 0.9f;
        [Tooltip("ハンドルを切りきるまでの速さ。1秒あたりの量")]
        [SerializeField] float wheelTurn = 2.5f;
        [Tooltip("切りきった時に車の向きが変わる速さ。度/秒")]
        [SerializeField] float yawRate = 9f;
        [Tooltip("ハンドルを離した時に車の向きが道の向きへ戻る速さ。度/秒")]
        [SerializeField] float alignRate = 6f;
        [Tooltip("道に対する車の向きの上限。度")]
        [SerializeField] float swingLimit = 7f;
        [Tooltip("轍のある道の中心。m。舗装の左車線の位置（BuildDrive.LaneOffset）から右へ測る。手動で運転する帯はここから走り出す")]
        [SerializeField] float trackCentre = 1.75f;
        [Tooltip("車体が轍のある道からはみ出した後に揺れながら走れる幅。m。この先は麦の列")]
        [SerializeField] float trackVerge = 0.5f;
        [Tooltip("車体が轍のある道からはみ出しきった時に速さの上限から引く割合。0.5ならアクセルを踏み続けても上限の半分までしか出ない")]
        [SerializeField, Range(0f, 1f)] float vergeDrag = 0.5f;
        [Tooltip("加速と減速で目が上下に傾く量。1m/s²あたりの度。ブレーキで前へ傾く")]
        [SerializeField] float surgeTilt = 0.15f;
        [Tooltip("ハンドルを切りきった時に目が切った向きへ向く量。度")]
        [SerializeField] float wheelTilt = 1.2f;
        [Tooltip("ハンドルを切りきった時に体が外へ傾く量。m")]
        [SerializeField] float leanShift = 0.012f;
        [Tooltip("アクセルを踏んだ秒の合計がこれを超えたら操作の案内を消す。秒")]
        [SerializeField] float hintGas = 1.5f;
        [Tooltip("窓を下ろし始めてから大きく息を吸うまで。秒")]
        [SerializeField] float inhaleAfter = 2.4f;

        [Header("朝の道の曲がり")]
        [Tooltip("手動で運転する帯で走り出してから最初の曲がりが始まるまで。m")]
        [SerializeField] float bendFirst = 50f;
        [Tooltip("曲がり1つの長さ。m")]
        [SerializeField] float bendLength = 150f;
        [Tooltip("曲がりと曲がりの間の真っ直ぐな道の長さ。m")]
        [SerializeField] float bendGap = 30f;
        [Tooltip("曲がり1つで道の向きが変わる角。度。右・左・左・右の順に繰り返す。0で曲がらない")]
        [SerializeField] float bendDegrees = 30f;
        [Tooltip("曲がりの間にハンドルを離していると車が曲がりの外へ向く量。道の向きが変わる速さ（度/秒）に掛ける秒")]
        [SerializeField] float bendSlip = 0.7f;
        [Tooltip("村の入口の無い道で、最後の曲がりの終わりの何m手前から停められるか。m。農家はここで停める案内が出る距離へ入るようにもっと手前から道の先に出し始める")]
        [SerializeField] float townSight = 40f;
        [Tooltip("車体が轍のある道からはみ出しきった時に、はみ出した側へ車体が傾く角。度。前の景色が傾いて見える")]
        [SerializeField] float vergeRoll = 2.2f;
        [Tooltip("車体の傾きが変わる速さ。度/秒")]
        [SerializeField] float vergeRollRate = 5f;
        [Tooltip("車体が轍のある道からはみ出しきった時にハンドルが震える幅。度")]
        [SerializeField] float vergeJudder = 5f;
        [Tooltip("ハンドルの震えの細かさ。走った距離に掛ける。7で1往復がおよそ0.9 m")]
        [SerializeField] float vergeJudderRate = 7f;

        [Header("計器とハンドル")]
        [Tooltip("ハンドルを切りきった時に輪が回る角。度。両手は輪を握ったまま付いて回る")]
        [SerializeField] float wheelLock = 45f;
        [Tooltip("自動で走る帯でハンドルが自分で動く幅。度。0で動かない")]
        [SerializeField] float wheelDrift = 2.5f;
        [Tooltip("自動で走る帯でハンドルが自分で動く細かさ。走った1mあたりの波の進み")]
        [SerializeField] float wheelDriftRate = 0.045f;

        [Header("体")]
        [Tooltip("主人公の体。ガレージでは立って歩き、運転席に着いたら座った形になる。" +
            "座った形は腕組み、手動運転の帯だけ二つ目の形（ハンドルに手を乗せる）")]
        [SerializeField] SeatedPose body;
        [Tooltip("手動で運転する帯。0から数える。無ければ-1")]
        [SerializeField] int drivenBand = 2;

        [Header("空と灯り")]
        [Tooltip("日射し。帯ごとに色と強さと向きを差し替える")]
        [SerializeField] Light sun;
        [Tooltip("背景を塗るカメラ")]
        [SerializeField] Camera eye;
        [Tooltip("乗り込む前の空と灯り。ガレージの天井の灯りを塗り潰さない明るさに留める")]
        [SerializeField] DriveSky garageSky;
        [Tooltip("帯ごとの空の物。雲など。帯と同じ並び。中身の無い帯は空の入れ物")]
        [SerializeField] Transform[] skies = new Transform[0];
        [Tooltip("前照灯が路面を照らした跡の板。車の子で、環には乗らない。" +
            "強さは帯が持つ（DriveBand.sky.beam）ので、ここへ渡すのは差し替える先だけ")]
        [SerializeField] Renderer beams;

        [Header("帯")]
        [Tooltip("景色の帯。DriveIds.Triggers と同じ並びにする")]
        [SerializeField] DriveBand[] bands = new DriveBand[0];
        [Tooltip("きっかけの対象。帯と同じ並び。その帯に入るまで伏せておく")]
        [SerializeField] GameObject[] triggers = new GameObject[0];

        [Header("記憶の霞（最後の景色の独白の最後の行）")]
        [Tooltip("霞の濃さの上限。0から1。0で掛けない。場面4の記憶の霞が1で場面9の弱い反応が0.45")]
        [SerializeField, Range(0f, 1f)] float scentHaze = 0.6f;
        [Tooltip("霞を上限まで上げる時間。秒")]
        [SerializeField] float scentRise = 0.8f;
        [Tooltip("霞を上限で保つ時間。秒")]
        [SerializeField] float scentHold = 1.2f;
        [Tooltip("霞を0へ戻す時間。秒")]
        [SerializeField] float scentFall = 2.5f;

        DriveRoute route;
        readonly BandClock clock = new BandClock();
        /// <summary>最後の景色の余韻が明けてから村へ着くまでの段取り</summary>
        readonly ArrivalClock arrival = new ArrivalClock();
        /// <summary>段取りを刻んでいる帯。黒のあいだも、終わる側のまま置く</summary>
        int band = -1;
        /// <summary>景色を並べてある帯。黒へ入った時点で次へ進む</summary>
        int shown = -1;
        /// <summary>いま見えている景色の帯。乗る前は -1。色の戻り方（<see cref="LostColor"/>）が読む</summary>
        public int Shown { get { return shown; } }
        bool aboard;
        /// <summary>乗り込みの最中。aboard はこの一連が終わってから立てる</summary>
        bool boarding;
        /// <summary>場面が閉じたときに走行音を止めた</summary>
        bool hushed;
        /// <summary>村へ着く一連を終えた。あとは SceneFlow が村へ切り替えるのを待つだけ</summary>
        bool handedOver;
        /// <summary>
        /// チップの独白の一行目。これが字幕に出たフレームで曲（<see cref="MusicCue.Drive"/>）を入れる。
        /// 積んでから出るまで（チップそのものの文を送るまで）持つ。無ければ null
        /// </summary>
        string musicCue;
        /// <summary>
        /// 最後の景色の独白の最後の行。記憶の中で嗅いだ匂いだと気づく行である。この行が字幕に出たフレームから記憶の霞を1度だけ掛ける。
        /// 積んでから出るまで持つ。無ければnull
        /// </summary>
        string scentCue;
        /// <summary>記憶の霞を掛け始めてからの秒。掛けていない間は負の値</summary>
        float scentClock = -1f;
        /// <summary>手動で運転する帯の車の動き</summary>
        readonly ManualDrive manual = new ManualDrive();
        /// <summary>速度計と回転計の針が指す所</summary>
        readonly DriveDials dials = new DriveDials();
        /// <summary>速度計と回転計の針。車に無ければnull</summary>
        GaugeNeedle speedNeedle, revNeedle;
        /// <summary>ハンドルとハンドルを握る両手を動かす部品。車にハンドルが無いか体が無ければnull</summary>
        WheelHands hands;

        /// <summary>風防のワイパー。車の下から探す。無ければ触らない</summary>
        Wipers wipers;
        /// <summary>エンジンの掛かり具合。0で止まっていて1で掛かっている。回転計と走行音が読む</summary>
        float engine;
        /// <summary>仮眠の一連が始まってからの秒。車が速さを落とし始めた時から数える。一連の外では負の値</summary>
        float nap = -1f;
        /// <summary>仮眠の瞼が落ち始めてからの秒。瞼が動いていない間は負の値</summary>
        float lids = -1f;
        /// <summary>仮眠から覚めた後の段取り。エンジンを掛けて走り出して仮眠の段を出すまでを持つ</summary>
        readonly ColdStart start = new ColdStart();
        /// <summary>大きく息を吸う時刻（Time.time）。予定が無い間は負の値</summary>
        float inhaleAt = -1f;

        /// <summary>轍のある道の幅。m。組み立て（BuildDrive.DirtHalf）の2倍</summary>
        public const float TrackWide = 4.6f;
        /// <summary>車の幅。m。組み立て（BuildDrive.BodyHalf）の2倍</summary>
        public const float CarWide = 1.94f;
        /// <summary>轍のある道の中心から左右へ動ける幅。m。ここまでは車体が道の中にある。この外では車体がはみ出して揺れが増える</summary>
        public const float TrackHalf = (TrackWide - CarWide) * 0.5f;

        /// <summary>仮眠の前に目を向ける道の先までの距離。m</summary>
        const float RoadAhead = 40f;

        /// <summary>手動で運転する帯の操作の案内。調べる対象を見ていない間に出す</summary>
        public const string DriveHint = "W　アクセル　　S　ブレーキ　　A/D　ハンドル";
        /// <summary>家が見えてからの案内。ここでブレーキを踏んだまま止まり続けると村へ着く</summary>
        public const string StopHint = "S　車を停める";
        /// <summary>仮眠から覚めてエンジンを掛ける前の案内</summary>
        public const string StartHint = "W　エンジンをかける";

        /// <summary>今、手動で運転しているか。瞼が閉じて開く間と村へ着く一連の間は false。自動で通す道具が読む</summary>
        public bool Driving { get { return aboard && Driven(shown) && nap < 0f && !arrival.Underway && !handedOver; } }

        /// <summary>家が見えていて、停めれば村へ着くか。自動で通す道具が読む</summary>
        public bool VillageInSight { get { return Driving && VillageNear(); } }

        /// <summary>車が道の真ん中から右へずれている量。m。左は負。自動で通す道具がハンドルを切る向きを決めるために読む</summary>
        public float OffTrack { get { return world.Lateral - trackCentre; } }

        /// <summary>今の仮眠の瞼の形</summary>
        public NapBlink Blink { get { return new NapBlink(napDroop, napHeavy, napLift, napLight, napShut, napDark, napOpen); } }

        /// <summary>仮眠の前に車を停める所の時刻表。今の秒の値から作る</summary>
        public PullOver Parking { get { return new PullOver(napSlow, napKill, napDoze); } }

        /// <summary>エンジンを掛け直す音を鳴らし始めた後にエンジンが掛かるまでの秒。素材の中では乗り込みの時と同じ所（<see cref="shakeAt"/>）で掛かる</summary>
        float CatchAfter { get { return Mathf.Max(0f, shakeAt - DriveSound.RestartFrom); } }

        /// <summary>
        /// i 番目の帯の値。DriveRoute は並びの問い合わせにだけ使い、秒数はここから直に読む。
        /// 秒数はオーナーが再生しながら Inspector で決めるので、
        /// Awake で写し取ると触っても効かなくなる
        /// </summary>
        DriveBand At(int i)
        {
            return i >= 0 && i < bands.Length ? bands[i] : new DriveBand();
        }

        DriveBand Now { get { return At(band); } }

        void Awake()
        {
            if (flow == null || hud == null || player == null || world == null)
            {
                Debug.LogError("DriveDirector: flow か hud か player か world が未接続", this);
                enabled = false;
                return;
            }
            if (bands.Length == 0 || triggers.Length != bands.Length)
                Debug.LogWarning("DriveDirector: 帯 " + bands.Length + " に対してきっかけ " + triggers.Length, this);
            route = new DriveRoute(bands);
            world.Rolling = false;
            world.Dress(-1);
            ShowTrigger(-1);
            // ガレージでは立って歩く。座った形は運転席に着いてから
            if (body != null) body.Seated = false;
            Arms(-1);
            // 走り出す前はガレージの中。ここへ帯の空を入れると、天井の灯りが二つある
            // 室内に朝日が差して壁も床も白く飛ぶ。空の物も出さない
            ShowSky(-1);
            garageSky.Apply(sun, eye, beams);
            // ガレージは屋内。雨は降っていない
            if (rainRig != null) rainRig.SetActive(false);
            band = -1;
            shown = -1;
            flow.Examined += Examined;
            if (!Application.isPlaying) return;
            Cabin();
            // 曲はチップの独白から。Web で展開を待たないよう、先に読み始めておく
            MusicBed.Warm(MusicCue.Drive);
            // ガレージの空気の音は場面の頭の黒のうちから鳴らす（自室の空気の音と同じ扱い）
            if (sound != null) sound.Air(true);
        }

        /// <summary>
        /// チップの独白の一行目が字幕に出たフレームで、曲をフェードインする（音楽の設計書 5 節、オーナー「メモリーチップにインタラクトして独白が始まったタイミングでフェードイン」）。
        /// SceneFlow が行を送るのは Update なので、同じフレームのうちに拾えるよう LateUpdate で見る
        /// </summary>
        void LateUpdate()
        {
            if (musicCue != null && flow.CurrentLine == musicCue)
            {
                musicCue = null;
                MusicBed.Play(MusicCue.Drive);
            }
            Scent();
            Gauges(Time.deltaTime, false);
        }

        /// <summary>車の下にある速度計と回転計の針の名。組み立て（BuildDrive と BuildEnding）もこの定数を使う</summary>
        public const string SpeedNeedleName = "SpeedNeedle";
        public const string RevNeedleName = "RevNeedle";

        /// <summary>
        /// 車の計器の針とハンドルを探す。車は運転席（seat）の親。針はエンジンが止まっている所（0）から始める。
        /// ハンドルを握る両手（<see cref="WheelHands"/>）は主人公の体へここで付ける
        /// </summary>
        void Cabin()
        {
            var car = seat != null ? seat.parent : null;
            if (car == null) return;
            speedNeedle = Needle(car, SpeedNeedleName);
            revNeedle = Needle(car, RevNeedleName);
            hands = WheelHands.On(body, car.Find(WheelHands.WheelName));
            wipers = car.GetComponentInChildren<Wipers>(true);
            Gauges(0f, true);
        }

        static GaugeNeedle Needle(Transform car, string name)
        {
            var found = car.Find(name);
            return found != null ? found.GetComponent<GaugeNeedle>() : null;
        }

        /// <summary>
        /// 速度計と回転計の針とハンドルとワイパーを1フレーム進める。帯の分岐や村へ着く一連の途中でも毎フレーム呼ぶ。
        /// snap を立てると針を遅れなしで今の値の所へ置く。
        ///
        /// 速度計は道の速さを指す。回転計はエンジンが掛かるとアイドリングの所へ上がる。そこから速さとアクセルに連れて上がる。
        /// ハンドルは手動で運転する帯では切った量の分だけ回り、道の外では震える。自動で走る帯では道に合わせて自分で小さく動く
        /// </summary>
        void Gauges(float dt, bool snap)
        {
            var speed = world.Rolling ? world.Speed : 0f;
            var cruise = At(shown).speed;
            var pace = cruise > 0f ? speed / cruise : 0f;
            var pedal = Driving ? Mathf.Max(0f, manual.Pedal) : 0f;
            if (snap) dials.Snap(speed, pace, pedal, engine);
            else dials.Tick(dt, speed, pace, pedal, engine);
            if (speedNeedle != null) speedNeedle.Show(dials.Speed);
            if (revNeedle != null) revNeedle.Show(dials.Rev);
            if (hands != null) hands.Angle = Steered();
            // ワイパーはエンジンが止まると伏せた所まで払って止まる。ガラスの水を後ろへ引く走行風は今の速さに合わせる
            if (wipers != null)
            {
                wipers.Powered = engine > 0.5f;
                wipers.Wind = pace;
            }
        }

        /// <summary>ハンドルを回す角。度。正が右</summary>
        float Steered()
        {
            if (!aboard || !world.Rolling) return 0f;
            // 道の外では輪が震える。止まりかけると震えの幅が縮み、止まると切った量だけの角へ戻る
            if (Driven(shown))
                return manual.Wheel * wheelLock
                    + Mathf.Sin(world.Travelled * vergeJudderRate) * Mathf.Abs(manual.Verge) * vergeJudder * Mathf.Clamp01(manual.Speed);
            return AutoWheel(world.Travelled, wheelDrift, wheelDriftRate);
        }

        /// <summary>
        /// 自動で走る帯でハンドルが自分で動く角。度。走った距離 travelled から決める。止まっている間は動かない。
        /// 幅 drift の内側をゆっくり行き来する
        /// </summary>
        public static float AutoWheel(float travelled, float drift, float rate)
        {
            if (drift <= 0f) return 0f;
            return drift * Mathf.Clamp((Mathf.PerlinNoise(travelled * rate, 0.37f) - 0.5f) * 2f, -1f, 1f);
        }

        /// <summary>いまの記憶の霞の形</summary>
        public EchoPulse ScentPulse { get { return new EchoPulse(scentHaze, scentRise, scentHold, scentFall); } }

        /// <summary>
        /// 最後の景色の独白の最後の行が字幕に出た時に記憶の霞（<see cref="HudView.SetHaze"/>）を1度だけ上げて戻す。
        /// 現実の景色に記憶の霞が掛かるのはここが最初になる。場面9の村の反応（<see cref="MemoryEcho"/>）はこの続きに当たる。
        /// この場面のHUDは霞の膜を持たないので掛ける時に作る（<see cref="HudView.NeedHaze"/>）
        /// </summary>
        void Scent()
        {
            if (scentCue != null && flow.CurrentLine == scentCue)
            {
                scentCue = null;
                scentClock = 0f;
                hud.NeedHaze();
            }
            if (scentClock < 0f) return;
            var pulse = ScentPulse;
            scentClock += Time.deltaTime;
            if (scentClock >= pulse.Length)
            {
                scentClock = -1f;
                hud.SetHaze(0f);
                return;
            }
            hud.SetHaze(pulse.At(scentClock));
        }

        /// <summary>
        /// 帯 band を走っている時に曲が流れているはずか。チップの帯（chipsBand）の独白で入れて、村へ着くまで流すので、それより後の帯なら流れている
        /// </summary>
        public static bool Scored(int band, int chipsBand)
        {
            return chipsBand >= 0 && band > chipsBand;
        }

        void OnDestroy()
        {
            if (flow == null) return;
            flow.Examined -= Examined;
            if (Driven(shown)) flow.ActionPrompt = null;
            // 走っている途中で消えたときに、場面を閉じられないまま置き去りにしない
            if (aboard) flow.Held = false;
        }

        void Update()
        {
            // 場面が閉じ始めたら手を引く。SceneFlow.Complete も同じ暗幕を書くので、
            // 毎フレーム Dark を書き戻すと「続く」が明るいまま出る
            if (flow.Completed)
            {
                // 場面が閉じたら走行音も切る。輪なので、放っておくと
                // 「続く」の字幕の裏で走り続ける
                if (!hushed && sound != null) { sound.Hush(); hushed = true; }
                return;
            }
            if (!aboard) return;

            // 一度渡したら二度と押さえ直さない。上げ直すと、余韻の途中で任意の対象を
            // 読み始めた人が読み終えたとき、閉じられないまま走り続けることになる
            if (handedOver) { flow.Held = false; return; }

            // 村へ着く一連の最中。**下の帯の分岐より前に置く。**
            // 最後の帯の時計は、余韻が明けると黒と明けの 0 秒を越えて Running へ戻っているので、
            // 下へ流すと帯の分岐を素通りして、無い次の帯を並べにいく
            if (arrival.Underway) { Arrive(Time.deltaTime); return; }

            // 仮眠の一連の間は帯の時計を進めない。景色の入れ替えも瞼が持つ
            if (nap >= 0f) { Nap(Time.deltaTime); return; }

            // 独白を送り切ったか。積んだ字幕が尽きたところで余韻へ移る
            if (clock.Beat == DriveBeat.Talking && !flow.Talking)
            {
                clock.Spoken();
                // ここから家が現れてよくなる。**その場では出さない。**
                // 目の前に湧くのは見ていて分かるので、環が一周して
                // 道の先から入ってくる区切りにだけ載せる
                croftsDue = true;
                EndRoad();
                // 次が手動で運転する帯なら余韻の秒を待たずに仮眠の一連へ入る。車が路肩へ動いて停まる間が余韻になる
                if (Driven(band + 1))
                {
                    nap = 0f;
                    lids = -1f;
                    FaceRoad();
                    Nap(0f);
                    return;
                }
            }

            // **最後の景色の return より前に置く。** 小麦畑は最後の景色なので、
            // 余韻に入ると下の分岐が return してしまい、ここから先は走らない。
            // 下に置いていたあいだ、家は秒数をどれだけ延ばしても一度も出なかった
            AdmitCrofts();

            Drive(Time.deltaTime);
            Hint();
            Breathe();
            Morning();

            // 最後の帯には次の景色が無い。独白を送り切った後は、村へ着く一連（Arrive）へ渡す所を待つ
            if (route.IsLast(band) && clock.Beat != DriveBeat.Running && clock.Beat != DriveBeat.Talking)
            {
                flow.Held = true;
                if (Driven(band))
                {
                    // 手動で運転する帯は余韻の秒で終わらない。家が見える所で自分で停めるまで走り続ける
                    if (!Parked()) return;
                    flow.ActionPrompt = null;
                    // ならした加速の残りで目が傾いたまま止まらないようにする
                    player.EyeTilt = Vector2.zero;
                }
                else
                {
                    // 余韻は流す。送り切った瞬間に場面が閉じると、最後の一行のあとが忙しない
                    if (!flow.Talking) clock.Tick(Time.deltaTime, Now);
                    // 次の帯は無いので、入れ替えの知らせは受け取って捨てる
                    clock.TakeSwap();
                    if (clock.Beat == DriveBeat.Afterglow) return;
                }
                // 止まる音はここで鳴らす。このフレームの分の時は進めない
                arrival.Begin();
                Arrive(0f);
                return;
            }
            flow.Held = true;

            // 黒と明けの秒数は「終わる側」の帯のもの
            var closing = Now;
            // 字幕が出ているあいだは段取りを止める。余韻の途中で任意の対象を読み始めた人を、
            // 読み終える前に黒へ落とさない。黒と明けのあいだは Freeze で送りを止めているので、
            // そこへ持ち越すと読めないまま暗転を跨ぐことになる
            if (!flow.Talking) clock.Tick(Time.deltaTime, closing);

            // 黒へ入った一度だけ、景色を先に入れ替える。段取りはまだ終わる側のまま。
            // ここで clock.Reset を呼んではいけない。黒が 1 フレームで終わる
            // 手動で運転する帯へ替わる時はここへ来ない。独白を送り切った所から仮眠の一連（Nap）が黒も入れ替えも持つ
            if (clock.TakeSwap()) Dress(band + 1);
            hud.SetFade(clock.Dark(closing));

            // 黒と明けのあいだは操作を止める
            if (clock.Beat == DriveBeat.Black || clock.Beat == DriveBeat.FadingIn) flow.Freeze(0.25f);

            // 明け切ったら、段取りも次の帯へ渡す。
            // TakeSwap より後に置く。秒数が全部 0 のとき、同じフレームで両方進む必要がある
            if (clock.Beat == DriveBeat.Running) band = shown;
        }

        void Examined(IInteractable item)
        {
            if (item == null) return;
            // ガレージのドアは二択を出す。「はい」を選んだあとに Examined が鳴るので、
            // ここへ来た時点で乗ると決まっている
            if (item.Id == DriveIds.Door) { Board(); return; }
            if (!aboard || band < 0) return;
            // 走っている最中にしか始めない。時計が受け付けない段で段を積むと、
            // 独白だけ流れて帯が終わらなくなる
            if (clock.Beat != DriveBeat.Running) return;
            // その帯のきっかけでなければ、対象そのものの文だけで終わる。
            // band を先に弾いておくのは、BandOf の「見つからない」も -1 で返るため。
            // 両方 -1 のまま比べると、どの対象を調べても通ってしまう
            if (route.BandOf(item.Id) != band) return;
            // 窓は調べたその場で下ろす。文が出るのと同時に音が鳴り、こもりも取れる。
            // 麦畑の風もここから重ねる。**窓を下ろす音はもう一か所（夜の高速の煙草）でも鳴るが、
            // あちらには麦畑が無いので Smoking では鳴らさない**
            if (item.Id == DriveIds.Window)
            {
                if (sound != null) { sound.WindowDown(); sound.Open(true); sound.Field(true); }
                Drift(true);
                // 窓が下りて外の空気が入った所で大きく息を吸う（調べた対象の文が「大きく息を吸い込んだ」）
                inhaleAt = Time.time + inhaleAfter;
            }

            // 煙草だけ、独白の前に一連の間が入る。**時計を進めるのはその後。**
            // ここで clock.Trigger を呼んでしまうと、段を積む前に Update が
            // 「話し終えた」と見なして（Talking かつ flow.Talking が false）、
            // 独白を出さないまま余韻へ移る
            if (item.Id == DriveIds.Cigar && cigarette != null)
            {
                StartCoroutine(Smoking());
                return;
            }
            clock.Trigger();
            Speak();
        }

        /// <summary>
        /// 村へ着く一連を1フレーム進める。車を止める音 → 間 → ドアを閉める音 → 待つ。
        ///
        /// 余韻の秒で終わる帯では、始めから黒のまま音だけで運ぶ。走行音と麦の風は、黒へ入ったところから止まる音に合わせて下げる。
        /// 手動で運転する帯では、自分で停めた景色を見せたままハンドブレーキの音を鳴らし、鳴り終わる所で黒へ切り替える。
        /// 麦の風は黒へ切り替えた所からドアを閉めるまでの間で消す。
        ///
        /// 着いたら場面を閉じるのを許す。SceneFlow が nextScene（Village）へ切り替える。
        /// **暗転は足さない。** 次の場面へ進むときは SceneFlow が幕を触らない（SceneExit.FadesOut）ので、
        /// ここで置いた黒が読み込みまで残り、村は明けた絵で映る。
        ///
        /// 秒数は毎フレーム値から読む。帯の秒数と同じく、再生しながら Inspector で触れば効く
        /// </summary>
        void Arrive(float dt)
        {
            // 自分で停めた時は、停めた景色を見せたままハンドブレーキを引く所から鳴らす。止まるまでの音は自分で止めたので要らない
            var seen = Driven(band);
            var stop = 0f;
            if (sound != null) stop = seen ? Mathf.Min(parkedHold, sound.HandbrakeSeconds) : sound.ParkSeconds;
            var times = new ArrivalTimes
            {
                stop = stop,
                settle = settleSeconds,
                gap = doorGap,
                hold = villageHold,
            };
            arrival.Tick(dt, times);
            // 曲は止まる音を鳴らしたところから消し始め、ドアを閉める音と同じ瞬間に消しきる（止まる音 + 間 の秒）。
            // ドアの所ではその場で止めて、0 のまま音源も止める
            if (arrival.TakeStop())
            {
                if (sound != null) { if (seen) sound.Handbrake(); else sound.Park(); }
                MusicBed.FadeOut(MusicFade(times));
            }
            if (arrival.TakeDoor())
            {
                if (sound != null) sound.DoorShut();
                MusicBed.Stop();
            }
            if (sound != null) sound.Settle(seen ? arrival.ParkedLevel(times) : arrival.Level(times));
            // エンジンの震えは、エンジンの音が消えるのに合わせて止める
            if (seen)
            {
                engine = 1f - Ease(times.stop <= 0f ? 1f : arrival.Elapsed / times.stop);
                world.Idling = idleRough * engine;
            }
            if (arrival.Beat == ArrivalBeat.Arrived)
            {
                // 間と待つ秒が0でも、村へ切り替わる前に黒を置く
                hud.SetFade(1f);
                handedOver = true;
                flow.Held = false;
                return;
            }
            flow.Held = true;
            // 自分で停めた時は、止まる音が鳴っている間は景色を見せておく
            hud.SetFade(seen && arrival.Beat == ArrivalBeat.Stopping ? 0f : 1f);
            // 黒のあいだは操作を止める。**着く時刻を越えて止めない。** ほかの演出と同じく
            // FreezeStep ずつ延ばすと、着いてから最大でその分 SceneFlow が閉じられず、
            // ドアから村までが villageHold より延びる
            flow.Freeze(Mathf.Min(FreezeStep, arrival.Left(times)));
        }

        /// <summary>
        /// 黒へ入ってから曲を消しきるまでの秒。ドアを閉める音が鳴るのと同じ所（止まる音の長さ + 間）。負の秒は 0 と読む（<see cref="ArrivalClock"/> と同じ）
        /// </summary>
        public static float MusicFade(ArrivalTimes times)
        {
            return Mathf.Max(0f, times.stop) + Mathf.Max(0f, times.gap);
        }

        /// <summary>手動で運転する帯か</summary>
        bool Driven(int which)
        {
            return which >= 0 && which == drivenBand && which < bands.Length;
        }

        /// <summary>
        /// 仮眠の一連を1フレーム進める。手動で運転する帯の前の帯で独白を送り切った所から始まる。
        ///
        /// 車が速さを落として路肩へ動く。停まった所でハンドブレーキを引いてエンジンが止まる（<see cref="Halt"/>）。
        /// 少し置いてから瞼が落ちて閉じる。黒の真ん中で次の帯の景色へ入れ替える。その後に瞼がゆっくり開く。
        /// 入れ替えた先では車は停まったままでエンジンも止まっている。文は出さない。
        /// 雨の音は瞼と一緒に消す。瞼が落ち始めた所から寝息を上げる。景色を入れ替えた所で寝息を朝の鳥の声と入れ替える。曲は鳴らしたままにする。
        ///
        /// 瞼が落ち始めるまでは首を振れて任意の対象も調べられる。字幕が出ている間は瞼を落とさずに待つ。
        /// 瞼が動いている間は操作を止める。開ききった所で段取りを次の帯へ渡す
        /// </summary>
        void Nap(float dt)
        {
            var pull = Parking;
            var blink = Blink;
            var before = nap;
            nap += dt;
            flow.Held = true;
            // 入れ替えは一度だけ行う。段取り（band）は開ききるまで終わる側のまま置く。並べてある帯（shown）と比べると入れ替えが済んだか分かる
            var swapped = shown != band;
            if (!swapped) Halt(pull, before);
            if (lids < 0f)
            {
                if (nap < pull.LidsAt || flow.Talking) return;
                lids = 0f;
                if (sound != null) sound.Breath(1f, breathRise);
            }
            else lids += dt;
            flow.Freeze(FreezeStep);
            if (!swapped && lids >= blink.SwapAt)
            {
                Dress(band + 1, true);
                // 寝息を消すのと同じ秒で朝の鳥の声を上げる。瞼が開ききる所で入れ替わりが終わる
                var rise = blink.Total - blink.SwapAt;
                if (sound != null)
                {
                    sound.Breath(0f, rise);
                    sound.Dawn(1f, rise);
                }
                // 仮眠から覚めた目は前の道を見ている。瞼が閉じている間に向きを運転席の正面へ戻しておく
                player.Yaw = player.transform.eulerAngles.y;
                player.Pitch = 0f;
            }
            hud.SetFade(blink.Level(lids));
            if (sound != null) sound.Settle(blink.Hear(lids));
            if (lids < blink.Total) return;
            nap = -1f;
            lids = -1f;
            band = shown;
            // 帯の時計は仮眠の間は止めてあった。次の帯を頭から刻む
            clock.Reset();
        }

        /// <summary>
        /// 目を道の先へ向ける。独白の間は調べた物を見ている。車が速さを落として路肩へ動く所が目に入るようにここで向きを戻す。
        /// 向け終えた後は自由に見回せる
        /// </summary>
        void FaceRoad()
        {
            var eye = player.transform.position + Vector3.up * player.EyeHeight;
            player.Face(eye + player.transform.forward * RoadAhead);
        }

        /// <summary>
        /// 仮眠の前に車が路肩へ動いて停まる所を今の時刻の形にする。景色を入れ替えるまで毎フレーム呼ぶ。before はこのフレームで進める前の時刻。
        /// 車は速さを落としながら左へ動く。減速の分だけ目が前へ傾く。走行音は速さに付けて下げる。停まった所でハンドブレーキを引く。
        /// 停まった後はエンジンが止まるのに合わせてエンジンの震えと回転計の針が落ちる。対向車は流れ続ける（<see cref="DriveWorld.Cruise"/>）
        /// </summary>
        void Halt(PullOver pull, float before)
        {
            var cruise = At(band).speed;
            var k = pull.Speed(nap);
            var sideways = napShoulder * pull.Sliding(nap);
            engine = pull.Engine(nap);
            world.Speed = cruise * k;
            world.Lateral = -napShoulder * pull.Side(nap);
            // 左へ動いている間だけ車が進む向きの分だけ左を向く
            world.Heading = sideways > 0f ? -Mathf.Atan2(sideways, Mathf.Max(world.Speed, 0.01f)) * Mathf.Rad2Deg : 0f;
            world.Idling = idleRough * DriveSound.IdleShare(k) * engine;
            player.EyeTilt = new Vector2(cruise * pull.Braking(nap) * surgeTilt, 0f);
            if (sound == null) return;
            if (nap <= pull.StopAt) sound.Pace(k, engine);
            else if (before <= pull.StopAt)
            {
                // 走行の輪を消してエンジンだけの音にした後にハンドブレーキの音へ渡す
                sound.Pace(0f, engine);
                sound.Handbrake();
            }
        }

        /// <summary>
        /// 仮眠から覚めた後のエンジンを掛けるまでを1フレーム進める。アクセルを踏むと鍵を回す音が鳴る。エンジンが掛かった所から車を動かせる。
        /// それまで車は停まったままでペダルもハンドルも車を動かさない
        /// </summary>
        void Rouse(float dt, float pedal)
        {
            if (start.TakeKey(pedal, ManualDrive.Dead) && sound != null) sound.Restart();
            if (!start.TakeCatch(dt, CatchAfter)) return;
            engine = 1f;
            dials.Fire();
            if (sound == null) return;
            sound.Caught(starterFade);
            sound.Dawn(0f, dawnFade);
        }

        /// <summary>
        /// エンジンを掛けて走り出した所で仮眠の段を一度だけ出す。目を開けた所では出さない。
        /// 文を出す所できっかけ（窓）も出す。それまでは窓を調べられない
        /// </summary>
        void Morning()
        {
            if (!start.TakeLine(world.Travelled, morningAfter)) return;
            ShowTrigger(shown);
            Say(DriveIds.Morning);
        }

        /// <summary>
        /// 速さと粗さを道へ渡す。秒数と同じ扱いで毎フレーム渡すので、再生しながら Inspector で速さを触ればその場で効く。
        ///
        /// 手動で運転する帯では、ペダルとハンドルの入力で車を動かし、速さ・道の上の位置と向きと傾き・揺れ・目の傾き・走行音へ渡す。
        /// 字幕が出ている間も読む。村の入口の前まで来ると入力に関わらずブレーキを掛ける（<see cref="TownApproach.Halt"/>）
        /// </summary>
        void Drive(float dt)
        {
            var cruise = At(shown).speed;
            world.Cruise = cruise;
            if (!Driven(shown))
            {
                world.Speed = cruise;
                world.Rough = At(shown).rough;
                return;
            }
            var input = player.MoveInput;
            if (start.Stalled)
            {
                Rouse(dt, input.y);
                return;
            }
            var pedal = input.y;
            // 村の入口の前まで来ても走っていたら車が自分でブレーキを掛ける。踏んでいるアクセルは読まない
            if (approach.Halt(world.Travelled, manual.Speed, landmarkStop, brakeDecel * landmarkBrake))
                pedal = Mathf.Min(pedal, -landmarkBrake);
            manual.Tick(dt, pedal, input.x, Tune(cruise));
            var k = cruise > 0f ? manual.Speed / cruise : 0f;
            var grip = Mathf.Clamp01(k);
            world.Speed = manual.Speed;
            world.Rough = At(shown).rough * manual.Rumble;
            world.Lateral = manual.Lateral;
            world.Heading = manual.Heading;
            // 道の外へ出た側へ車体が傾く。前の景色が傾くので、計器を見ていなくても道から外れた事が分かる
            world.Roll = Mathf.MoveTowards(world.Roll, manual.Verge * vergeRoll, vergeRollRate * dt);
            // 速さが落ちるとエンジンの震えが出てくる。止まっても車内が固まらない
            world.Idling = idleRough * DriveSound.IdleShare(k);
            // 体は切った向きの外へ傾き、目は切った向きへ向く。アクセルで目が上がり、ブレーキで下がる
            world.Lean = Vector3.left * (manual.Wheel * grip * leanShift);
            player.EyeTilt = new Vector2(-manual.Surge * surgeTilt, manual.Wheel * grip * wheelTilt);
            if (sound != null) sound.Pace(k, engine);
        }

        /// <summary>今の値から車の動きの値を作る。cruise は帯の速さ</summary>
        DriveTune Tune(float cruise)
        {
            return new DriveTune
            {
                cruise = cruise,
                top = cruise * topRate,
                creep = creepSpeed,
                gas = gasAccel,
                brake = brakeDecel,
                coast = coastDecel,
                turn = wheelTurn,
                yaw = yawRate,
                align = alignRate,
                swing = swingLimit,
                centre = trackCentre,
                half = TrackHalf,
                verge = trackVerge,
                drag = vergeDrag,
                bend = world.Bend != null ? world.Bend.Curve(world.Travelled) : 0f,
                slip = bendSlip,
            };
        }

        /// <summary>
        /// 手動で運転する帯の操作の案内。調べる対象を見ている間は SceneFlow がその対象の案内を出すので、これは見ていない間だけ出る。
        /// 字幕の間は出さない。家が見えたら停める案内へ替える。車が自分で停まり始めたら案内を消す。操作の案内はアクセルを少し踏めば消え、速さが落ちきるとまた出る。
        /// 仮眠から覚めた後はエンジンを掛ける案内だけを出す。掛け直している間は出さない
        /// </summary>
        void Hint()
        {
            if (!Driven(shown)) return;
            if (flow.Talking) flow.ActionPrompt = null;
            else if (start.Stalled) flow.ActionPrompt = start.Beat == ColdStartBeat.Parked ? StartHint : null;
            else if (approach.Halting) flow.ActionPrompt = null;
            else if (VillageNear()) flow.ActionPrompt = StopHint;
            else flow.ActionPrompt = manual.Gassed < hintGas || manual.Speed <= creepSpeed ? DriveHint : null;
        }

        /// <summary>
        /// 家が見える所で、ブレーキを踏んだまま止まり続けたか。村へ着く一連へ移る合図。
        /// 車が自分で停まった時もブレーキを掛けたまま止まっているのでここで拾う。字幕が出ている間は移らない。読み終える前に黒へ落とさない
        /// </summary>
        bool Parked()
        {
            return manual.Halted >= haltHold && !flow.Talking && (approach.Halting || VillageNear());
        }

        /// <summary>
        /// 家が見えているか。独白を送り切った後で、村の入口の区切りの頭が <see cref="landmarkSpan"/> の間に来ている時。
        /// 入口を置けなかった道では農家の前にいる時
        /// </summary>
        bool VillageNear()
        {
            if (!croftsDue) return false;
            return approach.Placed ? approach.Near(world.Travelled, landmarkSpan) : CroftNear();
        }

        /// <summary>出ている農家の乗った区切りが <see cref="villageSpan"/> の間に来ているか</summary>
        bool CroftNear()
        {
            for (var i = 0; i < crofts.Length; i++)
            {
                var held = crofts[i];
                // 農家の乗らない区切りにも空の入れ物がある
                if (held == null || !held.activeSelf || held.transform.childCount == 0) continue;
                if (TownApproach.Within(SliceZ(held), villageSpan)) return true;
            }
            return false;
        }

        /// <summary>
        /// 入れ物 held の乗った区切りの頭の z。帯の入れ物の中の値で読む。入れ物はハンドルで左右へ動く。
        /// 区切りに乗っていなければどの距離にも入らない値を返す
        /// </summary>
        static float SliceZ(GameObject held)
        {
            var slice = held.transform.parent;
            return slice != null ? slice.localPosition.z : float.NegativeInfinity;
        }

        /// <summary>窓を開けた後の大きく吸う息を、予定の時刻に一度だけ鳴らす</summary>
        void Breathe()
        {
            if (inhaleAt < 0f || Time.time < inhaleAt) return;
            inhaleAt = -1f;
            if (sound != null) sound.Inhale();
        }

        /// <summary>
        /// 煙草に火を点け、一服して、窓を下ろしてから独白を出す。
        ///
        /// 対象そのものの文（「煙草に火をつけ、窓を開ける」）は SceneFlow が先に出すので、
        /// それを送り切るまで待つ。待たずに始めると、字幕の裏で火が点いて煙が立つ
        /// </summary>
        System.Collections.IEnumerator Smoking()
        {
            while (flow.Talking) yield return null;

            // 火を点けて吸うところまでは Cigarette の時刻表どおり。
            // **吐くところまで任せない。** あちらは吸い終わって 0.55 秒で吐き始めるが、
            // 窓を下ろす音は 4.45 秒あるので、任せると窓の途中で吐いてしまう。
            // 順は「火を点ける → 吸う → 窓が下りる → 吐く」でなければならない
            if (smoke != null) smoke.Ink = SmokeInk;
            if (lips != null) lips.Take();
            cigarette.Light(drags);
            var lit = Time.time;
            bool struck = false, drawing = false;
            var drawn = SmokeBeats.DragAt(0, drags) + SmokeBeats.DragSeconds;
            while (cigarette.Smoking && Time.time - lit < drawn)
            {
                // 火が移ったら、口元に広がる煙ではなく、煙草の先から一筋を昇らせる。広がる煙は暗い車内では薄いもやにしか見えない
                if (smoke != null && smoke.Emitting && !smoke.Wisping) smoke.Smolder(CigaretteTip, false);
                if (!struck && Time.time - lit >= SmokeBeats.LitAt)
                {
                    struck = true;
                    if (lips != null) lips.Strike(SmokeBeats.FlameSeconds);
                }
                if (!drawing && Time.time - lit >= SmokeBeats.DragAt(0, drags))
                {
                    drawing = true;
                    if (lips != null) lips.Draw(SmokeBeats.DragSeconds);
                }
                flow.Freeze(FreezeStep);
                yield return null;
            }

            // 吸い終わったところで Cigarette を降ろす。ここから先はこちらで組む。
            // Stop は煙も止めるので、すぐ続きを出す。独白を読む速さはプレイヤー次第なので時刻では止めない（暗転のところで Dress が畳む）
            cigarette.Stop();
            if (smoke != null) smoke.Smolder(CigaretteTip, false);

            if (sound != null) { sound.WindowDown(); sound.Open(true); }
            Drift(true);
            yield return Wait((sound != null ? sound.WindowSeconds : 0f) + beforeExhale);

            // 窓が下りきってから吐く。煙のひと吹きも合わせる
            if (sound != null) sound.Exhale();
            if (smoke != null) smoke.Blow(SmokeBeats.BlowSeconds, SmokeLean);
            yield return Wait((sound != null ? sound.ExhaleSeconds : 0f) + afterSmoke);

            clock.Trigger();
            Speak();
        }

        /// <summary>煙を立てる所。くわえた煙草の火の先。煙草が無ければ null（口元から）</summary>
        Transform CigaretteTip { get { return lips != null ? lips.Tip : null; } }

        /// <summary>吐く息の濃さの倍率（<see cref="SmokePuffs.Ink"/>）。雨の筋と街灯の光が動く後ろでも煙が追える濃さ</summary>
        const float SmokeInk = 1.6f;
        /// <summary>
        /// 吐く向きの足し。開いた窓（右）へ寄せて、少し上げる。
        /// 前の下へ吐くと、計器盤の中へ入って見えない
        /// </summary>
        static readonly Vector3 SmokeLean = new Vector3(0.42f, 0.32f, 0f);

        /// <summary>今の景色の独白を積む</summary>
        void Speak()
        {
            var lines = Say(DriveIds.Page(band));
            if (lines == null || lines.Count == 0) return;
            // チップの帯の独白なら、一行目が字幕に出たところで曲を入れる（LateUpdate）
            if (band == route.BandOf(DriveIds.Chips)) musicCue = lines[0];
            // 最後の景色の独白なら最後の行が字幕に出たところで記憶の霞を掛ける（LateUpdate）
            if (route.IsLast(band) && scentHaze > 0f) scentCue = lines[lines.Count - 1];
        }

        /// <summary>文面のアセットの段を字幕に積んで、積んだ行を返す。段が無ければ知らせて null を返す</summary>
        System.Collections.Generic.IReadOnlyList<string> Say(string id)
        {
            if (script == null) { Debug.LogWarning("DriveDirector: 文面が未接続", this); return null; }
            var page = script.Find(id);
            if (page.id == null) { Debug.LogWarning("DriveDirector: 段が文面に無い: " + id, this); return null; }
            flow.Say(page.Lines);
            return page.Lines;
        }

        /// <summary>乗り込む。一連の演出は Boarding が持つ</summary>
        void Board()
        {
            if (aboard || boarding) return;
            boarding = true;
            StartCoroutine(Boarding());
        }

        /// <summary>
        /// 乗り込みの一連。ドアを開ける音 → 目が運転席へ滑る → ドアを閉める音 →
        /// イグニッション → 黒へ切り替え、動き出しの音 → フェードインして一つ目の景色。
        ///
        /// **aboard はこの一連が終わってから立てる。** 立てた時点で Update が
        /// hud.SetFade を毎フレーム書き始めるので、先に立てるとここで置いた黒が
        /// 次のフレームに上書きされて、暗転そのものが出ない。
        ///
        /// 代わりに flow.Held を先頭で立てる。garage.door は場面を閉じる対象なので、
        /// 「はい」を選んだ時点で SceneFlow が閉じにかかる。Update の flow.Held = true は
        /// aboard が立つまで走らないため、ここで押さえないと演出の途中で場面が終わる
        /// </summary>
        System.Collections.IEnumerator Boarding()
        {
            flow.Held = true;
            // 窓も煙も、始まりは閉め切った車内の扱い
            if (sound != null) sound.Shut();
            Drift(false);
            if (garageOnly != null) garageOnly.SetActive(false);
            // **足音は自分で止める。** Footsteps は CharacterController の velocity を見ていて、
            // PlayerController は CanMove が false のあいだ Move を一度も呼ばない。
            // 呼ばれない限り velocity は最後の値を持ち越すので、座ったまま歩き続けたことになり、
            // 走行中ずっとコンクリートの足音が鳴る。伏せる先がガレージではなく
            // プレイヤーの下にあるので、garage.SetActive(false) では消えない
            if (feet != null) feet.enabled = false;
            // 体の歩きも同じ理由で止める。止めないと、ドアが開くのを待つあいだ足踏みを続ける
            var motion = body != null ? body.GetComponent<BodyMotion>() : null;
            if (motion != null) motion.enabled = false;
            player.CanMove = false;

            // 板は閉じた姿から始める
            if (carDoor != null) carDoor.Set(0f);

            // **目の高さを足元へ写してから、足元そのものを目にする。**
            //
            // seat は足元ではなく目の位置。PlayerController は毎フレーム eye を
            // 足元から EyeHeight だけ上へ置き直すので、EyeHeight を 0 にして
            // 足元そのものを目として扱う。立っていたときの 1.6 のままだと目が屋根（1.52）の
            // 上へ突き抜け、車内のどの対象も判定の距離から外れて、
            // 一つ目のきっかけすら調べられなくなる。車内は座ったまま歩かないので、
            // 足元の高さはもう誰も使わない。
            //
            // 写さずに EyeHeight だけ 0 にすると、その 1 フレームで目が 1.6 m 落ちてしまう
            var eye = player.transform.position + Vector3.up * player.EyeHeight;
            // 体は Player の子なので、根を目へ上げた分だけ体の根を下げて地に残す。
            // 運転席の形（BuildDrive.Protagonist）も、この下げた根で解いてある
            if (body != null) body.transform.localPosition += Vector3.down * player.EyeHeight;
            player.EyeHeight = 0f;
            player.transform.position = eye;

            var seatYaw = seat != null ? seat.eulerAngles.y : player.Yaw;
            var sit = seat != null ? seat.position : eye;
            float yaw, pitch;

            // 蝶番から見た目の向き。閉じた板が 0 度、開ききった板が CarDoor.Swing 度。
            // 開くにつれ carDoor は回るので、向きの基は閉じているうちに控えておく
            var stood = player.transform.position;
            var hinge = carDoor != null ? carDoor.transform.position : stood;
            var along = carDoor != null ? -carDoor.transform.forward : Vector3.back;
            var outward = carDoor != null ? carDoor.transform.right : Vector3.right;
            var flat = stood - hinge;
            flat.y = 0f;
            var stoodFar = Mathf.Max(flat.magnitude, 1e-3f);
            var high = stood.y;
            var bearing = Mathf.Atan2(Vector3.Dot(flat, outward), Vector3.Dot(flat, along)) * Mathf.Rad2Deg;

            // ---- 一。立ったところでドアの方を向く ---------------------------------
            //
            // **足は動かさない。** ただし開ききった板より前（<see cref="CarDoor.Swing"/> 度
            // より大きい角）に立っていたときだけは、車体沿いに後ろへ滑らせる。
            // そこは開いた板の向こう側で、開いてしまうと板が目と戸口の間に立つ。
            // 板が閉じているうちなら邪魔は無いので、滑るのはこの段のあいだ。
            // 動くのは蝶番を中心にした弧の上だけで、車から離れはしない
            var kept = Mathf.Min(bearing, CarDoor.Swing);
            var stand = Reckon(hinge, along, outward, kept, stoodFar, high);
            Aim(stand, DoorAt(), out yaw, out pitch);
            yield return Slew(stood, stand, player.Yaw, yaw, player.Pitch, pitch, doorFace);
            bearing = kept;
            var way = (stand - hinge); way.y = 0f; way = way.normalized;

            // ---- 二。板が開く。迫ってきたぶんだけ譲る ----------------------------
            //
            // **退いてから開けるのではなく、立った場所から開ける。**
            // 決め打ちの場所へ先に退かせると、ドアのすぐ脇にいたときに
            // 2 m 以上も離れてから開くことになり、ドアから離れて見える。
            //
            // 板は目の高さを薙いで開くので、面が来たぶんだけは譲らざるを得ない。
            // 譲るのは蝶番から遠ざかる向きだけで、譲り終わるのは面が目の脇を
            // 通り過ぎるその瞬間。調べられる立ち位置 566 通りで測ると、
            // 退く距離は平均 0.44 m に収まる

            // 譲り終えた先と、面が目の脇を通り過ぎる頃合い
            var far = stoodFar;
            var pass = 1f;
            for (var s = 0f; s <= 1.0001f; s += 0.005f)
            {
                var turn = Ease(s) * CarDoor.Swing;
                far = Mathf.Max(far, Yield(bearing, turn));
                if (pass >= 1f && turn >= bearing) pass = s;
            }

            if (sound != null) sound.DoorOpen();
            for (var t = 0f; t < doorSwing; t += Time.deltaTime)
            {
                var k = doorSwing <= 0f ? 1f : t / doorSwing;
                if (carDoor != null) carDoor.Set(Ease(k));
                var gave = Mathf.Lerp(stoodFar, far, Ease(pass <= 0f ? 1f : k / pass));
                var at = hinge + way * gave;
                player.transform.position = new Vector3(at.x, high, at.z);
                // 板が開くにつれ取っ手も外へ出る。目はそれを追う
                Aim(player.transform.position, DoorAt(), out yaw, out pitch);
                player.Yaw = yaw;
                player.Pitch = pitch;
                flow.Freeze(FreezeStep);
                yield return null;
            }
            if (carDoor != null) carDoor.Set(1f);
            var stop = hinge + way * far;
            var clear = new Vector3(stop.x, high, stop.z);
            player.transform.position = clear;
            Aim(clear, DoorAt(), out yaw, out pitch);
            player.Yaw = yaw;
            player.Pitch = pitch;
            yield return Wait(doorHold);

            // ---- 三。戸口をくぐって運転席へ。車内が正面に来る ---------------------
            //
            // **直線で滑らせない。** 退いた場所から座席へ真っ直ぐ引くと、開いた板の
            // 外を掠めて斜めに吸い込まれる。戸口を制御点にした二次曲線で回り込ませ、
            // 向きはドアから車内（<see cref="cabinMark"/>）へ振る
            var gate = Gate(sit, clear);
            float inYaw, inPitch;
            Aim(sit, CabinAt(sit), out inYaw, out inPitch);
            var fromYaw = player.Yaw;
            var fromPitch = player.Pitch;
            for (var t = 0f; t < seatMove; t += Time.deltaTime)
            {
                var k = Ease(seatMove <= 0f ? 1f : t / seatMove);
                player.transform.position = Bend(clear, gate, sit, k);
                player.Yaw = Mathf.LerpAngle(fromYaw, inYaw, k);
                player.Pitch = Mathf.Lerp(fromPitch, inPitch, k);
                flow.Freeze(FreezeStep);
                yield return null;
            }
            player.transform.position = sit;
            // **座ったら体は運転席の向きに据え、ここからは首だけで振り向く。**
            // 体は Player の子なので、根を回したままドアを見ると、座った脚ごとドアの方を向く。
            // 根を座席の正面へ戻してから首を制限し、見ている向き（inYaw）は首の側へ移す
            player.transform.rotation = Quaternion.Euler(0f, seatYaw, 0f);
            player.HeadYawLimit = seatedYawLimit;
            player.Yaw = inYaw;
            player.Pitch = inPitch;
            if (body != null) body.Seated = true;
            yield return Wait(sitHold);

            // ---- 四。板の方へ向き直り、引いて閉める -------------------------------
            Aim(sit, DoorAt(), out yaw, out pitch);
            yield return Slew(sit, sit, inYaw, yaw, inPitch, pitch, doorLook);
            for (var t = 0f; t < doorShut; t += Time.deltaTime)
            {
                if (carDoor != null) carDoor.Set(1f - Ease(doorShut <= 0f ? 1f : t / doorShut));
                // 閉まっていく取っ手を目で追う。板より先に前を向くと、
                // 誰も触っていない板が勝手に閉まったように見える
                Aim(sit, DoorAt(), out yaw, out pitch);
                player.Yaw = yaw;
                player.Pitch = pitch;
                flow.Freeze(FreezeStep);
                yield return null;
            }
            if (carDoor != null) carDoor.Set(0f);
            if (sound != null) sound.DoorShut();
            Aim(sit, DoorAt(), out yaw, out pitch);

            // ---- 五。前を向く ----------------------------------------------------
            // 首の制限は、運転席に着いて体を正面へ据えたとき（三の終わり）に掛けてある。
            // **体の向きを決める前に掛けてはいけない。** PlayerController.Yaw は首が制限されていると
            // 体ではなく首を回すので、振り向いた先が体の正面のまま残る
            yield return Slew(sit, sit, yaw, seatYaw, pitch, 0f, faceFront);
            yield return Wait(shutHold);
            if (sound != null) sound.Ignition();

            // **黒へ落ちるのは、イグニッションを鳴らし終える pullHold 秒前。**
            // 黒のまま置く長さが pullHold なので、こうすると黒が明けるのと
            // 鍵の音が鳴り終わるのが同じ瞬間になる。走行音はそこから始まるので、
            // 明けた絵と走り出しの音がぴったり揃う。
            // 音より黒の方が長いときは、鳴らし始めたその場で黒へ落とす
            var lit = sound != null ? sound.IgnitionSeconds : 0f;
            // **掛かったところで震え出す。** 鍵を回している間は静かで、
            // 掛かってから黒へ落ちるまで、走行中よりおさえた震えが続く
            var black = Mathf.Max(0f, lit - pullHold);
            var quake = Mathf.Min(shakeAt, black);
            yield return Wait(quake);
            world.Idling = idleRough;
            engine = 1f;
            dials.Fire();
            // エンジンが掛かったらガレージの空気の音を絞り始める。車が出る所で消える
            if (sound != null) sound.AirOut(black - quake);
            yield return Wait(black - quake);

            // 鳴らし終えてから黒へ落ちるまでに間を置きたいときだけ、その間を埋める。
            // **間が 0 なら何も出さない。** 1 フレームだけ震えて鳴って消えるのは、
            // 演出ではなく不具合に見える
            if (ignitionHold > 0f)
            {
                world.Idling = idleRough;
                if (sound != null) sound.Idle(true);
                yield return Wait(ignitionHold);
            }

            // 黒を置くときだけ幕を下ろす。0 なら幕そのものを出さず、絵が切り替わるだけ
            if (pullHold > 0f) hud.SetFade(1f);
            if (garage != null) garage.SetActive(false);
            world.Rolling = true;
            // 走り出したら揺れは路面が持つ。残すと二重に揺れる
            world.Idling = 0f;
            if (sound != null) { sound.Idle(false); sound.Air(false); }
            Dress(0);
            band = 0;
            // 組み直すのは場面の頭でだけ。帯を跨ぐときには呼ばない
            clock.Reset();
            // **ここでは走行音を鳴らさない。** 黒のあいだはイグニッションの残りが鳴っている
            yield return Wait(pullHold);

            // 明ける。走行音はこの瞬間から。鍵の音が鳴り終わるのもここ
            if (sound != null) { sound.Road(At(0).gravel); sound.Weather(At(0).rain); }
            for (var t = 0f; t < pullFade; t += Time.deltaTime)
            {
                hud.SetFade(pullFade <= 0f ? 0f : 1f - t / pullFade);
                flow.Freeze(FreezeStep);
                yield return null;
            }
            hud.SetFade(0f);
            boarding = false;
            aboard = true;
        }

        /// <summary>演出のあいだ送りを止めておく長さ。秒。毎フレーム延長する</summary>
        const float FreezeStep = 0.25f;

        /// <summary>演出の間。待っているあいだも送りを止めておく</summary>
        System.Collections.IEnumerator Wait(float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.deltaTime)
            {
                flow.Freeze(FreezeStep);
                yield return null;
            }
        }

        /// <summary>両端を緩めた 0〜1。目が急に動き出したり止まったりしないように</summary>
        static float Ease(float k)
        {
            k = Mathf.Clamp01(k);
            return k * k * (3f - 2f * k);
        }

        /// <summary>
        /// 目を from から to へ、向きを yawFrom/pitchFrom から yawTo/pitchTo へ、
        /// seconds 秒かけて移す。両端は緩める。待っているあいだ送りは止めておく
        /// </summary>
        System.Collections.IEnumerator Slew(Vector3 from, Vector3 to,
            float yawFrom, float yawTo, float pitchFrom, float pitchTo, float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.deltaTime)
            {
                var k = Ease(seconds <= 0f ? 1f : t / seconds);
                player.transform.position = Vector3.Lerp(from, to, k);
                player.Yaw = Mathf.LerpAngle(yawFrom, yawTo, k);
                player.Pitch = Mathf.Lerp(pitchFrom, pitchTo, k);
                flow.Freeze(FreezeStep);
                yield return null;
            }
            player.transform.position = to;
            player.Yaw = yawTo;
            player.Pitch = pitchTo;
        }

        /// <summary>from から at を見るときの左右と上下の向き。度。上下は下向きが正</summary>
        static void Aim(Vector3 from, Vector3 at, out float yaw, out float pitch)
        {
            var way = at - from;
            var flat = new Vector2(way.x, way.z).magnitude;
            yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            pitch = flat < 1e-4f ? 0f : -Mathf.Atan2(way.y, flat) * Mathf.Rad2Deg;
        }

        /// <summary>いまのドアの取っ手の座。板が開いていれば一緒に外へ出ている</summary>
        Vector3 DoorAt()
        {
            return carDoor != null ? carDoor.transform.TransformPoint(doorMark) : Vector3.zero;
        }

        /// <summary>目を向ける車内の座</summary>
        Vector3 CabinAt(Vector3 sit)
        {
            return seat != null ? seat.TransformPoint(cabinMark) : sit + Vector3.forward;
        }

        /// <summary>
        /// 板が turn 度のとき、その面から <see cref="doorClear"/> だけ空けるのに
        /// 要る、蝶番からの水平の距離。m。
        ///
        /// 面までの垂線は「蝶番からの距離 × 角の差の正弦」なので、隙間を保つ距離は
        /// その逆数で出る。角の差が閉じるほど遠くへ要求されるが、板の先
        /// （<see cref="doorReach"/>）を越えればもう面は無いので、そこで頭打ちにする
        /// </summary>
        float Yield(float bearing, float turn)
        {
            var off = Mathf.Abs(bearing - turn) * Mathf.Deg2Rad;
            var sin = Mathf.Sin(off);
            if (sin < 1e-3f) return doorReach + doorClear;
            return Mathf.Min(doorReach + doorClear, doorClear / sin);
        }

        /// <summary>
        /// 戸口の通り道。座席から運転席側へ <see cref="doorGate"/> だけ出したところ。
        ///
        /// 前後は目のいる位置に合わせ、戸口の縁（<see cref="doorMouth"/>）で止める。
        /// 座席の真横で決め打ちにすると、戸口の前寄りに立っていたときに
        /// いったん後ろへ振ってから入ることになり、開いた板を掠める
        /// </summary>
        Vector3 Gate(Vector3 sit, Vector3 from)
        {
            if (seat == null) return sit;
            var near = seat.InverseTransformPoint(from);
            return seat.TransformPoint(new Vector3(doorGate, 0f,
                Mathf.Clamp(near.z, doorMouth.x, doorMouth.y)));
        }

        /// <summary>蝶番から見て turn 度・far m のところ。高さは high</summary>
        static Vector3 Reckon(Vector3 hinge, Vector3 along, Vector3 outward, float turn, float far, float high)
        {
            var rad = turn * Mathf.Deg2Rad;
            var at = hinge + (along * Mathf.Cos(rad) + outward * Mathf.Sin(rad)) * far;
            return new Vector3(at.x, high, at.z);
        }

        /// <summary>三点の二次曲線。a から c へ、b の側へ膨らませて</summary>
        static Vector3 Bend(Vector3 a, Vector3 b, Vector3 c, float k)
        {
            var one = 1f - k;
            return one * one * a + 2f * one * k * b + k * k * c;
        }

        /// <summary>
        /// which 番目の帯の景色を並べる。段取りの時計には触らない。
        /// 黒のあいだに呼ばれるので、入れ替えそのものは見えない。
        /// parked を立てると車が停まっていてエンジンも止まっている所から始める（仮眠から覚める所）。きっかけも伏せておく
        /// </summary>
        void Dress(int which, bool parked = false)
        {
            if (which < 0 || which >= route.Count)
            {
                // 普通はここへ来ない。最後の帯は余韻で段取りを止めるので、
                // その先を並べにくることが無い。黙って止めると mesh か当たりの不具合に見えるので、
                // 繋ぎ間違いだと分かるように残す
                Debug.LogWarning("DriveDirector: " + which + " 番目の帯が無い。走りを止める", this);
                world.Rolling = false;
                return;
            }
            shown = which;
            // **速さと粗さをここで渡す。** Update は aboard が立つまで走らないので、
            // 渡さないと黒のあいだも明けるあいだも速さが 0 のままで、
            // フェードが明けたところから走り出すことになる。
            // 景色は走っているところから始まらなければならない。停まった所から始める時だけ速さを0にする
            var pace = parked ? 0f : 1f;
            world.Speed = At(which).speed * pace;
            world.Cruise = At(which).speed;
            world.Rough = At(which).rough;
            // 車は帯の速さで真っ直ぐ走っている所から始める。前の帯で左右へ動いた分や傾きは残さない。
            // 手動で運転する帯は轍のある道の真ん中から始める。左右のどちらへも同じだけ動ける
            manual.Reset(world.Speed, Driven(which) ? trackCentre : 0f);
            if (parked)
            {
                engine = 0f;
                start.Park();
            }
            else start.Reset();
            world.Lateral = manual.Lateral;
            world.Heading = 0f;
            world.Roll = 0f;
            world.Lean = Vector3.zero;
            world.Idling = 0f;
            player.EyeTilt = Vector2.zero;
            flow.ActionPrompt = null;
            if (sound != null) sound.Pace(pace, pace);
            inhaleAt = -1f;
            // 手動で運転する帯だけ道が曲がる。並べ直す前に渡す。
            // 再生していない間は曲げない。再生せずに撮る道具がシーンの区切りに歪めた形を残さないため
            world.Bend = Driven(which) && bendDegrees != 0f && Application.isPlaying
                ? new RoadBend(bendFirst, bendLength, bendGap, bendDegrees)
                : null;
            world.Dress(which);
            world.Rewind();
            ShowTrigger(parked ? -1 : which);
            Arms(which);
            // 空と灯りもここで差し替える。**黒のあいだに呼ばれるのが要る。**
            // 走っている最中に時間帯が変わると、夜から朝へ切り替わるその一瞬が見える
            ShowSky(which);
            At(which).sky.Apply(sun, eye, beams);
            // 走行音も黒のあいだに入れ替える。舗装のまま続く景色では鳴らし直さない。
            // 乗り込みのときだけ Boarding が明けてから鳴らすので、ここでは出さない
            if (aboard && sound != null) sound.Road(At(which).gravel);
            // 雨は景色が持つ。風防の水とワイパーも音も、降っている景色でだけ出す
            if (rainRig != null) rainRig.SetActive(At(which).rain);
            if (aboard && sound != null) sound.Weather(At(which).rain);
            // 煙は景色を跨がない。黒のあいだに畳む
            if (smoke != null) smoke.Cancel();
            if (lips != null) lips.PutAway();
            // 窓も景色を跨がない。開けたのは前の景色の中の話。
            // **寄せずにその場で戻す。** 寄せると、次の景色が窓の開いた音から始まって
            // 1.6 秒かけて閉まっていく
            if (sound != null) sound.Shut();
            // 煙の流れも戻す。窓を開けるまでは真っ直ぐ立ちのぼる
            Drift(false);
            // 家は独白を送り切ってから出す。景色に入った時点では小麦だけ
            croftsDue = false;
            HideTown();
            // 景色は黒の間か絵の切り替わりで入れ替わる。針はその景色の速さとエンジンの掛かり具合を指している所から始める
            Gauges(0f, true);
        }

        /// <summary>
        /// 煙を窓の方へ流すか。**窓を開けるまでは流さない。**
        /// 閉め切った車内で煙が横へ持っていかれる理由が無い。
        /// 開けた瞬間から、開いた窓（運転席側＝右）の方へ抜けていく
        /// </summary>
        void Drift(bool open)
        {
            if (smoke != null) smoke.Pull = open ? Vector3.right * SmokePull : Vector3.zero;
        }

        /// <summary>窓を開けたあと煙が窓の方へ引かれる強さ。m/秒²</summary>
        const float SmokePull = 0.25f;

        /// <summary>
        /// 村の入口の無い道で、曲がりの繰り返しを終える時に最後の曲がりの終わりまでに残す距離。m。この距離だけ手前から農家を出し始める。
        /// 道の先（<see cref="croftFrom"/>）に出た農家が停める案内の出る距離（<see cref="villageSpan"/> の奥の端）へ入るまでに走る分を、
        /// <see cref="townSight"/> に加える
        /// </summary>
        float TownLead { get { return townSight + Mathf.Max(0f, croftFrom - villageSpan.y); } }

        /// <summary>
        /// 独白を送り切った所で朝の道の終わりを決める。
        ///
        /// **村の入口は霧の奥に置く。** 入口は沿道の区切りの1つに載っている。載せたままだと区切りが道の奥（110 m先）へ回ってきた所でいきなり出る。
        /// 霧はその距離では半分しか掛からないので、21 mある塔は出た瞬間にはっきり見える。
        /// 区切りから外して <see cref="landmarkAhead"/> m以上先へ置くと、置いた時にはほとんど見えず、走るにつれて靄の中から少しずつ現れる
        /// （<see cref="DriveWorld.Stand"/>）。
        ///
        /// 曲がりの繰り返しもここで終える。入口の手前に <see cref="landmarkStraight"/> m以上の真っ直ぐな道が残るように最後の曲がりを選ぶ。
        /// 入口は残りの曲がりの向こうに見えてきて、曲がりを抜けた先の真っ直ぐな道の脇に来る。
        ///
        /// 入口の入れ物が無ければ、農家の前で停める形にする。曲がりは <see cref="TownLead"/> で終える。
        /// 入れ物があっても今の帯の沿道に載っていなければ置けない。その時も農家の前で停める形になる。自動で走る帯の独白の終わりがこれに当たる
        /// </summary>
        void EndRoad()
        {
            if (landmark == null)
            {
                if (world.Bend != null) world.Bend.Close(world.Travelled, TownLead);
                return;
            }
            var bendEnd = float.NegativeInfinity;
            if (world.Bend != null)
            {
                world.Bend.Close(world.Travelled, TownApproach.BendLead(landmarkAhead, landmarkStraight, bendLength + bendGap));
                bendEnd = world.Bend.End;
            }
            var at = world.Stand(landmark.transform, TownApproach.Site(world.Travelled, landmarkAhead, bendEnd, landmarkStraight));
            if (at < 0f) return;
            approach.Place(at);
            landmark.SetActive(true);
        }

        /// <summary>小麦畑の農家と村の入口を伏せる。農家は区切りごとに 1 つあるのでまとめて切る</summary>
        void HideTown()
        {
            for (var i = 0; i < crofts.Length; i++)
                if (crofts[i] != null) crofts[i].SetActive(false);
            if (landmark != null) landmark.SetActive(false);
            approach.Reset();
        }

        /// <summary>
        /// 道の先から入ってくる区切りにだけ農家を載せる。
        ///
        /// **一度に全部出さない。** 独白を送り切った瞬間に出すと、すぐ横にも
        /// 目の前にも家が湧いて見える。区切りは環を回って道の先（110 m）から
        /// 入ってくるので、そこまで下がった区切りにだけ載せれば、
        /// 家はいつも遠景から現れて近づいてくる。
        ///
        /// **村の入口を置いた道では農家を出さない。** 農家は環の区切りに載っているので道の奥でいきなり出る。目当ては入口だけにする
        /// （<see cref="EndRoad"/>）。
        ///
        /// 入口を置けなかった道が曲がる帯では最後の曲がりの終わりの <see cref="TownLead"/> m手前まで待つ。
        /// そこから出し始めると家は曲がりの先に現れる。停める案内は曲がりを抜ける手前で出る
        /// </summary>
        void AdmitCrofts()
        {
            if (!croftsDue || approach.Placed) return;
            if (world.Bend != null && world.Travelled < world.Bend.End - TownLead) return;
            for (var i = 0; i < crofts.Length; i++)
            {
                var held = crofts[i];
                if (held == null || held.activeSelf) continue;
                if (SliceZ(held) < croftFrom) continue;
                held.SetActive(true);
            }
        }

        /// <summary>which 番目の帯の空の物だけ出す。-1 でどれも出さない</summary>
        void ShowSky(int which)
        {
            for (var i = 0; i < skies.Length; i++)
                if (skies[i] != null) skies[i].gameObject.SetActive(i == which);
        }

        /// <summary>which 番目の帯のきっかけだけ出す。-1 でどれも出さない</summary>
        void ShowTrigger(int which)
        {
            for (var i = 0; i < triggers.Length; i++)
                if (triggers[i] != null) triggers[i].SetActive(i == which);
        }

        /// <summary>
        /// which 番目の帯の腕の形にする。手動で運転する帯だけハンドルに手を乗せ、ほかは腕組み。
        /// -1（走り出す前）も腕組み。
        ///
        /// 最後の帯だけは原作どおり手動運転なので、ハンドルに手を乗せる。帯と一緒に黒のあいだに入れ替わる
        /// </summary>
        void Arms(int which)
        {
            if (body != null) body.UseAlternate = Driven(which);
        }

        // ---- 記憶する・思い出す ------------------------------------------------

        /// <summary>残す形。乗り込んだ後か、走っている帯</summary>
        [System.Serializable]
        public sealed class Memo
        {
            public bool aboard;
            public int band = -1;
        }

        public string MemoryKey { get { return "drive.band"; } }

        /// <summary>
        /// 乗り込みの一連の間は残さない。乗った後は、帯を走っている間（Running）だけ。
        /// 独白・余韻・暗転・明け・仮眠の一連、仮眠から覚めて仮眠の段を出すまで、村へ着く一連の間は残さない（その帯のきっかけを調べる前へ戻る）
        /// </summary>
        public bool Settled
        {
            get
            {
                if (boarding) return false;
                if (!aboard) return true;
                return clock.Beat == DriveBeat.Running && nap < 0f && start.Beat == ColdStartBeat.Off && !arrival.Underway && !handedOver;
            }
        }

        public string Capture()
        {
            return aboard && band >= 0 ? JsonUtility.ToJson(new Memo { aboard = true, band = band }) : null;
        }

        /// <summary>乗った後なら、乗り込みの一連を出さずに運転席に座った形にし、その帯を頭から並べて走らせる</summary>
        public void Restore(string data)
        {
            if (string.IsNullOrEmpty(data)) return;
            var memo = JsonUtility.FromJson<Memo>(data);
            // エディタで当てて撮る時は Awake が鳴らないので、帯の並びをここで写す
            if (route == null) route = new DriveRoute(bands);
            if (memo == null || !memo.aboard || memo.band < 0 || memo.band >= route.Count) return;
            SitNow(memo.band);
        }

        /// <summary>
        /// 乗り込みの一連（<see cref="Boarding"/>）の終わりの形へ一度に置く。ドア・イグニッションの音も、動き出しの暗転も出さない。
        /// 目の高さを足元へ写し（目を足元に置く）、体の根を下げ、運転席の正面に据えて首だけ振れるようにする。
        /// 向きは、あとで残した向きへ置き直される
        /// </summary>
        void SitNow(int which)
        {
            flow.Held = true;
            if (sound != null) sound.Shut();
            Drift(false);
            if (garageOnly != null) garageOnly.SetActive(false);
            if (feet != null) feet.enabled = false;
            var motion = body != null ? body.GetComponent<BodyMotion>() : null;
            if (motion != null) motion.enabled = false;
            player.CanMove = false;
            if (carDoor != null) carDoor.Set(0f);
            if (body != null) body.transform.localPosition += Vector3.down * player.EyeHeight;
            var sit = seat != null ? seat.position : player.transform.position + Vector3.up * player.EyeHeight;
            var seatYaw = seat != null ? seat.eulerAngles.y : player.Yaw;
            player.PlaceAt(sit, seatYaw, seatedYawLimit, 0f, 0f, 0f);
            if (body != null) body.Seated = true;
            if (garage != null) garage.SetActive(false);
            world.Rolling = true;
            world.Idling = 0f;
            engine = 1f;
            Dress(which);
            band = which;
            clock.Reset();
            boarding = false;
            aboard = true;
            // 曲も帯の状態。チップの独白より後の帯なら流しておく（黒から明けるのと一緒にフェードイン）
            if (Application.isPlaying && Scored(which, route.BandOf(DriveIds.Chips))) MusicBed.Play(MusicCue.Drive);
            // 走行音と雨は帯の状態なので鳴らしておく（乗り込みの一連の音とは違う）。エディタで当てて撮る時は鳴らさない
            if (sound == null || !Application.isPlaying) return;
            sound.Idle(false);
            sound.Air(false);
            sound.Road(At(which).gravel);
            sound.Weather(At(which).rain);
        }
    }
}
