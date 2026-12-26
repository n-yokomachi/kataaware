using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// 煙草の煙。吸っている間だけ粒を出し、止めた後も出ている分は消えるまで流れる。
    /// 出どころは口元に置き、粒は世界の座標で動かす。首を振っても煙は置き去りになる。
    ///
    /// **場面 1 は吸い終えても煙を立て続ける**（<see cref="Linger"/>。オーナー、2026-09-29「タバコ吸った後だけど、しばらくは煙草の煙を出し続けるようにして」）。
    /// 吸い終えたら口元の煙を止め、肘掛けに置いた右手の指先（煙草）の一点から昇る一筋に替える（<see cref="MakeWisp"/>）。
    /// 口元の燻る煙のままでは、机の上の薄い靄にしか見えなかった。一筋は指先から細くまっすぐ昇り、目の高さの手前で太さと濃さがほどけて、
    /// 薄く広がった所が空気の流れに乗って机の方（前）へ流れ、正面のモニターに時々・部分的にかかる
    /// （オーナー「ここまであからさまにしなくていい。煙の量は変えず、でも流れによってモニターにかぶるように」）。
    /// 筋のまま画面を横切らせない。粒の全部を同じ揺れで動かすと、太い紐がうねって画面を何度も横切って見えた。
    /// 上へ行くほど粒ごとにばらばらの向きへ散らし（<see cref="WispScatter"/>）、揃って動く揺れは小さくする（<see cref="WispSway"/>）。
    /// 流れはゆっくり揺らいで向きと強さが少しずつ変わる（<see cref="Draft"/>）。わざと顔の前に留めはしない。
    /// 指先が速く動いた時は、出る煙の量を変えずに通った長さへ引き伸ばすので、動いた跡は薄くなる（<see cref="Dilute"/>）。
    /// 時間だけで粒を出すと、手を上げ下ろしした跡（場面 7）に粒が点々と並んで見えた。
    /// 動く前に出ていた粒は、手が起こした風で散ったように早く薄める（<see cref="Faint"/>）。
    ///
    /// **吐く息は一度に出さず、吐いている間だけ口から前へ吹き出す**（<see cref="Blow"/>）。
    /// 一度に出すと、目の前に丸い玉が浮いたまま十秒ほど残り、後ろの画面が読めなかった。
    /// モニターを済ませたら、出す数と粒の大きさを <see cref="Fade"/> の秒で細くして止める（ふっと消さない。出ていた粒は寿命まで流れて、顔と文字がはっきり見えてくる）
    /// </summary>
    [DefaultExecutionOrder(45)]
    public sealed class SmokePuffs : MonoBehaviour
    {
        [SerializeField] ParticleSystem puffs;

        // ---- 吸い終えた後の一筋（場面 1。右手の指先から）。場面ファイルに持たせない（複数の担当が場面を保存し直すので、古い値が残らないよう定数にする）
        /// <summary>
        /// 一筋の粒を出す数。毎秒。細い所で隣の粒と重なり、切れ目の無い筋に見えるだけ出す。
        /// 口元へ上げた煙草の煙（場面 7）は目から 20 cm ほどに見えるので、78 では粒の間が 2 画素空いて点の連なりに見えた
        /// </summary>
        const float WispRate = 156f;
        /// <summary>
        /// 昇る速さ。m/秒。火を出た所は速く、ほどけた所は遅い。細い所では粒ごとの差を付けない（後の粒が前の粒に追い付くと、固まって間が空く）
        /// </summary>
        const float WispRise = 0.24f, WispRiseSlow = 0.10f;
        /// <summary>粒の寿命。秒</summary>
        const float WispLife = 6f;
        /// <summary>
        /// 空気の流れ。体の内側（x）と前（y）へ押す強さ。m/秒²。速さではなく加速で掛けるので、出た所ではまっすぐ昇り、昇るほど机とモニターの方へなびく
        /// </summary>
        static readonly Vector2 WispDraft = new Vector2(0.020f, 0.034f);
        /// <summary>流れの向きの揺らぎ。度（片側）。ゆっくり左右へ振れる</summary>
        const float WispWander = 28f;
        /// <summary>流れの強さの揺らぎ。1 に対する割合（片側）</summary>
        const float WispGust = 0.3f;
        /// <summary>流れが揺らぐ速さ。一巡りがおおよそこの逆数の秒</summary>
        const float WispWanderRate = 0.05f;
        /// <summary>ほどけた所で粒が散る速さ。m/秒（片側）。粒ごとに向きが違うので、筋のままうねらずに広がる</summary>
        const float WispScatter = 0.055f;
        /// <summary>粒が揃って動く横の揺れの強さ。大きくすると筋がうねる</summary>
        const float WispSway = 0.03f;
        /// <summary>粒の濃さ（不透明さ）。これに <see cref="Pulse"/> と <see cref="WispInk"/> を掛ける</summary>
        const float WispAlpha = 0.175f;
        /// <summary>寿命の割合ごとの粒の太さ（m）と濃さ（1 が出た所）。三割までが細い筋で、そこから先は広がって薄れる</summary>
        static readonly float[] WispAt = { 0f, 0.15f, 0.30f, 0.50f, 0.75f, 1f };
        static readonly float[] WispWide = { 0.0065f, 0.008f, 0.019f, 0.085f, 0.17f, 0.25f };
        static readonly float[] WispDense = { 1f, 0.85f, 0.30f, 0.065f, 0.035f, 0f };
        /// <summary>指先の骨から、煙草の火の所までの高さ。m。火の先（<see cref="TipName"/>）から出す時は足さない</summary>
        const float WispLift = 0.02f;
        /// <summary>煙草の火の先に置く入れ物の名前。一筋をここから出すと、火の先にぴったり付く</summary>
        public const string TipName = "Tip";

        /// <summary>
        /// 煙草の先がこの速さ（m/秒）を越えたら、それまでに出た粒を早く薄める。手の上げ下ろし（1 m/秒以上）だけが越え、座った体の揺れと、くわえたまま見回す速さでは越えない
        /// </summary>
        const float LeaveSpeed = 0.5f;
        /// <summary>その時に、粒の濃さがおよそ 1/3 になる秒</summary>
        const float LeaveTime = 0.16f;

        // ---- 目の近くで燃える煙草の一筋（場面 7 で口元へ上げた煙草と、場面 8 でくわえた煙草）
        // 上の一筋は、ほどけるまでに 40 cm ほど昇る。目から 20 cm の所では、ほどける前の 3 画素の筋だけが画面に入り、暗い糸にしか見えない。
        // 10 cm ほど昇る間に波打ってほどける短い一筋を別に持ち、煙草が目に近づくほどこちらへ替える
        /// <summary>煙草の先から目までがこの長さ（m）より近ければ短い一筋だけ、遠ければ長い一筋だけにする。間は混ぜる</summary>
        const float CloseFrom = 0.24f, CloseTo = 0.42f;
        const float CloseRate = 260f;
        const float CloseRise = 0.19f, CloseRiseSlow = 0.10f;
        const float CloseLife = 2.1f;
        const float CloseScatter = 0.018f;
        const float CloseSway = 0.20f;
        const float CloseAlpha = 0.20f;
        /// <summary>寿命の割合（<see cref="WispAt"/>）ごとの粒の太さ（m）と濃さ</summary>
        static readonly float[] CloseWide = { 0.012f, 0.017f, 0.030f, 0.055f, 0.085f, 0.11f };
        static readonly float[] CloseDense = { 1f, 0.80f, 0.46f, 0.24f, 0.10f, 0f };

        // ---- 吐く息（場面 1・5・7・8）。これも定数で持つ
        // 口元では細く濃く、進むほど広がって薄れる。広がった所まで濃いと、煙ではなく湯気のかたまりに見える。
        // 前へ出しながら下げ、目の高さより下を流す。上へ抜くと、画面に映った自分の目に掛かる
        /// <summary>吐く息の粒を出す数。毎秒。少ない粒を濃く出すと、口元で粒の一つずつが見える</summary>
        const float BreathRate = 250f;
        /// <summary>吐く音の長さのうち、煙が見えて出ている割合。終わりの細い息には煙が混じらない</summary>
        const float BreathShare = 0.57f;
        /// <summary>口を出る速さ。m/秒。<see cref="BreathSlow"/> 秒でおよそ三分の一まで落ちる</summary>
        const float BreathSpeed = 1.4f, BreathSlow = 0.6f;
        /// <summary>息の広がり。前へ進む速さに対する横の速さ（片側）</summary>
        const float BreathCone = 0.12f;
        /// <summary>前へ 1 進む間に下がる量</summary>
        const float BreathDown = 0.20f;
        /// <summary>上へ昇る強さ。m/秒²</summary>
        const float BreathLift = 0.012f;
        const float BreathLife = 4.6f;
        const float BreathSway = 0.11f;
        /// <summary><see cref="Pull"/> のうち息に掛かる割合。息は一筋より塊が大きく、流されにくい</summary>
        const float BreathPulled = 0.36f;
        /// <summary>口元の粒の濃さ。これに <see cref="BreathInk"/> を掛ける</summary>
        const float BreathAlpha = 0.075f;
        /// <summary>寿命の割合ごとの粒の太さ（m）と濃さ（1 が口元）</summary>
        static readonly float[] BreathAt = { 0f, 0.06f, 0.18f, 0.45f, 1f };
        static readonly float[] BreathWide = { 0.045f, 0.075f, 0.13f, 0.27f, 0.50f };
        static readonly float[] BreathInkAt = { 0f, 0.02f, 0.08f, 0.20f, 0.45f, 1f };
        static readonly float[] BreathDense = { 1f, 1f, 0.55f, 0.22f, 0.07f, 0f };

        /// <summary>吐く息の煙。初めて吐く時に作る</summary>
        ParticleSystem breath;
        /// <summary>吐き始めた時刻と、煙が出ている長さ。吐いていなければ始めた時刻は負</summary>
        float blowAt = -1f, blowFor;
        Vector3 blowLean;

        float until = -1f;
        /// <summary>時刻が来ても止めずに立て続けるか</summary>
        bool lingering;
        /// <summary>細くしている途中の、始めた時刻。細くしていなければ負</summary>
        float fadeStart = -1f;
        float fadeSeconds;
        /// <summary>細くしている煙と、細くし始めた時の出す数と粒の大きさ（二つの定数の間）。止めたら戻す</summary>
        ParticleSystem[] fading = new ParticleSystem[0];
        float[] baseRate = new float[0];
        float[] baseAlong = new float[0];
        float[] baseSizeMin = new float[0];
        float[] baseSizeMax = new float[0];
        /// <summary>吸い終えた後の一筋。初めて要る時に作る</summary>
        ParticleSystem wisp;
        /// <summary>煙草が目の近くにある時の短い一筋。<see cref="wispAnchor"/> がある時だけ作る</summary>
        ParticleSystem close;
        /// <summary>短い一筋へ替わった割合。0 が長い一筋だけ</summary>
        float nearness;
        /// <summary>一筋を出す所（煙草の火の先か、右手の指先の骨）。無ければ口元から出す</summary>
        Transform wispAnchor;
        /// <summary>今、一筋に掛かっている <see cref="Pull"/></summary>
        Vector3 pulled;
        /// <summary>吸い終えた後の一筋を立てているか（口元の煙から替わった後）</summary>
        bool afterOn;
        /// <summary>前のこまの、一筋の出どころ。<see cref="tracked"/> が立っている間だけ使える</summary>
        Vector3 tipWas;
        bool tracked;
        /// <summary>指先の速さで薄めた割合。1 が止まっている時</summary>
        float spread = 1f;
        /// <summary>煙草の先が最後に <see cref="LeaveSpeed"/> を越えていた時刻。これより前に出た粒を薄める。負なら薄めない</summary>
        float leftAt = -1f;
        /// <summary>粒を薄める時に使い回す入れ物</summary>
        ParticleSystem.Particle[] grains;

        /// <summary>今このとき煙を出しているか。動作確認から読む</summary>
        public bool Emitting { get { return until > 0f && (lingering || fadeStart >= 0f || Time.time < until); } }

        /// <summary>吸い終えた後も立て続けているか（細くしている途中は含まない）。動作確認から読む</summary>
        public bool Lingering { get { return lingering; } }

        /// <summary>細くしている途中か。動作確認から読む</summary>
        public bool Fading { get { return fadeStart >= 0f; } }

        /// <summary>吸い終えた後の一筋を立てているか。動作確認から読む</summary>
        public bool Wisping { get { return afterOn; } }

        /// <summary>
        /// 細くし始めてから elapsed 秒の、出す数の割合。1 から始めて seconds 秒で 0。両端をなだらかにする（ふっと消さない）
        /// </summary>
        public static float Thin(float elapsed, float seconds)
        {
            if (seconds <= 0f) return 0f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / seconds));
        }

        /// <summary>細くする間の粒の大きさの倍率。出す数の割合 thin が 0 に近づくほど半分まで細る</summary>
        public static float Size(float thin)
        {
            return Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(thin));
        }

        /// <summary>吸っている間の判定。始めた時刻から seconds 秒だけ出す</summary>
        public static bool Lit(float now, float startedAt, float seconds)
        {
            if (startedAt < 0f) return false;
            return now >= startedAt && now < startedAt + seconds;
        }

        /// <summary>seconds 秒のあいだ煙を立てる。<see cref="Linger"/> を掛けてあれば、時刻が来ても止めない</summary>
        public void Begin(float seconds)
        {
            Unfade();
            until = Time.time + seconds;
            if (puffs == null) return;
            puffs.Clear();
            puffs.Play();
        }

        /// <summary>
        /// 時刻が来ても止めずに立て続ける（場面 1。モニターを済ませるまで）。まだ立てていなければ、立て始めた時から効く。
        /// 時刻が来たら（吸い終えたら）、口元の煙を止めて、anchor（右手の指先）の一筋とモニターの前を漂う煙に替える。anchor が無ければ一筋は口元から
        /// </summary>
        public void Linger(Transform anchor = null)
        {
            lingering = true;
            wispAnchor = anchor;
        }

        /// <summary>
        /// 吸い終えた後の、立ち続けている形で始める（場面 1 を思い出した時。煙草を吸い終えてモニターがまだの所）。
        /// 吐いた煙の塊も口元の煙も出さず、一筋と漂う煙を、もう漂っている形（寿命ひと回りぶん進めた形）から始める。
        ///
        /// settled が false なら、煙は出どころから昇り始める
        /// </summary>
        public void Smolder(Transform anchor = null, bool settled = true)
        {
            Unfade();
            lingering = true;
            wispAnchor = anchor;
            until = Mathf.Max(0.001f, Time.time);
            StartAfter(settled);
        }

        /// <summary>
        /// 一筋を引き寄せる向きと強さ。世界の向きで m/秒²。開けた窓（場面 8）へ流す時に渡す。0 なら <see cref="WispDraft"/> だけで流れる。
        /// 掛かり始めと終わりは <see cref="PullEase"/> 秒でなだらかにする
        /// </summary>
        public Vector3 Pull { get; set; }

        /// <summary>吐く息の濃さの倍率。後ろが明るく動く所（場面 8 の夜の道）で、煙が埋もれる時に上げる</summary>
        public float Ink { get; set; } = 1f;

        /// <summary><see cref="Pull"/> が掛かりきるまでの秒</summary>
        const float PullEase = 1f;

        /// <summary>窓から入る風の強弱。時刻 t の、<see cref="Pull"/> への倍率。0.5〜1.5</summary>
        public static float Gust(float t)
        {
            return Mathf.Lerp(0.5f, 1.5f, Mathf.PerlinNoise(t * 0.35f + 3.1f, t * 0.13f + 8f));
        }

        /// <summary>立てている煙を、seconds 秒で出す数と粒の大きさを細くしてから止める。出ていた粒は寿命まで流れる</summary>
        public void Fade(float seconds)
        {
            if (until < 0f || fadeStart >= 0f) return;
            lingering = false;
            fadeStart = Time.time;
            fadeSeconds = Mathf.Max(0f, seconds);
            fading = !afterOn ? new[] { puffs } : close != null ? new[] { wisp, close } : new[] { wisp };
            baseRate = new float[fading.Length];
            baseAlong = new float[fading.Length];
            baseSizeMin = new float[fading.Length];
            baseSizeMax = new float[fading.Length];
            for (var i = 0; i < fading.Length; i++)
            {
                if (fading[i] == null) continue;
                baseRate[i] = fading[i].emission.rateOverTimeMultiplier;
                baseAlong[i] = fading[i].emission.rateOverDistanceMultiplier;
                baseSizeMin[i] = fading[i].main.startSize.constantMin;
                baseSizeMax[i] = fading[i].main.startSize.constantMax;
            }
        }

        /// <summary>口元の煙を止めて、一筋を立てる。settled なら、もう流れている形から始める</summary>
        void StartAfter(bool settled)
        {
            if (afterOn) return;
            var w = MakeWisp(wispAnchor);
            if (wispAnchor != null && close == null) close = MakeClose(wispAnchor);
            if (puffs != null) puffs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            nearness = Nearness();
            Breeze(Time.time);
            // 思い出した時は寿命ひと回りぶん進めて、流れている形から。吸い終えた時は出る所から少しずつ
            // 濃淡を付けるため、少しずつ時刻を進めて出す
            if (settled)
            {
                const float step = 0.1f;
                var life = w.main.startLifetime.constantMax;
                for (var t = 0f; t < life; t += step)
                {
                    Shade(Time.time - life + t);
                    w.Simulate(step, true, t <= 0f);
                }
            }
            w.Play();
            if (close != null) close.Play();
            afterOn = true;
            tracked = false;
            leftAt = -1f;
        }

        /// <summary>
        /// 時刻 t の空気の流れ。x は流れの向きのずれ（度。体の内側と前の間の向きから、上から見て右回りに正）、y は強さの倍率。
        /// ゆっくり揺らいで、少しずつ変わる（Perlin の雑音。同じ t なら同じ値）
        /// </summary>
        public static Vector2 Draft(float t)
        {
            // 雑音の面を斜めに切って読む（軸に沿って読むと、格子の点を決まった間隔で通って同じ値に戻る）
            var k = t * WispWanderRate;
            var turn = (Mathf.PerlinNoise(k, k * 0.61f + 0.37f) - 0.5f) * 2f * WispWander;
            var gust = 1f + (Mathf.PerlinNoise(k * 0.73f + 5.1f, k + 11.3f) - 0.5f) * 2f * WispGust;
            return new Vector2(turn, gust);
        }

        /// <summary>
        /// 時刻 t に出る煙の濃さの倍率。およそ 0.2〜1.25。火の燃え方は一定ではないので、濃い所と切れかけの所が交互に昇っていく。
        /// 同じ濃さで出し続けると、太さも濃さも揃った紐に見える
        /// </summary>
        public static float Pulse(float t)
        {
            var slow = Mathf.PerlinNoise(t * 0.55f + 17.2f, t * 0.21f + 3.7f);
            var quick = Mathf.PerlinNoise(t * 1.70f + 41.6f, t * 0.63f + 9.1f);
            return Mathf.Lerp(0.2f, 1.25f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.68f, slow * 0.65f + quick * 0.35f)));
        }

        /// <summary>
        /// 指先が speed（m/秒）で動いている時の、粒の濃さの倍率。止まっていれば 1。
        /// 火から出る煙の量は手の速さで変わらないので、昇る速さに手の速さが加わって長く伸びた分だけ薄くなる
        /// </summary>
        public static float Dilute(float speed)
        {
            return WispRise / (WispRise + Mathf.Max(0f, speed));
        }

        /// <summary>
        /// 手が離れた所に残った粒の濃さ alpha（0〜255）の、dt 秒後の値。必ず 1 は減るので、0.6 秒までに消える
        /// </summary>
        public static byte Faint(byte alpha, float dt)
        {
            return (byte)Mathf.Max(0f, Mathf.Ceil(alpha * Mathf.Exp(-dt / LeaveTime)) - 1f);
        }

        /// <summary>
        /// 煙草の先が動き終える前に strand から出た粒を薄める。寿命を縮めると、細い筋の粒が一度に太く広がって雲に見えるので、濃さだけを下げる
        /// </summary>
        void Disperse(ParticleSystem strand)
        {
            if (strand == null || strand.particleCount == 0) return;
            if (grains == null || grains.Length < strand.main.maxParticles) grains = new ParticleSystem.Particle[strand.main.maxParticles];
            var count = strand.GetParticles(grains);
            var since = Time.time - leftAt;
            for (var i = 0; i < count; i++)
            {
                if (grains[i].startLifetime - grains[i].remainingLifetime < since) continue;
                var c = grains[i].startColor;
                c.a = Faint(c.a, Time.deltaTime);
                grains[i].startColor = c;
                if (c.a == 0) grains[i].remainingLifetime = 0f;
            }
            strand.SetParticles(grains, count);
        }

        /// <summary>煙草の先から目までが distance（m）の時に、短い一筋へ替える割合。近いほど 1</summary>
        public static float Nearness(float distance)
        {
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CloseFrom, CloseTo, distance));
        }

        /// <summary>今の煙草の先と目から見た <see cref="Nearness(float)"/>。目が見つからないか、煙草から出していなければ 0</summary>
        float Nearness()
        {
            var eye = close != null ? Camera.main : null;
            return eye != null ? Nearness(Vector3.Distance(close.transform.position, eye.transform.position)) : 0f;
        }

        /// <summary>これから出る粒の濃さを、時刻 t の燃え方と指先の速さと、目からの近さに合わせる</summary>
        void Shade(float t)
        {
            var burn = Pulse(t) * spread;
            Shade(wisp, WispAlpha * burn * (1f - nearness));
            if (close != null) Shade(close, CloseAlpha * burn * nearness);
        }

        static void Shade(ParticleSystem strand, float a)
        {
            var main = strand.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.90f, 0.89f, 0.87f, a), new Color(0.84f, 0.83f, 0.81f, a * 0.9f));
            // 見えない粒は出さない
            var emission = strand.emission;
            emission.enabled = a > 1e-3f;
        }

        /// <summary>
        /// 一筋を時刻 t の空気の流れに乗せる。流れは出ている粒のすべてに効く（空気が動けば、昇った煙もまとめて流れる）。
        /// 遊ぶ間は毎こま、エディタで撮るときは撮る前に呼ぶ
        /// </summary>
        public void Breeze(float t)
        {
            if (wisp == null) return;
            Shade(t);
            var d = Draft(t);
            var along = Quaternion.AngleAxis(d.x, Vector3.up) * Body(new Vector3(-WispDraft.x, 0f, WispDraft.y), false) * d.y + pulled * Gust(t);
            Push(wisp, along);
            if (close != null) Push(close, along);
        }

        static void Push(ParticleSystem strand, Vector3 along)
        {
            var force = strand.forceOverLifetime;
            force.x = along.x;
            force.y = along.y;
            force.z = along.z;
        }

        /// <summary>
        /// 吸い終えた後の一筋を作る（まだ無ければ）。anchor（右手の指先の骨）の少し上から出し、付いて動く。無ければ口元から。
        /// 一点から出してまっすぐ昇らせ、三割ほど昇った所から粒ごとに散らし、太らせ、薄れさせる。
        /// 粒は世界の座標で動かす（手が動いても昇った煙は置き去り）。マテリアルは口元の煙と同じ。
        /// エディタで撮るときにも呼ぶ（その時は呼んだ側が撮った後に消す）
        /// </summary>
        public ParticleSystem MakeWisp(Transform anchor)
        {
            if (wisp != null) return wisp;
            wisp = Strand("SmokeWisp", anchor, WispLife, WispRate, l => Rise(WispRise, WispRiseSlow, l), WispScatter, WispWide, WispDense);
            // 揃って動く揺れは、出た所では無く、昇った所でもわずかに
            var noise = wisp.noise;
            noise.strength = new ParticleSystem.MinMaxCurve(WispSway, AnimationCurve.EaseInOut(0f, 0f, 0.6f, 1f));
            noise.frequency = 1.6f;
            noise.damping = true;
            Breeze(Time.time);
            return wisp;
        }

        /// <summary>
        /// 長い一筋と短い一筋の両方を作り、目 eye からの近さで濃さを分ける。再生せずに撮るときに呼ぶ（撮った後に呼んだ側が消す）
        /// </summary>
        public ParticleSystem[] MakeStrands(Transform anchor, Vector3 eye)
        {
            MakeWisp(anchor);
            if (close == null) close = MakeClose(anchor);
            nearness = Nearness(Vector3.Distance(close.transform.position, eye));
            Breeze(Time.time);
            return new[] { wisp, close };
        }

        /// <summary>煙草が目の近くにある時の短い一筋を作る。出し方は <see cref="MakeWisp"/> と同じで、昇ってすぐ細かく波打ってほどける</summary>
        ParticleSystem MakeClose(Transform anchor)
        {
            var ps = Strand("SmokeWispClose", anchor, CloseLife, CloseRate, l => Rise(CloseRise, CloseRiseSlow, l), CloseScatter, CloseWide, CloseDense);
            var noise = ps.noise;
            noise.strength = new ParticleSystem.MinMaxCurve(CloseSway, AnimationCurve.EaseInOut(0f, 0f, 0.6f, 1f));
            noise.frequency = 6f;
            noise.damping = false;
            return ps;
        }

        /// <summary>
        /// 一点から切れ目なく昇る煙の筋。life は粒の寿命（秒）、rate は出す数（毎秒）、rise は寿命の割合ごとの昇る速さ（m/秒）、
        /// scatter はほどけた所で粒が散る速さ、wide と dense は <see cref="WispAt"/> ごとの太さ（m）と濃さ。揺れ（noise）は呼んだ側が決める
        /// </summary>
        ParticleSystem Strand(string name, Transform anchor, float life, float rate, System.Func<float, float> rise, float scatter, float[] wide, float[] dense)
        {
            var at = anchor != null ? anchor : transform;
            var ps = NewSystem(name, at, at.name == TipName ? at.position : at.position + Vector3.up * WispLift);

            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.97f, life * 1.03f);
            // 大きさは昇りきった所の太さで持ち、その割合の曲線を掛ける
            var widest = wide[wide.Length - 1];
            main.startSize = new ParticleSystem.MinMaxCurve(widest * 0.94f, widest * 1.06f);
            main.maxParticles = 1800;

            var emission = ps.emission;
            emission.rateOverTime = rate;
            // 指先が動いた長さにも、止まって昇っている時と同じ間隔で並べる
            emission.rateOverDistance = rate / rise(0f);

            // 一点から出す
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.001f;

            // 昇る速さと、ほどけた所で粒ごとに散る速さ。三つの向きは同じ持ち方（二つの曲線の間）にする決まり
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = Between(l => -scatter * Loose(l), l => scatter * Loose(l));
            velocity.y = Between(l => rise(l) - scatter * 0.8f * Loose(l), l => rise(l) + scatter * 0.8f * Loose(l));
            velocity.z = Between(l => -scatter * Loose(l), l => scatter * Loose(l));

            // 空気の流れ。強さと向きは Breeze が毎こま決める
            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;

            var noise = ps.noise;
            noise.enabled = true;
            noise.scrollSpeed = 0.35f;
            noise.octaveCount = 2;
            noise.octaveMultiplier = 0.55f;
            noise.octaveScale = 2.3f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, Curve(l => Along(WispAt, wide, l) / widest));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var ink = new GradientAlphaKey[WispAt.Length + 1];
            ink[0] = new GradientAlphaKey(0f, 0f);
            ink[1] = new GradientAlphaKey(1f, 0.02f);
            for (var i = 1; i < WispAt.Length; i++) ink[i + 1] = new GradientAlphaKey(dense[i], WispAt[i]);
            color.color = new ParticleSystem.MinMaxGradient(Fades(ink));
            return ps;
        }

        /// <summary>吸い終えた後の煙の、共通の作り（世界の座標で動かす・止めてある・口元の煙と同じマテリアル）</summary>
        ParticleSystem NewSystem(string name, Transform parent, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.identity;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 5f;
            main.startSpeed = 0f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            var emission = ps.emission;
            emission.enabled = true;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            var from = puffs != null ? puffs.GetComponent<ParticleSystemRenderer>() : null;
            if (from != null)
            {
                renderer.sharedMaterial = from.sharedMaterial;
                renderer.sortingFudge = from.sortingFudge;
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        /// <summary>寿命の割合 life（0〜1）の所の、一筋の粒の太さ。m</summary>
        public static float WispWidth(float life) { return Along(WispAt, WispWide, life); }

        /// <summary>寿命の割合 life（0〜1）の所の、一筋の粒の濃さの割合。1 が出た所</summary>
        public static float WispInk(float life) { return Along(WispAt, WispDense, life); }

        /// <summary>寿命の割合 life（0〜1）の所の昇る速さ。出た所の quick から、ほどけた所の slow へ落ちる。m/秒</summary>
        static float Rise(float quick, float slow, float life) { return Mathf.Lerp(quick, slow, Mathf.SmoothStep(0f, 1f, life / 0.55f)); }

        /// <summary>寿命の割合 life（0〜1）の所の、粒のほどけ具合。細い筋の間は 0、広がりきった所で 1</summary>
        public static float Loose(float life) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.68f, life)); }

        /// <summary>at の所で value を取る折れ線の、life の所の値</summary>
        static float Along(float[] at, float[] value, float life)
        {
            for (var i = 1; i < at.Length; i++)
                if (life <= at[i]) return Mathf.Lerp(value[i - 1], value[i], Mathf.InverseLerp(at[i - 1], at[i], life));
            return value[value.Length - 1];
        }

        /// <summary>寿命の割合ごとの値 f を、粒の曲線にする</summary>
        static AnimationCurve Curve(Func<float, float> f)
        {
            const int steps = 20;
            var keys = new Keyframe[steps + 1];
            for (var i = 0; i <= steps; i++)
            {
                var at = i / (float)steps;
                var before = i > 0 ? (f(at) - f((i - 1) / (float)steps)) * steps : 0f;
                var after = i < steps ? (f((i + 1) / (float)steps) - f(at)) * steps : 0f;
                keys[i] = new Keyframe(at, f(at), before, after);
            }
            return new AnimationCurve(keys);
        }

        static ParticleSystem.MinMaxCurve Between(Func<float, float> low, Func<float, float> high)
        {
            return new ParticleSystem.MinMaxCurve(1f, Curve(low), Curve(high));
        }

        /// <summary>色は変えず、濃さだけを alpha のとおりに変える</summary>
        static Gradient Fades(GradientAlphaKey[] alpha)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alpha);
            return g;
        }

        /// <summary>体（Player の根）から見た右・上・前の量 v を、世界の向きへ直す。withUp でなければ上下は 0</summary>
        Vector3 Body(Vector3 v, bool withUp)
        {
            var body = transform.root;
            var right = Flat(body.right);
            var ahead = Flat(body.forward);
            return right * v.x + ahead * v.z + (withUp ? Vector3.up * v.y : Vector3.zero);
        }

        /// <summary>立てている煙を seconds 秒だけ長くする。時刻表を止めている間（場面 1 の 1 ページを読んでいる間）に呼ぶ</summary>
        public void Extend(float seconds)
        {
            if (until < 0f || seconds <= 0f) return;
            until += seconds;
        }

        /// <summary>
        /// ひと息ぶんを吐き出す。seconds は吐く音の長さ。煙はその前の方の間だけ、口から前へ細く吹き出し、目の高さより下を進みながら、広がり、遅くなり、薄れて消える。
        /// lean は吐く向きの足し（世界の向き。1 が前へ出る分と同じ長さ）
        /// </summary>
        public void Blow(float seconds = SmokeBeats.BlowSeconds, Vector3 lean = default)
        {
            if (puffs == null) return;
            if (breath == null) breath = MakeBreath();
            blowAt = Time.time;
            blowFor = Mathf.Max(0.1f, seconds * BreathShare);
            blowLean = lean;
            var a = BreathAlpha * Ink;
            var main = breath.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.82f, 0.81f, 0.78f, a * 0.75f), new Color(0.82f, 0.81f, 0.78f, a * 1.25f));
            Exhale();
            breath.Play();
        }

        /// <summary>
        /// 吐いている間、息の出る所と向きを顔に合わせ、出す数を減らしていく。吐き終えたら出すのを止める。
        /// 窓を開けた車内（場面 8）では、一筋と同じ <see cref="Pull"/> の向きへ流す
        /// </summary>
        void Exhale()
        {
            var drawn = pulled * BreathPulled;
            var force = breath.forceOverLifetime;
            force.x = drawn.x;
            force.y = BreathLift + drawn.y;
            force.z = drawn.z;
            if (blowAt < 0f) return;
            var k = (Time.time - blowAt) / blowFor;
            if (k >= 1f)
            {
                blowAt = -1f;
                breath.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                return;
            }
            // 出どころは上を向けてあるので、吐く向きは親（カメラ）の正面から取る
            var face = transform.parent != null ? transform.parent.forward : transform.forward;
            breath.transform.SetPositionAndRotation(transform.position, Quaternion.LookRotation(BreathWay(face, blowLean), Vector3.up));
            var emission = breath.emission;
            emission.rateOverTime = BreathRate * Mathf.Lerp(1.35f, 0.65f, k);
        }

        /// <summary>
        /// 吐く息の煙を作る。息の勢いは寿命の曲線で決める（前へ出る速さが指数で落ちる）。
        /// 首を振っても出た煙が付いて回らないよう、顔の子にはせず場面の根に置く
        /// </summary>
        ParticleSystem MakeBreath()
        {
            var ps = NewSystem("SmokeBreath", null, transform.position);
            SceneManager.MoveGameObjectToScene(ps.gameObject, gameObject.scene);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(BreathLife * 0.85f, BreathLife * 1.1f);
            var widest = BreathWide[BreathWide.Length - 1];
            main.startSize = new ParticleSystem.MinMaxCurve(widest * 0.8f, widest * 1.15f);
            main.maxParticles = 1000;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.008f;

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = Between(l => -BreathCone * Rush(l), l => BreathCone * Rush(l));
            velocity.y = Between(l => -BreathCone * Rush(l), l => BreathCone * Rush(l));
            velocity.z = Between(l => 0.70f * Rush(l), l => 1.15f * Rush(l));

            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.y = BreathLift;

            // 勢いが抜けた所から渦を巻いてほどける
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(BreathSway, AnimationCurve.EaseInOut(0f, 0f, 0.12f, 1f));
            noise.frequency = 2.2f;
            noise.scrollSpeed = 0.3f;
            noise.damping = true;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, Curve(l => BreathWidth(l) / widest));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var ink = new GradientAlphaKey[BreathInkAt.Length];
            ink[0] = new GradientAlphaKey(0f, 0f);
            for (var i = 1; i < ink.Length; i++) ink[i] = new GradientAlphaKey(BreathDense[i], BreathInkAt[i]);
            color.color = new ParticleSystem.MinMaxGradient(Fades(ink));
            return ps;
        }

        /// <summary>寿命の割合 life（0〜1）の所の、吐く息の粒の太さ。m</summary>
        public static float BreathWidth(float life) { return Along(BreathAt, BreathWide, life); }

        /// <summary>寿命の割合 life（0〜1）の所の、吐く息の粒の濃さの割合。1 が口元</summary>
        public static float BreathInk(float life) { return Along(BreathInkAt, BreathDense, life); }

        /// <summary>顔の正面 face に対して息を吐く向き。前へ出しながら下げ、lean の向きへ寄せる</summary>
        public static Vector3 BreathWay(Vector3 face, Vector3 lean = default) { return (face + Vector3.down * BreathDown + lean).normalized; }

        /// <summary>寿命の割合 life の所の、息の前へ出る速さ。m/秒</summary>
        static float Rush(float life) { return BreathSpeed * Mathf.Exp(-life * BreathLife / BreathSlow); }

        /// <summary>水平にならした向き。真上・真下なら前（z）</summary>
        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        /// <summary>止める。すでに出た粒はそのまま流れて消える</summary>
        public void Cancel()
        {
            until = -1f;
            lingering = false;
            Unfade();
            if (puffs != null) puffs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (wisp != null) wisp.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (close != null) close.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (breath != null) breath.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            blowAt = -1f;
            afterOn = false;
        }

        /// <summary>細くしていたら、出す数と粒の大きさを戻す</summary>
        void Unfade()
        {
            if (fadeStart >= 0f)
                for (var i = 0; i < fading.Length; i++)
                {
                    var ps = fading[i];
                    if (ps == null) continue;
                    var emission = ps.emission;
                    emission.rateOverTimeMultiplier = baseRate[i];
                    emission.rateOverDistanceMultiplier = baseAlong[i];
                    var main = ps.main;
                    main.startSize = new ParticleSystem.MinMaxCurve(baseSizeMin[i], baseSizeMax[i]);
                }
            fadeStart = -1f;
            fading = new ParticleSystem[0];
        }

        void Update()
        {
            if (breath != null) Exhale();
            pulled = Vector3.MoveTowards(pulled, Pull, Mathf.Max(Pull.magnitude, pulled.magnitude) * Time.deltaTime / PullEase);
            if (fadeStart >= 0f)
            {
                var thin = Thin(Time.time - fadeStart, fadeSeconds);
                // 大きさは二つの定数で持っているので、倍率ではなく定数ごと作り直す（倍率は片方にしか効かない）
                var k = Size(thin);
                for (var i = 0; i < fading.Length; i++)
                {
                    var ps = fading[i];
                    if (ps == null) continue;
                    var emission = ps.emission;
                    emission.rateOverTimeMultiplier = baseRate[i] * thin;
                    emission.rateOverDistanceMultiplier = baseAlong[i] * thin;
                    var main = ps.main;
                    main.startSize = new ParticleSystem.MinMaxCurve(baseSizeMin[i] * k, baseSizeMax[i] * k);
                }
                if (thin > 0f) return;
                Cancel();
                return;
            }
            // 吸い終えたら、口元の煙から指先の一筋へ替える。立てている間は空気の流れを揺らがせる
            if (lingering && until >= 0f && Time.time >= until && !afterOn) StartAfter(false);
            if (afterOn) Breeze(Time.time);
            if (until < 0f || lingering || Time.time < until) return;
            Cancel();
        }

        /// <summary>
        /// 腕と手が決まった後（<see cref="SmokeArm"/> より後）に指先の速さと目からの近さを測り、このこまに出る粒の濃さを決める。
        /// 指先が速く動いた後は、元の場所に残った粒を薄める
        /// </summary>
        void LateUpdate()
        {
            if (!afterOn || wisp == null || Time.deltaTime <= 0f) return;
            var at = wisp.transform.position;
            var speed = tracked ? (at - tipWas).magnitude / Time.deltaTime : 0f;
            spread = Dilute(speed);
            if (speed > LeaveSpeed) leftAt = Time.time;
            tipWas = at;
            tracked = true;
            nearness = Nearness();
            Shade(Time.time);
            if (leftAt < 0f || Time.time > leftAt + 1f) return;
            Disperse(wisp);
            Disperse(close);
        }
    }
}
