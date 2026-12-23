using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools.Rocketbox
{
    /// <summary>
    /// 近くで見る人物のマテリアルを <c>HalfAware/Person</c> にする。陰の色などの値は、逆光で見せる場面 6 の女性のほかは同じにし、ここから書き込む
    /// （マテリアルは値をファイルに持つので、シェーダーの既定を変えても、すでにあるマテリアルには届かない）。
    /// 組み立ての道具（<see cref="BuildRocketboxProtagonist.Lit"/> など）が通り、すでにあるマテリアルにはメニューで掛ける。
    /// 路地裏の群衆（遠くの人）は URP の Lit のまま
    /// </summary>
    public static class PersonMaterial
    {
        public const string ShaderName = "HalfAware/Person";

        /// <summary>光の回り込み。0 で URP の Lit と同じ</summary>
        public const float Wrap = 0.35f;
        /// <summary>受ける影の強さ。1 で URP の Lit と同じ</summary>
        public const float ShadowStrength = 0.92f;
        /// <summary>目の玉の艶の強さ</summary>
        public const float EyeGloss = 0.6f;
        /// <summary>縁の光の強さ</summary>
        public const float Rim = 0f;
        /// <summary>服と髪の陰の色（sRGB）。青みの灰</summary>
        public static readonly Color ShadeColor = new Color(0.20f, 0.22f, 0.27f);
        /// <summary>肌の陰の色（sRGB）。暖かい茶</summary>
        public static readonly Color SkinShadeColor = new Color(0.23f, 0.18f, 0.165f);

        /// <summary>
        /// 場面 6 の水を撒く女性の、光の回り込み。夕日の逆光で顔の上の半分を陰に沈め、口元だけを見せる場面なので、
        /// ほかの人と同じ回り込みでは、口元を照らす灯りが額まで届いて陰が消える
        /// </summary>
        public const float BacklitWrap = 0.1f;
        /// <summary>場面 6 の水を撒く女性の、陰の色の濃さ（ほかの人の陰の色に掛ける）</summary>
        public const float BacklitShade = 0.35f;

        /// <summary>髪の房とまつ毛の影のパス。切ると、顔に硬い帯の影が落ちない（髪の殻と体は落とす）</summary>
        const string ShadowPass = "ShadowCaster";

        /// <summary>m のシェーダーを差し替える。テクスチャ、色、切り抜き、放射はそのまま残す。casts が偽なら影を落とさない</summary>
        public static Material Put(Material m, bool casts)
        {
            var shader = Shader.Find(ShaderName);
            if (shader == null) throw new System.InvalidOperationException("人物のシェーダーが無い: " + ShaderName);
            var queue = m.rawRenderQueue;
            var type = m.GetTag("RenderType", false);
            var clip = m.IsKeywordEnabled("_ALPHATEST_ON");
            var glow = m.IsKeywordEnabled("_EMISSION");
            var gloss = m.HasProperty("_SpecGlossMap") && m.GetTexture("_SpecGlossMap") != null;
            m.shader = shader;
            var words = new List<string>();
            if (clip) words.Add("_ALPHATEST_ON");
            if (glow) words.Add("_EMISSION");
            if (gloss) words.Add("_METALLICSPECGLOSSMAP");
            m.shaderKeywords = words.ToArray();
            m.renderQueue = queue;
            m.SetOverrideTag("RenderType", type);
            m.SetShaderPassEnabled(ShadowPass, casts);
            m.SetFloat("_Wrap", Wrap);
            m.SetFloat("_ShadowStrength", ShadowStrength);
            m.SetFloat("_EyeGloss", EyeGloss);
            m.SetFloat("_RimStrength", Rim);
            m.SetColor("_ShadeColor", ShadeColor);
            m.SetColor("_SkinShadeColor", SkinShadeColor);
            return m;
        }

        /// <summary>path に書くマテリアル m が場面 6 の水を撒く女性の物なら、逆光の値にする</summary>
        public static void TuneFor(Material m, string path)
        {
            if (m.shader.name != ShaderName) return;
            if (path.IndexOf("/" + RocketboxPerson.Face14Hair14MadeDress.Name + "/", System.StringComparison.OrdinalIgnoreCase) < 0 && Path.GetFileNameWithoutExtension(path) != "WomanDress") return;
            m.SetFloat("_Wrap", BacklitWrap);
            m.SetColor("_ShadeColor", ShadeColor * BacklitShade);
            m.SetColor("_SkinShadeColor", SkinShadeColor * BacklitShade);
        }

        /// <summary>影のパスの有無を写す（CopyPropertiesFromMaterial は写さない）</summary>
        public static void CopyShadow(Material from, Material to)
        {
            to.SetShaderPassEnabled(ShadowPass, from.GetShaderPassEnabled(ShadowPass));
        }

        /// <summary>すでにある人物のマテリアルのパス。主人公と片割れと女性の組、記憶の人、買い手、場面 6 の服</summary>
        static IEnumerable<string> Paths()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Models", "Assets/Materials/Village" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var name = Path.GetFileNameWithoutExtension(path);
                if (path.StartsWith("Assets/Materials/Village/") ? name == "HostSeatedDress" || name == "WomanDress"
                    : path.Contains("/Painted/") ? IsPainted(name) && IsUsed(path)
                    : path.StartsWith(BuildDive.Generated + "People/") || path.Contains("/Crowd/") && name.Contains("_Buyer_"))
                    yield return path;
            }
        }

        /// <summary>場面に出る三人の組だけに掛ける。ほかの組は模型を選ぶときの見比べ用で、描き直すとこのシェーダーになる</summary>
        static bool IsUsed(string path)
        {
            foreach (var who in new[] { RocketboxPerson.Face14Hair14BodySports02, RocketboxPerson.Face14Hair14GardenWear, RocketboxPerson.Face14Hair14MadeDress })
                if (string.Equals(path.Substring(0, path.LastIndexOf('/') + 1), who.Painted, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static bool IsPainted(string name)
        {
            return name == "Body" || name == "Chest" || name == "Legs" || name == "Dress" || name == "Hat" || name == "Hair" || name == "Lash" || name == "Shell" || name.StartsWith("Head_");
        }

        static bool IsStrand(string name) { return name == "Hair" || name == "Lash" || name.EndsWith("_Hair"); }

        [MenuItem("HalfAware/People/Put the person shader on the materials")]
        public static void PutAll()
        {
            var sb = new StringBuilder();
            var n = 0;
            foreach (var path in Paths())
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m.shader.name != ShaderName && m.shader.name != "Universal Render Pipeline/Lit") throw new System.InvalidOperationException("思っていないシェーダー: " + path + " の " + m.shader.name);
                Put(m, !IsStrand(m.name));
                TuneFor(m, path);
                EditorUtility.SetDirty(m);
                sb.AppendLine(path);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("人物のシェーダーにしたマテリアル: " + n + "\n" + sb);
        }
    }
}
