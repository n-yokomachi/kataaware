using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 台詞の合図で手から手へ渡る持ち物。渡す側の手の物は合図で消え、受け取る側の手の物は合図で現れる。
    ///
    /// **物そのものは動かさない。** 手の骨に付けた二つの形のうち、どちらを見せるかを替えるだけ。
    /// 記憶 10・11 の餌の袋は、カルラの「餌の袋持ってて」で祖母の手から孫の手へ移る。
    /// 主の手は描かないので、主が渡す側（記憶 10）では孫の手に現れるだけ、
    /// 主が受け取る側（記憶 11）では祖母の手から消えるだけになる。
    ///
    /// <see cref="Mover"/> と同じく自分の時計を持たない。出た行数を DiveDirector から渡してもらう
    /// </summary>
    public sealed class Handed : MonoBehaviour
    {
        [Tooltip("何行目の台詞が出たら渡るか。これだけの行数が出たら替わる")]
        [SerializeField] int cue = 1;
        [Tooltip("合図で現れる（受け取る側）。切れば合図で消える（渡す側）")]
        [SerializeField] bool arrives = true;
        [Tooltip("合図で消える物を、この行数が出るまで隠しておく。0 なら初めから見せる")]
        [SerializeField] int since;
        [Tooltip("手を出す仕草。あれば、合図の後に手を出しきってから替わる")]
        [SerializeField] Gesture reach;

        [Tooltip("見せている間、この人の右手を握らせる。無ければ手はそのまま")]
        [SerializeField] PersonMotion fist;

        HandAim grip;
        bool gripped;
        bool shown;

        public int Cue { get { return cue; } }
        public bool Arrives { get { return arrives; } }

        /// <summary>頭から流し直すので、有効になった瞬間は合図の前の形に戻しておく</summary>
        void OnEnable()
        {
            Show(0);
        }

        /// <summary>
        /// 合図の行は出たが、手を出しきるのを待っていて、まだ替わっていないか。出た行数は spoken。
        /// 行が秒で流れる間（場面 4 の聞いた会話）は、これが false になるまで次の行を出さない。待たないと、物が手に載る前に会話が終わる
        /// </summary>
        public bool Reaching(int spoken)
        {
            return spoken >= cue && reach != null && !reach.Reached;
        }

        /// <summary>出た行数 spoken を渡して、見せるかを替える</summary>
        public void Show(int spoken)
        {
            var given = spoken >= cue && !Reaching(spoken);
            var on = given ? arrives : !arrives && spoken >= since;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = on;
            shown = on;
            if (fist == null || fist.Arms != null) return;
            fist.Arms = () =>
            {
                if (!shown) return;
                if (!gripped) grip = Fingers(fist.GetComponentInChildren<Animator>(true));
                gripped = true;
                Close(grip);
            };
        }

        /// <summary>今の手の向きのまま、右手の指を握り込んで親指を掛ける。組み立てが袋の口の所を測るのにも使う</summary>
        public static void Fist(Animator an)
        {
            Close(Fingers(an));
        }

        static void Close(HandAim hand)
        {
            hand.Open(1f);
            hand.Curl(1.25f, 0.5f, 1f);
            hand.Wrap(new Vector3(0.25f, 0.8f, 0.55f), new Vector3(-0.75f, 0.45f, 0.3f), 1f);
        }

        /// <summary>見た目の右手。根の x を裏返した模型では、ボーンの名の左右が逆になる</summary>
        static HandAim Fingers(Animator an)
        {
            return HandAim.Of(an, an.transform.lossyScale.x >= 0f, true);
        }
    }
}
