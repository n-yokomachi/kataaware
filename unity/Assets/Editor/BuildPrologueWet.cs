using UnityEngine;

namespace HalfAware.EditorTools
{
    public static partial class BuildPrologue
    {
        /// <summary>
        /// 雨の夜の路地の水たまり。看板の字と窓の灯りが映る（作りは <see cref="BuildAlleyWet"/>。場面 3 の路地裏と同じ物）。
        /// 目は (0, 1.55, 2) に立ち、路地の口から自分の両手へ下がる。手の先に見えるのは z = 3〜7 の路面なので、
        /// 大きい水たまりはそこへ置く。看板の字が読めるのは、水たまりの中へ映った所だけ
        /// </summary>
        static void Wet(Transform night)
        {
            // 水たまりの mesh は 1 m に 0.22 枚で貼るので、まわりの石畳（AlleySetts）の細かさへ合わせる
            var setts = Vector2.one * (SettsTexel / 0.22f);
            // 乾いた石畳と同じ色から少しだけ沈める。暗さで見せると、床に開いた穴に見える
            var damp = Lit("NightDamp", new Color(0.82f, 0.82f, 0.88f), 0.50f, "AlleyCobble", setts);
            // 映り込みは WetMirror が描くので、水面のつやは路面と同じにとどめる。
            // 上げると看板の横の灯り（点光源）の照り返しが一点に集まり、映った字を白く潰す
            var water = Lit("NightWater", new Color(0.62f, 0.62f, 0.70f), 0.45f, "AlleyCobble", setts);
            // 水面には、街の灯りを受けた雲が映る
            water.EnableKeyword("_EMISSION");
            water.SetColor("_EmissionColor", new Color(0.020f, 0.017f, 0.026f));
            water.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            BuildAlleyWet.Lend(night, night, new BuildAlleyWet.Loan
            {
                name = "PrologueWet",
                region = Rect.MinMaxRect(-4f, -1f, 4f, 23f),
                span = new Vector2(1f, 26f),
                // 路地の壁の面と、口の間から見える向かいの建物だけ
                seen = at => Mathf.Abs(at.x) < AlleyHalf + 0.1f || at.z > AlleyMouth + 5f && Mathf.Abs(at.x) < 6f,
                pools = new[]
                {
                    new Vector4(0.00f, 4.05f, 2.8f, 1.9f),
                    new Vector4(-0.55f, 6.40f, 1.9f, 1.4f),
                    new Vector4(0.90f, 8.10f, 1.4f, 1.7f),
                    new Vector4(-1.00f, 9.90f, 1.2f, 1.1f),
                    new Vector4(0.30f, 13.2f, 3.4f, 2.2f),
                    new Vector4(-2.10f, 17.0f, 2.2f, 1.8f),
                },
                seed = 2166,
                damp = damp,
                water = water,
                // 店の窓は大きく足元に映るので棚の柄まで、上の階の窓は絵の平均の明るさを掛けた一色で映す
                panes = new[]
                {
                    new BuildAlleyWet.Pane { material = "ShopNight", tint = Hex(0x9a8c80).linear, picture = "AlleyShops" },
                    new BuildAlleyWet.Pane { material = "PaneNight", tint = Hex(0xb89a70).linear * 0.35f },
                },
                rain = 0.12f,
                swell = 0.003f,
                meshes = Generated,
                materials = Materials,
            });
        }
    }
}
