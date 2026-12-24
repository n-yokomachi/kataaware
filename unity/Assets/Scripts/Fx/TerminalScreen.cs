using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// モニターの画面。消灯から起動して、中に開いた窓ごとに文字を流す。
    /// 場面 3 はジャックを繋いだ時に、場面 1 はスリープを解除した時（「はい」、<see cref="TerminalSeat"/>）に起動する。
    /// 場面 5・7 は点いたまま始まる（startLit）。
    ///
    /// **場面 1 の地は艶のある黒のまま。** 消えている間は部屋と顔（<see cref="TerminalReflection"/>）を映す鏡なので、
    /// 地のマテリアル（Placeholder/Screen.mat）は艶を残し、消えている間の光り（offGlow）は黒にしてある。
    /// 場面 3 の組み立ては地を艶の無い複製へ替え、off と offGlow を場面 3 の色に戻す（BuildConnect）。
    ///
    /// **地と文字を別の面に分ける。** 画面の面そのものに帯のテクスチャを貼ると、
    /// 消えている間も灰色の文字が見えてしまう。地の色に帯が掛かるので、
    /// 暗いなりに行が読めてしまうため。地は帯を貼らない一枚板にして、
    /// 文字は手前へ浮かせた小さな面（<see cref="Pane"/>）に持たせ、
    /// 消えている間はその面ごと伏せる。
    ///
    /// **面のマテリアルはこの場面のために複製したものを当てる。**
    /// 場面 1 と共有すると、こちらで灯した画面が向こうでも灯る。
    /// 複製したマテリアルでは emission を有効にしておく。
    /// 切ってあると <see cref="MaterialPropertyBlock"/> から色を渡しても効かない。
    ///
    /// **面は 1 枚ではなく机に並んだ 5 枚をまとめて持つ。** 5 枚でひとつの作業机なので、
    /// 点くときは 5 枚とも点く。1 枚だけ灯すと、残りの 4 枚が壊れているように見える。
    ///
    /// **点いた画面は机と手と椅子を照らす**（spill）。画面の色を塗るだけでは周りが暗いままで、画面だけが浮いて見える。
    /// 灯りは明るさを画面に合わせ、文字が流れる間だけごくわずかに揺れる。流れが止まれば揺れも止まる
    /// </summary>
    public sealed class TerminalScreen : MonoBehaviour
    {
        /// <summary>画面の中に開いた窓ひとつ。窓ごとに字の大きさも流れる速さも違う</summary>
        [System.Serializable]
        public struct Pane
        {
            [Tooltip("窓の面")]
            public Renderer face;
            [Tooltip("帯のテクスチャの割り当て。**小さいほど字が大きく映る**")]
            public Vector2 tiling;
            [Tooltip("流れる速さの倍率。窓ごとに変えて、揃って動かないようにする")]
            public float speed;
            [Tooltip("初めのずれ。窓ごとに変えて、同じ行が並ばないようにする")]
            public float phase;
        }

        [Tooltip("画面の地。机に並んだぶんを全部渡す")]
        [SerializeField] Renderer[] backs = new Renderer[0];
        [Tooltip("画面の中の窓")]
        [SerializeField] Pane[] panes = new Pane[0];
        [Tooltip("消えているときの地の色")]
        [SerializeField] Color off = new Color(0.035f, 0.040f, 0.045f);
        [Tooltip("消えているときの地の光り。場面 3・5・7 は地の色と同じ。" +
            "場面 1 は艶のある黒い画面に部屋と顔を映すので光らせない（黒。地のマテリアルの色のまま）")]
        [SerializeField] Color offGlow = new Color(0.035f, 0.040f, 0.045f);
        [Tooltip("点いているときの地の色。窓の外に出る")]
        [SerializeField] Color back = new Color(0.026f, 0.070f, 0.040f);
        [Tooltip("文字の色")]
        [SerializeField] Color glow = new Color(0.32f, 0.80f, 0.46f);
        [Tooltip("文字を流す速さ。UV/秒。行の高さは UV で 0.04 なので、0.06 なら 1 秒に 1.5 行進む")]
        [SerializeField] float scrollSpeed = 0.06f;
        [Tooltip("灯った状態で始める。場面 5 は挿さったまま戻ってくるので、起動の瞬きから見せない")]
        [SerializeField] bool startLit;
        [Tooltip("画面から机と人へ届く光。画面が消えている間は灯りごと消す")]
        [SerializeField] Light spill;
        [Tooltip("灯りきった時の spill の強さ")]
        [SerializeField] float spillPower = 1.1f;
        [Tooltip("机の天板に映る画面。無ければ映さない")]
        [SerializeField] DeskSheen sheen;

        /// <summary>文字が流れる間の spill の揺れの幅。強さに対する割合</summary>
        const float SpillWaver = 0.07f;
        /// <summary>帯が 1 枚ぶん流れる間に spill が揺れる細かさ</summary>
        const float SpillGrain = 23f;
        /// <summary>画面の面のうち、光る文字が占める割合。天板に映る色は地と文字をならした色にする</summary>
        const float RowShare = 0.2f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        // ずれは _BaseMap ではなくその ST へ渡す。テクスチャ側の id を足しても別物には当たらない
        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

        MaterialPropertyBlock block;
        float booted = -1f;
        float offset;
        bool scrolling;
        // 流れの速さの倍率。1が元の速さで0は停止
        float pace = 1f;
        float paceTarget = 1f;
        float paceSeconds;

        /// <summary>もう灯っているか</summary>
        public bool Lit { get { return booted >= 0f && ScreenBoot.Lit(booted); } }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            // 起動の途中からではなく、点きっぱなしの側から始める。
            // Boot を呼ぶと二度瞬いてしまい、戻ってきたばかりの画面が点き直して見える
            if (startLit) booted = ScreenBoot.Total;
            Paint(booted < 0f ? 0f : ScreenBoot.Level(booted));
        }

        /// <summary>灯す。二度瞬いてから明るさが上がる</summary>
        public void Boot()
        {
            if (booted >= 0f) return;
            booted = 0f;
        }

        /// <summary>瞬かずに、灯りきった形にする。思い出した時に、挿した後の画面へ一度に置く</summary>
        public void LightNow()
        {
            booted = ScreenBoot.Total;
            Paint(ScreenBoot.Level(booted));
        }

        /// <summary>文字を流すか</summary>
        public void Scroll(bool on) { scrolling = on; }

        /// <summary>
        /// 流れの速さの倍率をseconds秒かけてtargetへ近づける。0で止まり1で元の速さに戻る。
        /// 場面3の主人公は思考でリストを送っている。考え事に沈むとリストが止まる（<see cref="ConnectDirector"/>）。
        /// <see cref="Scroll"/>はその場で切り替える。こちらは流れている途中からなだらかに止めて止まった所からなだらかに戻す
        /// </summary>
        public void Pace(float target, float seconds)
        {
            paceTarget = Mathf.Clamp01(target);
            paceSeconds = Mathf.Max(0f, seconds);
            if (paceSeconds <= 0f) pace = paceTarget;
        }

        /// <summary>いまの流れの速さの倍率。動作確認から読む</summary>
        public float PaceNow { get { return pace; } }

        void Update()
        {
            if (booted >= 0f && !ScreenBoot.Lit(booted)) booted += Time.deltaTime;
            pace = ScrollPace.Step(pace, paceTarget, paceSeconds, Time.deltaTime);
            if (scrolling) offset += scrollSpeed * ScrollPace.Speed(pace) * Time.deltaTime;
            Paint(booted < 0f ? 0f : ScreenBoot.Level(booted));
        }

        void Paint(float level)
        {
            if (block == null) block = new MaterialPropertyBlock();
            var lit = level > 0.001f;
            Ground(lit ? Color.Lerp(off, back, level) : off, lit ? Color.Lerp(offGlow, back, level) : offGlow);
            Windows(level, lit);
            var power = lit ? level * Waver() : 0f;
            Spill(power, lit);
            if (sheen != null) sheen.Show(Shine(back, glow) * power);
        }

        /// <summary>画面の明るさの揺れ。流れた長さから引くので、流れが止まると止まる</summary>
        float Waver()
        {
            return 1f + (Mathf.PerlinNoise(offset * SpillGrain, 0.37f) - 0.5f) * 2f * SpillWaver;
        }

        /// <summary>地と文字をならした画面の色（リニア）</summary>
        static Vector3 Shine(Color ground, Color rows)
        {
            var g = ground.linear;
            var r = rows.linear;
            return new Vector3(g.r + r.r * RowShare, g.g + r.g * RowShare, g.b + r.b * RowShare);
        }

        /// <summary>画面から届く光</summary>
        void Spill(float power, bool lit)
        {
            if (spill == null) return;
            if (spill.enabled != lit) spill.enabled = lit;
            if (lit) spill.intensity = spillPower * power;
        }

        /// <summary>画面の地。帯を貼っていないので、色を渡すだけで一様に染まる。shine は光り（emission）の色</summary>
        void Ground(Color tone, Color shine)
        {
            if (backs == null) return;
            for (var i = 0; i < backs.Length; i++)
            {
                var face = backs[i];
                if (face == null) continue;
                face.GetPropertyBlock(block);
                block.SetColor(BaseColor, tone);
                block.SetColor(Emission, shine);
                face.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// 画面の中の窓。
        ///
        /// **消えている間はレンダラーごと伏せる。** 色を黒にするだけでは、
        /// 地との僅かな差で窓の四角が浮き、消えているはずの画面に枠が見える。
        ///
        /// 流す向きは下。ST のずれを増やすと、いま見えている行より上にあった行を
        /// 拾うようになるので、絵は下へ送られる。上へ送りたいなら符号を返す
        /// </summary>
        void Windows(float level, bool lit)
        {
            if (panes == null) return;
            var tone = Color.Lerp(Color.black, glow, level);
            for (var i = 0; i < panes.Length; i++)
            {
                var pane = panes[i];
                if (pane.face == null) continue;
                if (pane.face.enabled != lit) pane.face.enabled = lit;
                if (!lit) continue;
                pane.face.GetPropertyBlock(block);
                block.SetColor(BaseColor, tone);
                block.SetColor(Emission, tone);
                // 流すのは縦だけ。横へずらすと行が切れて読めない絵になる
                block.SetVector(BaseMapST,
                    new Vector4(pane.tiling.x, pane.tiling.y, 0f, pane.phase + offset * pane.speed));
                pane.face.SetPropertyBlock(block);
            }
        }
    }
}
