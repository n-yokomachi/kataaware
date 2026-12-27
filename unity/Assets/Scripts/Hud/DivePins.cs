using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// 場面 4 の記憶の中で、次に話す所と潜れる人に立てるピン。形は場面 6 の見る所のピン（<see cref="SightPins"/>）と同じで、色は端末の緑。
    ///
    /// 次に話す所（相手の頭の上か、歩いて行く先）のピンは大きく、上下に揺れる。画面の外にある時も、その向きの画面の端に先を外へ向けて出す。
    /// 後ろにある時は左右の近い方の端に出て、回る向きを指す（<see cref="SightPins.Seen"/>）。
    /// 相手が歩いてくる途中でまだ話せない間は、薄くして揺らさない。
    /// 潜れる人のピンは小さく、揺れない。会話が残っている間は薄い。画面の端に出すのは、次に話す所が無くて、画面の内にピンが1本も無い時だけ。
    /// 照合の進む人（<see cref="Spot.pull"/>）のピンだけは大きく、揺れないまま、画面の外にある時も端に出す。
    /// 端に出すピンは、右上の行の字には掛けない。出ている板と案内の字と流れる行の窓に重なるピンは、潜れる人のピンなら出さない。
    /// 次に話す所のピンは消さずに、板と字と窓の上へ上げる。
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
            /// <summary>潜れる人のうち、照合の進む人（<see cref="DiveChain.Toward"/>）。次に話す所と同じ大きさで、画面の外にある時も端に出す</summary>
            public bool pull;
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
        /// <summary>ピンの絵の長さ。先の指す所から、浮かせる分と揺れを含めて絵の端まで。Dot</summary>
        public static readonly float Tall = SightPins.Size.y + SightPins.Lift + 2f * SightPins.Bob;
        /// <summary>上げたピンの先を、板や案内の字の上の縁から離す幅。画面の高さに対する割合</summary>
        public const float Gap = 0.005f;
        /// <summary>HUD の基準の大きさ。Dot</summary>
        static readonly Vector2 Dots = new Vector2(1280f, 720f);

        /// <summary>
        /// 流れる行の窓が画面の上で占める四角（<see cref="HudView.PassingBox"/>）。画面の割合。出ていなければ幅 0 の四角。<see cref="Show"/> の前に入れる。
        /// 窓に重なるピンは、潜れる人のピンなら出さず、次に話す所のピンなら窓の上へ上げる
        /// </summary>
        public Rect Band { get; set; }

        static Texture2D shape;
        readonly List<RawImage> pins = new List<RawImage>();
        /// <summary>ピンごとの、目から見た向き（<see cref="SightPins.Seen"/>）と、後ろにある所のピンを出した側</summary>
        Vector3[] seen = new Vector3[0];
        float[] sides = new float[0];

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
        /// ピンの所 at（真ん中が 0、端が ±1）に、先を tip へ向けて立てたピンの絵が、板や案内の字の四角 board（画面の割合）に重なるか。
        /// 板の字の上にピンが載ると、板の一部に見える。案内の字の上に載ると、どちらも読めない。ピンの絵は先の指す所から tip の逆へ伸びる。
        /// 画面の内のピンは上へ伸びるので、板のすぐ下に立つピンも重なる。端のピンは画面の内へ伸びる
        /// </summary>
        public static bool Covered(Vector2 at, Vector2 tip, Rect board)
        {
            if (board.width <= 0f || board.height <= 0f) return false;
            var foot = at * 0.5f + new Vector2(0.5f, 0.5f);
            var head = foot - new Vector2(tip.x * Tall / Dots.x, tip.y * Tall / Dots.y);
            var half = SightPins.Size.x * 0.5f;
            var pad = new Vector2(Mathf.Abs(tip.y) * half / Dots.x, Mathf.Abs(tip.x) * half / Dots.y);
            var min = Vector2.Min(foot, head) - pad;
            var max = Vector2.Max(foot, head) + pad;
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y).Overlaps(board);
        }

        /// <summary>
        /// 画面の内に立つピンの所 at（真ん中が 0、端が ±1）の絵が四角 box（画面の割合）に重なるなら、先が box の上の縁のすぐ上に来る所まで上げる。
        /// 上げると絵が画面の上へはみ出す時は、元の所のまま。幅か高さが 0 なら何もしない
        /// </summary>
        public static Vector2 Raise(Vector2 at, Rect box)
        {
            return Raise(at, Vector2.down, box);
        }

        /// <summary>
        /// ピンの所 at に先を tip へ向けて立てた絵が四角 box に重なるなら、絵の下の端が box の上の縁のすぐ上に来る所まで上げる。
        /// 画面の端に出すピンは先が外を向き、絵は画面の内へ伸びる。先が下を向くピンは先が、横を向くピンは絵の幅の下の端が、box の上の縁に来る
        /// </summary>
        public static Vector2 Raise(Vector2 at, Vector2 tip, Rect box)
        {
            if (!Covered(at, tip, box)) return at;
            var pad = Mathf.Abs(tip.x) * SightPins.Size.x * 0.5f / Dots.y;
            // 先の指す所から絵の端までの高さ。先が下を向くピンの絵は上へ伸びるので負
            var reach = tip.y * Tall / Dots.y;
            var foot = box.yMax + Gap + pad + Mathf.Max(0f, reach);
            return foot + pad + Mathf.Max(0f, -reach) > 1f ? at : new Vector2(at.x, foot * 2f - 1f);
        }

        /// <summary>
        /// 目から見た向き local にあるピンを出すなら、画面の上の所 at と先の向き tip を返す。
        /// 出さないのは、画面の外にあって端に出さないピン（rims が false）と、出ている板か案内の字か流れる行の窓 band に重なる潜れる人のピン（<see cref="Covered"/>）。
        /// 次に話す所のピン（lead）は消さない。消すと、次に話す所を指す物が画面から無くなる。画面の内なら板と字の上へ上げる（<see cref="Raise"/>）。
        /// 流れる行の窓に重なる時は、画面の下の端に出すピンも窓の上へ上げる。上げた先は案内の字と板の高さなので、画面の内のピンと同じにその上へ上げる
        /// </summary>
        static bool Where(Camera lens, Vector3 local, bool lead, bool rims, Rect keepOff, Rect board, Rect prompt, Rect band, out Vector2 at, out Vector2 tip)
        {
            at = Vector2.zero;
            tip = Vector2.down;
            var within = SightPins.Within(local, lens.fieldOfView, lens.aspect);
            if (!within && !rims) return false;
            at = SightPins.Place(local, lens.fieldOfView, lens.aspect, out tip);
            if (!within) at = Lower(at, keepOff);
            if (!lead) return !Covered(at, tip, board) && !Covered(at, tip, prompt) && !Covered(at, tip, band);
            // 窓は画面のいちばん下にあるので先に外す。その後は上へしか動かさない
            var low = at.y;
            at = Raise(at, tip, band);
            // 字の上へ上げた所が板に掛かれば板の上へ、板の上へ上げた所が字に掛かれば字の上へ。上へしか動かさないので3回で両方から外れる
            if (within || at.y > low) at = Raise(Raise(Raise(at, tip, prompt), tip, board), tip, prompt);
            return true;
        }

        /// <summary>
        /// spots の所にピンを出す。前に出していて今は無い所のピンは消す。
        /// keepOff は右上の行の字の四角（<see cref="Lower"/>）、board と prompt は出ている板と案内の字の四角（<see cref="Covered"/>）。無ければ幅 0 の四角。
        /// 流れる行の窓の四角は <see cref="Band"/> から読む
        /// </summary>
        public void Show(Camera lens, IList<Spot> spots, Rect keepOff, Rect board, Rect prompt)
        {
            if (lens == null || spots == null) { Hide(); return; }
            if (shape == null) shape = SightPins.Draw("DivePin", Ink, Dark);
            while (pins.Count < spots.Count) pins.Add(SightPins.Pin(transform, shape));
            if (seen.Length < spots.Count)
            {
                System.Array.Resize(ref seen, spots.Count);
                System.Array.Resize(ref sides, spots.Count);
            }
            var turn = lens.transform.rotation;
            var eye = lens.transform.position;
            var anyLead = false;
            var anyWithin = false;
            for (var i = 0; i < spots.Count; i++)
            {
                seen[i] = SightPins.Seen(turn, spots[i].at - eye, ref sides[i]);
                anyLead |= spots[i].lead || spots[i].pull;
                anyWithin |= SightPins.Within(seen[i], lens.fieldOfView, lens.aspect);
            }
            for (var i = 0; i < pins.Count; i++)
            {
                var at = Vector2.zero;
                var tip = Vector2.down;
                var on = i < spots.Count && Where(lens, seen[i], spots[i].lead || spots[i].pull, Rims(spots[i].lead || spots[i].pull, anyLead, anyWithin), keepOff, board, prompt, Band, out at, out tip);
                pins[i].enabled = on;
                if (!on) continue;
                var spot = spots[i];
                var bob = spot.lead && !spot.faint ? SightPins.Bob * (1f + Mathf.Sin(Time.time * SightPins.BobSpeed)) : 0f;
                var rect = pins[i].rectTransform;
                rect.sizeDelta = SightPins.Size * (spot.lead || spot.pull ? 1f : Small);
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
