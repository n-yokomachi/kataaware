using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace HalfAware
{
    /// <summary>
    /// 歩く・見回す。CharacterController と Input System の Player マップ（Move / Look / Interact）で動く。
    /// カーソルは画面のクリックでロックし、ロック中だけ見回しと移動と調べる操作を受け付ける。
    /// 二択の札を出している間（<see cref="Pointing"/>）だけは、カーソルを出してロックを外し、マウスを札へ回す。
    /// 調べた物や話す相手へは目を回し（<see cref="Face"/>・<see cref="Follow"/>）、調べている間は見回しを封じる（<see cref="HoldLook"/>）。
    /// SceneFlow より先に Update が走るよう実行順を前に置く
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        public const float WalkSpeed = 1.4f;         // m/s。歩きの一巡とほぼ同じ速さ
        public const float RunSpeed = 3.0f;          // m/s。Shift を押している間
        public const float StandingEyeHeight = 1.6f;
        /// <summary>上を向ける限り。度</summary>
        public const float PitchUpLimit = 80f;
        /// <summary>
        /// 下を向ける限り。度。**主人公の性別は対面まで見せない**（シナリオ設計 1 節）。
        /// 体の胸が画面の下の縁に入り始めるのは、立って 47 度・座って 56 度なので、その手前で止める。
        /// 演出が視線を寄せるとき（JackPull・JackPlug など）も、この範囲に収める
        /// </summary>
        public const float PitchDownLimit = 40f;
        // 度 / ピクセル。試作は 0.0022 rad/px（＝ 0.126）だったが、実画面で速すぎたので半分にした（0.063）。
        // 2026-09-28 に「カメラ回転のスピードをもっと落として」と言われ、さらに 2/3 に落とした（0.042）。
        // 2026-09-28 にオーナーの指示で半分にした（「カメラの速さはデフォルト（1x）を今の1/2に」、0.021）。
        // **場面をまたいで効く。** 自室も路地裏も車内も同じ速さで振れる
        /// <summary>見回しの元の速さ。度 / ピクセル。コンソールの設定の「カメラの速さ」が 1 倍の時の速さ</summary>
        public const float BaseLookSensitivity = 0.021f;

        /// <summary>
        /// マウス（とポインター）で見回す速さ。度 / ピクセル。元の速さ（<see cref="BaseLookSensitivity"/>）に、コンソールの設定の
        /// 「カメラの速さ」の倍率（<see cref="GameSettings.LookScale"/>、0.25〜2 倍）を掛ける。
        /// スティックは <see cref="StickLookSpeed"/>（同じ倍率が掛かる）。倍率は見回しにだけ効く。
        /// 調べた物へ目を向ける動き（<see cref="Face"/>・<see cref="Follow"/>）は秒で決まるので、倍率に関わらない
        /// </summary>
        public static float LookSensitivity { get { return BaseLookSensitivity * GameSettings.LookScale.Value; } }

        /// <summary>
        /// ゲームパッドの右スティック（とジョイスティックのハット）で見回す速さ。倒しきった時の度 / 秒。倒した量に比例する。
        /// スティックは毎フレーム「どれだけ倒しているか」（-1〜1）を返すので、マウスの度 / ピクセルを掛けると
        /// 倒しきっても 1 フレームに 0.042 度（60 fps で毎秒 2.5 度）にしかならず、使えなかった（2026-09-28）。
        ///
        /// 初めの 120 の根拠: 据え置きの一人称の既定の見回し（倒しきって毎秒 150〜200 度ほど）より遅めにした。
        /// オーナーはマウスの見回しを二度落としており（0.126 → 0.063 → 0.042）、歩いて眺める遊びなので速く回す要が無い。
        /// 2026-09-28 にオーナーの指示で、マウスと一緒に半分にした（「カメラの速さはデフォルト（1x）を今の1/2に」、120 → 60）。
        /// 倒しきって 6 秒で一回り、半分倒せば毎秒 30 度。上下も同じ速さ（マウスと同じく左右と上下を揃える）。
        /// コンソールの設定の「カメラの速さ」の倍率（<see cref="GameSettings.LookScale"/>）も掛かる
        /// </summary>
        public const float StickDegreesPerSecond = 60f;

        /// <summary>スティックで見回す速さ。度 / 秒。<see cref="StickDegreesPerSecond"/> × 設定の倍率</summary>
        public static float StickLookSpeed { get { return StickDegreesPerSecond * GameSettings.LookScale.Value; } }

        /// <summary>
        /// 見回しの入力を、この一フレームで回す角度（度。x が左右、y が上下で上が正）にする。
        /// stick が false ならマウス（とポインター）の動いた画素で、<see cref="LookSensitivity"/> を掛ける（秒は関わらない）。
        /// true ならスティックの倒した量（大きさは 1 までに収める）で、<see cref="StickLookSpeed"/> × deltaTime を掛ける
        /// </summary>
        public static Vector2 LookTurn(Vector2 input, bool stick, float deltaTime)
        {
            if (!stick) return input * LookSensitivity;
            return Vector2.ClampMagnitude(input, 1f) * (StickLookSpeed * Mathf.Max(0f, deltaTime));
        }

        /// <summary>見回しの入力が、スティック（倒した量で来る物）からか。マウス・ペン・タッチ（動いた画素で来る物）でなければ true</summary>
        public static bool FromStick(InputControl control)
        {
            return control != null && !(control.device is Pointer);
        }
        /// <summary>
        /// 調べた物や話す相手へ目を向けるのにかける秒（<see cref="Face"/>・<see cref="Follow"/>）。
        /// 動き出しと止まりはなめらかに（<see cref="Gaze.Ease"/>）。
        /// 0.3 秒では「インタラクトする際のカメラ移動はもっとゆっくり」と差し戻された（2026-09-27）。
        /// 場面 4 の記憶の頭で名を呼ぶ人へ向けるのも同じ秒（回る角度が大きい時は、速さの上限に合わせて延びる。<see cref="Follow"/>）
        /// </summary>
        public const float FaceSeconds = 1.0f;
        /// <summary>動いている相手を追うときの遅れ。秒（<see cref="Follow"/>、<see cref="Gaze.Chase"/>）</summary>
        public const float FollowLag = 0.12f;
        /// <summary>
        /// 追っている相手が画面の真ん中からこの度の内で動く間は、目を動かさない（<see cref="Gaze.Slack"/>）。
        /// 1.5 m 先で頭が 4 cm 動くと 1.5 度。立つ人の揺れには付いて行かず、歩く人にはこの度だけ遅れて付いて行く
        /// </summary>
        public const float FollowSlack = 0.9f;

        [SerializeField] InputActionAsset actions;
        [SerializeField] Transform eye;
        [Tooltip("目は背骨の中心ではなく顔にある。体の前へこれだけ出す。メートル")]
        [SerializeField] float eyeLead = 0.22f;

        CharacterController body;
        readonly HeadTurn head = new HeadTurn();
        InputAction move;
        InputAction look;
        InputAction interact;
        float pitch;
        bool pointing;
        /// <summary>見回しを封じている者。調べている SceneFlow、話している DiveDirector、開けている戸など</summary>
        readonly System.Collections.Generic.HashSet<object> lookHolds = new System.Collections.Generic.HashSet<object>();
        /// <summary>歩きを封じている者。見回しと同じ者が、調べている間だけ封じる</summary>
        readonly System.Collections.Generic.HashSet<object> moveHolds = new System.Collections.Generic.HashSet<object>();
        bool facing;
        bool following;
        Transform faceTarget;
        /// <summary>止まった物ならその置き場。追う相手なら、相手からのずれ</summary>
        Vector3 facePoint;
        float faceClock;
        /// <summary>目の回る速さの上限。度/秒。0なら上限なし（<see cref="Follow"/>）</summary>
        float faceRate;
        float faceSeconds;
        Vector2 faceFrom;
        /// <summary>目を向ける動きが最後に書いた向き。ほかの誰かが書き換えたかを見る</summary>
        Vector2 faceWrote;

        /// <summary>走っているときの速さ。押している間だけ上げる</summary>
        public static float Speed(bool running)
        {
            return running ? RunSpeed : WalkSpeed;
        }

        /// <summary>借りた体の速さ。倍率が 0 以下なら基準のまま歩かせる</summary>
        public static float Speed(bool running, float scale)
        {
            return Speed(running) * (scale > 0f ? scale : 1f);
        }

        /// <summary>
        /// 歩く速さの倍率。基準が 1。場面 4 は記憶ごとに借りる体が違い、
        /// 六歳の子と七十八歳の老人が同じ速さで歩くと体を借りている感じが消える。
        /// 直列化しない。掛けるのは場面の側で、場面を抜ければ 1 へ戻す
        /// </summary>
        public float SpeedScale { get; set; } = 1f;

        /// <summary>今このフレームで走っているか。動作確認から読む</summary>
        public bool Running { get; private set; }

        /// <summary>false の間は見回しだけできる（座っている、演出中など）</summary>
        public bool CanMove { get; set; } = true;

        /// <summary>false の間は見回しも受け付けない。自動で進む演出のあいだに使う</summary>
        public bool CanLook { get; set; } = true;

        /// <summary>
        /// 歩けるまま、まだ終わっていない会話の行を聞いているか（場面 4 で行を全部もう読んだ会話が流れている間、<c>DiveDirector.Overhear</c>）。
        /// 会話の終わりを待って動く人（<c>HandInHand.Free</c>）は、主が歩けるだけでは会話が終わったと見ない
        /// </summary>
        public bool Listening { get; set; }

        /// <summary>足元からカメラまでの高さ。座位と立位で変える</summary>
        public float EyeHeight { get; set; } = StandingEyeHeight;

        /// <summary>カメラ。位置と向きの読み取りに使う</summary>
        public Transform Eye => eye;

        public static bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;

        /// <summary>このフレームで調べる操作（E か左クリック）が押されたか。ロック中だけ true になる</summary>
        public bool InteractPressed { get; private set; }

        /// <summary>
        /// 調べる操作（<see cref="InteractPressed"/> と同じ入力）を押し続けているか。ロック中に押し始めた入力だけを数えるので
        /// カーソルをロックするためのクリックは入らない。二択の札を指している間（<see cref="Pointing"/>）は false
        /// </summary>
        public bool InteractHeld { get; private set; }

        /// <summary>
        /// 上下の送り。1 で上（車輪を奥へ回す・上の矢印・PageUp）、-1 で下、0 で据え置き。
        /// 場面 4 の板の `潜る`・`切断` の選びが読む。TAB のコンソールは自分で鍵盤を読む
        /// </summary>
        public int LogStep { get; private set; }

        /// <summary>
        /// 二択の札をマウスで指している間。true にするとカーソルを出してロックを外し、false に戻すとロックして隠す。
        ///
        /// そのあいだ見回しと歩きは止まる。左右（<see cref="ChoiceStep"/>）と E（<see cref="InteractPressed"/>）は今どおり読むが、
        /// 左クリックは調べる操作にせず、カーソルの位置（<see cref="Pointer"/>）と一緒に札の当たりへ回す。
        /// クリックでロックし直すこともしない。
        /// TAB のコンソールは開く前のカーソルを覚えて閉じると戻すので、二択の間に開け閉めしてもロックは外れたまま
        /// </summary>
        public bool Pointing
        {
            get { return pointing; }
            set
            {
                if (pointing == value) return;
                pointing = value;
                if (value) Free();
                else Lock();
            }
        }

        /// <summary>カーソルの位置。画面の座標。<see cref="Pointing"/> の間だけ書き直す</summary>
        public Vector2 Pointer { get; private set; }

        /// <summary>このフレームで左ボタンを押したか。<see cref="Pointing"/> の間だけ true になる</summary>
        public bool PointerPressed { get; private set; }

        /// <summary>このフレームで左ボタンを離したか。<see cref="Pointing"/> の間だけ true になる</summary>
        public bool PointerReleased { get; private set; }

        /// <summary>
        /// 二択の左右。-1 が左、+1 が右、倒していなければ 0。
        /// 押した瞬間を取るのは呼び手の仕事で、ここは倒れ具合をそのまま渡す
        /// </summary>
        public int ChoiceStep { get; private set; }

        /// <summary>
        /// 縦に並べた問いの上下の倒れ具合。下へ倒すと 1（次の行）、上へ倒すと -1。読む条件は <see cref="ChoiceStep"/> と同じ。
        /// 前後へ倒していない時は、上下の送り（<see cref="LogStep"/>。上下の矢印とホイール）を読む
        /// </summary>
        public int ChoiceRowStep { get; private set; }

        /// <summary>
        /// このフレームの歩く入力。x が左右で y が前後。-1から1。カーソルを掴んでいる間だけ読み、コンソールを開いている間と札を指している間は0。
        /// 歩けない場面（<see cref="CanMove"/> が false）でも読むので、場面8の朝の道の運転がこれを使う
        /// </summary>
        public Vector2 MoveInput { get; private set; }

        /// <summary>
        /// 座っている間、左右に振れる角度。度。片側の値。0 以下なら体ごと回れる。
        /// 立ち上がるときは ReleaseHead を呼んで、首の向きを体へ渡す
        /// </summary>
        public float HeadYawLimit
        {
            get { return head.Limit; }
            set { head.Limit = value; }
        }

        /// <summary>体から見た首の向き。度</summary>
        public float HeadYaw { get { return head.Yaw; } }

        /// <summary>首の制限を解き、溜めていた向きを体へ移す。見た目は繋がったまま</summary>
        public void ReleaseHead()
        {
            var carried = head.Release();
            if (Mathf.Abs(carried) > 1e-4f) transform.Rotate(0f, carried, 0f);
        }

        /// <summary>
        /// 立ち位置・体の向き・首の限りと向き・上下・目の高さを一度に置く。思い出した時に、記憶した形へ戻すのに使う
        /// （<see cref="SceneMemory.Place"/>）。CharacterController のコライダーを切ってから動かす（入れたままだと床や壁に押し出される）。
        /// 目を向ける動きはやめ、目の置き場もその場で書き直す（最初のフレームから置いた形で映る）
        /// </summary>
        public void PlaceAt(Vector3 position, float bodyYaw, float headLimit, float headYaw, float pitchDegrees, float eyeHeight)
        {
            StopFacing();
            head.Release();
            head.Limit = headLimit;
            var hull = body != null ? body : GetComponent<CharacterController>();
            var was = hull != null && hull.enabled;
            if (was) hull.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, bodyYaw, 0f));
            if (was) hull.enabled = true;
            if (head.Limited) head.Set(headYaw);
            Pitch = pitchDegrees;
            EyeHeight = eyeHeight;
            if (eye != null) Aim();
        }

        /// <summary>
        /// 向きを変えずに足元だけを運ぶ。演出がプレイヤーを少しずつ下がらせる時や、椅子へ座らせる時に毎フレーム呼ぶ。
        /// CharacterController のコライダーを切ってから動かす（<see cref="PlaceAt"/> と同じ）
        /// </summary>
        public void Slide(Vector3 position)
        {
            var hull = body != null ? body : GetComponent<CharacterController>();
            var was = hull != null && hull.enabled;
            if (was) hull.enabled = false;
            transform.position = position;
            if (was) hull.enabled = true;
        }

        /// <summary>左右の向き。度。体と首を合わせた向きを指す。演出から正面へ戻すのに使う</summary>
        public float Yaw
        {
            get { return transform.eulerAngles.y + head.Yaw; }
            set
            {
                if (head.Limited) head.Set(Mathf.DeltaAngle(transform.eulerAngles.y, value));
                else transform.rotation = Quaternion.Euler(0f, value, 0f);
            }
        }

        /// <summary>上下の向き。度。書き込むと範囲（下は <see cref="PitchDown"/>）に収まる。動作確認から視線を向けるのにも使う</summary>
        public float Pitch
        {
            get { return pitch; }
            set { pitch = ClampPitch(value, pitchDown); }
        }

        /// <summary>
        /// この場面で下を向ける限り。度。ふだんは <see cref="PitchDownLimit"/>（主人公の胸を画面に入れない決まり）。
        /// 体が主人公でない記憶（場面 6 の主は片割れ）では、演出がこれを広げる。直列化しないので、シーンを読むたびに元へ戻る。
        /// 書き込むと、今の向きもその範囲に収め直す
        /// </summary>
        public float PitchDown
        {
            get { return pitchDown; }
            set
            {
                pitchDown = Mathf.Max(0f, value);
                pitch = ClampPitch(pitch, pitchDown);
            }
        }
        float pitchDown = PitchDownLimit;

        /// <summary>上下の向きを、向けられる範囲（上 <see cref="PitchUpLimit"/>・下 <see cref="PitchDownLimit"/>）に収める。正が下向き</summary>
        public static float ClampPitch(float pitch)
        {
            return ClampPitch(pitch, PitchDownLimit);
        }

        /// <summary>上下の向きを、上 <see cref="PitchUpLimit"/>・下 down の範囲に収める。正が下向き</summary>
        public static float ClampPitch(float pitch, float down)
        {
            return Mathf.Clamp(pitch, -PitchUpLimit, down);
        }

        /// <summary>目の位置に上乗せするずれ。眩暈の漂いが毎フレーム入れる</summary>
        public Vector3 EyeOffset { get; set; }

        /// <summary>目の向きに上乗せする傾き。x が上下、y が左右。度。眩暈の漂いが毎フレーム入れる</summary>
        public Vector2 EyeTilt { get; set; }

        /// <summary>
        /// 演出が目を上へ上げる角。度。見回しの向き（<see cref="Pitch"/>）は変えずに、目の向きへ上乗せする。
        /// 眩暈の漂い（<see cref="EyeTilt"/>）は毎フレーム書き直されるので、別に持つ。入れた演出が 0 へ戻す
        /// </summary>
        public float EyeRaise { get; set; }

        // ---- 調べた物へ目を向ける ----------------------------------------------
        //
        // 調べる操作は視線から 0.7 rad（40 度）の内の物を拾うので、調べた物が画面の真ん中から外れていることがある。
        // 調べたら目をその物へ回し（Face）、調べている間（字幕・二択・その物が起こした止まり）は見回しと歩きを封じる
        // （HoldLook・HoldMove）。「インタラクト中は移動もできないように」（オーナー、2026-09-27）。
        //
        // **演出の側を先にする。** 演出が見回しを預かったら（CanLook を下げる）、あるいは Yaw・Pitch を自分で書いたら、
        // 目を向ける動きはそこでやめる。路地裏の売り買いで露店の内側へ回すときや、端末の前へ座らせるときと取り合わない

        /// <summary>
        /// 見回しを封じる。by ごとに数えるので、SceneFlow と戸のように別々の者が封じても、
        /// どちらかが解いただけでは戻らない。<see cref="CanLook"/> とは別に持つ（演出が CanLook を戻しても、調べている間は封じたまま）
        /// </summary>
        public void HoldLook(object by)
        {
            if (by != null) lookHolds.Add(by);
        }

        /// <summary><see cref="HoldLook"/> を解く</summary>
        public void FreeLook(object by)
        {
            if (by != null) lookHolds.Remove(by);
        }

        /// <summary>だれかが見回しを封じているか</summary>
        public bool LookHeld { get { return lookHolds.Count > 0; } }

        /// <summary>
        /// 歩きを封じる。<see cref="HoldLook"/> と同じく by ごとに数える。
        /// <see cref="CanMove"/> とは別に持つので、解いても、座っている間や演出が止めている間（CanMove が false）に歩けるようにはならない。
        /// 封じている間は足を止め、体の速さも 0 に戻す（足音が最後の速さのまま鳴り続けない）
        /// </summary>
        public void HoldMove(object by)
        {
            if (by != null) moveHolds.Add(by);
        }

        /// <summary><see cref="HoldMove"/> を解く</summary>
        public void FreeMove(object by)
        {
            if (by != null) moveHolds.Remove(by);
        }

        /// <summary>だれかが歩きを封じているか</summary>
        public bool MoveHeld { get { return moveHolds.Count > 0; } }

        /// <summary>目を向けている最中か。向け終えるか、追うのをやめるまで true</summary>
        public bool Facing { get { return facing; } }

        /// <summary>
        /// point を画面の真ん中へ持ってくるよう、seconds 秒かけて目を回す。端はなめらかに（<see cref="Gaze.Ease"/>）。
        /// 座っていて首の振りに限りがあるときは、限りの中までしか回らない（<see cref="Yaw"/>）。
        /// 上下も向けられる範囲（<see cref="ClampPitch"/>）に収まる
        /// </summary>
        public void Face(Vector3 point, float seconds = FaceSeconds)
        {
            StartFacing(null, point, seconds, false);
        }

        /// <summary>
        /// target（に offset を足した所）へ目を回し、そのあとも動くのに付いて追う。<see cref="StopFacing"/> まで続く。
        /// 場面 4 で話している相手や、記憶の頭で名を呼ぶ人を追うのに使う。
        ///
        /// **rate が正なら、目の回る速さを毎秒 rate 度までに抑える。** 回る角度が大きい時は seconds を延ばし（<see cref="Gaze.Seconds"/>）、
        /// 相手が動いても1フレームに回る角度を上限までにする。長いフレームの後も向きを飛ばさずに続きから回す（<see cref="Gaze.Step"/>）。
        /// 回るのにかける秒を返す
        /// </summary>
        public float Follow(Transform target, Vector3 offset, float seconds, float rate = 0f)
        {
            if (target == null) return 0f;
            StartFacing(target, offset, seconds, true, rate);
            return faceSeconds;
        }

        /// <summary>目を向ける動きをやめる。向きはその場のまま</summary>
        public void StopFacing()
        {
            facing = false;
            following = false;
            faceTarget = null;
        }

        void StartFacing(Transform target, Vector3 point, float seconds, bool follow, float rate = 0f)
        {
            faceTarget = target;
            facePoint = point;
            faceRate = Mathf.Max(0f, rate);
            faceClock = 0f;
            following = follow;
            facing = true;
            faceFrom = new Vector2(Yaw, Pitch);
            faceWrote = faceFrom;
            faceSeconds = Gaze.Seconds(Gaze.Apart(faceFrom, FaceWant), faceRate, Mathf.Max(0f, seconds));
        }

        /// <summary>目を向ける先の、いまの置き場</summary>
        Vector3 FaceAt { get { return faceTarget != null ? faceTarget.position + facePoint : facePoint; } }

        /// <summary>目を向ける先を画面の真ん中に置く向き。目は体の前へ出ているので、回ったあとの目の置き場から測る（<see cref="Gaze.Toward"/>）</summary>
        Vector2 FaceWant
        {
            get { return Gaze.Toward(transform.position, transform.eulerAngles.y, !head.Limited, new Vector3(0f, EyeHeight, eyeLead), FaceAt); }
        }

        /// <summary>
        /// 目を向ける一フレーム分。演出が見回しを預かったか向きを書き換えたら、そこでやめる。
        /// 速さに上限のある動き（<see cref="Follow"/> の rate）は、時計を <see cref="Gaze.Step"/> で進め、
        /// 1フレームに回る角度を上限までにする
        /// </summary>
        void Steer(float dt)
        {
            if (!facing) return;
            if (following && faceTarget == null) { StopFacing(); return; }
            var moved = Mathf.Abs(Mathf.DeltaAngle(Yaw, faceWrote.x)) > 0.01f || Mathf.Abs(Pitch - faceWrote.y) > 0.01f;
            if (!CanLook || moved) { StopFacing(); return; }
            var step = faceRate > 0f ? Gaze.Step(dt) : dt;
            faceClock += step;
            var want = FaceWant;
            var k = faceSeconds > 0f ? faceClock / faceSeconds : 1f;
            var was = new Vector2(Yaw, Pitch);
            Vector2 now;
            if (k < 1f) now = Gaze.Blend(faceFrom, want, Gaze.Ease(k));
            else if (following) now = Gaze.Chase(was, Gaze.Slack(was, want, FollowSlack), dt, FollowLag);
            else now = want;
            if (faceRate > 0f) now = Gaze.Reach(was, now, faceRate * step);
            Yaw = now.x;
            Pitch = now.y;
            // 首の限りや上下の範囲で丸められた値を覚える。次のフレームにこれと違えば、ほかの誰かが書いた
            faceWrote = new Vector2(Yaw, Pitch);
            if (k >= 1f && !following) facing = false;
        }

        void Awake()
        {
            body = GetComponent<CharacterController>();
            var map = actions.FindActionMap("Player", true);
            move = map.FindAction("Move", true);
            look = map.FindAction("Look", true);
            interact = map.FindAction("Interact", true);
        }

        void OnEnable() => actions.FindActionMap("Player", true).Enable();

        void OnDisable() => actions.FindActionMap("Player", true).Disable();

        /// <summary>
        /// 車輪の一フレームぶんの回りを、上下の送りの一段にする。奥へ回すと 1（上）、手前へ回すと -1（下）。
        /// 一刻みの量は環境で違う（120 や 1）ので、向きだけを見る
        /// </summary>
        public static int WheelStep(float scrollY)
        {
            if (scrollY > 0.01f) return 1;
            if (scrollY < -0.01f) return -1;
            return 0;
        }

        /// <summary>左右の倒れ具合。半分より倒していれば -1 か 1</summary>
        public static int SideStep(Vector2 stick)
        {
            return stick.x > 0.5f ? 1 : stick.x < -0.5f ? -1 : 0;
        }

        /// <summary>
        /// 上下の倒れ具合を行の送りに直す。半分より手前へ倒していれば 1（下の行）、奥へ倒していれば -1。
        /// 倒していなければ上下の送り logStep（上が 1）を行の向きへ直して返す
        /// </summary>
        public static int RowStep(Vector2 stick, int logStep = 0)
        {
            var step = -SideStep(new Vector2(stick.y, 0f));
            return step != 0 ? step : -logStep;
        }

        /// <summary>
        /// 上下の送りの入力。専用の割り当ては作らず、車輪と上下の矢印を直に見る。
        /// 板を出している間しか使わないので、歩きの入力とは取り合わない
        /// </summary>
        static int ReadLogStep()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                var wheel = WheelStep(mouse.scroll.ReadValue().y);
                if (wheel != 0) return wheel;
            }
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (keys == null) return 0;
            if (keys.upArrowKey.wasPressedThisFrame || keys.pageUpKey.wasPressedThisFrame) return 1;
            if (keys.downArrowKey.wasPressedThisFrame || keys.pageDownKey.wasPressedThisFrame) return -1;
            return 0;
        }

        void Update()
        {
            // 押し始めた後は離すまで続いているとみなす。コンソールを開いている間もここで読む。押したままコンソールを閉じた時に離したことにしないため
            InteractHeld = InteractHeld && interact.IsPressed();
            InteractPressed = false;
            LogStep = 0;
            ChoiceStep = 0;
            ChoiceRowStep = 0;
            MoveInput = Vector2.zero;
            PointerPressed = false;
            PointerReleased = false;
            // コンソールを開いている間は、歩く・見回す・調べる・送るを全部止める。
            // カーソルもコンソールが預かっているので、ここでロックし直さない
            if (ImplantConsole.IsOpen)
            {
                Running = false;
                Aim();
                return;
            }
            LogStep = ReadLogStep();
            // 調べた物へ目を向ける。二択の札を出している間も続ける（札は画面の真ん中、調べた物の前に浮かぶ）
            Steer(Time.deltaTime);
            if (pointing)
            {
                InteractHeld = false;
                Point();
                Aim();
                return;
            }
            if (CursorLocked)
            {
                InteractPressed = interact.WasPressedThisFrame();
                if (InteractPressed) InteractHeld = true;
                var stick = move.ReadValue<Vector2>();
                MoveInput = stick;
                ChoiceStep = SideStep(stick);
                ChoiceRowStep = RowStep(stick, LogStep);
                // 目を向けている間と、調べている間は、マウスで見回さない
                if (CanLook && !LookHeld && !facing)
                    Look(LookTurn(look.ReadValue<Vector2>(), FromStick(look.activeControl), Time.deltaTime));
                // 調べている間は歩かない（MoveHeld）。足は止めても、床へは下ろし続ける
                if (CanMove) Walk(MoveHeld ? Vector2.zero : stick);
            }
            else
            {
                InteractHeld = false;
                // ロックが外れている間はカーソルを見せる。ロックするためのクリックは調べる操作に使わない
                Cursor.visible = true;
                if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) Lock();
            }
            Aim();
        }

        /// <summary>
        /// 目の位置と向きは、ロックの有無にかかわらず毎フレーム書き直す。
        /// 上乗せしていく形にすると、書き直されない間にずれが溜まって視界が回り続ける。
        /// 傾きをこの順で組むと、左右の傾きが親の水平面で効くので、下を向いていても画面が回らない
        /// </summary>
        void Aim()
        {
            eye.localPosition = new Vector3(0f, EyeHeight, eyeLead) + EyeOffset;
            eye.localRotation = Quaternion.Euler(pitch + EyeTilt.x - EyeRaise, head.Yaw + EyeTilt.y, 0f);
        }

        /// <summary>
        /// 札を指している間の入力。見回しも歩きもしない。E と左右は読み、マウスは位置と押し離しだけ渡す。
        /// カーソルは外したまま・見せたままを毎フレーム言い直す。ほかの所がロックし直しても、札を指せなくならないように
        /// </summary>
        void Point()
        {
            Running = false;
            Free();
            InteractPressed = PressedByKeys(interact);
            var stick = move.ReadValue<Vector2>();
            ChoiceStep = SideStep(stick);
            ChoiceRowStep = RowStep(stick, LogStep);
            var mouse = Mouse.current;
            if (mouse == null) return;
            Pointer = mouse.position.ReadValue();
            PointerPressed = mouse.leftButton.wasPressedThisFrame;
            PointerReleased = mouse.leftButton.wasReleasedThisFrame;
        }

        /// <summary>action がこのフレームでマウス以外（E・パッド）から押されたか。左クリックは札の当たりが受け持つ</summary>
        static bool PressedByKeys(InputAction action)
        {
            var controls = action.controls;
            for (var i = 0; i < controls.Count; i++)
            {
                if (controls[i].device is Mouse) continue;
                var button = controls[i] as ButtonControl;
                if (button != null && button.wasPressedThisFrame) return true;
            }
            return false;
        }

        static void Lock()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        static void Free()
        {
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }

        /// <summary>turn（度。<see cref="LookTurn"/>）だけ見回す</summary>
        void Look(Vector2 turn)
        {
            // 座っている間は首だけ。立てば体ごと回る
            if (!head.Add(turn.x)) transform.Rotate(0f, turn.x, 0f);
            Pitch -= turn.y;
        }

        void Walk(Vector2 input)
        {
            var local = Vector3.ClampMagnitude(new Vector3(input.x, 0f, input.y), 1f);
            // Shift を押している間だけ速くする。入力の割り当てを増やさず、鍵盤を直に見る
            var keys = Keyboard.current;
            Running = local.sqrMagnitude > 0.01f && keys != null
                && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed);
            body.SimpleMove(transform.TransformDirection(local) * Speed(Running, SpeedScale));
        }
    }
}
