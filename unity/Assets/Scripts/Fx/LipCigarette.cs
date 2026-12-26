using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 運転席でくわえた煙草（場面 8）。目のカメラの子に置き、火の先だけを画面の下の縁に見せる。
    /// ハンドルから手を離さずに吸うので、手は出さない。煙草が画面に無いと、煙が車のどこから出ているのか分からない。
    ///
    /// 火が点くまでは火の先の部品を伏せておく。ジッポの火は炎の形を出さず、車内を照らす揺れる光（<see cref="flame"/>）だけで見せる。
    /// いつ点けていつ吸うかは <see cref="DriveDirector"/> が <see cref="SmokeBeats"/> の時刻で呼ぶ。組み立てでは伏せておく（HandCigarette.Lips）
    /// </summary>
    public sealed class LipCigarette : MonoBehaviour
    {
        [Tooltip("火の先。煙をここから立てる")]
        [SerializeField] Transform tip;
        [Tooltip("火の芯")]
        [SerializeField] Renderer ember;
        [Tooltip("火の縁")]
        [SerializeField] Renderer emberEdge;
        [Tooltip("火が点いてから出る灰")]
        [SerializeField] Renderer ash;
        [Tooltip("ジッポの火の光")]
        [SerializeField] Light flame;
        [Tooltip("ジッポの火の強さ")]
        [SerializeField] float power = 0.22f;

        /// <summary>くわえる時に、画面の下からここまで上がってくる長さ（m）と秒</summary>
        const float Below = 0.035f, TakeTime = 0.45f;
        /// <summary>吸う間に火の先が上を向く角（度）と、向きを変える秒</summary>
        const float Lift = 2.5f, LiftTime = 0.5f;
        /// <summary>火が強まりきる秒と、弱まりきる秒</summary>
        const float EmberRise = 0.5f, EmberFall = 1.2f;
        /// <summary>ジッポの火が立つ秒と、蓋を閉じて消える秒</summary>
        const float FlameRise = 0.06f, FlameFall = 0.09f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        MaterialPropertyBlock block;
        Vector3 home;
        Quaternion facing;
        bool known;
        float taken = -1f;
        float flameAt = -1f, flameFor;
        float drawAt = -1f, drawFor;
        float heat, lift;

        /// <summary>火の先。煙をここから立てる</summary>
        public Transform Tip { get { return tip; } }

        /// <summary>くわえているか。動作確認から読む</summary>
        public bool Held { get { return taken >= 0f; } }

        /// <summary>くわえる。火はまだ点いていない</summary>
        public void Take()
        {
            if (!known)
            {
                home = transform.localPosition;
                facing = transform.localRotation;
                known = true;
            }
            taken = Time.time;
            flameAt = drawAt = -1f;
            heat = lift = 0f;
            Burn(false);
            if (flame != null) flame.enabled = false;
            gameObject.SetActive(true);
            Place();
        }

        /// <summary>ジッポの火を寄せて火を点ける。seconds 秒で蓋を閉じる</summary>
        public void Strike(float seconds)
        {
            if (!Held) return;
            flameAt = Time.time;
            flameFor = seconds;
            Burn(true);
        }

        /// <summary>seconds 秒吸う。火が強まり、火の先が少し上を向く</summary>
        public void Draw(float seconds)
        {
            if (!Held) return;
            drawAt = Time.time;
            drawFor = seconds;
        }

        /// <summary>しまう。景色を替える黒の間に呼ぶ</summary>
        public void PutAway()
        {
            taken = flameAt = drawAt = -1f;
            if (flame != null) flame.enabled = false;
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (!Held) return;
            var now = Time.time;
            var drawing = drawAt >= 0f && now < drawAt + drawFor;
            heat = Mathf.MoveTowards(heat, drawing ? 1f : 0f, Time.deltaTime / (drawing ? EmberRise : EmberFall));
            lift = Mathf.MoveTowards(lift, drawing ? 1f : 0f, Time.deltaTime / LiftTime);
            Place();
            Glow(Mathf.SmoothStep(0f, 1f, heat));
            if (flame == null) return;
            var bright = flameAt < 0f ? 0f : Flame(now - flameAt, flameFor);
            flame.enabled = bright > 0f;
            flame.intensity = power * bright;
        }

        void Place()
        {
            var up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - taken) / TakeTime));
            transform.localPosition = home + Vector3.down * (Below * (1f - up));
            transform.localRotation = Quaternion.AngleAxis(-Lift * Mathf.SmoothStep(0f, 1f, lift), Vector3.right) * facing;
        }

        /// <summary>
        /// 火を擦ってから elapsed 秒の、ジッポの火の明るさ。立った所で 1 を少し越え、seconds 秒で蓋を閉じて消えるまで揺れる
        /// </summary>
        public static float Flame(float elapsed, float seconds)
        {
            if (elapsed < 0f || elapsed >= seconds + FlameFall) return 0f;
            var rise = Mathf.Clamp01(elapsed / FlameRise);
            var fall = 1f - Mathf.Clamp01((elapsed - seconds) / FlameFall);
            var flare = 1f + 0.35f * Mathf.Exp(-elapsed / 0.12f);
            var flicker = 0.8f + 0.4f * Mathf.PerlinNoise(elapsed * 6f + 2.3f, elapsed * 1.7f + 7.9f);
            return rise * fall * flare * flicker;
        }

        void Burn(bool lit)
        {
            foreach (var part in new[] { ember, emberEdge, ash })
                if (part != null) part.enabled = lit;
        }

        /// <summary>火の色を hot（0〜1）の強さにする。縁は芯より暗くする（場面 5 と場面 7 の手の煙草と同じ色）</summary>
        void Glow(float hot)
        {
            var core = Color.Lerp(MirrorSmoking.EmberDim, MirrorSmoking.EmberHot, hot);
            Paint(ember, core);
            var edge = core * 0.55f;
            edge.a = 1f;
            Paint(emberEdge, edge);
        }

        void Paint(Renderer part, Color color)
        {
            if (part == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, color);
            part.SetPropertyBlock(block);
        }
    }
}
