using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 道の灯りが、走る車の車体と車内を次々に照らしていくところ。
    ///
    /// 道の灯りは沿道の区切りに乗って手前へ流れてくる（<see cref="SweepLamp"/>）。その位置に
    /// 車だけを照らす影つきの灯りを重ねるので、窓枠と柱の影が計器盤・腕・ドアの内張りの上を
    /// 前から後ろへ流れ、ボンネットの照り返しが手前へ滑ってくる。
    ///
    /// 影つきの灯りは列ごとに一つで、いま一番強く届く道の灯りへ付け替える（<see cref="SweepShare"/>）。
    /// 灯りの円錐は車がちょうど収まる開きに絞る。道の灯りそのものの広い円錐で影を作ると、
    /// 影の絵の大半が路面に使われて、窓枠の影が潰れる。
    ///
    /// 道と沿道を照らす灯りは別にあり（BuildDrive が沿道の区切りに置く）、こちらとは照らす相手を
    /// Rendering Layer で分ける。分けないと、影の無い道の灯りが屋根を抜けて車内を照らす。
    ///
    /// 計器盤と膝に当たった光は天井と内張りへ回り込む。その分は影の無い弱い灯り一つ（bounce）で足す。
    /// ガラスの雨粒は灯りの方を向いた所だけ光る。位置と強さを Shader.SetGlobal で渡す
    /// （HalfAware/Screenwater が読む）。
    ///
    /// 実行順は DriveWorld（-20）が沿道を動かした後
    /// </summary>
    [DefaultExecutionOrder(-12)]
    public sealed class LampSweep : MonoBehaviour
    {
        /// <summary>影つきの灯りの数。HalfAware/Screenwater の配列の長さと同じにする</summary>
        public const int Lanes = 3;

        static readonly int AtId = Shader.PropertyToID("_SweepAt");
        static readonly int HueId = Shader.PropertyToID("_SweepHue");

        [Tooltip("車だけを照らす影つきの灯り。並びが SweepLamp の lane")]
        [SerializeField] Light[] beams = new Light[0];
        [Tooltip("計器盤と膝から回り込む光。影は落とさない")]
        [SerializeField] Light bounce;
        [Tooltip("車の原点")]
        [SerializeField] Transform car;
        [Tooltip("灯りを向ける先。車から見た位置")]
        [SerializeField] Vector3 focus = new Vector3(0f, 1.15f, 0.75f);
        [Tooltip("灯りに収める球の半径。m。鼻先から座席の背まで")]
        [SerializeField] float girth = 2.2f;
        [Tooltip("回り込む光の強さ。窓から入った光の何割か")]
        [SerializeField] float bounceRate = 0.10f;

        SweepLamp[] lamps = new SweepLamp[0];
        readonly Vector4[] at = new Vector4[Lanes];
        readonly Vector4[] hues = new Vector4[Lanes];

        /// <summary>
        /// 道の灯りが無いあいだも一つだけ点けておく強さ。画面には出ない。
        /// 影つきの灯りが初めて点いた瞬間に、車と道のシェーダーがまとめて組み直されて止まるため、
        /// ガレージを読み込むときに済ませておく
        /// </summary>
        const float Pilot = 0.002f;

        void Awake()
        {
            Gather();
        }

        void OnDisable()
        {
            for (var i = 0; i < Lanes; i++) at[i] = Vector4.zero;
            Shader.SetGlobalVectorArray(AtId, at);
        }

        /// <summary>道の灯りを集める。伏せてある景色の分も持っておき、照らすのは出ている分だけにする</summary>
        void Gather()
        {
            lamps = GetComponentsInChildren<SweepLamp>(true);
        }

        void LateUpdate()
        {
            Tick();
        }

        /// <summary>いまの沿道の位置で、車を照らす灯りを置き直す。エディタで撮るときは外から呼ぶ</summary>
        public void Tick()
        {
            if (car == null) return;
            if (lamps.Length == 0) Gather();
            var centre = car.TransformPoint(focus);
            var entered = 0f;
            var mix = Vector3.zero;

            for (var lane = 0; lane < Lanes; lane++)
            {
                SweepLamp best = null;
                float top = 0f, next = 0f, sent = 0f;
                for (var i = 0; i < lamps.Length; i++)
                {
                    var l = lamps[i];
                    if (l == null || l.lane != lane || !l.isActiveAndEnabled) continue;
                    var to = centre - l.transform.position;
                    var power = l.power * SweepShare.Fade(-to.z, l.reach) * SweepShare.Lobe(l.transform.forward, to, l.lobe);
                    var felt = power / Mathf.Max(to.sqrMagnitude, 1f);
                    if (felt > top)
                    {
                        next = top;
                        top = felt;
                        best = l;
                        sent = power;
                    }
                    else if (felt > next) next = felt;
                }

                var share = SweepShare.Share(top, next);
                var strength = best != null ? sent * share : 0f;
                var from = best != null ? best.transform.position : centre + Vector3.up * 6f;
                var hue = best != null ? best.hue : Color.black;
                Aim(lane, from, centre, hue, strength);

                var linear = hue.linear;
                at[lane] = new Vector4(from.x, from.y, from.z, strength);
                hues[lane] = new Vector4(linear.r, linear.g, linear.b, 0f);
                var came = top * share * SweepShare.Enter(from.z - centre.z);
                entered += came;
                mix += new Vector3(linear.r, linear.g, linear.b) * came;
            }

            Shader.SetGlobalVectorArray(AtId, at);
            Shader.SetGlobalVectorArray(HueId, hues);

            if (bounce == null) return;
            bounce.enabled = entered > 0.001f;
            if (!bounce.enabled) return;
            mix /= entered;
            bounce.color = new Color(mix.x, mix.y, mix.z).gamma;
            bounce.intensity = entered * bounceRate;
        }

        /// <summary>lane 番目の灯りを from に置き、車へ向ける</summary>
        void Aim(int lane, Vector3 from, Vector3 centre, Color hue, float strength)
        {
            if (lane >= beams.Length || beams[lane] == null) return;
            var beam = beams[lane];
            // 一つ目だけは消さない（Pilot）
            var pilot = lane == 0 && strength < Pilot;
            beam.enabled = pilot || strength >= Pilot;
            if (!beam.enabled) return;
            var to = centre - from;
            var far = to.magnitude;
            beam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to, Mathf.Abs(to.normalized.y) > 0.98f ? Vector3.forward : Vector3.up));
            var cone = Mathf.Clamp(SweepShare.Cone(far, girth), 6f, 120f);
            // 円錐の縁で明るさが落ちると、鼻先と座席の背だけ暗くなる。縁の手前まで同じ強さにする
            beam.spotAngle = Mathf.Min(cone * 1.12f, 150f);
            beam.innerSpotAngle = cone;
            beam.range = far + girth * 4f;
            // 手前の面を車の近くまで寄せ、影の奥行きの細かさを車に使う
            beam.shadowNearPlane = Mathf.Max(0.2f, far - girth * 1.2f);
            beam.color = pilot ? Color.white : hue;
            beam.intensity = pilot ? Pilot : strength;
        }
    }
}
