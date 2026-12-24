using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    public static partial class BuildPrologue
    {
        // 母の服。編みの上着と、黒に近い灰のズボン。青は姉妹、黄は主人公、白とオリーブは庭の服なので使わない
        static readonly Color Knit = new Color(0.47f, 0.34f, 0.37f), Slacks = new Color(0.21f, 0.195f, 0.20f);

        // 髪は元の色に近い焦げ茶へ、灰の毛筋を混ぜる
        static readonly RocketboxMemoryPaint.HairTone Dark = new RocketboxMemoryPaint.HairTone
        {
            shadow = new Color(0.055f, 0.045f, 0.042f), shine = new Color(0.29f, 0.24f, 0.21f), gamma = 1.15f,
        };
        static readonly RocketboxMemoryPaint.HairTone Silver = new RocketboxMemoryPaint.HairTone
        {
            shadow = new Color(0.17f, 0.155f, 0.145f), shine = new Color(0.60f, 0.57f, 0.53f), gamma = 1f,
        };

        /// <summary>
        /// 母を 40 代半ばに見せる。髪に灰の毛筋、顔に皺、服は腰まで隠れるゆったりした編みの上着に替える。
        /// 元の模型は 20 代に見える。体の作り（<see cref="BuildAlleyCrowd.Evacuee"/>）はほかの人と同じ物なので、出来た絵とメッシュだけを書き直す
        /// </summary>
        static void Age(StagedActor.Rig rig, string model)
        {
            var who = BuildAlleyCrowd.FindMob(model);
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(who.Model));
            go.hideFlags = HideFlags.HideAndDontSave;
            var baked = new Mesh();
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var smr = BuildDiveCast.Body(go);
                var names = smr.sharedMaterials;
                var anchors = RocketboxPaint.Anchors.Of(go.transform);
                var full = smr.sharedMesh;
                var at = Places(smr, go.transform, baked);
                float low = float.MaxValue, high = float.MinValue;
                foreach (var p in at) { low = Mathf.Min(low, p.y); high = Mathf.Max(high, p.y); }
                var tall = (high - low) / 1.70f;
                var wrists = new Dictionary<string, Vector3>();
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) wrists[t.name] = go.transform.InverseTransformPoint(t.position);
                for (var i = 0; i < names.Length; i++)
                {
                    if (names[i] == null) continue;
                    var slot = names[i].name;
                    var path = People + "Evacuee_" + slot + ".png";
                    if (!File.Exists(path)) continue;
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    tex.LoadImage(File.ReadAllBytes(path));
                    var px = tex.GetPixels();
                    var s = RocketboxPaint.Surface.Of(at, full.uv, full.GetTriangles(i), tex.width);
                    if (slot == who.HeadSlot) px = AgedHead(px, s, anchors);
                    else if (slot == who.HairSlot) px = AgedStrands(px, s, anchors);
                    else if (slot == who.BodySlot) px = Clothes(px, s, tall, low, wrists);
                    tex.SetPixels(px);
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                }
                // 腰まわりを膨らませ、上着の裾を作る。減らした後のメッシュを、同じ束ねた姿勢で動かす
                foreach (var skin in rig.body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = skin.sharedMesh;
                    smr.sharedMesh = mesh;
                    Loosen(mesh, Places(smr, go.transform, baked), smr.transform, go.transform, tall, low, wrists);
                    EditorUtility.SetDirty(mesh);
                }
            }
            finally
            {
                Object.DestroyImmediate(baked);
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>束ねた姿勢の頂点の位置。模型の根から見た m</summary>
        static Vector3[] Places(SkinnedMeshRenderer smr, Transform root, Mesh baked)
        {
            smr.BakeMesh(baked, true);
            var v = baked.vertices;
            for (var i = 0; i < v.Length; i++) v[i] = root.InverseTransformPoint(smr.transform.TransformPoint(v[i]));
            return v;
        }

        // ---- 髪と顔 ----------------------------------------------------------------------

        /// <summary>灰の毛筋の割合。毛は頭の上から下へ流れるので、頭のまわりの角度で縞にする。こめかみと分け目に多い</summary>
        static float Greying(Vector3 p, RocketboxPaint.Anchors a)
        {
            var eyeY = (a.eyeL.y + a.eyeR.y) * 0.5f;
            var round = Mathf.Atan2(p.x, p.z - a.head.z);
            var strand = Mathf.PerlinNoise(round * 11f + 40f, p.y * 5f + 7f) * 0.6f + Mathf.PerlinNoise(round * 27f + 90f, p.y * 9f + 3f) * 0.4f;
            var streak = RocketboxPaint.Smooth(0.44f, 0.62f, strand) * 0.6f;
            var front = RocketboxPaint.Smooth(a.head.z - 0.01f, a.head.z + 0.06f, p.z);
            var temple = front * RocketboxPaint.Smooth(0.075f, 0.02f, Mathf.Abs(p.y - eyeY - 0.045f)) * 0.45f;
            var crown = RocketboxPaint.Smooth(eyeY + 0.07f, eyeY + 0.12f, p.y) * 0.18f;
            return Mathf.Clamp01(streak * 0.55f + (temple + crown) * (0.35f + strand));
        }

        static Color[] AgedStrands(Color[] px, RocketboxPaint.Surface s, RocketboxPaint.Anchors a)
        {
            string note;
            var dark = RocketboxMemoryPaint.Strands(px, s.N, s.N, s, a, Dark, out note);
            var pale = RocketboxMemoryPaint.Strands(px, s.N, s.N, s, a, Silver, out note);
            for (var i = 0; i < dark.Length; i++)
            {
                var alpha = dark[i].a;
                dark[i] = Color.Lerp(dark[i], pale[i], s.On[i] ? Greying(s.P[i], a) : 0.25f);
                dark[i].a = alpha;
            }
            return dark;
        }

        /// <summary>顔の皺。正面から見た線（x, y）と、太さ m と、濃さ</summary>
        struct Crease
        {
            public Vector2 a, b;
            public float wide, deep;
        }

        static List<Crease> Creases(RocketboxPaint.Anchors f)
        {
            var list = new List<Crease>();
            System.Action<Vector2, Vector2, float, float> add = (a, b, wide, deep) => list.Add(new Crease { a = a, b = b, wide = wide, deep = deep });
            foreach (var left in new[] { true, false })
            {
                var eye = left ? f.eyeL : f.eyeR;
                var mouth = left ? f.mouthL : f.mouthR;
                var brow = left ? f.browInL : f.browInR;
                var o = Mathf.Sign(eye.x);
                Vector2 e = new Vector2(eye.x, eye.y), m = new Vector2(mouth.x, mouth.y);
                // 小鼻から口の横へ下りる線
                var wing = new Vector2(o * 0.019f, f.nose.y + 0.004f);
                var bend = new Vector2(m.x + o * 0.007f, Mathf.Lerp(wing.y, m.y, 0.55f));
                add(wing, bend, 0.0024f, 0.46f);
                add(bend, m + new Vector2(o * 0.009f, -0.004f), 0.0024f, 0.38f);
                // 口の端から顎へ
                add(m + new Vector2(o * 0.004f, -0.004f), m + new Vector2(o * 0.006f, -0.019f), 0.0022f, 0.30f);
                // 目の下のたるみ
                add(e + new Vector2(-o * 0.013f, -0.014f), e + new Vector2(o * 0.002f, -0.019f), 0.0028f, 0.32f);
                add(e + new Vector2(o * 0.002f, -0.019f), e + new Vector2(o * 0.017f, -0.013f), 0.0026f, 0.26f);
                // 目尻
                for (var k = -1; k <= 1; k++)
                    add(e + new Vector2(o * 0.021f, k * 0.0025f), e + new Vector2(o * 0.033f, k * 0.0075f), 0.0015f, 0.34f);
                // 眉間
                add(new Vector2(o * 0.0055f, brow.y - 0.004f), new Vector2(o * 0.0065f, brow.y + 0.010f), 0.0016f, 0.28f);
                // 額
                for (var k = 0; k < 2; k++)
                    add(new Vector2(0f, brow.y + 0.020f + k * 0.012f), new Vector2(o * 0.030f, brow.y + 0.023f + k * 0.012f), 0.0017f, 0.24f);
            }
            return list;
        }

        /// <summary>皺の濃さの全体の倍率。1 では 60 代に見えた</summary>
        const float Depth = 0.5f;

        static Color[] AgedHead(Color[] px, RocketboxPaint.Surface s, RocketboxPaint.Anchors a)
        {
            float[] hair;
            string note;
            var dark = RocketboxMemoryPaint.Head(px, s, a, Dark, 0.20f, 0f, out hair, out note);
            var pale = RocketboxMemoryPaint.Head(px, s, a, Silver, 0.20f, 0f, out hair, out note);
            var lines = Creases(a);
            var o = new Color[px.Length];
            for (var i = 0; i < px.Length; i++)
            {
                o[i] = Color.Lerp(dark[i], pale[i], s.On[i] ? Greying(s.P[i], a) : 0.25f);
                if (!s.On[i]) continue;
                var p = s.P[i];
                // 目の玉と口の中は、頭の中に入った別の面
                if (p.z < a.eyeL.z - 0.035f || (p - a.eyeL).magnitude < 0.0135f || (p - a.eyeR).magnitude < 0.0135f) continue;
                var skin = 1f - hair[i];
                if (skin <= 0f) continue;
                var here = new Vector2(p.x, p.y);
                var shade = 0f;
                foreach (var c in lines)
                {
                    var along = c.b - c.a;
                    var u = Mathf.Clamp01(Vector2.Dot(here - c.a, along) / along.sqrMagnitude);
                    var d = (here - c.a - along * u).magnitude / c.wide;
                    // 線の端は細く消える
                    shade = Mathf.Max(shade, c.deep * Depth * (0.45f + 0.55f * Mathf.Sin(Mathf.PI * Mathf.Clamp(u, 0.1f, 0.9f))) * Mathf.Exp(-d * d));
                }
                // 影は赤みを残して沈む。肌の色つやも少し落とす
                var made = new Color(o[i].r * 0.985f * (1f - shade * 0.80f), o[i].g * 0.975f * (1f - shade), o[i].b * 0.97f * (1f - shade));
                o[i] = Color.Lerp(o[i], made, skin);
                o[i].a = 1f;
            }
            return o;
        }

        // ---- 服 --------------------------------------------------------------------------

        /// <summary>上着の裾と、ズボンの上の縁の高さ。背 1.70 m の時の m</summary>
        const float HemAt = 0.84f, BeltAt = 0.99f;

        /// <summary>手首より先か</summary>
        static bool Palmed(Vector3 p, Dictionary<string, Vector3> bones, float back)
        {
            foreach (var side in new[] { "L", "R" })
            {
                Vector3 elbow, wrist;
                if (!bones.TryGetValue("Bip01 " + side + " Forearm", out elbow) || !bones.TryGetValue("Bip01 " + side + " Hand", out wrist)) continue;
                if (p.x * wrist.x > 0f && Vector3.Dot(p - wrist, (wrist - elbow).normalized) > -back && (p - wrist).magnitude < 0.3f) return true;
            }
            return false;
        }

        static Color[] Clothes(Color[] px, RocketboxPaint.Surface s, float tall, float low, Dictionary<string, Vector3> bones)
        {
            var o = (Color[])px.Clone();
            float top = 0f, leg = 0f;
            int tops = 0, legs = 0;
            for (var pass = 0; pass < 2; pass++)
            {
                if (pass == 1)
                {
                    if (tops == 0 || legs == 0) throw new System.InvalidOperationException("母の服の面が見つからない");
                    top /= tops;
                    leg /= legs;
                }
                for (var i = 0; i < px.Length; i++)
                {
                    if (!s.On[i]) continue;
                    var p = s.P[i];
                    var y = (p.y - low) / tall;
                    if (y < 0.13f || Palmed(p, bones, 0.012f)) continue;
                    float h, sat, v;
                    Color.RGBToHSV(px[i], out h, out sat, out v);
                    var knit = y > HemAt;
                    // 中に着ている薄い青は、胸元に残す
                    if (y > BeltAt + 0.03f && h > 0.45f && h < 0.75f) continue;
                    var g = px[i].grayscale;
                    if (pass == 0)
                    {
                        if (y > BeltAt) { top += g; tops++; }
                        else if (!knit) { leg += g; legs++; }
                        continue;
                    }
                    if (!knit)
                    {
                        o[i] = Slacks * Mathf.Clamp(0.55f + 0.45f * g / leg, 0.7f, 1.25f);
                    }
                    else
                    {
                        // 裾の上はもともとジーンズなので、濃淡を平らにして上着の続きにする
                        var k = y > BeltAt ? Mathf.Clamp(0.25f + 0.75f * g / top, 0.55f, 1.15f) : 0.93f;
                        // 編みの縦の畝と、裾の折り返し
                        k *= 1f + 0.07f * Mathf.Sin(Mathf.Atan2(p.x, p.z) * 46f);
                        if (y < HemAt + 0.05f) k *= 0.82f;
                        if (y < HemAt + 0.012f) k *= 0.7f;
                        o[i] = Knit * k;
                    }
                    o[i].a = 1f;
                }
            }
            return o;
        }

        static void Loosen(Mesh mesh, Vector3[] at, Transform skin, Transform root, float tall, float low, Dictionary<string, Vector3> bones)
        {
            var v = mesh.vertices;
            float depth = 0f, off = 0f;
            var n = 0;
            for (var i = 0; i < v.Length; i++)
            {
                off = Mathf.Max(off, (root.InverseTransformPoint(skin.TransformPoint(v[i])) - at[i]).magnitude);
                var y = (at[i].y - low) / tall;
                if (y < 0.95f || y > 1.2f || Mathf.Abs(at[i].x) > 0.25f) continue;
                depth += at[i].z;
                n++;
            }
            depth /= Mathf.Max(1, n);
            for (var i = 0; i < v.Length; i++)
            {
                var y = (at[i].y - low) / tall;
                if (y > 1.32f || y < HemAt - 0.04f || Mathf.Abs(at[i].x) > 0.27f || Palmed(at[i], bones, 0.3f)) continue;
                var way = new Vector3(at[i].x, 0f, at[i].z - depth);
                var far = way.magnitude;
                if (far < 0.02f) continue;
                // 胸の下から膨らみ始め、裾でいちばん開き、裾の下で脚へ戻る
                var wide = Mathf.Lerp(0f, 0.030f, RocketboxPaint.Smooth(1.32f, 1.10f, y)) + Mathf.Lerp(0f, 0.014f, RocketboxPaint.Smooth(1.05f, HemAt, y));
                wide *= RocketboxPaint.Smooth(HemAt - 0.04f, HemAt, y) * tall;
                v[i] += skin.InverseTransformVector(root.TransformVector(way / far * wide));
            }
            mesh.vertices = v;
            mesh.RecalculateBounds();
            Debug.Log("[Prologue] 母の上着。束ねた姿勢と素のメッシュのずれ " + off.ToString("F4") + " m");
        }
    }
}
