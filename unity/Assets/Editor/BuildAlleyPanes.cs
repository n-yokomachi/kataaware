using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 店の窓からこぼれる光の形。窓の外の路面に、方立てで割れた明るい帯を落とす。
    ///
    /// 灯りに影を付けて本物の窓枠に遮らせると、店の数だけ影の絵を描く回数が増える。窓は動かないので、
    /// 灯りから見た窓の抜けを先に絵へ描いて、スポットライトの Cookie に掛ける。
    /// 絵は間口ごとに Assets/Textures/WindowLight/ へ書き出し、同じ形の窓は 1 枚を使い回す
    /// </summary>
    public static partial class BuildAlley
    {
        const string PaneFolder = "Assets/Textures/WindowLight";
        /// <summary>絵の一辺。スポットライトの Cookie は正方形しか受け付けない</summary>
        const int PaneSide = 256;
        /// <summary>スポットライトの開き。度。間口の広い店でも両端の硝子まで入る</summary>
        const float PaneSpread = 130f;
        /// <summary>店の中の灯りの、窓からの奥行きと高さ。m</summary>
        const float PaneDeep = 1.6f;
        const float PaneLampY = 2.2f;
        /// <summary>縁のぼけ。窓の面の上で測った m</summary>
        const float PaneSoft = 0.025f;
        /// <summary>方立ての太さの半分。実物は 7 cm だが、低い解像度でも帯の割れ目が読めるように太らせる</summary>
        internal const float PaneBar = 0.06f;

        /// <summary>間口 z0〜z1 を step ごとの方立てで割った硝子。x・y は z の端、z・w は高さの端</summary>
        internal static List<Vector4> Glazed(float z0, float z1, float y0, float y1, float step)
        {
            var list = new List<Vector4>();
            var from = z0;
            for (var z = z0 + step; z < z1 - 0.2f; z += step)
            {
                list.Add(new Vector4(from, z - PaneBar, y0, y1));
                from = z + PaneBar;
            }
            list.Add(new Vector4(from, z1, y0, y1));
            return list;
        }

        /// <summary>灯りから見た窓の抜けの絵。白が硝子</summary>
        static Texture2D PaneCookie(Leak leak)
        {
            var name = leak.n.x > 0f ? "E" : "W";
            // 5 cm より細かい違いは画面で読めないので、丸めて同じ絵を使う
            var panes = leak.panes.Select(p => new Vector4(Near(p.x), Near(p.y), Near(p.z), Near(p.w))).ToArray();
            var key = 17u;
            foreach (var p in panes)
                for (var i = 0; i < 4; i++)
                    key = unchecked(key * 31u + (uint)Mathf.RoundToInt(p[i] * 100f));
            var path = PaneFolder + "/" + name + key.ToString("x8") + ".png";

            var turn = Aim(leak);
            var tan = Mathf.Tan(PaneSpread * 0.5f * Mathf.Deg2Rad);
            var soft = new[] { Vector2.zero, new Vector2(PaneSoft, 0f), new Vector2(-PaneSoft, 0f), new Vector2(0f, PaneSoft), new Vector2(0f, -PaneSoft) };
            var px = new Color32[PaneSide * PaneSide];
            for (var y = 0; y < PaneSide; y++)
                for (var x = 0; x < PaneSide; x++)
                {
                    var hit = 0;
                    for (var s = 0; s < 4; s++)
                    {
                        var u = ((x + 0.25f + 0.5f * (s & 1)) / PaneSide * 2f - 1f) * tan;
                        var v = ((y + 0.25f + 0.5f * (s >> 1)) / PaneSide * 2f - 1f) * tan;
                        var dir = turn * new Vector3(u, v, 1f);
                        var away = Vector3.Dot(dir, leak.n);
                        if (away < 0.01f) continue;
                        var at = dir * (PaneDeep / away);
                        foreach (var o in soft)
                            if (Open(panes, at.z + o.x, leak.at.y + at.y + o.y)) hit++;
                    }
                    var k = (byte)(255 * hit / (4 * soft.Length));
                    px[y * PaneSide + x] = new Color32(k, k, k, 255);
                }

            var draw = new Texture2D(PaneSide, PaneSide, TextureFormat.RGB24, false, true);
            draw.SetPixels32(px);
            var png = draw.EncodeToPNG();
            Object.DestroyImmediate(draw);
            Directory.CreateDirectory(PaneFolder);
            if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(png))
            {
                File.WriteAllBytes(path, png);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti.sRGBTexture || ti.mipmapEnabled || ti.wrapMode != TextureWrapMode.Clamp)
            {
                // 絵は明るさの割合なので、色として直さない
                ti.sRGBTexture = false;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Near(float v) { return Mathf.Round(v * 20f) / 20f; }

        static bool Open(Vector4[] panes, float z, float y)
        {
            foreach (var p in panes)
                if (z > p.x && z < p.y && y > p.z && y < p.w) return true;
            return false;
        }
    }
}
