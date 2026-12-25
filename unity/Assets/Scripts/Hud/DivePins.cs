using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// 場面 4 の記憶の中で、次に話す所と潜れる人に立てるピン。形は場面 6 の見る所のピン（<see cref="SightPins"/>）と同じで、色は端末の緑。
    ///
    /// 次に話す所（相手の頭の上か、歩いて行く先）のピンは大きく、上下に揺れる。画面の外にある時も、その向きの画面の端に先を外へ向けて出す。
    /// 相手が歩いてくる途中でまだ話せない間は、薄くして揺らさない。
    /// 潜れる人のピンは小さく、揺れない。会話が残っている間は薄い。画面の端に出すのは、次に話す所が無くて、画面の内にピンが1本も無い時だけ。
    /// 端に出すピンは、右上の行の字には掛けない。出ている板に重なるピンは出さない。
    /// HUD に描くので、壁の向こうの人や階の違う行き先にも立つ。実行時に作り、シーンのファイルには入れない
    /// </summary>
    public sealed class DivePins : MonoBehaviour
    {
        /// <summary>ピンを立てる所ひとつ</summary>
        public struct Spot
        {
            /// <summary>ピンの先が指す所。ワールド</summary>
            public Vector3 at;
            /// <summary>次に話す所か。そうでなければ潜れる人</summary>
            public bool lead;
            /// <summary>薄くして、揺らさない。まだ話せない次の相手（歩いてくる途中）と、会話が残っている間の潜れる人</summary>
            public bool faint;
        }

        /// <summary>ピンの色。端末の緑（記憶の中の台詞の窓の枠と同じ）</summary>
        public static readonly Color Ink = new Color32(110, 214, 132, 240);
        /// <summary>縁と頭の穴の色。台詞の窓の地と同じ暗い緑</summary>
        public static readonly Color Dark = new Color32(6, 40, 34, 240);
        /// <summary>潜れる人のピンの大きさ。次に話す所のピンを 1 として</summary>
        public const float Small = 0.7f;
        /// <summary>薄いピンの濃さ</summary>
        public const float Faint = 0.45f;
        /// <summary>端に出すピンを右上の行の字から離す幅。画面の幅・高さに対する割合</summary>
        public static readonly Vector2 Clear = new Vector2(0.03f, 0.05f);
        /// <summary>ピンの絵が、先の指す所から左右と上へ占める幅。画面の幅・高さに対する割合（幅の半分と、浮かせる分と揺れを含めた高さ）</summary>
        public static readonly Vector2 Body = new Vector2(14f / 1280f, 64f / 720f);

        static Texture2D shape;
        readonly List<RawImage> pins = new List<RawImage>();

        /// <summary>HUD の下に作る</summary>
        public static DivePins Make(Transform hud)
        {
            return SightPins.Layer(hud, "DivePins").gameObject.AddComponent<DivePins>();
        }

        /// <summary>
        /// 画面の外にある所のピンを、画面の端に出すか。次に話す所はいつも出す。
        /// 潜れる人は、次に話す所が無くて、画面の内にピンが1本も無い時だけ出す。端が潜れる人の数だけ埋まらない
        /// </summary>
        public static bool Rims(bool lead, bool anyLead, bool anyWithin)
        {
            return lead || (!anyLead && !anyWithin);
        }

        /// <summary>
        /// 画面の端に出すピンの所 at（真ん中が 0、端が ±1）が keepOff（画面の割合。左下が 0）に掛かるなら、その下へ下げる。
        /// keepOff は右上の行の字の四角で、<see cref="Clear"/> だけ広げて見る。幅か高さが 0 なら何もしない
        /// </summary>
        public static Vector2 Lower(Vector2 at, Rect keepOff)
        {
            if (keepOff.width <= 0f || keepOff.height <= 0f) return at;
            var x = at.x * 0.5f + 0.5f;
            var y = at.y * 0.5f + 0.5f;
            if (x < keepOff.xMin - Clear.x || x > keepOff.xMax + Clear.x || y < keepOff.yMin - Clear.y || y > keepOff.yMax + Clear.y) return at;
            return new Vector2(at.x, (keepOff.yMin - Clear.y) * 2f - 1f);
        }

        /// <summary>
        /// ピンの所 at（真ん中が 0、端が ±1）に立てたピンの絵が、板の四角 board（画面の割合）に重なるか。
        /// 板の字の上にピンが載ると、板の一部に見える。ピンの絵は先の指す所から上へ伸びるので、板のすぐ下に立つピンも重なる
        /// </summary>
        public static bool Covered(Vector2 at, Rect board)
        {
            if (board.width <= 0f || board.height <= 0f) return false;
            var x = at.x * 0.5f + 0.5f;
            var y = at.y * 0.5f + 0.5f;
            return x >= board.xMin - Body.x && x <= board.xMax + Body.x && y >= board.yMin - Body.y && y <= board.yMax;
        }

        /// <summary>
        /// spots の所にピンを出す。前に出していて今は無い所のピンは消す。
        /// keepOff は右上の行の字の四角（<see cref="Lower"/>）、board は出ている板の四角（<see cref="Covered"/>）。どちらも無ければ幅 0 の四角
        /// </summary>
        public void Show(Camera lens, IList<Spot> spots, Rect keepOff, Rect board)
        {
            if (lens == null || spots == null) { Hide(); return; }
            if (shape == null) shape = SightPins.Draw("DivePin", Ink, Dark);
            while (pins.Count < spots.Count) pins.Add(SightPins.Pin(transform, shape));
            var turn = Quaternion.Inverse(lens.transform.rotation);
            var eye = lens.transform.position;
            var anyLead = false;
            var anyWithin = false;
            for (var i = 0; i < spots.Count; i++)
            {
                anyLead |= spots[i].lead;
                anyWithin |= SightPins.Within(turn * (spots[i].at - eye), lens.fieldOfView, lens.aspect);
            }
            for (var i = 0; i < pins.Count; i++)
            {
                var spot = i < spots.Count ? spots[i] : new Spot();
                var local = turn * (spot.at - eye);
                var within = i < spots.Count && SightPins.Within(local, lens.fieldOfView, lens.aspect);
                var on = i < spots.Count && (within || Rims(spot.lead, anyLead, anyWithin));
                var tip = Vector2.down;
                var at = Vector2.zero;
                if (on)
                {
                    at = SightPins.Place(local, lens.fieldOfView, lens.aspect, out tip);
                    if (!within) at = Lower(at, keepOff);
                    on = !Covered(at, board);
                }
                pins[i].enabled = on;
                if (!on) continue;
                var bob = spot.lead && !spot.faint ? SightPins.Bob * (1f + Mathf.Sin(Time.time * SightPins.BobSpeed)) : 0f;
                var rect = pins[i].rectTransform;
                rect.sizeDelta = SightPins.Size * (spot.lead ? 1f : Small);
                SightPins.Stand(rect, at, tip, SightPins.Lift + bob);
                pins[i].color = new Color(1f, 1f, 1f, spot.faint ? Faint : 1f);
            }
        }

        public void Hide()
        {
            foreach (var p in pins) if (p != null) p.enabled = false;
        }
    }
}
