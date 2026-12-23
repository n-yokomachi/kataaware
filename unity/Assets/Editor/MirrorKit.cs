using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 艶のある面に映る周りの景色を、場所ごとに撮ってアセットにする。
    ///
    /// **何も渡さないと、艶のある面は Unity の既定の青空を映す。** 焼いたライティングのデータを
    /// どの場面も持っていないので、映り込みの既定の絵がそのまま使われる。夜の路地裏の水たまりが
    /// 青い板に見え、窓を閉めた自室の机と床が青みを帯びていたのはこのため。
    ///
    /// 撮った絵は 64 画素の立方体で、荒い面ほどぼけた段を読む。描く回数もスクリプトの仕事も増えない
    /// </summary>
    public static class MirrorKit
    {
        const string Dir = "Assets/Textures/Mirrors/";

        /// <summary>name の絵。無ければ null</summary>
        public static Texture Load(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Texture>(Dir + name + ".exr");
        }

        /// <summary>at から見た周りを撮って name のアセットにする。開いている場面をそのまま撮る。撮れなければ null</summary>
        public static Texture Shoot(string name, Vector3 at, float far = 200f)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Textures/Mirrors")) AssetDatabase.CreateFolder("Assets/Textures", "Mirrors");
            var path = Dir + name + ".exr";
            var go = new GameObject("MirrorShot");
            try
            {
                go.transform.position = at;
                var probe = go.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Baked;
                probe.resolution = 64;
                probe.hdr = true;
                probe.nearClipPlane = 0.05f;
                probe.farClipPlane = far;
                probe.shadowDistance = 40f;
                probe.clearFlags = RenderSettings.skybox != null ? ReflectionProbeClearFlags.Skybox : ReflectionProbeClearFlags.SolidColor;
                var eye = Camera.main;
                probe.backgroundColor = eye != null ? eye.backgroundColor : Color.black;
                // 画面の字（5 番）と、モニターの映り込みの写し（30 番）は撮らない
                probe.cullingMask = ~((1 << 5) | (1 << TerminalReflection.MirrorLayer));
                // 撮る面が前の映り込み（既定の青空）を映したままだと、絵の中に青が残る
                var intensity = RenderSettings.reflectionIntensity;
                RenderSettings.reflectionIntensity = 0f;
                var made = Lightmapping.BakeReflectionProbe(probe, path);
                RenderSettings.reflectionIntensity = intensity;
                if (!made) { Debug.LogWarning("映り込みを撮れなかった: " + path); return null; }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
            AssetDatabase.ImportAsset(path);
            Settle(path);
            return AssetDatabase.LoadAssetAtPath<Texture>(path);
        }

        /// <summary>取り込みの設定。荒さごとにぼけた段を持つ立方体。WebGL でも同じ明るさの幅で持つ</summary>
        static void Settle(string path)
        {
            var im = AssetImporter.GetAtPath(path) as TextureImporter;
            if (im == null) return;
            im.textureShape = TextureImporterShape.TextureCube;
            im.sRGBTexture = false;
            im.mipmapEnabled = true;
            im.wrapMode = TextureWrapMode.Clamp;
            var s = new TextureImporterSettings();
            im.ReadTextureSettings(s);
            s.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
            s.cubemapConvolution = TextureImporterCubemapConvolution.Specular;
            s.seamlessCubemap = true;
            im.SetTextureSettings(s);
            var web = im.GetPlatformTextureSettings("WebGL");
            web.overridden = true;
            web.maxTextureSize = 64;
            web.format = TextureImporterFormat.RGBAHalf;
            im.SetPlatformTextureSettings(web);
            im.SaveAndReimport();
        }

        /// <summary>場面ぜんたいの映り込みを picture にする</summary>
        public static void Use(Texture picture, float gain)
        {
            if (picture == null) return;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = picture;
            RenderSettings.reflectionIntensity = gain;
        }
    }
}
