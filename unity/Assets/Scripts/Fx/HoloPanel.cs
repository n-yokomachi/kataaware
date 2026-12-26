using TMPro;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 人の脇に浮く板。一行目にその人の行、二行目に `潜る　　　切断`。
    /// 呼び手が小さい行（<see cref="Note"/>）を渡すと、その二つの間に出して板を縦に伸ばす（場面4の「未照合　N人」）。
    /// 板と相手を細い線でつなぐ事もできる（<see cref="Tether"/>）。人を避けて置いた板が別の人の頭の横に出ても、誰の板かが分かる。
    ///
    /// **`E` は板に書かない。** 鍵の案内は画面の下の `E ○○` が持っている
    /// （場面 1・2・3・8 と同じ場所・同じ書式で <see cref="DiveDirector"/> が出す）。
    /// 板にも書くと、一つの操作に `E` が二つ出て、どちらを押す話なのか読めなくなる。
    /// 板に残すのは、誰の脇に出ているかと、`切断` がどれだけ育ったかだけ。
    ///
    /// **Quad も 3D の TextMeshPro も法線が -z。** どちらも -z の側から見たときに
    /// 表が見えるので、目の方へ向けるには forward を目から離す向きに置く。
    /// 表を向けるつもりで目の方へ forward を向けると、板も字もまとめて裏になって消える
    /// （場面 3 の窓で踏んだ）。
    ///
    /// いつ出していつ消すかは DiveDirector が決める。板は言われたとおりに出るだけ。
    ///
    /// **潜れない人の板**（<see cref="Lock"/>、場面 6 の女性）は、二行目を薄い色の「防壁あり」（<see cref="Locked"/>）一つにする。
    /// **画面の真ん中の下の案内を避ける**（<see cref="AvoidPrompt"/>）。案内の帯に掛かれば、帯の上へ持ち上げる
    /// </summary>
    public sealed class HoloPanel : MonoBehaviour
    {
        public const string Dive = "潜る";
        public const string Cut = "切断";

        /// <summary>
        /// 板を描く層。**板は後処理（記憶ごとのぼやけ・色味・光のにじみ）の後に描く**（2026-09-27）。
        /// 板は主の端末が描くもので、借りた目の出来には従わない（設計書 5 節）。景色と一緒に描いていた頃は、
        /// 年寄りの近くぼやけ（1.6 m から）と目の疲れのぼやけが、板の字まで溶かした。板は透けるので深さを書かず、
        /// ぼやけは板の後ろの景色の深さで掛かっていた。
        /// この層は描き手（PC_Renderer・Mobile_Renderer）の不透明と半透明の描画から外し、
        /// RenderObjects の「Holo」が後処理の後・減色（Ps1）の前に描く。後処理の後には深さが無いので、板は景色の上に出る。
        /// 眩暈（Daze、後処理の前）も板には掛からない
        /// </summary>
        public const string LayerName = "Holo";

        /// <summary>押せないあいだの `切断` の色。端末の緑から彩りを抜いたもの</summary>
        static readonly Color Dead = new Color(0.46f, 0.50f, 0.47f);

        /// <summary>潜れない板の二行目の色。薄い字のまま、板の地の上で読める明るさにする</summary>
        static readonly Color Barred = new Color(0.74f, 0.80f, 0.76f);

        [Tooltip("主の目。板はここへ表を向ける")]
        [SerializeField] Transform eye;
        [Tooltip("一行目。その人の行")]
        [SerializeField] TMP_Text rowText;
        [Tooltip("二行目。操作")]
        [SerializeField] TMP_Text actionText;
        [Tooltip("肩の高さ。相手の背丈に対する割合")]
        [SerializeField] float shoulder = 0.82f;
        // 体の縁と板の縁のあいだ。狭いのは、寄るほど体の幅が角度を食って
        // 板の外の縁が画面の右へはみ出すため。0.05 で 1.65 m まで収まる
        [Tooltip("相手の体の縁と板の縁のあいだ。m")]
        [SerializeField] float gap = 0.05f;
        [Tooltip("目からの距離 1 m あたりの板の大きさ。遠近で見かけの大きさを揃える。" +
            "0.82 で、板の丈が画面の縦のおよそ 19 %（427×240 で 42 px）になる")]
        [SerializeField] float perMetre = 0.82f;
        [Tooltip("大きさの下限と上限")]
        [SerializeField] float least = 0.45f;
        // **上限はそのまま「見かけの大きさが揃う距離」。** 2.20 だと 2.7 m から先は
        // 板ごと縮んで字が潰れ、部屋の向こう側の人が読めなかった。2.60 で 3.2 m まで伸びる。
        // これ以上伸ばすと板の実寸が 2.5 m を超えて、廊下の壁を突き抜けたところが欠ける。
        // それより遠い人の板は、同じ向きのまま目の側へ引いて、この大きさで置く（Beside）
        [SerializeField] float most = 2.60f;

        /// <summary>小さい行の字の箱の高さ。m。この分だけ板が縦に伸びて、一行目は上へ、二行目は下へ半分ずつ動く</summary>
        const float NoteHigh = 0.12f;
        /// <summary>
        /// 小さい行の字の大きさ。一行目（0.74）よりわずかに小さくする。0.60 では一文字が 9 画素になり、「合」の横棒が消えて「台」に見えた。
        /// 字が短い行なので自動では縮めない。行の中の数は一行目より大きくする（<see cref="Enlarge"/>）
        /// </summary>
        public const float NoteFont = 0.70f;
        /// <summary>小さい行の中の数に掛ける TextMeshPro のタグ。周りの字より目立つ大きさ（0.84）</summary>
        public const string NoteBig = "<size=120%>", NoteBigEnd = "</size>";

        /// <summary>
        /// 小さい行に出す形。note の中の数（半角の数字の並び）だけを <see cref="NoteBig"/> で挟む。
        /// 「未照合　3人」の 3 が、選ぶ手がかりとして先に目に入る
        /// </summary>
        public static string Enlarge(string note)
        {
            if (string.IsNullOrEmpty(note)) return "";
            var text = new System.Text.StringBuilder(note.Length + 24);
            var inside = false;
            foreach (var c in note)
            {
                var digit = c >= '0' && c <= '9';
                if (digit != inside) text.Append(digit ? NoteBig : NoteBigEnd);
                inside = digit;
                text.Append(c);
            }
            if (inside) text.Append(NoteBigEnd);
            return text.ToString();
        }
        /// <summary>つなぐ線の太さ。画面の高さの割合。粗い画面（縦240）で1画素より少し太い</summary>
        const float TetherThick = 0.0055f;
        /// <summary>
        /// 板と相手の体の空きが画面の高さのこの割合以上なら、線を出す。大きく写る相手のすぐ脇にある板には要らない。
        /// 脇に置いた板の空き（<see cref="BodyGap"/>。横で約0.021、縦で0.012）より広く取る
        /// </summary>
        public const float TetherLeast = 0.05f;
        /// <summary>つなぐ線の色。端末の緑を少し透かす</summary>
        static readonly Color TetherInk = new Color(0.55f, 1f, 0.62f, 0.8f);

        Transform host;
        /// <summary>小さい行。シーンに「Note」という子があればそれを使い、無ければ初めて要る時に二行目を写して作る</summary>
        TMP_Text noteText;
        string note = "";
        /// <summary>組み立てた時の、地の板の丈と、一行目と二行目の高さ</summary>
        float paneHigh = 0.30f, rowY, actionY;
        Transform pane;
        bool tether;
        /// <summary>相手の体の画面の上の四角。人を避けて置いた時（<see cref="ScreenFit"/>）に測った物。<see cref="bodySeen"/> が立っている間だけ使える</summary>
        Rect body;
        bool bodySeen;
        MeshFilter cord;
        Mesh cordMesh;
        readonly Vector3[] cordAt = new Vector3[4];
        /// <summary>相手の体の高さと半幅。Show のときに一度だけ測る</summary>
        float tall = 1.7f;
        float half = 0.25f;
        /// <summary>板そのものの幅。m。寄せ幅を出すのに要る。Pane の大きさが唯一の出どころ</summary>
        float wide = 0.92f;
        /// <summary>板そのものの丈。m。物に埋まっていないか測るのに要る</summary>
        float high = 0.30f;
        /// <summary>いま出している側。1 が主の右、-1 が左。毎フレーム選び直すと左右に飛ぶ</summary>
        float side = 1f;
        /// <summary>主の体。板が目の近くまで引かれたとき、自分の当たりを物と数えないため</summary>
        Collider mine;
        readonly Collider[] caught = new Collider[8];
        string line = "";
        float size = DiveChain.CutStart;
        int index;
        bool flashed;

        /// <summary>いま出ているか</summary>
        public bool Showing { get { return host != null; } }

        /// <summary>`切断` が `潜る` と同じ大きさになったか</summary>
        public bool Ready { get { return size >= 1f - 1e-4f; } }

        /// <summary>選んでいる方。0 が `潜る`、1 が `切断`</summary>
        public int Index { get { return index; } }

        /// <summary>二行目に出している文字列</summary>
        public string Action { get { return Compose(); } }

        void Awake()
        {
            Learn();
            if (eye != null) mine = eye.GetComponentInParent<Collider>();
            Underlay();
            Paint();
        }

        /// <summary>組み立てた板の寸法を覚える。エディタで撮る時は Awake を通らないので、初めて出す時にも呼ぶ</summary>
        void Learn()
        {
            if (pane != null) return;
            pane = transform.Find("Pane");
            if (pane == null) return;
            wide = pane.localScale.x;
            paneHigh = high = pane.localScale.y;
            if (rowText != null) rowY = rowText.transform.localPosition.y;
            if (actionText != null) actionY = actionText.transform.localPosition.y;
        }

        /// <summary>
        /// 地の板を字より先に描く。
        ///
        /// **字の一部は子の <c>TMP_SubMesh</c> が描く。** 字は出た順にフォントのアトラスへ入り、一枚目に入らなかった字（「男」「7」など）は
        /// 二枚目のアトラスのマテリアルで子の物が描く。透ける物は目から遠い順に描かれるので、板の端に寄った字だけの子は
        /// 地の板の真ん中より遠いと判じられて先に描かれ、その上に地の板が重なって字が消えた（場面 4・6 の板）。
        /// 地の板の並びを字より前（sortingOrder を一つ下）にして、距離に関わらず先に描く
        /// </summary>
        void Underlay()
        {
            Learn();
            var r = pane != null ? pane.GetComponent<Renderer>() : null;
            if (r != null && r.sortingOrder != PaneOrder) r.sortingOrder = PaneOrder;
            Thicken();
        }

        /// <summary>
        /// 板の字の線を太くする量（TMP の _FaceDilate）。板は 3D の絵と同じ粗い画面に描くので、一文字が 10 画素ほどになり、
        /// 元の線（0.7 画素）は背景に溶けて『』の片側や「未照合」が読みにくい。0.2 で線が 1 画素を少し超える。
        /// 0.3 では「照」「潜」の中の隙間が埋まる
        /// </summary>
        const float Stroke = 0.2f;

        Material thick;

        /// <summary>
        /// 字のマテリアルを、線の太い写しに替える。再生中だけ（エディタで場面に写しを書き残さない）。
        /// 二枚目のアトラスの字を描く子の物にも、TMP がこの写しの値を引き継ぐ
        /// </summary>
        void Thicken()
        {
            if (thick != null || !Application.isPlaying || rowText == null || rowText.fontSharedMaterial == null) return;
            thick = new Material(rowText.fontSharedMaterial) { name = "HoloText", hideFlags = HideFlags.DontSave };
            if (thick.HasProperty(ShaderUtilities.ID_FaceDilate)) thick.SetFloat(ShaderUtilities.ID_FaceDilate, Stroke);
            rowText.fontSharedMaterial = thick;
            if (actionText != null) actionText.fontSharedMaterial = thick;
            if (noteText != null) noteText.fontSharedMaterial = thick;
        }

        /// <summary>地の板の描く並び。字（0）より先</summary>
        public const int PaneOrder = -1;

        /// <summary>
        /// beside の脇に出す。一行目に出すのは飛び先の行で、
        /// 板は「この人へ潜るか」を訊くものだから。飛び先が無いときだけ、
        /// いま借りている体の行で代える
        /// </summary>
        public void Show(Transform beside, string row, string targetRow, string note = null)
        {
            host = beside;
            this.note = note ?? "";
            pinned = false;
            if (IsLocked) Backing(avoid != null ? DenseBacking : -1f);
            locked = null;
            Underlay();
            glow = 0f;
            if (prefer != 0f) side = prefer;
            Measure(beside);
            line = Brief(string.IsNullOrEmpty(targetRow) ? row : targetRow);
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            // 置き場を決める前に行を積む。小さい行の有る無しで板の丈が変わる
            Stack();
            Place();
            Paint();
        }

        public void Hide()
        {
            host = null;
            pinned = false;
            index = 0;
            locked = null;
            // 小さい行で伸ばした丈を組み立てた形へ戻す。伸びたままシーンに残ると、次に寸法を覚える時（Learn）に伸びた丈を元の丈と取り違える
            note = "";
            Stack();
            Unjoin();
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>
        /// 一行目と二行目の間の小さい行を text にする。空なら行ごと消して板を元の丈へ戻す。
        /// <see cref="Show"/> にも渡せる。出ている間に数が変わった時はこちらで書き替える
        /// </summary>
        public void Note(string text)
        {
            text = text ?? "";
            if (note == text) return;
            note = text;
            Stack();
            Paint();
        }

        /// <summary>
        /// 板と相手を細い線でつなぐ。板の縁のうち相手にいちばん近い所から、相手の肩の高さの体の真ん中へ引く。
        /// 板が大きく写る相手の体のすぐ脇にある時は出さない（<see cref="Tethered"/>）。場面4は人を避けて板を置くので、奥の人の板が手前の人の頭の横に出る事がある
        /// </summary>
        public void Tether()
        {
            tether = true;
        }

        /// <summary>
        /// 二行目の左の字を word にする。初めは <see cref="Dive"/>。場面 4 の行き止まりでは、潜る代わりにリストを開く事を板にも書く。
        /// 次に呼ぶまで続く。板が出ていない間に呼んでもよい
        /// </summary>
        public void Offer(string word)
        {
            if (act == word) return;
            act = word;
            Paint();
        }

        string act = Dive;

        /// <summary>二行目の `切断` の大きさ。<see cref="DiveChain.CutStart"/> から 1 まで。1 に届いて押せるようになるまでは灰色</summary>
        public void Grow(float size)
        {
            this.size = Mathf.Clamp(size, DiveChain.CutStart, 1f);
            if (!Ready) index = 0;
            Paint();
        }

        /// <summary>
        /// 二行目の `切断` を白くする。false で元の色へ戻す。`切断` が押せるようになった所の点滅に使う（DiveDirector）。
        /// 押せない間（<see cref="Ready"/> でない間）は白くならない
        /// </summary>
        public void Flash(bool on)
        {
            if (flashed == on) return;
            flashed = on;
            Paint();
        }

        /// <summary>
        /// 0 で `潜る`、1 で `切断`。大きさが揃うまでは呼ばれても `潜る` のまま。
        /// 選べるように見せると、押しても何も起きない操作を覚えさせてしまう
        /// </summary>
        public void Select(int index)
        {
            this.index = Ready && index == 1 ? 1 : 0;
            Paint();
        }

        /// <summary>
        /// 潜れない人の板にする。二行目を、潜る・切断の代わりに薄い色の text（<see cref="Locked"/>）一つにする。▶ は付けない。
        /// 次に <see cref="Show"/> か <see cref="Hide"/> を呼ぶまで続く
        /// </summary>
        public void Lock(string text)
        {
            locked = text;
            index = 0;
            // 庭の木と塀に重なっても字が読めるよう、地を濃くする
            Backing(DenseBacking);
            Stack();
            Paint();
        }

        /// <summary>潜れない人の板の二行目（場面 6 の庭の記憶の女性。記憶を失くした主人公なので潜れない）。場面 1 の走査条件の「対象: 防壁なし」と同じ言葉</summary>
        public const string Locked = "防壁あり";

        /// <summary>潜れない板にしているか</summary>
        public bool IsLocked { get { return !string.IsNullOrEmpty(locked); } }

        string locked;

        /// <summary>
        /// 出す側を決める。1 で目から見て相手の右、-1 で左。次の <see cref="Show"/> の時から、その側を先に試す
        /// （塞がっていれば今までどおり反対の側か目の側へ逃げる）。0 で指定を外す（いま出している側を先に試す）。
        /// 場面 6 の女性の板は、右のトンネルの葉に埋もれないよう左に出す
        /// </summary>
        public void Prefer(float which)
        {
            prefer = which > 0f ? 1f : which < 0f ? -1f : 0f;
            if (prefer != 0f) side = prefer;
        }

        float prefer;

        /// <summary>
        /// 潜れない板の二行目（<see cref="Lock"/>）を明るくする。0 で薄い色のまま、1 で端末の緑。
        /// 場面 6 で板に E を押した時の返り（弾かれた）に、演出が少しのあいだ上げて戻す
        /// </summary>
        public void Brighten(float amount)
        {
            var next = Mathf.Clamp01(amount);
            if (Mathf.Approximately(next, glow)) return;
            glow = next;
            Paint();
        }

        float glow;

        /// <summary>明るくした時の二行目の色。端末の緑</summary>
        static readonly Color Lit = new Color(0.55f, 1f, 0.62f);

        /// <summary>人が動けば板も一緒に動くので、人を動かし終えた後に置き直す</summary>
        void LateUpdate()
        {
            Place();
            Join();
        }

        /// <summary>いま置き直す。再生せずに撮るときに呼ぶ（LateUpdate が回らないので）</summary>
        public void PlaceNow()
        {
            Place();
            Join();
        }

        /// <summary>
        /// 画面の上の四角 board の縁か内で、点 to にいちばん近い所。画面の割合。to が四角の内ならその点
        /// </summary>
        public static Vector2 Nearest(Rect board, Vector2 to)
        {
            return new Vector2(Mathf.Clamp(to.x, board.xMin, board.xMax), Mathf.Clamp(to.y, board.yMin, board.yMax));
        }

        /// <summary>
        /// 画面の上の二つの四角の間の空き。画面の高さを1とした長さ。重なっているか接していれば0
        /// </summary>
        public static float Apart(Rect a, Rect b, float aspect)
        {
            var x = Mathf.Max(0f, Mathf.Max(a.xMin - b.xMax, b.xMin - a.xMax)) * aspect;
            var y = Mathf.Max(0f, Mathf.Max(a.yMin - b.yMax, b.yMin - a.yMax));
            return Mathf.Sqrt(x * x + y * y);
        }

        /// <summary>
        /// 人を避けて置いた板と相手を線でつなぐか。板と体の空きが <see cref="TetherLeast"/> 以上の時と、相手の体が板より低く写っている時につなぐ。
        /// 遠くて小さく写る相手は、板がすぐ脇にあっても体に掛かっていても、手前に大きく写る人の板に見える
        /// </summary>
        public static bool Tethered(Rect board, Rect body, float aspect)
        {
            return Apart(board, body, aspect) >= TetherLeast || body.height < board.height;
        }

        /// <summary>
        /// 板と相手をつなぐ線を置き直す。線は画面の上で同じ太さに見えるよう、板の側と相手の側で深さに合わせた幅にする。
        /// 相手が目の後ろにいる時は出さない。人を避けて置いた板は <see cref="Tethered"/> で決める。
        /// 体の四角を測っていない板（人を避けない板）は、線の長さが <see cref="TetherLeast"/> 以上の時に出す
        /// </summary>
        void Join()
        {
            Rect board;
            if (!tether || host == null || eye == null || !Board(out board)) { Unjoin(); return; }
            var cam = lens.transform;
            var to = host.position + Vector3.up * (tall * shoulder);
            var at = lens.WorldToViewportPoint(to);
            var from = Nearest(board, at);
            // 画面の高さを1とした長さで測る
            var run = new Vector2((at.x - from.x) * lens.aspect, at.y - from.y);
            var shown = bodySeen ? Tethered(board, body, lens.aspect) : run.magnitude >= TetherLeast;
            if (at.z <= lens.nearClipPlane || !shown || run.sqrMagnitude < 1e-8f) { Unjoin(); return; }
            if (cord == null) Cord();
            if (cord == null) return;
            if (!cord.gameObject.activeSelf) cord.gameObject.SetActive(true);
            var depth = Vector3.Dot(transform.position - cam.position, cam.forward);
            var start = lens.ViewportToWorldPoint(new Vector3(from.x, from.y, depth));
            var across = (cam.right * -run.y + cam.up * run.x).normalized;
            var tan = Mathf.Tan(lens.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var nearWide = across * (TetherThick * depth * tan);
            var farWide = across * (TetherThick * at.z * tan);
            var into = cord.transform;
            cordAt[0] = into.InverseTransformPoint(start - nearWide);
            cordAt[1] = into.InverseTransformPoint(start + nearWide);
            cordAt[2] = into.InverseTransformPoint(to + farWide);
            cordAt[3] = into.InverseTransformPoint(to - farWide);
            cordMesh.vertices = cordAt;
            cordMesh.RecalculateBounds();
        }

        /// <summary>つなぐ線を消す</summary>
        void Unjoin()
        {
            if (cord != null && cord.gameObject.activeSelf) cord.gameObject.SetActive(false);
        }

        /// <summary>
        /// 置いた板の画面の上の四角。画面の割合。板の角が一つでも目の後ろにあるか、カメラが無ければ false
        /// </summary>
        bool Board(out Rect board)
        {
            board = new Rect();
            if (lens == null && eye != null) lens = eye.GetComponent<Camera>();
            if (lens == null) return false;
            var span = transform.localScale.x;
            var half = new Vector2(wide * span * 0.5f, high * span * 0.5f);
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (var i = 0; i < 4; i++)
            {
                var corner = transform.position + transform.right * (i % 2 == 0 ? -half.x : half.x) + transform.up * (i < 2 ? -half.y : half.y);
                var v = lens.WorldToViewportPoint(corner);
                if (v.z <= 0f) return false;
                min = Vector2.Min(min, v);
                max = Vector2.Max(max, v);
            }
            board = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return true;
        }

        /// <summary>出ている板の画面の上の四角（<see cref="Board"/>）。画面の割合。出ていなければ幅も高さも 0</summary>
        public Rect Box
        {
            get
            {
                Rect board;
                return Showing && Board(out board) ? board : new Rect();
            }
        }

        /// <summary>
        /// つなぐ線の面を作る。地の板と同じマテリアルを色だけ替えて使い、同じ層で字より先に描く。
        /// 面は両側から見えるよう表と裏の両方を張る。シーンのファイルには残さない
        /// </summary>
        void Cord()
        {
            var r = pane != null ? pane.GetComponent<Renderer>() : null;
            if (r == null || r.sharedMaterial == null) return;
            var go = new GameObject("Tether") { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
            go.transform.SetParent(transform, false);
            cord = go.AddComponent<MeshFilter>();
            cordMesh = new Mesh { name = "Tether", hideFlags = HideFlags.DontSave };
            cordMesh.MarkDynamic();
            cordMesh.vertices = cordAt;
            cordMesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 2, 1, 0, 3, 2, 0 };
            cord.sharedMesh = cordMesh;
            var draw = go.AddComponent<MeshRenderer>();
            draw.sharedMaterial = r.sharedMaterial;
            draw.sortingOrder = PaneOrder;
            draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            draw.receiveShadows = false;
            var ink = new MaterialPropertyBlock();
            ink.SetColor("_BaseColor", TetherInk);
            draw.SetPropertyBlock(ink);
        }

        void OnDestroy()
        {
            if (thick != null) Destroy(thick);
            if (cordMesh == null) return;
            if (Application.isPlaying) Destroy(cordMesh); else DestroyImmediate(cordMesh);
        }

        /// <summary>
        /// 相手の体を測る。背丈も幅も模型と縮尺でまちまちで、
        /// 高さを決め打ちにすると子どもの脇では頭の上へ大きく浮く
        /// </summary>
        void Measure(Transform beside)
        {
            tall = 1.7f;
            half = 0.25f;
            if (beside == null) return;
            var parts = beside.GetComponentsInChildren<Renderer>();
            if (parts.Length == 0) return;
            var box = parts[0].bounds;
            for (var i = 1; i < parts.Length; i++) box.Encapsulate(parts[i].bounds);
            tall = Mathf.Max(0.4f, box.size.y);
            half = Mathf.Max(0.1f, Mathf.Max(box.size.x, box.size.z) * 0.5f);
        }

        /// <summary>
        /// 肩の脇へ置く。設計書 5 節の「肩の脇」。
        ///
        /// **頭の上には置かない。** 二 m ほどまで寄ると、頭の上の板が右上の行
        /// （いま潜っている人の行）と重なり、端末の緑どうしが二重になって
        /// どちらも読めなかった（オーナーの差し戻し）
        /// </summary>
        void Place()
        {
            bodySeen = false;
            if (host == null || eye == null) return;
            if (pinned) { Put(pinAt, pinSpan); return; }
            var at = host.position + Vector3.up * (tall * shoulder);
            var away = at - eye.position;
            if (away.sqrMagnitude < 1e-6f) return;
            // 寄せるのは目から見た真横。
            // 相手の向きで寄せる側を決めると、横を向いた人では板が顔の前か後ろへ回り込み、
            // 相手の周りを歩くと左右が入れ替わる瞬間に板が飛ぶ
            var flat = eye.right;
            flat.y = 0f;
            if (flat.sqrMagnitude < 1e-6f) flat = host.right;
            flat.Normalize();

            // **いま出している側を先に試す。** 毎フレーム左右を選び直すと、
            // 壁際を歩くあいだ板が右と左を行き来して読めない
            if (Settle(at, flat, side)) { Finish(); return; }
            if (Settle(at, flat, -side)) { side = -side; Finish(); return; }
            Pull(at, flat);
            Finish();
        }

        /// <summary>
        /// 置いた後の詰め。人を避ける相手（<see cref="Avoid"/>）を渡されていれば、画面の上で相手とほかの人の体に掛からない所へ寄せる
        /// （<see cref="ScreenFit"/>）。渡されていないか、相手の体が目の後ろまで来ていて測れなければ、案内の帯を避けて画面の内へ詰め、
        /// 掛けない四角（<see cref="KeepOff"/>）の下へ下げる
        /// </summary>
        void Finish()
        {
            if (avoid != null && ScreenFit()) return;
            AvoidPrompt();
            KeepInView();
            AvoidOff();
        }

        /// <summary>
        /// 肩 at の which の側の置き場と大きさ。
        ///
        /// **見かけの大きさを揃える。** 寄られると画面の半分を覆い、
        /// 離れると行が読めなくなる。目からの距離に比例させれば、どちらも起きない。
        /// 測るのは肩までの距離。板の位置から測ると、寄せ幅と大きさが互いを押し合う。
        /// 板の内側の縁が体に掛からないところまで出す。体の幅は相手ごとに、板の幅は遠近で変わるので、どちらも数に入れる。
        ///
        /// **遠い人の板も縮めない。** 上限（<see cref="most"/>、3.2 m）より遠い人の脇にそのまま置くと、板は距離なりに縮み、
        /// 7 m 先の公園の少女では粗い画面で数画素になって、街灯の陰で読めなかった（2026-09-27、「ソフィアから次の人に飛ぶことができない」）。
        /// 遠い人の脇の置き場を、目から見た向きのまま目の側へ引き、上限の大きさで置く。画面の上では同じ所（相手の肩の脇）に、
        /// 3.2 m の人と同じ見かけの大きさで出る
        /// </summary>
        void Beside(Vector3 at, Vector3 flat, float which, out Vector3 pos, out float span)
        {
            var want = Mathf.Max(least, (at - eye.position).magnitude * perMetre);
            span = Mathf.Min(want, most);
            pos = at + flat * which * (half + gap + wide * want * 0.5f);
            if (want <= most) return;
            pos = eye.position + (pos - eye.position) * (most / want);
        }

        /// <summary>その側へ出せるなら出して true</summary>
        bool Settle(Vector3 at, Vector3 flat, float which)
        {
            Vector3 pos;
            float span;
            Beside(at, flat, which, out pos, out span);
            if (!Clear(pos, span)) return false;
            Put(pos, span);
            return true;
        }

        /// <summary>
        /// 左右どちらも塞がっているときに、目の側へ引いてくる。
        ///
        /// **相手の脇に留めるより、読めることを採る。** 廊下や部屋の中では、
        /// 肩の脇に出した板が壁や箪笥に食い込んで、行が半分欠けた（オーナーの差し戻し）。
        /// 引いた先で距離に合わせて大きさを取り直すので、見かけの大きさは変わらない
        /// </summary>
        void Pull(Vector3 at, Vector3 flat)
        {
            Vector3 want;
            float span;
            Beside(at, flat, side, out want, out span);
            var back = eye.position - want;
            var reach = back.magnitude;
            if (reach > 1e-4f)
            {
                back /= reach;
                for (var k = 1; k <= Tries; k++)
                {
                    var pos = want + back * (reach * k / (Tries + 1f));
                    var near = Mathf.Clamp((pos - eye.position).magnitude * perMetre, least, most);
                    if (!Clear(pos, near)) continue;
                    Put(pos, near);
                    return;
                }
            }
            // どこも空いていなければ目のすぐ前に出す。埋まって読めないよりはまし
            var edge = want - eye.position;
            var head = edge.sqrMagnitude > 1e-6f ? edge.normalized : eye.forward;
            Put(eye.position + head * Close, Mathf.Clamp(Close * perMetre, least, most));
        }

        /// <summary>目から見えて、なおかつ物に食い込んでいないか</summary>
        bool Clear(Vector3 pos, float span)
        {
            var rot = Facing(pos);
            var box = new Vector3(wide * span * 0.5f, high * span * 0.5f, Thin);
            // 記憶ごとの見えない囲い（Ignore Raycast の層）は板を押し退けない。DiveDirector の光線と同じ層だけを見る
            var n = Physics.OverlapBoxNonAlloc(pos, box, caught, rot, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < n; i++)
                if (caught[i] != null && caught[i] != mine) return false;

            var away = pos - eye.position;
            var reach = away.magnitude - Thin;
            if (reach <= 0f) return true;
            RaycastHit hit;
            if (!Physics.Raycast(eye.position, away / (reach + Thin), out hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return true;
            return hit.collider == mine;
        }

        bool pinned;
        Vector3 pinAt;
        float pinSpan;

        /// <summary>
        /// 置き場 pos と大きさ span を呼び手が決める。次に <see cref="Show"/> か <see cref="Hide"/> を呼ぶまで、肩の脇へは置き直さない。
        /// 目の前まで寄った人の顔に板を掛けたくない所（場面 10 でもう一度見る記憶）で、顔の脇へ出すのに使う
        /// </summary>
        public void Pin(Vector3 pos, float span)
        {
            pinned = true;
            pinAt = pos;
            pinSpan = span;
            if (host != null && eye != null) Put(pos, span);
        }

        void Put(Vector3 pos, float span)
        {
            transform.position = pos;
            transform.rotation = Facing(pos);
            transform.localScale = Vector3.one * span;
        }

        // ---- 画面の下の案内を避ける ------------------------------------------------
        //
        // 板は肩の脇に浮くので、目を留めた人を画面の真ん中に置くと、板の二行目がちょうど画面の真ん中の下の案内
        // （「E/(左クリック)　この人の記憶へ潜る」など、HudView の Prompt）の高さに来て、字が重なって読めなかった（2026-09-28）。
        // 置いた後で板の画面の上の四角を測り、案内の出る帯に掛かれば、帯の上の縁の上まで目から見た上へ持ち上げる

        /// <summary>
        /// 案内の出る帯。画面の割合（左下が 0）。HudView の案内（Prompt）は、基準 1280×720 の真ん中から 40 下に、幅 800・高さ 40 で置く
        /// </summary>
        public static readonly Rect PromptBand = new Rect(0.5f - 400f / 1280f, 0.5f - 60f / 720f, 800f / 1280f, 40f / 720f);

        /// <summary>下げた案内（<see cref="HudView.SetPromptLow"/>）の出る帯</summary>
        public static readonly Rect LowPromptBand = new Rect(PromptBand.x, 0.5f + (HudView.PromptLowY - 20f) / 720f, PromptBand.width, PromptBand.height);

        /// <summary>この板が避ける案内の帯</summary>
        Rect band = PromptBand;

        /// <summary>案内を下げて出す場面（場面 4）で、避ける帯も下げる</summary>
        public void PromptLow() { band = LowPromptBand; }

        /// <summary>帯から離す余白。画面の高さの割合</summary>
        public const float PromptMargin = 0.012f;

        /// <summary>
        /// 板の画面の上の四角 board が帯 band に掛かっていれば、板を上へどれだけ持ち上げれば帯の上の縁（と余白）を越えるか。画面の高さの割合。
        /// 掛かっていなければ 0
        /// </summary>
        public static float Lift(Rect board, Rect band, float margin)
        {
            if (board.xMax <= band.xMin || board.xMin >= band.xMax) return 0f;
            if (board.yMax <= band.yMin - margin || board.yMin >= band.yMax + margin) return 0f;
            return band.yMax + margin - board.yMin;
        }

        /// <summary>
        /// 板の画面の上の四角 board が band（と余白）に掛かっていれば、板を下へどれだけ下げれば band の下の縁（と余白）をくぐるか。画面の高さの割合。
        /// 掛かっていないか、band の幅か高さが 0 なら 0
        /// </summary>
        public static float Drop(Rect board, Rect band, float margin)
        {
            if (band.width <= 0f || band.height <= 0f) return 0f;
            if (board.xMax <= band.xMin - margin || board.xMin >= band.xMax + margin) return 0f;
            if (board.yMax <= band.yMin - margin || board.yMin >= band.yMax + margin) return 0f;
            return board.yMax - (band.yMin - margin);
        }

        /// <summary>置いた板が案内の帯に掛かっていれば、目から見た上へ持ち上げる</summary>
        void AvoidPrompt()
        {
            Rect board;
            if (!Board(out board)) return;
            var lift = Lift(board, band, PromptMargin);
            if (lift > 0f) Shift(new Vector2(0f, lift));
        }

        /// <summary>置いた板が掛けない四角（<see cref="KeepOff"/>）に掛かっていれば、目から見た下へ下げる。画面の下へ出るなら動かさない</summary>
        void AvoidOff()
        {
            Rect board;
            if (!Board(out board)) return;
            var drop = Drop(board, off, PromptMargin);
            if (drop > 0f && board.yMin - drop >= EdgeMargin) Shift(new Vector2(0f, -drop));
        }

        /// <summary>置いた板を、画面の割合 by だけ目から見た横と縦へ動かす。割合は板の所の深さでの長さへ直す</summary>
        void Shift(Vector2 by)
        {
            var depth = Vector3.Dot(transform.position - lens.transform.position, lens.transform.forward);
            var tall = 2f * depth * Mathf.Tan(lens.fieldOfView * 0.5f * Mathf.Deg2Rad);
            transform.position += lens.transform.right * (by.x * tall * lens.aspect) + lens.transform.up * (by.y * tall);
            transform.rotation = Facing(transform.position);
        }

        Camera lens;

        // ---- 画面の内へ詰める ------------------------------------------------------
        //
        // 相手が画面の端にいると、肩の脇の板が画面の外へはみ出して字が欠けた（電車の向かいの乗客、教室の先生、公園の池の縁）。
        // 置いた後で板の画面の上の四角を測り、端から出ていれば、出た分だけ目から見た横と縦へ寄せる（設計書 2026-12-14 の 3.2 節の 12）。
        // 相手の脇に留めるより行が読めることを採る（設計書 5 節）

        /// <summary>画面の端から離す余白。画面の幅・高さの割合</summary>
        public const float EdgeMargin = 0.02f;

        /// <summary>
        /// 板の画面の上の四角 board を、画面（0〜1）の内へ margin を残して収めるのに要るずらし。画面の割合。
        /// 収まっていれば 0。板が画面より大きい向きは、真ん中へ寄せる
        /// </summary>
        public static Vector2 Inside(Rect board, float margin)
        {
            return new Vector2(Inside1(board.xMin, board.xMax, margin), Inside1(board.yMin, board.yMax, margin));
        }

        static float Inside1(float min, float max, float margin)
        {
            var lo = margin;
            var hi = 1f - margin;
            if (max - min > hi - lo) return 0.5f - (min + max) * 0.5f;
            if (min < lo) return lo - min;
            if (max > hi) return hi - max;
            return 0f;
        }

        /// <summary>置いた板が画面の外へはみ出していれば、目から見た横と縦へ寄せて内へ収める</summary>
        void KeepInView()
        {
            Rect board;
            if (!Board(out board)) return;
            var shift = Inside(board, EdgeMargin);
            if (shift != Vector2.zero) Shift(shift);
        }

        // ---- 人の体を避ける ------------------------------------------------------------
        //
        // 画面の内へ詰めた板が相手の胴に重なり、相手の体の後ろに隠れて一行目の頭が読めなかった（電車で立った乗客）。
        // 遠い相手では板が頭に掛かり、奥の人の板が手前に座った人の頭に重なってその人の板に見えた（記憶 16 の夫とカルラ）。
        // 板の大きさのまま、画面の上で相手の体の右・左・上・下を試し、相手とほかの人の体と案内の帯に掛からない所へ置く。
        // どこも掛かるなら掛かりの最も少ない所に置き、掛かる体より目の側へ引いて、体の後ろに隠れないようにする

        /// <summary>避ける人。相手もこの中にいてよい。null なら避けない（場面 6）</summary>
        Transform[] avoid;

        /// <summary>
        /// 板を置くときに画面の上で避ける人を渡す（場面 4 の記憶の人）。null で避けない
        /// </summary>
        public void Avoid(Transform[] people)
        {
            avoid = people;
            Backing(people != null ? DenseBacking : -1f);
        }

        /// <summary>板を掛けない四角。画面の割合。幅か高さが 0 なら無い</summary>
        Rect off;

        /// <summary>
        /// 画面の上で板を掛けない四角を渡す（画面の割合）。場面 4 は右上の行の字の四角を渡す。板が行に重なると、端末の緑どうしでどちらも読めない。
        /// 次に呼ぶまで続く。幅か高さが 0 の四角を渡すと外れる
        /// </summary>
        public void KeepOff(Rect band)
        {
            off = band;
        }

        /// <summary>
        /// 人を避けて置く板の地の濃さ（不透明度）。マテリアルの 0.78 のままでは、目の側へ引いた板の後ろに天井の灯りや明るい壁が来ると、
        /// 透けた光で字の一部（「男」「7」）が白く飛んで読めなかった（場面 4 の電車と公営住宅のデッキ）
        /// </summary>
        public const float DenseBacking = 0.93f;

        MaterialPropertyBlock backing;

        /// <summary>板の地の不透明度を alpha にする。負ならマテリアルのまま</summary>
        void Backing(float alpha)
        {
            Learn();
            var r = pane != null ? pane.GetComponent<Renderer>() : null;
            if (r == null || r.sharedMaterial == null) return;
            if (alpha < 0f) { r.SetPropertyBlock(null); return; }
            if (backing == null) backing = new MaterialPropertyBlock();
            var c = r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : Color.black;
            c.a = alpha;
            backing.SetColor("_BaseColor", c);
            r.SetPropertyBlock(backing);
        }

        /// <summary>体と板のあいだの余白。画面の幅の割合</summary>
        public const float BodyGap = 0.012f;

        /// <summary>板を掛けない四角（<see cref="KeepOff"/>）との重なりの重さ。相手の体（4）より重い。体に掛かった板は読めるが、字に掛かった板は読めない</summary>
        public const float OffWeight = 6f;
        /// <summary>相手の顔と、案内の帯に残った重なりの重さ（<see cref="Choose"/>）。胴に掛かるより、顔と字を空ける方を採る</summary>
        public const float FaceWeight = 12f, PromptWeight = 12f;

        /// <summary>二つの四角の重なりの面積。画面の割合</summary>
        public static float Overlap(Rect a, Rect b)
        {
            var w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            var h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }

        /// <summary>
        /// 相手の体の四角 host のまわりで、大きさ size の板を置く四角を選ぶ。prefer が正なら右を先に、負なら左を先に試し、上と下が続く。
        /// どの案も画面の内へ詰めてから、相手（重さ 4）・ほかの人（重さ 2）・案内の帯（重さ <see cref="PromptWeight"/>）との重なりで比べ、いちばん少ない物を返す。
        /// 相手が目の前まで寄って体が画面を塞いでいれば、画面の左右の端と、案内の帯のすぐ下も試す。体に掛かるのは避けられないので、
        /// 相手の顔 face（重さ <see cref="FaceWeight"/> を足す）と案内の字だけは空ける（記憶 13 で机の前に立つ先生）。
        /// y は横に置く時の板の真ん中の高さ（肩の脇）。
        /// prompt は案内の帯。渡さなければ <see cref="PromptBand"/>。
        /// off は板を掛けない四角（<see cref="KeepOff"/>）。掛かる案はその下へ下げてから比べる。下げられずに残った重なりは相手より重く数える（<see cref="OffWeight"/>）
        /// </summary>
        public static Rect Choose(Rect host, Rect[] others, Vector2 size, float y, float prefer, out float cost, Rect off = default(Rect), Rect face = default(Rect), Rect prompt = default(Rect))
        {
            if (prompt.width <= 0f) prompt = PromptBand;
            var g = BodyGap;
            var right = new Vector2(host.xMax + g + size.x * 0.5f, y);
            var left = new Vector2(host.xMin - g - size.x * 0.5f, y);
            var above = new Vector2(host.center.x, host.yMax + g + size.y * 0.5f);
            var below = new Vector2(host.center.x, host.yMin - g - size.y * 0.5f);
            var tries = new System.Collections.Generic.List<Vector2>();
            tries.AddRange(prefer < 0f ? new[] { left, right, above, below } : new[] { right, left, above, below });
            // 相手のまわりがほかの人で塞がっていれば、相手とその人をひとまとめにした四角の上、横、下を試す。
            // 上を先にする。横に出すと、隣の人の板に見える
            var group = host;
            if (others != null)
                foreach (var o in others)
                {
                    var near = Rect.MinMaxRect(host.xMin - size.x - g, host.yMin - size.y - g, host.xMax + size.x + g, host.yMax + size.y + g);
                    if (Overlap(near, o) > 0f) group = Rect.MinMaxRect(Mathf.Min(group.xMin, o.xMin), Mathf.Min(group.yMin, o.yMin), Mathf.Max(group.xMax, o.xMax), Mathf.Max(group.yMax, o.yMax));
                }
            if (group != host)
            {
                tries.Add(new Vector2(host.center.x, group.yMax + g + size.y * 0.5f));
                tries.Add(prefer < 0f ? new Vector2(group.xMin - g - size.x * 0.5f, y) : new Vector2(group.xMax + g + size.x * 0.5f, y));
                tries.Add(prefer < 0f ? new Vector2(group.xMax + g + size.x * 0.5f, y) : new Vector2(group.xMin - g - size.x * 0.5f, y));
                tries.Add(new Vector2(host.center.x, group.yMin - g - size.y * 0.5f));
            }
            var high = prompt.yMax + PromptMargin + size.y * 0.5f;
            var low = prompt.yMin - PromptMargin - size.y * 0.5f;
            var first = prefer < 0f ? 0f : 1f;
            tries.AddRange(new[]
            {
                new Vector2(first, Mathf.Max(y, high)), new Vector2(1f - first, Mathf.Max(y, high)),
                new Vector2(first, low), new Vector2(1f - first, low), new Vector2(host.center.x, low), new Vector2(host.center.x, high),
            });
            var best = new Rect();
            cost = float.MaxValue;
            foreach (var c in tries)
            {
                var r = new Rect(c - size * 0.5f, size);
                r.position += Inside(r, EdgeMargin);
                // 案内の帯に掛かれば、帯の上へ持ち上げる（AvoidPrompt と同じ）
                var lift = Lift(r, prompt, PromptMargin);
                if (lift > 0f && r.yMax + lift <= 1f - EdgeMargin) r.y += lift;
                var drop = Drop(r, off, PromptMargin);
                if (drop > 0f && r.yMin - drop >= EdgeMargin) r.y -= drop;
                var k = Overlap(r, host) * 4f + Overlap(r, face) * FaceWeight + Overlap(r, prompt) * PromptWeight + Overlap(r, off) * OffWeight;
                if (others != null) foreach (var o in others) k += Overlap(r, o) * 2f;
                if (k < cost - 1e-6f) { cost = k; best = r; }
                if (cost <= 0f) break;
            }
            return best;
        }

        /// <summary>体の四角を測る骨。頭・胸・腰・両の手と肘と肩・両の膝と足</summary>
        static readonly HumanBodyBones[] Frame =
        {
            HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.Hips,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
        };

        /// <summary>骨の点から外へ見る肉の厚み。m。頭の上はもう少し足す</summary>
        const float Flesh = 0.12f;
        const float Crown = 0.14f;
        /// <summary>目からこれより近い点は、画面の上の所が大きく外れるので数えない。m</summary>
        const float Behind = 0.15f;

        /// <summary>その人の顔の画面の上の四角。頭のボーンが無いか目の後ろなら幅 0</summary>
        Rect Face(Transform who)
        {
            var an = who.GetComponentInChildren<Animator>();
            var head = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head == null) return new Rect();
            // 頭のボーンは首の付け根寄りにある
            var mid = lens.WorldToViewportPoint(head.position + Vector3.up * 0.07f);
            if (mid.z <= Behind) return new Rect();
            var tall = 2f * mid.z * Mathf.Tan(lens.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var half = new Vector2(0.11f / (tall * lens.aspect), 0.14f / tall);
            return new Rect((Vector2)mid - half, half * 2f);
        }

        /// <summary>
        /// 人の体の画面の上の四角。骨の点（<see cref="Frame"/>）を肉の厚みだけ広げて写す。
        /// **レンダラーの広がりは使わない。** 組み立てで据えた広がりは立った形か座った形のままで、座る・立つ構えへ移った人や
        /// 身を乗り出した人では体から大きく外れ、板が要らない所まで逃げた。骨が無ければレンダラーの広がり。
        /// 目の後ろの点は数えない。すぐ前に立つ人は足が目の後ろへ回る。そこで測るのをやめていた頃は、板が顔と案内の字に重なった。頭が目の後ろなら false
        /// </summary>
        bool ScreenRect(Transform who, out Rect rect, out float near)
        {
            rect = new Rect();
            near = float.MaxValue;
            if (who == null || !who.gameObject.activeInHierarchy) return false;
            var points = new System.Collections.Generic.List<Vector3>();
            var an = who.GetComponentInChildren<Animator>();
            if (an != null && an.isHuman)
                foreach (var bone in Frame)
                {
                    var t = an.GetBoneTransform(bone);
                    if (t != null) points.Add(t.position);
                }
            if (points.Count == 0)
            {
                var parts = who.GetComponentsInChildren<Renderer>();
                if (parts.Length == 0) return false;
                var box = parts[0].bounds;
                for (var i = 1; i < parts.Length; i++) box.Encapsulate(parts[i].bounds);
                points.Add(box.min);
                points.Add(box.max);
            }
            var cam = lens.transform;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (var i = 0; i < points.Count; i++)
            {
                var top = i == 0 && an != null ? Crown : Flesh;
                foreach (var d in new[] { cam.right * Flesh, -cam.right * Flesh, Vector3.up * top, Vector3.down * Flesh })
                {
                    var v = lens.WorldToViewportPoint(points[i] + d);
                    if (v.z <= Mathf.Max(lens.nearClipPlane, Behind))
                    {
                        if (i == 0) return false;
                        continue;
                    }
                    near = Mathf.Min(near, v.z);
                    min = Vector2.Min(min, v);
                    max = Vector2.Max(max, v);
                }
            }
            rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return true;
        }

        /// <summary>
        /// 板を画面の上で人の体に掛からない所へ置く。板の見かけの大きさは変えない。置けたら true。
        /// 掛かりが残るなら、掛かる体のいちばん手前より目の側へ引いて、体の後ろに隠れないようにする
        /// </summary>
        bool ScreenFit()
        {
            if (lens == null && eye != null) lens = eye.GetComponent<Camera>();
            if (lens == null || host == null) return false;
            float hostNear;
            if (!ScreenRect(host, out body, out hostNear)) return false;
            bodySeen = true;
            var others = new System.Collections.Generic.List<Rect>();
            var nears = new System.Collections.Generic.List<float>();
            foreach (var who in avoid)
            {
                if (who == null || who == host) continue;
                Rect r;
                float n;
                if (!ScreenRect(who, out r, out n)) continue;
                others.Add(r);
                nears.Add(n);
            }
            var cam = lens.transform;
            var depth = Vector3.Dot(transform.position - cam.position, cam.forward);
            if (depth <= lens.nearClipPlane) return false;
            // 見かけの大きさは、相手の肩の脇に置いた時の大きさ（Beside）に揃える。目の側へ引いた後の板は見かけが大きくなっていることがある
            var shoulderAt = host.position + Vector3.up * (this.tall * shoulder);
            var reach = (shoulderAt - eye.position).magnitude;
            var want = Mathf.Max(least, reach * perMetre);
            var apparent = want <= most ? want / Mathf.Max(0.05f, reach) : most / Mathf.Max(0.05f, reach * most / want);
            var span = apparent * depth;
            var tall = 2f * depth * Mathf.Tan(lens.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var broad = tall * lens.aspect;
            var size = new Vector2(wide * span / broad, high * span / tall);
            var now = lens.WorldToViewportPoint(transform.position);
            float cost;
            var at = Choose(body, others.ToArray(), size, now.y, side, out cost, off, Face(host), band);
            // 掛かりが残る体より手前へ引く。見かけの大きさは保つ
            if (cost > 0f)
            {
                var front = Overlap(at, body) > 0f ? hostNear : float.MaxValue;
                for (var i = 0; i < others.Count; i++) if (Overlap(at, others[i]) > 0f) front = Mathf.Min(front, nears[i]);
                var pulled = Mathf.Min(depth, front - 0.15f);
                if (pulled > lens.nearClipPlane + 0.1f && pulled < depth)
                {
                    span *= pulled / depth;
                    depth = pulled;
                }
            }
            var c = at.center;
            // **目の近くへ引いて置く。** 画面の上で人を避けて動かした板は、相手の深さのままだと天井の吊り物や戸口の枠、
            // 灯りの笠（どれも当たりを持たない）の後ろに入って字が欠けた。見かけの大きさは保つので、引いても見え方は変わらない
            if (depth > Near)
            {
                span *= Near / depth;
                depth = Near;
            }
            // 置き場の手前に壁や天井の物があれば、そこより目の側へ引く。見かけの大きさと画面の上の所は変えない
            var blocked = Hidden(at, depth);
            if (blocked < depth)
            {
                var pulled = Mathf.Max(lens.nearClipPlane + 0.1f, blocked - 0.08f);
                span *= pulled / depth;
                depth = pulled;
            }
            transform.position = lens.ViewportToWorldPoint(new Vector3(c.x, c.y, depth));
            transform.localScale = Vector3.one * span;
            // 画面と平行に置く。目の方へ向ける（Facing）と、画面の端の板は端の側へ伸びて選んだ四角からはみ出し、
            // 見下ろしている時は傾いて写る
            transform.rotation = cam.rotation;
            return true;
        }

        /// <summary>
        /// 画面の上の四角 at を深さ depth に置いた時、目から四隅と真ん中への線を遮る物の、いちばん手前の深さ。遮る物が無ければ depth
        /// </summary>
        float Hidden(Rect at, float depth)
        {
            var cam = lens.transform;
            var least = depth;
            var spots = new[] { at.center, at.min, at.max, new Vector2(at.xMin, at.yMax), new Vector2(at.xMax, at.yMin) };
            foreach (var v in spots)
            {
                var to = lens.ViewportToWorldPoint(new Vector3(v.x, v.y, depth));
                var away = to - cam.position;
                var reach = away.magnitude;
                if (reach < 1e-3f) continue;
                var n = Physics.RaycastNonAlloc(cam.position, away / reach, rays, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (var i = 0; i < n; i++)
                {
                    var hit = rays[i].collider;
                    if (hit == null || hit == mine) continue;
                    if (host != null && hit.transform.IsChildOf(host)) continue;
                    var d = Vector3.Dot(rays[i].point - cam.position, cam.forward);
                    if (d < least) least = d;
                }
            }
            return least;
        }

        readonly RaycastHit[] rays = new RaycastHit[8];

        /// <summary>人を避けて置く板の深さの上限。m。主の体（当たりの太さ 0.26 m）より外で、腕を伸ばした先ほど</summary>
        const float Near = 0.75f;

        /// <summary>目から離れる向きへ forward を置く。Quad も 3D の字も -z から見て表だから</summary>
        Quaternion Facing(Vector3 pos)
        {
            var away = pos - eye.position;
            if (away.sqrMagnitude < 1e-6f) return transform.rotation;
            return Facing(away, eye.up);
        }

        /// <summary>
        /// 目から板への向き away と目の上の向き up から、板の向きを決める。板の上は、目の上の向きに合わせる。
        /// 世界の上に合わせると、見上げた時や見下ろした時に、画面の脇に出た板の行が画面の上で斜めになる
        /// （子どもの記憶ですぐ脇の大人を見上げると、行が30度ほど傾いて画面の下の案内に重なった）。
        /// 目の上の向きに合わせれば、板の縦は画面の上でいつも縦になる。目が水平な間は世界の上と同じ
        /// </summary>
        public static Quaternion Facing(Vector3 away, Vector3 up)
        {
            return Quaternion.LookRotation(away.normalized, up);
        }

        /// <summary>板の厚みの半分。面には厚みが無いので、測るときだけ持たせる</summary>
        const float Thin = 0.02f;
        /// <summary>目の側へ引くときに試す刻みの数</summary>
        const int Tries = 6;
        /// <summary>最後の逃げ場。目からこれだけ前へ置く</summary>
        const float Close = 0.7f;

        /// <summary>
        /// 板に出すぶんだけ切り出す。行は「性別　年齢　『名前』　日付 時刻」の形だが、
        /// 板は相手の目の前に浮く小さな面で、二十数文字を流し込むと一字が数 px になって潰れる。
        /// 日付と時刻は右上の行が出しているので、板は名前までで足りる
        /// </summary>
        static string Brief(string row)
        {
            if (string.IsNullOrEmpty(row)) return "";
            var shut = row.IndexOf('』');
            return shut < 0 ? row : row.Substring(0, shut + 1);
        }

        void Paint()
        {
            if (rowText != null) rowText.text = line;
            if (actionText != null) actionText.text = Compose();
            // エディタで撮る時は、開いたままの場面の字の形が、フォントのアトラスを詰め直す前の位置を指したまま残ることがある
            // （同じ文字列を入れ直しても TextMeshPro は形を作り直さない）。撮るたびに作り直す
            if (!Application.isPlaying)
            {
                if (rowText != null) rowText.ForceMeshUpdate(true, true);
                if (actionText != null) actionText.ForceMeshUpdate(true, true);
                if (noteText != null && noteText.gameObject.activeSelf) noteText.ForceMeshUpdate(true, true);
            }
        }

        /// <summary>
        /// 行を積み直す。小さい行があれば板を <see cref="NoteHigh"/> だけ縦に伸ばし、一行目を上へ、二行目を下へ半分ずつ動かして、間に小さい行を置く。
        /// 無ければ組み立てた形へ戻す。板の真ん中は動かさないので、置き場を決める計算は丈（high）だけを見ればよい
        /// </summary>
        void Stack()
        {
            Learn();
            if (pane == null) return;
            var on = !string.IsNullOrEmpty(note) && !IsLocked;
            if (on && noteText == null) noteText = Small();
            // 小さい行を一度も出していない板は組み立てた形のまま
            if (noteText == null) return;
            var grow = on ? NoteHigh : 0f;
            high = paneHigh + grow;
            pane.localScale = new Vector3(wide, high, 1f);
            Level(rowText, rowY + grow * 0.5f);
            Level(actionText, actionY - grow * 0.5f);
            noteText.gameObject.SetActive(grow > 0f);
            if (grow <= 0f) return;
            Level(noteText, (rowY + actionY) * 0.5f);
            noteText.text = Enlarge(note);
        }

        static void Level(TMP_Text text, float y)
        {
            if (text == null) return;
            var at = text.transform.localPosition;
            if (!Mathf.Approximately(at.y, y)) text.transform.localPosition = new Vector3(at.x, y, at.z);
        }

        /// <summary>小さい行の字。シーンに「Note」という子があればそれ。無ければ二行目を写して作る。シーンのファイルには残さない</summary>
        TMP_Text Small()
        {
            var had = transform.Find("Note");
            var text = had != null ? had.GetComponent<TMP_Text>() : null;
            if (text == null && actionText != null)
            {
                text = Instantiate(actionText, transform);
                text.name = "Note";
                text.gameObject.hideFlags = HideFlags.DontSave;
                text.color = rowText != null ? rowText.color : actionText.color;
            }
            if (text == null) return null;
            // 開いたままのシーンに残っていた物にも同じ大きさを入れる
            text.enableAutoSizing = false;
            text.fontSize = NoteFont;
            var box = text.rectTransform.sizeDelta;
            text.rectTransform.sizeDelta = new Vector2(box.x, NoteHigh);
            return text;
        }

        string Compose()
        {
            if (IsLocked) return "<color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(Barred, Lit, glow)) + ">" + locked + "</color>";
            var cut = "<size=" + Mathf.RoundToInt(Mathf.Clamp01(size) * 100f) + "%>"
                + (index == 1 ? Choice.Cursor : "") + Cut + "</size>";
            if (!Ready) cut = "<color=#" + ColorUtility.ToHtmlStringRGB(Dead) + ">" + cut + "</color>";
            else if (flashed) cut = "<color=#FFFFFF>" + cut + "</color>";
            return (index == 0 ? Choice.Cursor : "") + act + "　　　" + cut;
        }
    }
}
