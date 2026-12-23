using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面 8 の音。乗り込みの一連（ドア・イグニッション・動き出し）と、走行音の輪。
    ///
    /// **どれも 2D で鳴らす。** 耳はいつも運転席にあり、音源も同じ車の中にある。
    /// 距離で減らすと、視線を振っただけで走行音の大きさが変わる。
    ///
    /// 最後の景色（朝靄の未舗装路と小麦畑）で窓を開けると、麦畑の風の輪（<see cref="Field"/>）を走行音に重ねる。
    /// その景色の余韻が明けると黒のまま車を止める（<see cref="Park"/>）。走行音と麦の風は
    /// 止まる音に合わせて <see cref="Settle"/> で下げる。止まる音が鳴り終わったら、ドアを閉める音（<see cref="DoorShut"/>）で場面を閉じる。
    ///
    /// 乗り込む前のガレージでは空気の音（<see cref="Air"/>）を小さく流し続ける。足音と戸の音の合間を無音にしない。
    /// エンジンが掛かった所から絞って（<see cref="AirOut"/>）車が出る所で止める。
    ///
    /// 手動で運転する帯では、走行音の大きさと高さを速さに付けて動かす（<see cref="Pace"/>）。速さが落ちるとエンジンだけの音が出てくる。
    /// 自分で停めた時は、止まる音のうちハンドブレーキを引く所から先だけを鳴らす（<see cref="Handbrake"/>）。
    ///
    /// 仮眠では瞼が落ちる所から寝息（<see cref="Breath"/>）を鳴らす。朝の道へ替わった所から鳥の声（<see cref="Dawn"/>）を鳴らす。
    /// 覚めた後にエンジンを掛け直す音はイグニッションの音のうち鍵を回す所から先を使う（<see cref="Restart"/>）。
    ///
    /// 走行音は舗装と未舗装の二本を持ち、帯が変わるところで入れ替える。
    /// 入れ替えは暗転の黒のあいだに呼ばれるので、切り替わる瞬間は聞こえても見えない。
    ///
    /// 素材そのものの大きさは揃っていない。舗装の輪は実効値 -35dB、未舗装は -25dB で
    /// 10dB 開いている。素材の頂点は動かさない決まりなので（Audio/LICENSES.md）、
    /// 差は <see cref="pavedVolume"/> と <see cref="gravelVolume"/> で吸収する
    /// </summary>
    public sealed class DriveSound : MonoBehaviour
    {
        [Tooltip("単発。ドア・イグニッション・動き出し")]
        [SerializeField] AudioSource oneShot;
        [Tooltip("走行音。輪で鳴らし続ける")]
        [SerializeField] AudioSource road;
        [Tooltip("雨とワイパー。走行音に重ねる輪")]
        [SerializeField] AudioSource weather;
        [Tooltip("エンジンだけ掛かっている音。止まっているあいだの輪")]
        [SerializeField] AudioSource motor;
        [Tooltip("窓の外の麦畑の風。最後の景色で窓を開けたところから、走行音に重ねる輪。" +
            "こもりの蓋（AudioLowPassFilter）は付けない。窓を開けてから鳴る音なので要らない")]
        [SerializeField] AudioSource field;

        [Header("単発")]
        [SerializeField] AudioClip doorOpen;
        [SerializeField] AudioClip doorShut;
        [SerializeField] AudioClip ignition;
        [Tooltip("運転席の窓を下ろす音")]
        [SerializeField] AudioClip windowDown;
        [Tooltip("車を止めてハンドブレーキを引く音。場面 8 の終わり、黒のあいだに鳴らす。" +
            "止まる・ハンドブレーキ・エンジンが続く、の三つが一つに入っている（Audio/LICENSES.md）")]
        [SerializeField] AudioClip park;
        [Tooltip("煙を吐く息。**Cigarette が持つのと同じ素材。**" +
            "あちらは時刻表どおりに吸ってすぐ吐くが、ここでは窓を下ろし終えてから吐かせたいので、" +
            "吐く息だけこちらから鳴らす")]
        [SerializeField] AudioClip exhale;

        [Header("走行音")]
        [Tooltip("舗装された道")]
        [SerializeField] AudioClip paved;
        [Tooltip("土と轍の道")]
        [SerializeField] AudioClip gravel;
        [Tooltip("雨とワイパー。ワイパーの周期 0.9485 秒の 14 倍で輪にしてある")]
        [SerializeField] AudioClip rain;
        [Tooltip("エンジンだけ掛かっている音")]
        [SerializeField] AudioClip idle;
        [Tooltip("麦畑の風（Wheat in the Wind）。村の夕方と同じ輪")]
        [SerializeField] AudioClip wheat;

        [Header("大きさ")]
        [SerializeField] float shotVolume = 0.85f;
        // **どれも 1.00。** 二度「もう少し大きめに」と差し戻された末の指示がこれ。
        // AudioSource.volume の上限が 1 なので、ここから先は上げられない。
        // 窓を開けたときの「さらに大きく」は、音量ではなくこもりの取れ方で出す
        // （<see cref="Open"/>）。素材の実効値が舗装 -35dB、未舗装 -25dB と
        // 10dB 開いているので、同じ 1.00 でも未舗装の方がはっきり大きく鳴る
        [Tooltip("舗装の輪")]
        [SerializeField] float pavedVolume = 1.00f;
        [Tooltip("土と轍の輪")]
        [SerializeField] float gravelVolume = 1.00f;
        [Tooltip("雨とワイパー。走行音に重ねる")]
        [SerializeField] float rainVolume = 1.00f;
        [Tooltip("エンジンだけ掛かっている音")]
        [SerializeField] float idleVolume = 0.60f;
        [Tooltip("吐く息。口元なので単発より控えめに。場面 1 の Cigarette は 0.40")]
        [SerializeField] float breathVolume = 0.40f;
        [Tooltip("窓を下ろす音。走行の輪の上で鳴るので単発の既定より大きく")]
        [SerializeField] float windowVolume = 1.00f;
        [Tooltip("車を止める音。頭は走行の輪の下に潜るので単発の既定より大きく。" +
            "素材は頂点 -6dB・実効 -26dB で、走行の輪（実効 -19dB）より小さい")]
        [SerializeField] float parkVolume = 1.00f;
        // 未舗装の輪は 500Hz より下に寄っていて（実効 -19.7dB）、上は -41〜-51dB しかない。
        // 麦の風は 500Hz より上が -29〜-31dB あるので、0.80 でも上の帯では走行音より 8dB 以上前に出る
        [Tooltip("麦畑の風。走行音に埋もれない所から始める。上げる余地を残して 0.80")]
        [SerializeField, Range(0f, 1f)] float wheatVolume = 0.80f;
        [Tooltip("窓を開けてから麦畑の風が上がりきるまで。秒。窓が下りる音（4.45 秒）のうちに上がりきる")]
        [SerializeField] float wheatRise = 3.0f;

        [Header("窓")]
        [Tooltip("窓を閉めているときに走行音と雨から上を削る高さ。Hz")]
        [SerializeField] float shutCut = 1500f;
        [Tooltip("窓を開けたときの高さ。Hz。22000 で実質こもりなし")]
        [SerializeField] float openCut = 22000f;
        [Tooltip("こもりが取れるまでの秒数。窓が下りる速さに合わせる")]
        [SerializeField] float openSeconds = 1.6f;

        AudioLowPassFilter roadMuffle;
        AudioLowPassFilter weatherMuffle;
        float cut = -1f;
        float want;
        bool fieldOn;
        float fieldLevel;
        /// <summary>今鳴らしている走行の輪の大きさ。<see cref="settle"/> を掛ける前の値</summary>
        float roadLevel;
        /// <summary>走行音・雨・麦の風に掛ける大きさ。場面 8 の終わりにだけ 1 から下がる</summary>
        float settle = 1f;
        /// <summary>雨の輪を重ねているか</summary>
        bool wet;
        /// <summary>ガレージの空気の音</summary>
        readonly Bed air = new Bed(AirCue);
        /// <summary>仮眠の後の朝の鳥の声</summary>
        readonly Bed dawn = new Bed(DawnCue);
        /// <summary>仮眠の寝息</summary>
        readonly Bed breath = new Bed(BreathCue);
        /// <summary>走行音に掛ける、速さから決まる大きさ。手動で運転する帯のほかは1</summary>
        float pace = 1f;
        /// <summary>ハンドブレーキを引く所から鳴らす音源。鳴らす時に作る</summary>
        AudioSource brake;
        /// <summary>エンジンだけの音を絞る速さ。1秒に下げる大きさ。0なら絞っていない</summary>
        float motorRate;
        /// <summary>エンジンを掛け直す音の音源。鳴らす時に作る</summary>
        AudioSource starter;
        /// <summary>掛け直す音を絞る速さ。1秒に下げる大きさ。0なら絞っていない</summary>
        float starterRate;

        /// <summary>ガレージの空気の音の <see cref="SoundCue"/> の名前</summary>
        public const string AirCue = "GarageAir";
        /// <summary>朝の道で窓を開けた時に吸う息の <see cref="SoundCue"/> の名前。場面6の頭の息と同じ素材</summary>
        public const string InhaleCue = "DriveInhale";
        /// <summary>仮眠の後の朝の鳥の声の <see cref="SoundCue"/> の名前。場面9の朝の村と同じ素材</summary>
        public const string DawnCue = "DriveDawn";
        /// <summary>仮眠の寝息の <see cref="SoundCue"/> の名前。場面1の冒頭の呼吸と同じ素材</summary>
        public const string BreathCue = "DriveBreath";

        /// <summary>
        /// 止まる音（<see cref="park"/>）のうち、ハンドブレーキを引く所の少し前。秒。素材の頭から数える。
        /// 車が止まるまでの部分はここより前にあり、自分で停めた時は鳴らさない。引く音は6.95秒から
        /// </summary>
        public const float HandbrakeFrom = 6.6f;

        /// <summary>
        /// イグニッションの音（<see cref="ignition"/>）のうち鍵を回す所の少し前。秒。素材の頭から数える。
        /// 鍵を差す音はここより前にある。エンジンを掛け直す時は鍵を差す音を鳴らさない。鍵を回す音は3.9秒から始まる。エンジンが掛かるのは5秒を過ぎた所
        /// </summary>
        public const float RestartFrom = 3.85f;

        /// <summary>ハンドブレーキを引いた所でエンジンだけの音を絞りきるまで。秒。止まる音に入っているエンジンの音へ渡す</summary>
        const float MotorOut = 0.7f;

        /// <summary>
        /// 雨の景色で走行音と雨の両方に掛ける大きさ（約 -2dB）。どちらも 1.00 のまま重ねると、曲と合わせた頂点が 1 を超えて音が割れる。
        /// 二つの釣り合いは変えない
        /// </summary>
        const float WetTrim = 0.8f;

        float Trim { get { return wet ? WetTrim : 1f; } }

        /// <summary>走行の輪の今の大きさ</summary>
        float RoadVolume { get { return roadLevel * settle * Trim * pace; } }

        // 単発の長さ。Web では鳴らした直後（読み込みから展開が済むまで）に長さが 0 になるので、
        // 鳴らす前に読んだ値を持っておく（SoundLoad.Seconds）。エディタとスタンドアロンでは使わない
        float ignitionSeconds;
        float parkSeconds;
        float windowSeconds;
        float exhaleSeconds;

        /// <summary>イグニッションの長さ。秒。鳴らし終えてから震え出すのに使う</summary>
        public float IgnitionSeconds { get { return SoundLoad.Seconds(ignition, ref ignitionSeconds); } }

        /// <summary>車を止める音の長さ。秒。鳴り終わってからドアを閉める</summary>
        public float ParkSeconds { get { return SoundLoad.Seconds(park, ref parkSeconds); } }

        /// <summary>ハンドブレーキを引く所から鳴らした時の長さ。秒</summary>
        public float HandbrakeSeconds { get { return Mathf.Max(0f, ParkSeconds - HandbrakeFrom); } }

        /// <summary>窓を下ろす音の長さ。秒。下ろし終えてから独白を出すのに使う</summary>
        public float WindowSeconds { get { return SoundLoad.Seconds(windowDown, ref windowSeconds); } }

        /// <summary>
        /// 窓を開けた／閉めた。**音量では上げない。**
        ///
        /// 走行音も雨も既に 1.00 で、AudioSource.volume の上限に張り付いている。
        /// 窓を開けて大きく聞こえるのは、実際には音量より「こもりが取れる」こと
        /// なので、そちらで出す。閉まっているあいだは 1.5kHz から上を削り、
        /// 開けるとその蓋が外れる。路面の擦れも雨の粒も高い方に居るので、
        /// 蓋が外れた瞬間にどちらもぐっと前へ出る
        /// </summary>
        public void Open(bool open)
        {
            want = open ? openCut : shutCut;
        }

        /// <summary>
        /// 窓の開け閉めを、寄せずにその場で決める。景色が変わるときに使う。
        ///
        /// **景色の頭で寄せてはいけない。** 前の景色で窓を開けていると、
        /// 次の景色に入っても 1.6 秒かけて閉まっていく途中の音から始まる。
        /// 暗転を無くしたので、その 1.6 秒がそのまま聞こえる
        /// </summary>
        public void Shut()
        {
            want = shutCut;
            cut = shutCut;
            Apply(shutCut);
            // 窓の外の風も景色を跨がない
            Field(false);
        }

        /// <summary>
        /// 窓の外の麦畑の風。**窓を開けたところで on にする**（最後の景色の窓のきっかけ）。
        /// on は 0 から <see cref="wheatRise"/> 秒かけて上げる。off はその場で止める（窓を閉めた扱い）
        /// </summary>
        public void Field(bool on)
        {
            fieldOn = on;
            if (field == null) return;
            if (!on)
            {
                fieldLevel = 0f;
                field.volume = 0f;
                if (field.isPlaying) field.Stop();
                return;
            }
            if (wheat == null) return;
            if (field.clip == wheat && field.isPlaying) return;
            fieldLevel = 0f;
            field.volume = 0f;
            field.clip = wheat;
            field.loop = true;
            field.Play();
        }

        /// <summary>
        /// 麦畑の風の大きさを level から target へ寄せる。0 から full までを seconds 秒で上げきる速さ。
        /// seconds が 0 以下ならその場で
        /// </summary>
        public static float Rise(float level, float target, float full, float dt, float seconds)
        {
            if (seconds <= 0f) return target;
            return Mathf.MoveTowards(level, target, Mathf.Max(full, 0.01f) * dt / seconds);
        }

        void Awake()
        {
            roadMuffle = Muffle(road);
            weatherMuffle = Muffle(weather);
            want = shutCut;
            cut = shutCut;
            Apply(shutCut);
            // Web: 単発はどれも先読みしない設定。長さを読み込みの前に読んで持ち、それから展開を始めておく。
            // 鳴らす時に読み込みが始まると、鳴り出しが展開の後へ延び、その間は長さも 0 になる（SoundLoad）
            SoundLoad.Seconds(ignition, ref ignitionSeconds);
            SoundLoad.Seconds(park, ref parkSeconds);
            SoundLoad.Seconds(windowDown, ref windowSeconds);
            SoundLoad.Seconds(exhale, ref exhaleSeconds);
            // エンジンだけの音は、手動で運転する帯で速さが落ちた所から鳴らす
            SoundLoad.Warm(doorOpen, doorShut, ignition, windowDown, park, exhale, idle);
            var inhale = SoundCue.Load(InhaleCue);
            if (inhale != null) SoundLoad.Warm(inhale.clip);
            dawn.Warm();
            breath.Warm();
        }

        void Update()
        {
            // 空気の音と麦畑の風はこもりの寄せより先に動かす。下の寄せは寄せ終わると return する
            air.Tick(Time.deltaTime);
            dawn.Tick(Time.deltaTime);
            breath.Tick(Time.deltaTime);
            if (Drained(motor, motorRate)) Idle(false);
            if (Drained(starter, starterRate))
            {
                starterRate = 0f;
                starter.Stop();
            }
            if (fieldOn && field != null && field.isPlaying)
            {
                fieldLevel = Rise(fieldLevel, wheatVolume, wheatVolume, Time.deltaTime, wheatRise);
                field.volume = fieldLevel * settle;
            }
            if (Mathf.Approximately(cut, want)) return;
            // 対数で寄せる。Hz を線形で動かすと、聞こえ方は終わり際にしか変わらない
            var from = Mathf.Log(Mathf.Max(20f, cut));
            var to = Mathf.Log(Mathf.Max(20f, want));
            var step = Mathf.Abs(Mathf.Log(Mathf.Max(20f, openCut)) - Mathf.Log(Mathf.Max(20f, shutCut)));
            var rate = openSeconds > 0.0001f ? step / openSeconds : step;
            cut = Mathf.Exp(Mathf.MoveTowards(from, to, rate * Time.deltaTime));
            if (Mathf.Abs(cut - want) / Mathf.Max(1f, want) < 0.01f) cut = want;
            Apply(cut);
        }

        /// <summary>音源の大きさを1秒に rate ずつ0へ下げる。絞っている途中で0まで下がったら true。rate が0なら絞っていないので何もしない</summary>
        static bool Drained(AudioSource source, float rate)
        {
            if (rate <= 0f || source == null) return false;
            source.volume = Mathf.MoveTowards(source.volume, 0f, rate * Time.deltaTime);
            return source.volume <= 0f;
        }

        void Apply(float hz)
        {
            if (roadMuffle != null) roadMuffle.cutoffFrequency = hz;
            if (weatherMuffle != null) weatherMuffle.cutoffFrequency = hz;
        }

        static AudioLowPassFilter Muffle(AudioSource on)
        {
            if (on == null) return null;
            var had = on.GetComponent<AudioLowPassFilter>();
            if (had == null) had = on.gameObject.AddComponent<AudioLowPassFilter>();
            had.lowpassResonanceQ = 1f;
            return had;
        }

        /// <summary>
        /// 車を止めてハンドブレーキを引く音。場面 8 の終わり、黒へ切り替えたその場で鳴らす。
        /// 走行音と麦の風はこれに合わせて <see cref="Settle"/> で下げる
        /// </summary>
        public void Park()
        {
            if (oneShot == null || park == null) return;
            oneShot.PlayOneShot(park, parkVolume);
        }

        /// <summary>
        /// 自分で車を停めた後の音。止まる音のうちハンドブレーキを引く所（<see cref="HandbrakeFrom"/>）から先だけを鳴らす。
        /// 引く音の後はエンジンの音が小さくなって消える。エンジンだけの音の輪はここから絞って、素材に入っているエンジンの音へ渡す。
        /// 単発の音源は途中から鳴らせないので、専用の音源で鳴らす
        /// </summary>
        public void Handbrake()
        {
            if (motor != null && motor.isPlaying) motorRate = Mathf.Max(motor.volume, 0.01f) / MotorOut;
            PlayFrom(ref brake, "Handbrake", park, HandbrakeFrom, ParkSeconds, parkVolume);
        }

        /// <summary>
        /// 停めた車のエンジンを掛け直す音。イグニッションの音のうち鍵を回す所（<see cref="RestartFrom"/>）から先だけを鳴らす。
        /// 素材にはエンジンが掛かった後の音も入っている。掛かった所で <see cref="Caught"/> を呼んで絞る
        /// </summary>
        public void Restart()
        {
            starterRate = 0f;
            PlayFrom(ref starter, "Starter", ignition, RestartFrom, IgnitionSeconds, shotVolume);
        }

        /// <summary>
        /// 掛け直したエンジンが掛かった。イグニッションの音に入っているエンジンの音を seconds 秒で絞って止める。
        /// ここから先のエンジンの音はエンジンだけの音の輪と走行音（<see cref="Pace"/>）が持つ
        /// </summary>
        public void Caught(float seconds)
        {
            if (starter == null || !starter.isPlaying) return;
            starterRate = Mathf.Max(starter.volume, 0.01f) / Mathf.Max(seconds, 0.001f);
        }

        /// <summary>
        /// 素材を頭から from 秒の所から鳴らす。単発の音源（PlayOneShot）は途中から鳴らせない。そのため専用の音源で鳴らす。
        /// 音源が無ければこの下に作る。seconds は素材の長さ。from が長さを超えないように使う
        /// </summary>
        void PlayFrom(ref AudioSource voice, string name, AudioClip clip, float from, float seconds, float volume)
        {
            if (clip == null) return;
            if (voice == null) voice = Voice(name);
            voice.clip = clip;
            voice.volume = volume;
            voice.time = Mathf.Min(from, Mathf.Max(0f, seconds - 0.1f));
            voice.Play();
        }

        /// <summary>
        /// 走行音を速さに付ける。k は帯の速さに対する今の速さの割合。0で止まっている。
        /// 走行の輪は遅いほど小さく低くし、止まると消える。代わりにエンジンだけの音を出して、止まっている間も車内を無音にしない。
        /// engine はエンジンの回り方。0ならエンジンが止まっていてエンジンだけの音も出さない。
        /// 速さを変えない帯は k に1を渡して元の大きさと高さへ戻す
        /// </summary>
        public void Pace(float k, float engine)
        {
            pace = PaceVolume(k);
            if (road != null)
            {
                road.volume = RoadVolume;
                road.pitch = PacePitch(k);
            }
            if (motor == null) return;
            var share = IdleShare(k) * Mathf.Clamp01(engine);
            if (share <= 0f) { Idle(false); return; }
            Idle(true);
            motor.volume = idleVolume * share;
        }

        /// <summary>走行の輪の大きさ。止まると0、帯の速さの7割から上は1</summary>
        public static float PaceVolume(float k)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.7f));
        }

        /// <summary>走行の輪の高さ。止まる手前で0.8、帯の速さで1、それより速いと1.08まで上がる</summary>
        public static float PacePitch(float k)
        {
            if (k <= 1f) return Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(k));
            return Mathf.Lerp(1f, 1.08f, Mathf.Clamp01((k - 1f) / 0.3f));
        }

        /// <summary>エンジンだけの音の大きさの割合。止まると1、帯の速さの半分から上は0</summary>
        public static float IdleShare(float k)
        {
            return 1f - Mathf.Clamp01(k / 0.5f);
        }

        /// <summary>
        /// 走行音・雨・麦の風に掛ける大きさ。1 で元のまま、0 で消える。
        /// 車が止まるにつれて下げる。**止めはしない。** 0 のまま輪は回り続け、場面が閉じるときに <see cref="Hush"/> が止める
        /// </summary>
        public void Settle(float level)
        {
            settle = Mathf.Clamp01(level);
            if (road != null) road.volume = RoadVolume;
            if (weather != null) weather.volume = rainVolume * settle * Trim;
            if (field != null) field.volume = fieldLevel * settle;
        }

        public void DoorOpen() { Shot(doorOpen); }
        public void DoorShut() { Shot(doorShut); }
        public void Ignition() { Shot(ignition); }
        /// <summary>
        /// 窓を下ろす音。**単発の既定より大きく鳴らす。**
        /// 走行の輪を素材ごと 16dB 持ち上げたので、既定の音量では埋もれて
        /// 「消えてる？」と差し戻された
        /// </summary>
        public void WindowDown()
        {
            if (oneShot == null || windowDown == null) return;
            oneShot.PlayOneShot(windowDown, windowVolume);
        }

        /// <summary>煙を吐く息。窓を下ろし終えてから鳴らす</summary>
        public void Exhale()
        {
            if (oneShot == null || exhale == null) return;
            oneShot.PlayOneShot(exhale, breathVolume);
        }

        /// <summary>吐く息の長さ。秒</summary>
        public float ExhaleSeconds { get { return SoundLoad.Seconds(exhale, ref exhaleSeconds); } }

        /// <summary>
        /// 大きく吸う息（<see cref="InhaleCue"/>）。朝の道で窓を開けた所で鳴らす。場面6の記憶の頭の息と同じ素材なので、庭の匂いに気づく息として繋がる
        /// </summary>
        public void Inhale()
        {
            var cue = SoundCue.Load(InhaleCue);
            if (oneShot == null || cue == null || cue.clip == null) return;
            oneShot.PlayOneShot(cue.clip, cue.volume);
        }

        /// <summary>
        /// エンジンだけ掛かっている音。イグニッションのあと、走り出すまでの間を埋める。
        /// **これが無いと音が切れる。** 鍵を回し終えたところで静かになり、
        /// 「音声止めた？」と差し戻された
        /// </summary>
        public void Idle(bool running)
        {
            motorRate = 0f;
            if (motor == null) return;
            if (!running)
            {
                if (motor.isPlaying) motor.Stop();
                return;
            }
            if (idle == null) return;
            motor.volume = idleVolume;
            if (motor.clip == idle && motor.isPlaying) return;
            motor.clip = idle;
            motor.loop = true;
            motor.Play();
        }

        /// <summary>
        /// ガレージの空気の音（<see cref="AirCue"/>）。on で鳴らし始めて off でその場で止める。
        /// 音源はこの下に作る。走行音のこもりの蓋（AudioLowPassFilter）が掛からないように別の物にする
        /// </summary>
        public void Air(bool on)
        {
            air.Aim(this, on ? 1f : 0f, 0f);
        }

        /// <summary>
        /// 朝の鳥の声（<see cref="DawnCue"/>）。大きさを素材の大きさの share 倍へ seconds 秒で動かす。0まで下げると止まる。
        /// 仮眠の黒の間に朝の道へ替わった所から上げる。エンジンを掛けた所で下げる。エンジンの止まった車の中を無音にしない
        /// </summary>
        public void Dawn(float share, float seconds)
        {
            dawn.Aim(this, share, seconds);
        }

        /// <summary>
        /// 寝息（<see cref="BreathCue"/>）。大きさを素材の大きさの share 倍へ seconds 秒で動かす。0まで下げると止まる。
        /// 瞼が落ち始めた所から上げる。景色を朝の道へ入れ替えた所から下げる
        /// </summary>
        public void Breath(float share, float seconds)
        {
            breath.Aim(this, share, seconds);
        }

        /// <summary>この下に2Dの音源を作る。シーンのファイルに無い音を鳴らす時に使う</summary>
        AudioSource Voice(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var voice = go.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            return voice;
        }

        /// <summary>空気の音を seconds 秒で0まで絞って止める。エンジンが掛かった所で呼んで車が出る所までに消す</summary>
        public void AirOut(float seconds)
        {
            air.Aim(this, 0f, Mathf.Max(seconds, 0.001f));
        }

        /// <summary>雨の輪。走行音に重ねる。降っていない景色では止める</summary>
        public void Weather(bool wet)
        {
            this.wet = wet;
            if (road != null) road.volume = RoadVolume;
            if (weather == null) return;
            if (!wet)
            {
                if (weather.isPlaying) weather.Stop();
                return;
            }
            if (rain == null) return;
            weather.volume = rainVolume * settle * Trim;
            if (weather.clip == rain && weather.isPlaying) return;
            weather.clip = rain;
            weather.loop = true;
            weather.Play();
        }

        /// <summary>走行音を鳴らし始める。同じ道が続くなら鳴らし直さない</summary>
        public void Road(bool rough)
        {
            if (road == null) return;
            var want = rough ? gravel : paved;
            if (want == null) return;
            roadLevel = rough ? gravelVolume : pavedVolume;
            road.volume = RoadVolume;
            // **同じ音なら触らない。** 帯が変わっても舗装のままなら、
            // 鳴らし直すと輪の頭へ戻って継ぎ目が聞こえる
            if (road.clip == want && road.isPlaying) return;
            road.clip = want;
            road.loop = true;
            road.Play();
        }

        /// <summary>走行音を止める。場面が閉じるとき</summary>
        public void Hush()
        {
            if (road != null && road.isPlaying) road.Stop();
            if (weather != null && weather.isPlaying) weather.Stop();
            Idle(false);
            if (brake != null) brake.Stop();
            if (starter != null) starter.Stop();
            Field(false);
            Air(false);
            dawn.Stop();
            breath.Stop();
        }

        void Shot(AudioClip clip)
        {
            if (oneShot == null || clip == null) return;
            oneShot.PlayOneShot(clip, shotVolume);
        }

        /// <summary>
        /// Resourcesの素材（<see cref="SoundCue"/>）を輪で鳴らす音。大きさは素材の大きさに対する割合で動かす。
        /// 音源は最初に鳴らす時に <see cref="DriveSound"/> の下へ作る。0まで下がると止める
        /// </summary>
        sealed class Bed
        {
            readonly string cue;
            AudioSource voice;
            /// <summary>素材の大きさ（<see cref="SoundCue.volume"/>）</summary>
            float full;
            /// <summary>今の割合</summary>
            float level;
            /// <summary>動かす先の割合</summary>
            float want;
            /// <summary>1秒に動かす割合</summary>
            float rate;

            public Bed(string cue)
            {
                this.cue = cue;
            }

            /// <summary>Webで鳴らす時に展開が済んでいるように先に読み込みを始めておく</summary>
            public void Warm()
            {
                var tone = SoundCue.Load(cue);
                if (tone != null) SoundLoad.Warm(tone.clip);
            }

            /// <summary>割合を share へ seconds 秒で動かす。seconds が0以下ならその場で決める。鳴っていなければ鳴らし始める</summary>
            public void Aim(DriveSound owner, float share, float seconds)
            {
                want = Mathf.Clamp01(share);
                if (seconds <= 0f) level = want;
                rate = seconds > 0f ? Mathf.Abs(want - level) / seconds : 0f;
                if (want <= 0f && level <= 0f) { Stop(); return; }
                if (voice == null)
                {
                    var tone = SoundCue.Load(cue);
                    if (tone == null || tone.clip == null) return;
                    voice = owner.Voice(cue);
                    voice.loop = true;
                    voice.clip = tone.clip;
                    full = tone.volume;
                }
                voice.volume = full * level;
                if (!voice.isPlaying) voice.Play();
            }

            public void Tick(float dt)
            {
                if (voice == null || level == want) return;
                level = Mathf.MoveTowards(level, want, rate * dt);
                voice.volume = full * level;
                if (level <= 0f && want <= 0f) voice.Stop();
            }

            /// <summary>その場で止める。鳴っているかは見ない。Web では読み込みを待っている間に止めても鳴り出さないようにする</summary>
            public void Stop()
            {
                level = 0f;
                want = 0f;
                if (voice != null) voice.Stop();
            }
        }
    }
}
