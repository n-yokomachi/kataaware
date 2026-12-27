using UnityEngine;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// 記憶の中にいる間の台詞の窓。画面の端から離した四角い窓。暗い緑の地に細い横線を重ねて端末の緑の枠で囲む。
    /// 話した人の名は窓の左上に付く札に入れる。独白では札を出さない。
    /// 現実の字幕（画面の下から上へ薄れる黒の帯）と一目で見分けるための形。緑は場面4と場面6の右上の行と同じ端末の色。
    ///
    /// **見た目はここで組む。** シーンにもプレハブにも置かない。<see cref="HudView.SetMemory"/> で初めて記憶の中の窓にした時に字幕の地の中へ作る。
    /// 台詞の字の桁は現実の帯と同じ幅のまま使う。原稿の改行が現実と同じ位置で折れる
    /// </summary>
    public sealed class MemoryPane
    {
        public const string RootName = "MemoryPane";

        /// <summary>窓の下の縁を画面の下の縁から離す高さ</summary>
        public const float Raise = 14f * ChoiceLayout.Dot;
        /// <summary>窓の左右の縁を台詞の字の桁から外へ離す幅</summary>
        public const float PadX = 16f * ChoiceLayout.Dot;
        /// <summary>
        /// 窓の上の縁から台詞の字の枠の頭まで。字の枠は1行目の上にルビの高さを含む（<see cref="SubtitleBox.TopEm"/>）。
        /// 1行目の字の上の空きが最後の行の字の下の空きとほぼ同じになる
        /// </summary>
        public const float Head = 7f * ChoiceLayout.Dot;
        /// <summary>名の札の高さ。窓の上の縁から上へ出る</summary>
        public const float TabHigh = 17f * ChoiceLayout.Dot;
        /// <summary>名の札の中で名の左右に取る余白</summary>
        public const float TabPad = 8f * ChoiceLayout.Dot;
        /// <summary>横線の繰り返しの高さ。1 Dotの線と2 Dotの隙間</summary>
        public const float ScanPitch = 3f * ChoiceLayout.Dot;
        /// <summary>Eで送る行の地の濃さと流れる行の地の濃さ。流れる行は薄くする</summary>
        const float GroundDepth = 0.84f, PassingDepth = 0.46f;
        const float Line = ChoiceView.Line;

        /// <summary>端末の緑。枠と名の字</summary>
        public static readonly Color Green = ImplantConsole.Rgb(110, 214, 132, 1f);
        /// <summary>台詞の字。薄い緑がかった白</summary>
        public static readonly Color Ink = ImplantConsole.Rgb(214, 255, 226, 1f);
        /// <summary>送りの印の字</summary>
        public static readonly Color HintInk = ImplantConsole.Tint(ImplantConsole.Rgb(110, 214, 132, 0.75f));
        static readonly Color Ground = ImplantConsole.Veil(ImplantConsole.Rgb(6, 40, 34, GroundDepth));
        static readonly Color PassingGround = ImplantConsole.Veil(ImplantConsole.Rgb(6, 40, 34, PassingDepth));
        static readonly Color PassingEdge = ImplantConsole.Tint(ImplantConsole.Rgb(110, 214, 132, 0.5f));
        static readonly Color Scan = ImplantConsole.Tint(ImplantConsole.Rgb(110, 214, 132, 0.07f));

        static Texture2D scanTexture;

        readonly RectTransform root;
        readonly RectTransform tab;
        readonly RectTransform topLeft;
        readonly RectTransform topRight;
        readonly RawImage scan;
        readonly Image[] grounds;
        readonly Image[] edges;

        public bool Visible
        {
            set { root.gameObject.SetActive(value); }
        }

        /// <summary>窓の枠。左右は台詞の字の桁から <see cref="PadX"/> だけ外、上下は字幕の地いっぱい。名の札はこの上の縁の上に <see cref="TabHigh"/> だけ載る</summary>
        public RectTransform Root { get { return root; } }

        /// <summary>名の札の幅。名の字の幅nameWideの左右に余白を取る。名が無ければ0</summary>
        public static float TabWide(float nameWide)
        {
            return nameWide > 0f ? nameWide + TabPad * 2f : 0f;
        }

        /// <summary>高さhighの窓に横線を繰り返す数</summary>
        public static float Scans(float high)
        {
            return Mathf.Max(0f, high) / ScanPitch;
        }

        /// <summary>
        /// 字幕の地bandの中へ窓を組む。左右はcolumn（台詞の字の枠）の桁から<see cref="PadX"/>だけ外へ広げる。上下はbandいっぱいに張る。
        /// 並びの先頭に入れるので字は窓の上に出る。再生していない時に作った物はシーンに保存しない
        /// </summary>
        public MemoryPane(RectTransform band, RectTransform column)
        {
            // エディタでスクリプトを読み直すと前に作った窓だけが残る。重ねて作らない
            var stale = band.Find(RootName);
            if (stale != null) Object.DestroyImmediate(stale.gameObject);
            root = ChoiceView.Rect(band, RootName);
            root.SetAsFirstSibling();
            root.anchorMin = new Vector2(column.anchorMin.x, 0f);
            root.anchorMax = new Vector2(column.anchorMax.x, 1f);
            root.offsetMin = new Vector2(column.offsetMin.x - PadX, 0f);
            root.offsetMax = new Vector2(column.offsetMax.x + PadX, 0f);

            var ground = ChoiceView.Solid(root, "Ground", Ground);
            ChoiceView.Stretch(ground.rectTransform);
            scan = Scanlines(root);
            var bottom = Across(root, "Bottom", 0f);
            var left = Upright(root, "Left", 0f, Line);
            var right = Upright(root, "Right", 1f, Line);
            // 上の線は名の札の所で切る。札の左までと札の右からの2本に分ける
            var topLeftLine = Across(root, "TopLeft", 1f);
            topLeft = topLeftLine.rectTransform;
            topLeft.anchorMax = new Vector2(0f, 1f);
            var topRightLine = Across(root, "TopRight", 1f);
            topRight = topRightLine.rectTransform;

            // 札は窓の上の縁の上に載る。左の縁を名の字から余白の分だけ外へ取る
            tab = ChoiceView.Rect(root, "Tab");
            tab.anchorMin = tab.anchorMax = new Vector2(0f, 1f);
            tab.pivot = Vector2.zero;
            tab.anchoredPosition = new Vector2(PadX - TabPad, 0f);
            var tabGround = ChoiceView.Solid(tab, "Ground", Ground);
            ChoiceView.Stretch(tabGround.rectTransform);
            var tabTop = Across(tab, "Top", 1f);
            var tabLeft = Upright(tab, "Left", 0f, 0f);
            var tabRight = Upright(tab, "Right", 1f, 0f);

            grounds = new[] { ground, tabGround };
            edges = new[] { bottom, left, right, topLeftLine, topRightLine, tabTop, tabLeft, tabRight };
            if (!Application.isPlaying)
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave;
        }

        /// <summary>
        /// 窓を今の字幕に合わせる。highは窓の高さ。nameWideは名の字の幅（独白は0で札を出さない）。
        /// passingは流れる行。地と枠を薄くしてEで送る行と見分ける
        /// </summary>
        public void Lay(float high, float nameWide, bool passing)
        {
            var wide = TabWide(nameWide);
            var named = wide > 0f;
            tab.gameObject.SetActive(named);
            tab.sizeDelta = new Vector2(wide, TabHigh);
            // 札の縦の線の下の端に窓の上の線の端が付く
            var from = tab.anchoredPosition.x;
            topLeft.offsetMin = new Vector2(0f, -Line);
            topLeft.offsetMax = new Vector2(named ? from + Line : 0f, 0f);
            topRight.offsetMin = new Vector2(named ? from + wide - Line : 0f, -Line);
            topRight.offsetMax = Vector2.zero;
            // 横線は枠の線の内側に貼ってある
            scan.uvRect = new Rect(0f, 0f, 1f, Scans(high - Line * 2f));
            var ground = passing ? PassingGround : Ground;
            var edge = passing ? PassingEdge : Green;
            for (var i = 0; i < grounds.Length; i++) grounds[i].color = ground;
            for (var i = 0; i < edges.Length; i++) edges[i].color = edge;
        }

        /// <summary>横の線。edgeが1なら上の縁。0なら下の縁。左右いっぱいに引く</summary>
        static Image Across(RectTransform parent, string name, float edge)
        {
            var line = ChoiceView.Solid(parent, name, Green);
            var r = line.rectTransform;
            r.anchorMin = new Vector2(0f, edge);
            r.anchorMax = new Vector2(1f, edge);
            r.pivot = new Vector2(0.5f, edge);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(0f, Line);
            return line;
        }

        /// <summary>縦の線。sideが0なら左の縁。1なら右の縁。上は横の線の太さだけ短くして下はbelowだけ短くする。横の線とは重ねない</summary>
        static Image Upright(RectTransform parent, string name, float side, float below)
        {
            var line = ChoiceView.Solid(parent, name, Green);
            var r = line.rectTransform;
            r.anchorMin = new Vector2(side, 0f);
            r.anchorMax = new Vector2(side, 1f);
            r.offsetMin = new Vector2(side > 0f ? -Line : 0f, below);
            r.offsetMax = new Vector2(side > 0f ? 0f : Line, -Line);
            return line;
        }

        /// <summary>細い横線。1本の絵を縦に繰り返して貼る。繰り返す数は<see cref="Lay"/>が窓の高さから決める</summary>
        static RawImage Scanlines(RectTransform parent)
        {
            if (scanTexture == null)
            {
                scanTexture = new Texture2D(1, 3, TextureFormat.RGBA32, false)
                {
                    name = "MemoryScan", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat
                };
                scanTexture.SetPixels(new[] { ImplantConsole.Clear, ImplantConsole.Clear, Scan });
                scanTexture.Apply();
            }
            var r = ChoiceView.Rect(parent, "Scan");
            var raw = r.gameObject.AddComponent<RawImage>();
            raw.texture = scanTexture;
            raw.raycastTarget = false;
            ChoiceView.Stretch(r);
            r.offsetMin = new Vector2(Line, Line);
            r.offsetMax = new Vector2(-Line, -Line);
            return raw;
        }
    }
}
