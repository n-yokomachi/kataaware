using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 押している間だけ吸う操作の入力（場面5と場面7）。<see cref="PlayerController.InteractHeld"/> を読んで <see cref="Cigarette"/> を動かす。
    /// 1ページを送るのも同じ入力なので始めてから一度離すまでは押していないとみなす。そうしないとページを送った一押しで吸い始める
    /// </summary>
    public sealed class SmokeInput
    {
        bool armed;

        /// <summary>入力の代わりに押したままにするか。動作確認から使う</summary>
        public bool Forced { get; set; }

        /// <summary>押されたままの入力を一度離すまで受けないようにする</summary>
        public void Begin()
        {
            armed = false;
        }

        /// <summary>操作を受け始める。heldは指に挟んだ煙草。吸っている間は火を明るくして右手を口元へ上げる</summary>
        public void Open(Cigarette cigarette, GameObject held)
        {
            Begin();
            cigarette.OpenHold(held);
            SmokeArm.Follow(cigarette, held);
        }

        /// <summary>操作を受けるのを終えて案内を消す。吸っている途中なら吐いて終わる。受けていなければ案内を消すだけ</summary>
        public void Close(SceneFlow flow, Cigarette cigarette)
        {
            if (flow != null) flow.ActionPrompt = null;
            if (cigarette != null) cigarette.CloseHold();
        }

        /// <summary>入力がheldの時に吸う操作として押しているか</summary>
        public bool Read(bool held)
        {
            if (!held) armed = true;
            return Forced || (armed && held);
        }

        /// <summary>
        /// 案内を出す間か。一口の途中（煙草を口元へ運び始めてから吐き終わるまで。breathing）と、吐き終わって次をまだ吸えない間（exhaling）は出さない。
        /// 右手が煙草を口元へ上げている間は、煙草の先が画面の真ん中の下に来て案内の字に重なる（場面7、2026-12-25 の再生の評価）。押している間は案内も要らない
        /// </summary>
        public static bool Prompts(bool breathing, bool exhaling)
        {
            return !breathing && !exhaling;
        }

        /// <summary>
        /// 1フレームの操作。押していれば吸い始める。離していれば吐く。moreがfalseなら新しく吸い始めない。
        /// 案内は一口と一口の間だけ出す（<see cref="Prompts"/>）。コンソールを開いている間は秒が止まっているので何もしない
        /// </summary>
        public void Step(SceneFlow flow, Cigarette cigarette, bool more)
        {
            if (ImplantConsole.IsOpen) return;
            var player = flow.Player;
            if (Read(player != null && player.InteractHeld))
            {
                if (more && cigarette.CanDraw) cigarette.DrawIn();
            }
            else cigarette.LetOut();
            flow.ActionPrompt = Prompts(cigarette.Breathing, cigarette.Exhaling) ? SmokeHold.Prompt : null;
        }
    }
}
