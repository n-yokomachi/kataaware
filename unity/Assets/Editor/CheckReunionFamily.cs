using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 10 の、名を呼ばれてから手を取るまで（<see cref="FamilyDirector"/>）を撮る所。
    /// 再生中に毎フレーム回る部品のうち、この所に要る物（見回しの一歩、座った形、差込口、ケーブル、庭の女性の動き）を、同じ順に呼んで進める
    /// </summary>
    public static partial class CheckReunion
    {
        sealed partial class Run
        {
            /// <summary>字の無い所で、この秒ごとに撮る</summary>
            const float Every = 0.8f;

            /// <summary>重ねた絵が出ている間は、この秒ごとに撮る</summary>
            const float VeilEvery = 0.25f;

            /// <summary>一ページを読む秒。台詞に合わせた身振りが形になるまで待つ</summary>
            const float PageSeconds = 2.4f;
            /// <summary>長いページは、読む人と同じくらい待つ。早く送ると、途中の身振りが画に出ない。一字あたりの秒と、待つ上限</summary>
            const float LetterSeconds = 0.08f, PageMost = 6f;

            FamilyDirector family;
            PersonMotion woman;
            SeatedPose heroineSeat;
            GameObject heroine;
            GameObject cable;
            SkinPoint[] ports = new SkinPoint[0];
            bool womanFresh, cableAwake, plugBound;

            static readonly BindingFlags Inside = BindingFlags.NonPublic | BindingFlags.Instance;

            void Bind(SerializedObject so)
            {
                family = D.Family;
                var garden = Object.FindFirstObjectByType<GardenMemoryDirector>(FindObjectsInactive.Include);
                woman = garden != null ? garden.WomanMotion : null;
                foreach (var root in new[] { (so.FindProperty("reunion").objectReferenceValue as GameObject), woman != null ? woman.gameObject : null })
                {
                    if (root == null) continue;
                    foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.forceMatrixRecalculationPerRender = true;
                }
                if (family == null) return;
                var fso = new SerializedObject(family);
                heroine = (GameObject)fso.FindProperty("heroine").objectReferenceValue;
                heroineSeat = (SeatedPose)fso.FindProperty("heroineSeat").objectReferenceValue;
                cable = (GameObject)fso.FindProperty("cable").objectReferenceValue;
                ports = ((GameObject)so.FindProperty("reunion").objectReferenceValue).GetComponentsInChildren<SkinPoint>(true);
            }

            static void Call(object on, string method, params object[] with)
            {
                on.GetType().GetMethod(method, Inside).Invoke(on, with);
            }

            /// <summary>片割れが向き直る速さの限り。度/秒。人の動きは 12 こまなので、これより速いと体が一こまで飛んで見える</summary>
            const float SpinMost = 150f;
            float heading = float.NaN, spinning;
            string spun = "";

            /// <summary>片割れの体の回る速さを測る。黒の間に置き直した所（一フレームで 30 度より大きい）は除く</summary>
            void Spin()
            {
                var now = twin.transform.eulerAngles.y;
                var by = float.IsNaN(heading) ? 0f : Mathf.Abs(Mathf.DeltaAngle(heading, now));
                heading = now;
                if (by > 30f || by / Dt <= spinning) return;
                spinning = by / Dt;
                spun = string.Format("{0:0.00} 秒 {1}", played, family.At);
            }

            /// <summary>演出と人の動きの後の一歩。名を呼ばれるまでは何もしない</summary>
            void Together()
            {
                // 手を取り終えて暗転へ移った後も、ゲームと同じにつないだ手を保つ
                if (family == null || !(family.Running || family.Finished)) return;
                Spin();
                Call(player, "Steer", Dt);
                Call(player, "Aim");
                if (family.Recalling && woman != null && woman.isActiveAndEnabled)
                {
                    if (!womanFresh) { woman.Blinks = false; woman.Restart(); womanFresh = true; }
                    woman.Step(Dt);
                    woman.Late();
                }
                if (heroine != null && heroine.activeInHierarchy)
                {
                    heroineSeat.Apply();
                    if (!plugBound) { heroine.GetComponent<JackPlug>().Bind(); plugBound = true; }
                }
                family.Late(Dt);
                foreach (var p in ports) if (p != null && p.isActiveAndEnabled) p.Follow();
                if (cable == null || !cable.activeInHierarchy) return;
                var line = cable.GetComponent<Cable>();
                if (!cableAwake) { Call(line, "Awake"); cableAwake = true; }
                Call(line, "LateUpdate");
            }

            /// <summary>名を呼ばれてから手を取るまでを回し、ページごと・案内ごとと、字の無い所は一定の秒ごとに撮る</summary>
            public void Family(string dir, bool side, StringBuilder sb)
            {
                if (family == null) { sb.AppendLine("後半の進行が無い"); return; }
                var n = 0;
                var since = 0f;
                string line = null;
                var paged = 0f;
                var covered = false;
                var part = FamilyDirector.Part.None;
                var veil = family.Veil;
                System.Action<string> take = what =>
                {
                    var name = string.Format("{0}/f{1:000}_{2}_{3}", dir, n++, family.At, what);
                    var shot = Laid(new[] { veil.ShotOf(0), veil.ShotOf(1) }, new[] { veil.AlphaOf(0), veil.AlphaOf(1) }, name + ".png");
                    sb.AppendLine(string.Format("{0:0.00} 秒 {1} {2}「{3}」案内 {4}・片割れ {5} 向き {6:0}・目 {7} 向き {8:0}/{9:0}・手の隔たり {10} → {11}", played, family.At, what, family.Line, family.Asking,
                        twin.transform.position.ToString("F2"), twin.transform.eulerAngles.y, player.Eye.position.ToString("F2"), player.Yaw, player.Pitch, family.Misses.ToString("F3"), shot));
                    // 目が顔に近すぎると、顔の内側が映る
                    var apart = Vector3.Distance(player.Eye.position, D.Face());
                    if (!family.Recalling && twin.gameObject.activeInHierarchy && apart < 0.42f) sb.AppendLine(string.Format("!! 目と片割れの顔が近すぎる {0:0.00} m", apart));
                    if (side && !family.Recalling && D.Current == ReunionDirector.Beat.Family) sb.AppendLine("  " + Across(name + "_side.png"));
                    since = 0f;
                };
                for (var i = 0; i < 20000 && D.Current == ReunionDirector.Beat.Family; i++)
                {
                    if (family.At != part)
                    {
                        part = family.At;
                        marks.Add(string.Format("{0:0.00} 秒: 後半 {1}", played, part));
                    }
                    if (family.WaitsAtChair) { ToChair(take); continue; }
                    if (family.Asking != null)
                    {
                        Hold(0.5f);
                        take("ask");
                        Step(true);
                        continue;
                    }
                    if (family.Reading)
                    {
                        if (family.Line != line) { line = family.Line; paged = 0f; covered = false; }
                        paged += Dt;
                        // 重ねた絵が全部を覆った所も一枚撮る
                        if (!covered && veil.AlphaOf(0) >= 1f) { covered = true; take("cover"); }
                        if (paged < Mathf.Clamp(line.Length * LetterSeconds, PageSeconds, PageMost)) { Step(false); continue; }
                        // 読んでいる間に画が移る所は、移り終わるまで一定の秒ごとに撮る
                        for (var showing = 0f; veil.AlphaOf(0) > 0f || veil.AlphaOf(1) > 0f; )
                        {
                            Step(false);
                            showing += Dt;
                            if (showing < Every) continue;
                            showing = 0f;
                            take("veil");
                        }
                        take("page");
                        line = null;
                        Step(true);
                        continue;
                    }
                    line = null;
                    Step(false);
                    since += Dt;
                    if (since >= (veil.AlphaOf(0) > 0f ? VeilEvery : Every) && D.Current == ReunionDirector.Beat.Family) take("t");
                }
                sb.AppendLine(string.Format("{0}片割れの向き直る速さの最大 {1:0} 度/秒（{2}）", spinning > SpinMost ? "!! " : "", spinning, spun));
                sb.AppendLine(Note("手を取り終えた"));
            }

            /// <summary>椅子の見える所まで寄って、座る</summary>
            void ToChair(System.Action<string> take)
            {
                var to = family.ChairPoint;
                Hold(1.0f);
                take("free");
                for (var i = 0; i < 300 && new Vector2(to.x - player.transform.position.x, to.z - player.transform.position.z).magnitude > 1.25f; i++)
                {
                    var at = player.transform.position;
                    player.transform.position = Ground(at + Vector3.ClampMagnitude(new Vector3(to.x - at.x, 0f, to.z - at.z), PlayerController.WalkSpeed * Dt));
                    Look(to);
                    Step(false);
                }
                Look(to);
                Step(false);
                take("sit_ask");
                Step(true);
            }

            /// <summary>二人を横から撮る。椅子の北（座った主人公の右の後ろ寄り）から、二人の間を見る</summary>
            string Across(string path)
            {
                var mid = Vector3.Lerp(player.Eye.position, D.Face(), 0.5f) + Vector3.down * 0.28f;
                var away = D.Face() - player.Eye.position;
                away.y = 0f;
                var gap = away.magnitude;
                var across = Vector3.Cross(Vector3.up, away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.forward);
                var from = mid + across * Mathf.Max(1.3f, gap * 0.9f) + Vector3.up * 0.25f;
                var look = mid - from;
                return CheckVillage.Game(new CheckVillage.View("side", from, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg,
                    -Mathf.Atan2(look.y, new Vector2(look.x, look.z).magnitude) * Mathf.Rad2Deg), path);
            }
        }
    }
}
