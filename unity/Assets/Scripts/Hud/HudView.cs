using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// 字幕（画面の下から上へ薄れる黒の地に、名前の行と台詞の行）、二択の札（<see cref="ChoiceView"/>）、リストの枠（<see cref="ListView"/>）、
    /// 印（中央）、中央の文字、暗転、幕。
    /// 記憶の中にいる間は字幕を緑の枠の窓（<see cref="MemoryPane"/>）に替える（<see cref="SetMemory"/>）。
    /// 見せるだけで、何をいつ出すかは SceneFlow と場面固有の演出が決める。
    /// 煙は画面を覆う層ではなく世界の粒で描くので、ここには無い（SmokePuffs）。
    /// 暗転と幕の層は、繋がっていなければ何もしない。
    ///
    /// 遊んでいる間は、この Canvas を粗い画面（<see cref="UiLens"/>）で描く。
    /// 中央の文字（冒頭のカード・「続く」）だけは粗くせず、別の Canvas に分けてくっきり描く。
    /// TAB のコンソールを開いている間は、字幕・二択の札・リストの枠・印・中央の文字を伏せる
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        [Tooltip("字幕の地。下から上へ薄れる黒のグラデーション。高さは入っている行数で伸びる")]
        [SerializeField] GameObject subtitleBand;
        [SerializeField] TMP_Text subtitleText;
        [Tooltip("話した人の名前の行。台詞と色を変える。独白では出さない")]
        [SerializeField] TMP_Text subtitleName;
        [Tooltip("送れる時だけ右下に出す送りの印（「E/」と左クリックのアイコン）。字は HudView.Advance で上書きする")]
        [SerializeField] TMP_Text subtitleHint;
        [Tooltip("地の上下の余白をあわせた高さ。名前の行を含む。台詞の行の頭（subtitleHead）が 0 の場面だけが使う。" +
            "行の送りは SubtitleBox.LineEm、下の余白は HudView.SubtitleBottom でコードが決める")]
        [SerializeField] float subtitlePadding = 34f;
        [Tooltip("地の上の縁から台詞の行の頭まで。名前の行を含む。0 なら台詞の行を動かさない")]
        [SerializeField] float subtitleHead = 0f;
        [SerializeField] TMP_Text promptText;
        [SerializeField] TMP_Text centerText;
        [Tooltip("画面全体の黒い層。暗転に使う")]
        [SerializeField] Image fadeLayer;
        [Tooltip("画面全体を覆う黒い幕。クレジットのカードを載せる")]
        [SerializeField] Image curtainLayer;
        [Tooltip("画面の角へ向かって白く溶ける膜。場面 4 だけが使う。無い場面では null")]
        [SerializeField] ScreenHaze hazeLayer;

        [Header("流れる行（SetPassing）")]
        [Tooltip("送らずに消える行の地の濃さ。E で送る字幕より薄くする。場面 4 の一行目だけが使う")]
        [SerializeField] float passingAlpha = 0.45f;

        float baseFontSize;
        TextAlignmentOptions listlessAlignment = TextAlignmentOptions.TopLeft;
        /// <summary>組み立てた字幕の色と位置を覚えたか。流れる行と記憶の中の窓のあとで覚えた色と位置へ戻す</summary>
        bool framed;
        Color bandColor;
        Color textColor;
        Color nameColor;
        Color hintColor;
        float bandY;
        float nameY;
        /// <summary>記憶の中の窓で出しているか</summary>
        bool memory;
        /// <summary>地と字が組み立てた形から変わっているか（流れる行か記憶の中の窓）</summary>
        bool dressed;
        /// <summary>記憶の中の窓。初めて記憶の中の窓にする時に作る</summary>
        MemoryPane pane;
        /// <summary>字幕の地が載っているキャンバス。<see cref="PassingBox"/> が初めに探して持つ</summary>
        Canvas whole;
        /// <summary>いま字幕に出している行と出し方。字幕が出ている最中に窓を替える時に出し直す</summary>
        string shownText;
        SubtitleKind shownKind;
        bool shownPassing;
        bool shownAdvance;
        /// <summary>出すように言われているか。コンソールを開いている間は、言われていても伏せる</summary>
        bool subtitleOn;
        bool promptOn;
        bool centerOn;
        bool choiceOn;
        bool listOn;
        bool hidden;
        /// <summary>二択の札。初めて二択を出すときに作る</summary>
        ChoiceView choiceView;
        /// <summary>リストの枠。初めてリストのページを出すときに作る</summary>
        ListView listView;

        // ---- 案内の書式 ----------------------------------------------------------
        //
        // 調べられる物に目を留めたときの案内と、字幕の送りの印。**書式はここ一か所だけが持つ。**
        // 調べる物（SceneFlow）・格子戸（SwingGate）・場面 4 の `話す` と板（DiveDirector）は、どれも Prompt を通して出す。
        //
        // 案内は「E/」＋左クリックのアイコン＋全角の空白＋対象の名。送りの印は「E/」＋アイコンだけ（「送る」も ▼ も付けない）。
        // アイコンは左のボタンだけ塗ったマウスの画素絵で、TMP のスプライト（Resources/Sprite Assets/MouseLeft、
        // 作るのは HalfAware/Make the click icon）。字の色で塗る（tint）。案内の絵（large）のまわりと内側には黒い下地が焼いてあり、明るい景色の前でも形が読める。
        // 粗い画面（UiLens、0.75）の中で、印の字（16.5 画素）には 15 画素の絵（large）、送りの印の字（11 画素）には 10 画素の絵（small）を、
        // どちらも一画素ずつ字の高さに揃えて描き分けてある

        /// <summary>左クリックのアイコンを持つ TMP のスプライトアセットの名。Resources/Sprite Assets/ の下に置く</summary>
        public const string ClickAsset = "MouseLeft";

        /// <summary>印（画面の真ん中の案内）の大きさの字に揃えたアイコン</summary>
        public const string ClickLarge = "<sprite=\"" + ClickAsset + "\" name=\"large\" tint=1>";

        /// <summary>送りの印の大きさの字に揃えたアイコン</summary>
        public const string ClickSmall = "<sprite=\"" + ClickAsset + "\" name=\"small\" tint=1>";

        /// <summary>調べる操作の鍵。E か左クリック</summary>
        public const string Keys = "E/";

        /// <summary>送りの印。「E/」と左クリックのアイコンだけ</summary>
        public const string Advance = Keys + ClickSmall;

        /// <summary>調べられる物に目を留めたときの案内。「E/」＋左クリックのアイコン＋全角の空白＋ label</summary>
        public static string Prompt(string label)
        {
            return Keys + ClickLarge + "　" + label;
        }

        void Awake()
        {
            if (subtitleText != null)
            {
                baseFontSize = subtitleText.fontSize;
                listlessAlignment = subtitleText.alignment;
            }
            if (Application.isPlaying)
            {
                // 見出しは粗くしない。先に別の Canvas へ移してから、残りを粗い画面へ渡す
                Unblur(centerText);
                UiLens.Adopt(GetComponent<Canvas>(), 0);
                if (promptText != null) promptText.fontSharedMaterial = Haloed(promptText.fontSharedMaterial);
            }
            Frame();
            SetSubtitle(null);
            SetPrompt(null);
            SetCenter(null);
            Cover(fadeLayer);
            SetFade(0f);
            SetCurtain(false);
            SetHaze(0f);
        }

        /// <summary>
        /// text を、くっきり描く Canvas へ移す。HUD と同じ拡縮で、粗い画面の一つ上に重ねる。
        /// 場面の物なので、場面を移れば一緒に消える
        /// </summary>
        public static Canvas Unblur(TMP_Text text)
        {
            if (text == null) return null;
            var from = text.canvas != null ? text.canvas.GetComponent<CanvasScaler>() : null;
            var go = new GameObject("HudCard", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            if (go.scene != text.gameObject.scene) SceneManager.MoveGameObjectToScene(go, text.gameObject.scene);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = UiLens.ShowOrder + 1;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = from != null ? from.referenceResolution : new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = from != null ? from.matchWidthOrHeight : 0.5f;
            text.transform.SetParent(go.transform, false);
            return canvas;
        }

        /// <summary>コンソールを開いたら伏せ、閉じたら戻す。言われていた状態は覚えたまま</summary>
        void LateUpdate()
        {
            if (hidden == ImplantConsole.IsOpen) return;
            hidden = ImplantConsole.IsOpen;
            Sync();
        }

        void Sync()
        {
            if (subtitleBand != null) subtitleBand.SetActive(subtitleOn && !hidden);
            if (promptText != null) promptText.gameObject.SetActive(promptOn && !hidden);
            if (promptPlate != null) promptPlate.gameObject.SetActive(promptPlateOn && promptOn && !hidden);
            if (centerText != null) centerText.gameObject.SetActive(centerOn && !hidden);
            if (choiceView != null) choiceView.Visible = choiceOn && !hidden;
            if (listView != null) listView.Visible = listOn && !hidden;
        }

        /// <summary>リストの枠。まだ一度もリストのページを出していなければ null。動作確認から読む</summary>
        public ListView List => listView;

        /// <summary>出しているリストの枠の上の縁の、画面での高さ（下の縁が 0、上の縁が 1）。枠を出していなければ 0</summary>
        public float ListTop => listOn && listView != null ? ListLayout.Top(listView.Frame, listView.Drop) : 0f;

        /// <summary>
        /// 出ている看板のページの枠を、上の縁が画面の高さ under（下の縁が 0、上の縁が 1）より上へ出ない所まで下げる。
        /// 幅は元の所から測り、下げられるのは <see cref="ListLayout.Drop"/> まで。元の所でもう under より下なら下げない。
        /// すぐ前で読む看板は枠の上の空きより高く見えるので、枠を下げて空きを広げる。下げた後の <see cref="ListTop"/> は下げた所を返す。
        /// 看板のページを出している間だけ下がったままで、ほかの文へ替わるか閉じると元の所へ戻る
        /// </summary>
        public void LowerList(float under)
        {
            if (listOn && listView != null) listView.Drop = ListLayout.Drop(listView.Frame, ListLayout.Top(listView.Frame) - under);
        }

        /// <summary>リストの枠で1行の値を打ち直している途中か。この間はページを送らせない</summary>
        public bool Rewriting => listOn && listView != null && listView.Editing;

        /// <summary>
        /// 二択の札を出す。null で下げる。字幕の枠には出さず、画面の真ん中に浮かべる（<see cref="ChoiceView"/>）。
        /// 札は初めて出すときに HUD の Canvas の中に作る。毎フレーム呼んでよく、選びが変わった時だけ塗り直す
        /// </summary>
        public void SetChoice(Choice choice)
        {
            choiceOn = choice != null;
            if (choiceOn && choiceView == null) choiceView = MakeChoice();
            if (choiceView != null) choiceView.Show(choice);
            Sync();
        }

        /// <summary>画面の座標 screen の下にある札の番号。札を出していない・伏せている・札の外なら -1</summary>
        public int ChoiceAt(Vector2 screen)
        {
            if (choiceView == null || !choiceOn || hidden) return -1;
            return choiceView.At(screen);
        }

        /// <summary>札を組む。暗転と幕より下に重ねる（二択の最中に暗転することは無いが、重なりの順は崩さない）</summary>
        ChoiceView MakeChoice()
        {
            var view = ChoiceView.Build((RectTransform)transform);
            Below(view.Root);
            return view;
        }

        /// <summary>リストの枠を組む。札と同じく、暗転と幕より下に重ねる</summary>
        ListView MakeList()
        {
            var view = ListView.Build((RectTransform)transform);
            Below(view.Root);
            return view;
        }

        /// <summary>r を暗転と幕の層より下へ入れる</summary>
        void Below(RectTransform r)
        {
            var below = int.MaxValue;
            if (fadeLayer != null && fadeLayer.transform.parent == transform) below = Mathf.Min(below, fadeLayer.transform.GetSiblingIndex());
            if (curtainLayer != null && curtainLayer.transform.parent == transform) below = Mathf.Min(below, curtainLayer.transform.GetSiblingIndex());
            if (below != int.MaxValue) r.SetSiblingIndex(below);
        }

        /// <summary>
        /// 角の白い膜の強さ。0 で消える。
        /// 膜を持たない場面で呼ばれても黙って何もしない
        /// </summary>
        public void SetHaze(float amount)
        {
            if (hazeLayer == null) return;
            hazeLayer.Amount = amount;
            var on = amount > 1e-4f;
            if (hazeLayer.gameObject.activeSelf != on) hazeLayer.gameObject.SetActive(on);
        }

        /// <summary>
        /// 角の白い膜を持たない場面に膜を作る（<see cref="ScreenHaze.Make"/>）。既にあれば何もしない。
        /// 並びの先頭に入れるので字幕と案内と暗転の層は膜の上に出る
        /// </summary>
        public void NeedHaze()
        {
            if (hazeLayer != null) return;
            hazeLayer = ScreenHaze.Make(transform);
            hazeLayer.transform.SetAsFirstSibling();
            hazeLayer.gameObject.SetActive(false);
        }

        /// <summary>
        /// layerを暗転の層のすぐ上に入れる。暗転の黒に沈まない絵を重ねる時に使う。
        /// 暗転の層がこのCanvasの直下に無ければ並びの最後に入れる
        /// </summary>
        public void OverFade(RectTransform layer)
        {
            if (layer == null) return;
            layer.SetParent(transform, false);
            if (fadeLayer != null && fadeLayer.transform.parent == transform)
                layer.SetSiblingIndex(fadeLayer.transform.GetSiblingIndex() + 1);
        }

        /// <summary>
        /// 画面の実寸を拡大率で割って丸めるので、キャンバスは画面より 1 ピクセルほど
        /// 小さくなることがある。幕をぴったり張ると端に地が覗くので、少し外へはみ出させる
        /// </summary>
        const float Overscan = 96f;

        /// <summary>
        /// 幕を画面いっぱい、四方へ大きくはみ出させて張る。
        /// 暗転で端に地が覗くのは目に付くうえ、はみ出させて困ることは何も無いので、
        /// ぎりぎりを狙わずに十分な余りを取る
        /// </summary>
        static void Cover(Image layer)
        {
            if (layer == null) return;
            var rect = layer.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-Overscan, -Overscan);
            rect.offsetMax = new Vector2(Overscan, Overscan);
        }

        /// <summary>
        /// null で地ごと隠す。入っている行数に合わせて地を伸ばし、
        /// 長いものは字を小さくして収める。台詞は E で送れるものとして送りの印（<see cref="Advance"/>）を添える。
        /// 並びになっているもの（<see cref="ListFormat.IsList"/>）は字幕の窓に出さず、画面の真ん中の枠（<see cref="ListView"/>）に出す
        /// </summary>
        public void SetSubtitle(string text)
        {
            SetSubtitle(text, SubtitleKind.Line);
        }

        /// <summary>kind で寄せ方と表に組むかを決める。台詞として E で送れるものは送りの印を添える</summary>
        public void SetSubtitle(string text, SubtitleKind kind)
        {
            Show(text, kind, false, kind == SubtitleKind.Line);
        }

        /// <summary>advance が true の時だけ、右下に送りの印（<see cref="Advance"/>）を出す。送れない間（演出で止まっている間）は false</summary>
        public void SetSubtitle(string text, SubtitleKind kind, bool advance)
        {
            Show(text, kind, false, advance);
        }

        /// <summary>
        /// 送らずに流れて消える行。地を薄くし、送りの印も出さずに、E で送る字幕と見分ける。null で隠す。
        ///
        /// **場面4だけが使う。** 声の主を引けない時の一行目（名を呼ぶ声）と、別の記憶でもう読んだ行。
        /// どちらも決まった秒で次へ進む。Eで送る字幕と同じ地で出すと、
        /// 送り待ちに見えて E を押させてしまう
        /// </summary>
        public void SetPassing(string text)
        {
            Show(text, SubtitleKind.Line, true, false);
        }

        void Show(string text, SubtitleKind kind, bool passing, bool advance)
        {
            // 並びになっているものは、字幕の窓を伏せて、画面の真ん中の枠に表で出す（二択の札と同じ扱い）
            var list = text != null && !passing && kind == SubtitleKind.Line && ListFormat.IsList(text);
            listOn = list;
            if (list)
            {
                if (listView == null) listView = MakeList();
                listView.Show(text, advance);
            }
            // 枠を下げたままにするのは、看板のページを出している間だけ
            if (listView != null && !(list && ListFormat.IsSign(text))) listView.Drop = 0;
            if (list) text = null;
            subtitleOn = text != null;
            shownText = text;
            shownKind = kind;
            shownPassing = passing;
            shownAdvance = advance;
            Sync();
            subtitleText.text = text ?? string.Empty;
            if (subtitleName != null) subtitleName.text = string.Empty;
            if (subtitleHint != null) subtitleHint.gameObject.SetActive(false);
            if (text == null)
            {
                // 伏せている間は組み立てた形へ戻しておく。再生せずに撮る道具が窓を出した後もシーンのオブジェクトに窓の色と位置を残さない
                if (dressed) Shape(false, false, (RectTransform)subtitleBand.transform);
                return;
            }
            // 一行に入る幅は地の幅と字の大きさで決まるので、どちらも先に決める。
            // エディタで Awake を通さずに呼ばれると字の大きさが 0 のままで、一行に二文字ずつ割れる
            if (baseFontSize <= 0f) baseFontSize = subtitleText.fontSize;
            // 「名前「台詞」」は名前の行と台詞の行に分け、鉤括弧を外す。独白は名前の行を出さない
            var who = string.Empty;
            var said = text;
            if (kind == SubtitleKind.Line) Speech.Split(text, out who, out said);
            if (subtitleName != null) subtitleName.text = Ruby.Expand(who);
            if (subtitleHint != null)
            {
                // 場面に焼いてある字（組み立てた時の書式）に頼らず、ここで書式を当てる
                if (subtitleHint.text != Advance) subtitleHint.text = Advance;
                subtitleHint.gameObject.SetActive(advance && !passing && kind == SubtitleKind.Line);
            }
            // 1 行に入る幅はウインドウの実寸から。全角 1 文字で半角 2 つぶん。
            // 書いてある改行（原稿の <br/>）には従い、窓の幅を超える行だけを割る（SubtitleBox.Wrap）
            var fits = Mathf.Max(SubtitleBox.BaseRows * 2, Mathf.FloorToInt(RoomEm(1f) * 2f) - 1);
            var shown = SubtitleBox.Wrap(said, fits);
            // 記憶の中の窓は1行の台詞なら1行の高さにする。現実の帯は2行より低くしない
            var rows = SubtitleBox.Rows(shown, memory ? SubtitleBox.MemoryRows : SubtitleBox.BaseRows);
            var scale = SubtitleBox.FontScale(shown);
            var fontSize = baseFontSize * scale;
            subtitleText.fontSize = fontSize;
            // ルビは折り返してから書式に直す。
            // 先に直すと、折り返しがタグを字数に数えてしまう。
            // 行の間は、ルビの有る無しにかかわらず、ルビが入る分を含めた一定の間（SubtitleBox.Frame）。1 行目の上にもルビの分を取る
            subtitleText.text = SubtitleBox.Frame(Ruby.Expand(shown));
            subtitleText.lineSpacing = 0f;
            subtitleText.alignment = listlessAlignment;
            // 字の枠の高さは行の数と一定の行の間で決まる。字を小さくしたぶん低くなる
            var body = SubtitleBox.BodyEm(rows) * fontSize;
            // 記憶の中の窓は名前を窓の上の札に出すので窓の中に名前の行を取らない
            var head = memory ? MemoryPane.Head : subtitleHead;
            var band = subtitleBand.GetComponent<RectTransform>();
            if (band != null)
            {
                var size = band.sizeDelta;
                // 地の下の余白は SubtitleBottom（オーナー、2026-09-29「下側の余白はもうちょっととってほしい。そのため帯自体をもう少し幅出して」）。
                // 名前の行と字の枠の頭までの寸法（subtitleHead）だけを場面から読み、下の余白は場面に焼かずにここで足す
                size.y = head > 0f ? head + body + SubtitleBottom : subtitlePadding + body;
                band.sizeDelta = size;
                Shape(memory, passing, band);
            }
            if (subtitleHint != null)
            {
                // 送りの印は下の余白の中に置く。最後の行の字にかからない
                var hint = subtitleHint.rectTransform;
                hint.anchoredPosition = new Vector2(hint.anchoredPosition.x, HintBottom);
            }
            // 台詞の行は、地の上の縁から名前の行のぶん下げて置く。
            // 独白でも同じ所に置き、会話と独白が続いても行が跳ねないようにする
            if (head > 0f)
            {
                var line = subtitleText.rectTransform;
                line.anchoredPosition = new Vector2(line.anchoredPosition.x, -head);
                line.sizeDelta = new Vector2(line.sizeDelta.x, body);
            }
        }

        /// <summary>記憶の中の窓で出しているか</summary>
        public bool Memory => memory;

        /// <summary>
        /// 字幕を記憶の中の窓（<see cref="MemoryPane"/>）にする。falseで現実の帯へ戻す。独白も台詞も流れる行も同じ窓に出る。
        /// 場面のHUDは現実の帯で始まる。絵が記憶へ替わる瞬間と現実へ戻る瞬間に演出が呼ぶ。字幕が出ている最中に呼ぶとその場で替わる
        /// </summary>
        public void SetMemory(bool inside)
        {
            if (memory == inside) return;
            memory = inside;
            if (subtitleOn) Show(shownText, shownKind, shownPassing, shownAdvance);
        }

        /// <summary>
        /// 字幕の地の下の余白。字の枠（最後の行の下の端の線）から地の下の縁まで。粗い画面の 17 画素（Dot）。
        /// 最後の行の字の下から地の下の縁まで 19 Dot ほど。
        /// 2026-09-29 にオーナーの「下側の余白はもうちょっと」で 14 Dot から 26 Dot（字の下から 30 Dot ほど）に広げた後、
        /// 「字幕の下側の余白を今の2/3に」で 17 Dot に詰めた
        /// </summary>
        public const float SubtitleBottom = 17f * ChoiceLayout.Dot;

        /// <summary>送りの印の箱の下の縁を、地の下の縁からどれだけ上に置くか。印の字が下の余白の中ほどに来て、最後の行の字にかからない</summary>
        public const float HintBottom = 2f * ChoiceLayout.Dot;

        /// <summary>
        /// 組み立てた字幕の色と位置を覚える。**組み立てた形をそのまま現実の帯の正とする。**
        /// エディタで Awake を通さずに呼ばれたときのために、初めて出すときにも呼ぶ
        /// </summary>
        void Frame()
        {
            if (framed || subtitleBand == null || subtitleText == null) return;
            var shade = subtitleBand.GetComponent<Image>();
            bandColor = shade != null ? shade.color : Color.black;
            bandY = ((RectTransform)subtitleBand.transform).anchoredPosition.y;
            textColor = subtitleText.color;
            if (subtitleName != null)
            {
                nameColor = subtitleName.color;
                nameY = subtitleName.rectTransform.anchoredPosition.y;
            }
            if (subtitleHint != null) hintColor = subtitleHint.color;
            framed = true;
        }

        /// <summary>
        /// 地と字を出し方の形にする。現実は組み立てた黒の帯。流れる行（passing）は帯を薄くする。
        /// 記憶の中（inside）は帯を消して画面の下の縁から離し、緑の枠の窓を敷いて名前を窓の上の札へ上げる
        /// </summary>
        void Shape(bool inside, bool passing, RectTransform band)
        {
            Frame();
            if (!framed) return;
            dressed = inside || passing;
            var shade = subtitleBand.GetComponent<Image>();
            if (shade != null)
            {
                var col = bandColor;
                if (inside) col.a = 0f;
                else if (passing) col.a = passingAlpha;
                shade.color = col;
            }
            Lift(band, inside ? bandY + MemoryPane.Raise : bandY);
            subtitleText.color = inside ? MemoryPane.Ink : textColor;
            if (subtitleHint != null) subtitleHint.color = inside ? MemoryPane.HintInk : hintColor;
            var nameWide = 0f;
            if (subtitleName != null)
            {
                subtitleName.color = inside ? MemoryPane.Green : nameColor;
                Lift(subtitleName.rectTransform, inside ? MemoryPane.TabHigh : nameY);
                if (inside && !string.IsNullOrEmpty(subtitleName.text)) nameWide = subtitleName.preferredWidth;
            }
            if (inside && pane == null) pane = new MemoryPane(band, subtitleText.rectTransform);
            if (pane == null) return;
            pane.Visible = inside;
            if (inside) pane.Lay(band.sizeDelta.y, nameWide, passing);
        }

        /// <summary>rの高さをyにする。同じ高さなら触らない</summary>
        static void Lift(RectTransform r, float y)
        {
            var at = r.anchoredPosition;
            if (at.y != y) r.anchoredPosition = new Vector2(at.x, y);
        }

        /// <summary>地に入る横幅を em で。1 行に入る字数をこれで決める</summary>
        float RoomEm(float scale)
        {
            var size = baseFontSize * scale;
            if (size <= 0f) return 0f;
            return subtitleText.rectTransform.rect.width / size;
        }

        /// <summary>
        /// null で隠す。印は割らずに一行で出す。
        /// 場面 4 の板の案内（`E/(左クリック)　▶ この人の記憶へ潜る　　切断　（↑↓ かホイールで選ぶ）`）は印の枠より長いが、
        /// 割ると印が二段になって読みにくい。真ん中に寄せたまま両脇へはみ出させる
        /// </summary>
        public void SetPrompt(string text)
        {
            PromptLow(false);
            Prompted(text);
        }

        /// <summary>
        /// 案内を字幕の帯のすぐ上まで下げて出す。目の前の人の顔が画面の真ん中に来る所（場面 10）で、字が口に重ならないようにする。
        /// 次に <see cref="SetPrompt"/> を呼ぶと、ふだんの高さへ戻る
        /// </summary>
        public void SetPromptLow(string text)
        {
            PromptLow(true);
            Prompted(text);
        }

        /// <summary>下げた案内の高さ。画面の真ん中から。HUD の単位</summary>
        public const float PromptLowY = -180f;

        float promptY;
        bool promptLowered;

        void PromptLow(bool low)
        {
            if (low == promptLowered || promptText == null) return;
            promptLowered = low;
            var rect = promptText.rectTransform;
            if (low) promptY = rect.anchoredPosition.y;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, low ? PromptLowY : promptY);
        }

        /// <summary>
        /// 流れる行（<see cref="SetPassing"/>）の窓が画面の上で占める四角。画面の割合で左下が 0。記憶の中の窓は、上の縁に載る名の札の高さも入れる。
        /// 流れる行を出していなければ幅も高さも 0。場面 4 のピンは流れる行の窓に重ねない
        /// </summary>
        public Rect PassingBox
        {
            get
            {
                if (!subtitleOn || !shownPassing || hidden || subtitleBand == null) return new Rect();
                var frame = memory && pane != null ? pane.Root : (RectTransform)subtitleBand.transform;
                if (whole == null) whole = frame.GetComponentInParent<Canvas>();
                if (whole == null) return new Rect();
                var root = (RectTransform)whole.rootCanvas.transform;
                var all = root.rect;
                if (all.width <= 0f || all.height <= 0f) return new Rect();
                var inner = frame.rect;
                var tab = memory && pane != null ? MemoryPane.TabHigh : 0f;
                var min = root.InverseTransformPoint(frame.TransformPoint(new Vector3(inner.xMin, inner.yMin)));
                var max = root.InverseTransformPoint(frame.TransformPoint(new Vector3(inner.xMax, inner.yMax + tab)));
                return Rect.MinMaxRect((min.x - all.xMin) / all.width, (min.y - all.yMin) / all.height,
                    (max.x - all.xMin) / all.width, (max.y - all.yMin) / all.height);
            }
        }

        /// <summary>いま出ている案内の字。出ていなければ null。字が画面の上で占める四角を測るのに使う（場面 4 のピンは案内の字に重ねない）</summary>
        public TMP_Text PromptShown { get { return promptOn && !hidden ? promptText : null; } }

        void Prompted(string text)
        {
            promptOn = text != null;
            Sync();
            if (promptText.textWrappingMode != TextWrappingModes.NoWrap) promptText.textWrappingMode = TextWrappingModes.NoWrap;
            promptText.text = text ?? string.Empty;
            PromptShake();
            PlatePlace(text);
        }

        /// <summary>案内の字の縁の影の色と濃さ</summary>
        static readonly Color PromptHalo = Color.black;
        /// <summary>
        /// 案内の字の縁の影のぼかしと太さ（TMP の下敷きの値。0〜1）。字体のアトラスの余白（字の高さの 9%）までしか縁は出せないので、
        /// ぼかさずに余白のほぼ全部を縁に使う。粗い画面で 1.4 画素ほどの縁になる。ぼかしを 0.45、太さを 0.75 にすると縁が薄く、
        /// 白い看板の前で字が読めない
        /// </summary>
        const float PromptHaloSoftness = 0.1f, PromptHaloDilate = 0.9f;

        static Material haloed, haloedFrom;

        /// <summary>
        /// from の写しに字の縁の影（TMP の下敷き）を付けた物。案内は白い字を地なしで景色に重ねるので、明るい物（白い看板、点いた画面）の前では
        /// 字が景色に溶ける。縁を暗くして読めるようにする。作った写しを 1 つ覚えておき、同じマテリアルからなら場面をまたいで使い回す。再生中だけ（シーンのファイルに写しを書き残さない）
        /// </summary>
        static Material Haloed(Material from)
        {
            if (from == null) return null;
            if (haloed != null && haloedFrom == from) return haloed;
            haloedFrom = from;
            haloed = TextUnderlay.Copy(from, from.name + " PromptHalo", PromptHalo, PromptHaloSoftness, PromptHaloDilate, 0f, true);
            return haloed;
        }

        /// <summary>案内の字の後ろに敷く帯の濃さ</summary>
        const float PromptPlateDepth = 0.62f;
        /// <summary>帯が字の左右と上下に取る余白。HUD の単位</summary>
        const float PromptPlatePadX = 22f, PromptPlatePadY = 5f;

        Image promptPlate;
        bool promptPlateOn;
        string promptPlateFor;

        /// <summary>
        /// 案内の字の後ろに暗い帯を敷くか。案内の字を読み比べて選ぶ所（場面 2 の卓のチップの札）で、字が後ろに並ぶ物に紛れないようにする。
        /// 帯は案内が出ている間だけ出て、字の幅に合わせ、字と一緒に動く（<see cref="RefusePrompt"/> の震えも）。
        /// 再生中に作り、シーンのファイルには入れない
        /// </summary>
        public void SetPromptPlate(bool on)
        {
            promptPlateOn = on;
            if (on && promptPlate == null && promptText != null) promptPlate = MakePromptPlate();
            Sync();
            PlatePlace(promptOn ? promptText.text : null);
        }

        /// <summary>帯を案内の字のすぐ後ろ（一つ前の兄弟）に作る</summary>
        Image MakePromptPlate()
        {
            var text = promptText.rectTransform;
            var image = ChoiceView.Solid(text.parent, "PromptPlate", new Color(0f, 0f, 0f, PromptPlateDepth));
            image.gameObject.hideFlags = HideFlags.DontSave;
            image.transform.SetSiblingIndex(text.GetSiblingIndex());
            var rect = image.rectTransform;
            rect.anchorMin = text.anchorMin;
            rect.anchorMax = text.anchorMax;
            rect.pivot = text.pivot;
            image.gameObject.SetActive(false);
            return image;
        }

        /// <summary>帯を案内の字 text の幅と今の位置に合わせる。幅を測るのは字が変わった時だけ</summary>
        void PlatePlace(string text)
        {
            if (promptPlate == null || !promptPlateOn || string.IsNullOrEmpty(text)) return;
            var from = promptText.rectTransform;
            var rect = promptPlate.rectTransform;
            rect.anchoredPosition = from.anchoredPosition;
            if (text == promptPlateFor) return;
            promptPlateFor = text;
            rect.sizeDelta = new Vector2(promptText.GetPreferredValues(text).x + PromptPlatePadX * 2f, from.sizeDelta.y + PromptPlatePadY * 2f);
        }

        float promptRefused = -1f;
        float promptX;

        /// <summary>
        /// 出ている案内の字を左右に二度震わせて戻す。押した操作が通らない事を、文を出さずに手応えで見せる
        /// （リストの空いた名の欄と同じ震え。<see cref="ListView.RefuseOffset"/>）。字は出したままなので、読み比べられる
        /// </summary>
        public void RefusePrompt()
        {
            if (promptRefused < 0f) promptX = promptText.rectTransform.anchoredPosition.x;
            promptRefused = Time.time;
        }

        /// <summary>案内の字を震えの分だけ横へずらす。案内は毎フレーム入れ直されるので、そこから呼ぶ</summary>
        void PromptShake()
        {
            if (promptRefused < 0f) return;
            var rect = promptText.rectTransform;
            var t = Time.time - promptRefused;
            if (t >= ListView.RefuseSeconds) promptRefused = -1f;
            rect.anchoredPosition = new Vector2(promptX + (promptRefused < 0f ? 0f : ListView.RefuseOffset(t)), rect.anchoredPosition.y);
        }

        /// <summary>null で隠す</summary>
        public void SetCenter(string text)
        {
            centerOn = text != null;
            Sync();
            centerText.text = Ruby.Expand(text ?? string.Empty);
        }

        /// <summary>いまの黒い層の濃さ。層が繋がっていなければ 0。暗転に合わせて音を絞る演出が読む</summary>
        public float Fade => fadeLayer != null ? fadeLayer.color.a : 0f;

        /// <summary>黒い層の濃さ。0 で透明、1 で真っ黒</summary>
        public void SetFade(float alpha)
        {
            Cover(fadeLayer);
            SetAlpha(fadeLayer, alpha);
        }

        /// <summary>seconds 秒かけて黒い層の濃さを変える</summary>
        public IEnumerator FadeTo(float alpha, float seconds)
        {
            Cover(fadeLayer);
            return Ramp(fadeLayer, alpha, seconds);
        }

        /// <summary>seconds 秒かけて黒い幕の濃さを変える。切り替えずに明けたいときに使う</summary>
        public IEnumerator CurtainTo(float alpha, float seconds)
        {
            return Ramp(curtainLayer, alpha, seconds);
        }

        static IEnumerator Ramp(Image layer, float alpha, float seconds)
        {
            if (layer == null || seconds <= 0f)
            {
                SetAlpha(layer, alpha);
                yield break;
            }
            var from = layer.color.a;
            for (var t = 0f; t < seconds; t += Time.deltaTime)
            {
                SetAlpha(layer, Mathf.Lerp(from, alpha, t / seconds));
                yield return null;
            }
            SetAlpha(layer, alpha);
        }

        /// <summary>
        /// 黒い幕。true で画面を覆い、false で消す。動きは付けず、そのまま切り替える。
        /// 濃さもここで戻すので、CurtainTo で薄くした後に覆い直しても透けない
        /// </summary>
        public void SetCurtain(bool covered)
        {
            if (curtainLayer == null) return;
            Cover(curtainLayer);
            SetAlpha(curtainLayer, covered ? 1f : 0f);
        }

        // ---- 場面 4 の渡ると切断（設計書 2026-12-14 の 3.2 節の 10） ----------------------

        /// <summary>角の白い膜の、組み立てで決めた角の濃さ。初めて <see cref="HazeBoost"/> を呼んだ時に覚える</summary>
        float hazeDepth = -1f;

        /// <summary>
        /// 角の白い膜を濃くする。boost は組み立てで決めた角の濃さに足す割合（0 で元のまま、1 で倍）。
        /// 記憶から記憶へ渡る瞬間に一度だけ濃くして戻す（DiveDirector）
        /// </summary>
        public void HazeBoost(float boost)
        {
            if (hazeLayer == null) return;
            if (hazeDepth < 0f) hazeDepth = hazeLayer.Depth;
            hazeLayer.Depth = Mathf.Clamp01(hazeDepth * (1f + Mathf.Max(0f, boost)));
        }

        /// <summary>
        /// 最後のこま shot を、真ん中に縦の筋を入れてから左右の二枚に割り、seconds 秒で画面の外へ開く。割れ目の奥は黒。
        /// 終わった後も黒を残す（次の場面を読むまで）。shot が無ければ初めから黒。
        /// above はこの HUD の中の物で、割れるこまと黒の上に残す
        /// </summary>
        public IEnumerator Tear(Texture shot, float seconds, Transform above = null)
        {
            var root = new GameObject("Tear", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(transform, false);
            Stretch(root, 0f);
            root.SetAsLastSibling();
            // above を入れている HUD の直下の物ごと、黒の上へ出す
            while (above != null && above.parent != transform) above = above.parent;
            if (above != null) above.SetAsLastSibling();
            var black = new GameObject("Black", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            black.rectTransform.SetParent(root, false);
            Stretch(black.rectTransform, Overscan);
            black.color = Color.black;
            black.raycastTarget = false;
            var halves = new RawImage[2];
            for (var i = 0; i < 2; i++)
            {
                var half = new GameObject(i == 0 ? "Left" : "Right", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                var rt = half.rectTransform;
                rt.SetParent(root, false);
                rt.anchorMin = new Vector2(i * 0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f + i * 0.5f, 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                half.texture = shot;
                half.uvRect = new Rect(i * 0.5f, 0f, 0.5f, 1f);
                half.color = shot != null ? Color.white : Color.black;
                half.raycastTarget = false;
                halves[i] = half;
            }
            // 縦の筋。割れ始める前の一瞬だけ、真ん中に白く光る
            var seam = new GameObject("Seam", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            seam.rectTransform.SetParent(root, false);
            seam.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            seam.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            seam.rectTransform.sizeDelta = new Vector2(TearSeam, 0f);
            seam.color = new Color(0.85f, 1f, 0.9f, 0.9f);
            seam.raycastTarget = false;
            var width = root.rect.width + Overscan * 2f;
            var lead = Mathf.Min(TearLead, seconds * 0.3f);
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                var open = t < lead ? 0f : Mathf.SmoothStep(0f, 1f, (t - lead) / Mathf.Max(1e-3f, seconds - lead));
                // 開くほど筋は黒い割れ目に呑まれる
                seam.color = new Color(0.85f, 1f, 0.9f, 0.9f * (1f - open));
                halves[0].rectTransform.anchoredPosition = new Vector2(-open * width * 0.5f, 0f);
                halves[1].rectTransform.anchoredPosition = new Vector2(open * width * 0.5f, 0f);
                yield return null;
            }
            halves[0].gameObject.SetActive(false);
            halves[1].gameObject.SetActive(false);
            seam.gameObject.SetActive(false);
        }

        /// <summary>
        /// いまの画面を撮って、そのこまを左右に割る（<see cref="Tear"/>）。場面 4 の「切断」。
        /// above はこまに入れない字。撮るフレームだけ見えなくして、割れるこまと黒の上に残す（場面 4 の右上の字。端末の字なので記憶の絵と一緒には割れない）。
        /// こまはフレームの終わりに撮る。<see cref="ShotWait"/> 秒待っても撮れない実行（画面を描かない実行）では、初めから黒にして先へ進む
        /// </summary>
        public IEnumerator TearScreen(float seconds, TMP_Text above = null)
        {
            var ink = above != null ? above.alpha : 1f;
            if (above != null) above.alpha = 0f;
            lastShot = null;
            shooting = true;
            StartCoroutine(Shoot());
            for (var waited = 0f; shooting && waited < ShotWait; waited += Time.unscaledDeltaTime) yield return null;
            if (shooting) Debug.LogWarning("HudView: 最後のこまを撮れなかった。黒で代える", this);
            shooting = false;
            if (above != null) above.alpha = ink;
            var torn = lastShot;
            lastShot = null;
            yield return Tear(torn, seconds, above != null ? above.transform : null);
            // 割れきったこまはもう映らない
            if (torn != null) Destroy(torn);
        }

        /// <summary>最後のこまを待つ秒の上限</summary>
        const float ShotWait = 0.25f;
        /// <summary>撮った最後のこま。撮れなければ null</summary>
        Texture2D lastShot;
        /// <summary>最後のこまを撮り終えるのを待っているか</summary>
        bool shooting;

        /// <summary>フレームの終わりに画面を撮って <see cref="lastShot"/> へ入れる。待つのをやめた後に来た時は撮らない</summary>
        IEnumerator Shoot()
        {
            yield return new WaitForEndOfFrame();
            if (!shooting) yield break;
            try { lastShot = ScreenCapture.CaptureScreenshotAsTexture(); }
            catch (System.Exception e) { Debug.LogWarning("HudView: 最後のこまを撮れなかった。黒で代える " + e.Message, this); }
            shooting = false;
        }

        /// <summary>裂ける前に縦の筋だけが見える秒</summary>
        const float TearLead = 0.08f;
        /// <summary>縦の筋の太さ。基準 1280×720 の px</summary>
        const float TearSeam = 6f;

        internal static void Stretch(RectTransform rt, float overscan)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-overscan, -overscan);
            rt.offsetMax = new Vector2(overscan, overscan);
        }

        static void SetAlpha(Image layer, float alpha)
        {
            if (layer == null) return;
            var color = layer.color;
            color.a = alpha;
            layer.color = color;
            layer.gameObject.SetActive(alpha > 0f);
        }
    }
}
