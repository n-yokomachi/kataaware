using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 記憶の中の面に貼る、繰り返しの絵。煉瓦の目地・敷石の骨材・絨毯の柄・壁紙・木目。
    ///
    /// 五つの場所は面ごとに一色の Lit で塗り分けて組んである。その色と灯りの調子を変えずに絵柄だけを足すので、
    /// **貼った後の平均の色が元の一色と同じになるように、絵の平均でマテリアルの色を割り戻す**（<see cref="Clad"/>）。
    /// 遠くではミップが平均の色に落ち着き、離れて見た画面は絵を貼る前と変わらない。
    ///
    /// uv は面の置かれた座標（m）から振る（<see cref="Bank.Planar"/>）。面ごとに隅から振ると、
    /// 窓の上と脇で煉瓦の段が食い違う。
    ///
    /// 絵は tools/make-dive-skins.py が描く。描く画素が少ない（320×180）ので、1 枚は 128 画素四方までで足りる
    /// </summary>
    public static partial class BuildDive
    {
        const string DiveSkins = DiveTextures + "Skins/";

        struct Skin
        {
            public readonly string File;
            /// <summary>1 枚が覆う横と縦の大きさ。m。make-dive-skins.py の各絵の説明と揃える</summary>
            public readonly Vector2 Metres;

            public Skin(string file, float wide, float high)
            {
                File = file;
                Metres = new Vector2(wide, high);
            }
        }

        static readonly Skin SkinBrick = new Skin("Brick", 1.8f, 1.2f);
        static readonly Skin SkinCast = new Skin("Cast", 2.4f, 1.2f);
        static readonly Skin SkinSlab = new Skin("Slab", 2f, 2f);
        static readonly Skin SkinTarmac = new Skin("Tarmac", 1.6f, 1.6f);
        static readonly Skin SkinRender = new Skin("Render", 1.6f, 1.6f);
        static readonly Skin SkinTile = new Skin("Tile", 0.6f, 0.6f);
        static readonly Skin SkinBoards = new Skin("Boards", 1f, 2f);
        static readonly Skin SkinGrain = new Skin("Grain", 0.6f, 1.2f);
        static readonly Skin SkinBeech = new Skin("Beech", 0.8f, 1.6f);
        static readonly Skin SkinWoodchip = new Skin("Woodchip", 0.8f, 0.8f);
        static readonly Skin SkinPlaster = new Skin("Plaster", 1.2f, 1.2f);
        static readonly Skin SkinFloral = new Skin("Floral", 1.06f, 1.06f);
        static readonly Skin SkinTrellis = new Skin("Trellis", 1.06f, 1.06f);
        static readonly Skin SkinFleck = new Skin("Fleck", 0.8f, 0.8f);
        static readonly Skin SkinSwirl = new Skin("Swirl", 1.2f, 1.2f);
        static readonly Skin SkinLincrusta = new Skin("Lincrusta", 0.4f, 0.4f);
        static readonly Skin SkinLino = new Skin("Lino", 1.2f, 1.2f);
        static readonly Skin SkinTerracotta = new Skin("Terracotta", 1.2f, 1.2f);
        static readonly Skin SkinCord = new Skin("Cord", 0.48f, 0.48f);
        static readonly Skin SkinWeave = new Skin("Weave", 0.5f, 0.5f);
        static readonly Skin SkinBlock = new Skin("Block", 1.8f, 0.9f);
        static readonly Skin SkinGrass = new Skin("Grass", 2f, 2f);
        static readonly Skin SkinLeaf = new Skin("Leaf", 1f, 1f);
        static readonly Skin SkinBark = new Skin("Bark", 0.6f, 1.2f);
        static readonly Skin SkinGravel = new Skin("Gravel", 1.6f, 1.6f);
        static readonly Skin SkinSlate = new Skin("Slate", 2f, 1.2f);
        static readonly Skin SkinScuff = new Skin("Scuff", 2.4f, 2.4f);

        /// <summary>
        /// マテリアルの名前と、貼る絵。ここに無い名前は一色のまま。
        /// 硝子・金物・塗った樹脂・紙・灯りのように、もともと柄の無い面は入れない
        /// </summary>
        static readonly Dictionary<string, Skin> Skins = new Dictionary<string, Skin>
        {
            // どの場所からも使う物
            { "Timber", SkinGrain },
            { "Door", SkinGrain },
            { "Cloth", SkinWeave },
            { "Coat", SkinWeave },
            // 団地の棟と住戸
            { "EstateFacing", SkinBrick },
            { "EstateCast", SkinCast },
            { "EstateCrete", SkinSlab },
            { "EstateSkin", SkinRender },
            { "EstateBoard", SkinBoards },
            { "EstateTile", SkinTile },
            { "EstateLinen", SkinWeave },
            { "EstateWallA", SkinWoodchip },
            { "EstateWallB", SkinFloral },
            { "EstateCarpetA", SkinFleck },
            { "EstateCarpetB", SkinSwirl },
            { "EstateCeil", SkinPlaster },
            { "EstateCord", SkinCord },
            { "EstateTurf", SkinGrass },
            // 敷地と通り。台所の裏庭・校庭・公園も同じマテリアルを使う
            { "EstateYardBrick", SkinBrick },
            { "EstateYardGrass", SkinGrass },
            { "EstateYardTarmac", SkinTarmac },
            { "EstateYardKerb", SkinSlab },
            { "EstateYardRubber", SkinTarmac },
            { "EstateYardBark", SkinBark },
            { "EstateLeaf", SkinLeaf },
            { "EstateNextBrick", SkinBrick },
            { "EstateNextCrete", SkinCast },
            { "EstateMidStock", SkinBrick },
            { "EstateMidSlate", SkinSlate },
            // 台所
            { "KitchenLino", SkinLino },
            { "KitchenQuarry", SkinTerracotta },
            { "KitchenPaper", SkinTrellis },
            { "KitchenDado", SkinLincrusta },
            { "KitchenOak", SkinGrain },
            { "KitchenTweed", SkinCord },
            // 教室
            { "ClassLino", SkinLino },
            { "ClassWall", SkinBlock },
            { "ClassDado", SkinBlock },
            { "ClassBeech", SkinBeech },
            { "ClassYard", SkinTarmac },
            // 公園
            { "ParkPave", SkinGravel },
            // 電車
            { "TrainSkin", SkinScuff },
        };

        /// <summary>絵を貼るマテリアルなら、焼く前に uv を座標から振り直す。一色の面はそのまま</summary>
        static void LaySkin(Bank bank, Material m)
        {
            Skin skin;
            if (m != null && Skins.TryGetValue(m.name, out skin)) bank.Planar(skin.Metres);
        }

        /// <summary>
        /// 地の色を入れ、表にある名前なら絵を貼る。
        /// 絵の平均の色で割り戻すので、<paramref name="col"/> は貼った後の平均の色になる
        /// </summary>
        static void Clad(Material m, string name, Color col)
        {
            Skin skin;
            Texture2D tex = null;
            Color mean = Color.white;
            if (Skins.TryGetValue(name, out skin)) tex = SkinPicture(skin.File, out mean);
            m.SetTexture("_BaseMap", tex);
            if (tex == null)
            {
                m.SetTextureScale("_BaseMap", Vector2.one);
                m.SetColor("_BaseColor", col);
                return;
            }
            m.SetTextureScale("_BaseMap", new Vector2(1f / skin.Metres.x, 1f / skin.Metres.y));
            // 掛け算はリニアで行われるので、割り戻すのもリニアで
            var want = col.linear;
            var back = new Color(want.r / mean.r, want.g / mean.g, want.b / mean.b, 1f);
            var top = Mathf.Max(back.r, Mathf.Max(back.g, back.b));
            if (top > 1f)
                Debug.LogWarning("記憶の面の絵 " + skin.File + ": " + name + " の色が明るすぎて割り戻せない（" + top.ToString("0.00") + "）。1 で止める");
            back = new Color(Mathf.Min(1f, back.r), Mathf.Min(1f, back.g), Mathf.Min(1f, back.b), 1f).gamma;
            back.a = col.a;
            m.SetColor("_BaseColor", back);
        }

        static readonly Dictionary<string, Color> skinMeans = new Dictionary<string, Color>();

        /// <summary>繰り返しの絵と、その平均の色（リニア）。取り込みの設定が違えば直す</summary>
        static Texture2D SkinPicture(string file, out Color mean)
        {
            mean = Color.white;
            var path = DiveSkins + file + ".png";
            if (!File.Exists(path))
            {
                Debug.LogWarning("記憶の面の絵が無い: " + path + "。python tools/make-dive-skins.py で描く");
                return null;
            }
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path);
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
            }
            if (importer != null && (importer.maxTextureSize != 128 || !importer.mipmapEnabled
                || importer.wrapMode != TextureWrapMode.Repeat || importer.filterMode != FilterMode.Bilinear
                || importer.alphaSource != TextureImporterAlphaSource.None))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 128;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.SaveAndReimport();
            }

            if (!skinMeans.TryGetValue(file, out mean))
            {
                // 取り込んだ物は読めない設定なので、png を直に開いて測る
                var raw = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                raw.LoadImage(File.ReadAllBytes(path));
                var sum = Vector3.zero;
                var px = raw.GetPixels();
                foreach (var p in px)
                {
                    var l = p.linear;
                    sum += new Vector3(l.r, l.g, l.b);
                }
                sum /= Mathf.Max(1, px.Length);
                mean = new Color(sum.x, sum.y, sum.z, 1f);
                Object.DestroyImmediate(raw);
                skinMeans[file] = mean;
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
