using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 朝の村の生き物。どれも鳴かず、道の邪魔をしない。静かな村のまま、近くで何かが動いているようにする。
    /// <list type="bullet">
    /// <item><description>塀に留まったミヤマガラス。近づくと牧場の上へ飛び去る</description></item>
    /// <item><description>路地の鳩。場面 4 の鳩と同じ形と動き（<see cref="Pigeon"/>）</description></item>
    /// <item><description>道の上を回るツバメ</description></item>
    /// <item><description>郵便ポストの石の柱に座る猫、門の近くで草を食む羊、池の鴨</description></item>
    /// <item><description>遠くの村の人と犬（<see cref="Folk"/>）</description></item>
    /// </list>
    /// 朝の入れ物（Hours/Morning/Alive）に置くので、夕方の庭の記憶では点かない
    /// </summary>
    public static partial class BuildVillage
    {
        const string AliveName = "Alive";

        static void Alive(Transform root, StringBuilder note)
        {
            var morning = root.Find("Hours/Morning");
            if (morning == null) { note.AppendLine("朝の灯りの入れ物が無い: Village/Hours/Morning"); return; }
            var old = morning.Find(AliveName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var parent = Child(morning, AliveName);

            // ツバメ。(輪の芯 x, 高さ, z, 半径 x)
            var swallow = new[] { BirdShape("SwallowUp", 38f, false), BirdShape("SwallowMid", 4f, false), BirdShape("SwallowDown", -26f, false) };
            var rings = new[]
            {
                new Vector4(-62f, 4.4f, -4f, 11f), new Vector4(-58f, 6.2f, 2f, 14f), new Vector4(-44f, 7.6f, 0f, 13f),
                new Vector4(-30f, 5.2f, -2f, 12f), new Vector4(-24f, 8.0f, 3f, 15f),
            };
            for (var i = 0; i < rings.Length; i++)
            {
                var r = rings[i];
                var bird = Creature<VillageBird>(parent, "Swallow" + i, swallow[1], new Vector3(r.x, r.y, r.z), i * 70f);
                var so = new SerializedObject(bird);
                Meshes(so.FindProperty("wings"), swallow);
                so.FindProperty("circles").boolValue = true;
                so.FindProperty("reach").vector2Value = new Vector2(r.w, r.w * (0.34f + Hash(1301, i) * 0.2f));
                so.FindProperty("speed").floatValue = (i % 2 == 0 ? 7.5f : -8.5f);
                so.FindProperty("phase").floatValue = i * 1.7f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // ミヤマガラス。牧場の低い塀と門の柱の上
            var rook = new[] { BirdShape("RookUp", 42f, true), BirdShape("RookMid", 4f, true), BirdShape("RookDown", -30f, true) };
            var perched = PerchShape();
            var perches = new[]
            {
                new Vector4(-60.2f, 1.06f, -3.67f, 30f), new Vector4(-59.4f, 1.04f, -3.70f, 330f), new Vector4(-57.6f, 1.05f, -3.65f, 80f),
                new Vector4(MeadowGateEast + 0.12f, 1.49f, -3.67f, 200f),
            };
            for (var i = 0; i < perches.Length; i++)
            {
                var p = perches[i];
                var bird = Creature<VillageBird>(parent, "Rook" + i, perched, new Vector3(p.x, p.y, p.z), p.w);
                var so = new SerializedObject(bird);
                Meshes(so.FindProperty("wings"), rook);
                so.FindProperty("circles").boolValue = false;
                so.FindProperty("near").floatValue = 5.2f + i * 0.35f;
                so.FindProperty("flight").vector3Value = i < 3 ? new Vector3(0.75f - i * 0.25f, 0.42f, -0.8f) : new Vector3(0.7f, 0.3f, -0.7f);
                so.FindProperty("speed").floatValue = 6.5f + Hash(1303, i) * 1.5f;
                so.FindProperty("phase").floatValue = i * 0.23f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            Doves(parent, note);

            // 猫。郵便ポストの石の柱の上で、道を眺めて時々首を回す
            Swapper(parent, "Cat", new[] { CatShape("CatAhead", 0f, 0f), CatShape("CatLeft", -48f, 6f), CatShape("CatRight", 42f, -4f), CatShape("CatDown", 8f, 24f) },
                PostBoxAt + new Vector3(0.05f, 1.58f, 0.02f), 20f, 5, 1.6f, 5.5f);

            // 門の近くの羊。草を食んでは頭を上げる
            var ewes = new[] { new Vector4(-63.4f, -7.2f, 60f, 0f), new Vector4(-60.9f, -8.2f, 300f, 0f), new Vector4(-67.4f, -9.2f, 140f, 0f) };
            var graze = SheepShape("EweGraze", 1);
            var raised = SheepShape("EweRaised", 0);
            for (var i = 0; i < ewes.Length; i++)
                Swapper(parent, "Ewe" + i, new[] { graze, raised }, new Vector3(ewes[i].x, 0f, ewes[i].y), ewes[i].z, 11 + i, 2.5f, 7f);

            // 鴨。池の上をゆっくり漂う
            var drake = DuckShape("Drake", true);
            var hen = DuckShape("DuckHen", false);
            for (var i = 0; i < 4; i++)
            {
                var at = PondAt + new Vector3(-1.9f + i * 1.15f, 0.02f, 0.5f - (i % 2) * 0.9f);
                var duck = Creature<Hover>(parent, "Duck" + i, i % 3 == 0 ? drake : hen, at, 60f + i * 47f);
                var so = new SerializedObject(duck);
                so.FindProperty("lift").floatValue = 0.008f;
                so.FindProperty("drift").floatValue = 0.55f;
                so.FindProperty("rate").floatValue = 0.22f + i * 0.03f;
                so.FindProperty("bank").floatValue = 1.5f;
                so.FindProperty("phase").floatValue = i * 1.9f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Folk(parent, note);
            note.AppendFormat("村の生き物 {0} 個", parent.childCount).AppendLine();
        }

        static void Meshes(SerializedProperty list, Mesh[] all)
        {
            list.arraySize = all.Length;
            for (var i = 0; i < all.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
        }

        static T Creature<T>(Transform parent, string name, Mesh mesh, Vector3 at, float yaw) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = SwatchMat();
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.AddComponent<T>();
        }

        static void Swapper(Transform parent, string name, Mesh[] poses, Vector3 at, float yaw, int seed, float shortest, float longest)
        {
            var swap = Creature<PoseSwap>(parent, name, poses[0], at, yaw);
            // 羊は大きいので影を落とす
            if (longest > 6f) swap.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            var so = new SerializedObject(swap);
            Meshes(so.FindProperty("poses"), poses);
            so.FindProperty("seed").intValue = seed;
            so.FindProperty("hold").vector2Value = new Vector2(shortest, longest);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>路地の鳩。形とマテリアルは場面 4 で焼いた物をそのまま使う</summary>
        static void Doves(Transform parent, StringBuilder note)
        {
            var names = System.Enum.GetNames(typeof(Pigeon.Shape));
            var poses = new Mesh[names.Length];
            for (var i = 0; i < names.Length; i++)
            {
                poses[i] = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/generated/dive/Pigeon" + names[i] + ".asset");
                if (poses[i] == null) { note.AppendLine("鳩の形が無い: " + names[i]); return; }
            }
            var spots = new[]
            {
                new Vector3(-57.0f, 0.02f, 0.9f), new Vector3(-56.4f, 0.02f, 1.5f), new Vector3(-55.4f, 0.02f, 1.1f),
                new Vector3(-27.2f, 0.02f, -1.3f), new Vector3(-26.3f, 0.02f, -0.8f),
            };
            for (var i = 0; i < spots.Length; i++)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Dive/Pigeon" + (i % 3 == 1 ? 1 : 0) + ".mat");
                if (mat == null) { note.AppendLine("鳩のマテリアルが無い"); return; }
                var bird = Creature<Pigeon>(parent, "Dove" + i, poses[0], spots[i], i * 97f);
                bird.GetComponent<MeshRenderer>().sharedMaterial = mat;
                // モリバトは街の鳩より大きい
                bird.transform.localScale = Vector3.one * 1.2f;
                var so = new SerializedObject(bird);
                Meshes(so.FindProperty("poses"), poses);
                so.FindProperty("leg").enumValueIndex = (int)Pigeon.Leg.Stays;
                so.FindProperty("seed").intValue = 40 + i;
                so.FindProperty("lag").floatValue = Mathf.Repeat(i * 0.37f, 1f);
                so.FindProperty("yaw").floatValue = i * 97f;
                so.FindProperty("spot").vector3Value = spots[i];
                so.FindProperty("roam").floatValue = 0.7f;
                so.FindProperty("yard").vector4Value = new Vector4(-79f, 16f, -1.9f, 1.9f);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ---- 形 -------------------------------------------------------------------------

        /// <summary>溜めた形を mesh のアセットにして返す。置いた物は捨てる</summary>
        static Mesh Shape(Bank b, string name)
        {
            var go = b.Emit(null, "Alive" + name, SwatchMat(), false, Generated);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            return mesh;
        }

        /// <summary>
        /// 飛ぶ鳥。前は +z。wing は翼の上げ下げの度。rook ならミヤマガラス（翼が広く尾が扇）、でなければツバメ（細い翼と二股の尾）。
        /// 320×180 で鳥に見えるよう、ツバメは実寸の 1.3 倍
        /// </summary>
        static Mesh BirdShape(string name, float wing, bool rook)
        {
            var b = new Bank { Texel = 1f };
            var back = rook ? SwBlack : SwNavy;
            var belly = rook ? SwBlack : SwWhite;
            var s = rook ? 1f : 0.55f;
            Blob(b, Vector3.zero, new Vector3(0.075f, 0.07f, 0.21f) * s, Quaternion.identity, back);
            Blob(b, new Vector3(0f, -0.018f, 0.02f) * s, new Vector3(0.066f, 0.062f, 0.17f) * s, Quaternion.identity, belly);
            Blob(b, new Vector3(0f, 0.02f, 0.21f) * s, new Vector3(0.05f, 0.05f, 0.075f) * s, Quaternion.identity, back);
            Tint(b, new Vector3(0f, 0.01f, 0.31f) * s, new Vector3(0.025f, 0.025f, rook ? 0.10f : 0.04f) * s, Quaternion.identity, rook ? SwCarPaint : SwBlack);
            var span = rook ? 0.46f : 0.25f;
            foreach (var side in new[] { -1f, 1f })
            {
                var inner = Quaternion.Euler(0f, 0f, side * wing);
                var outer = Quaternion.Euler(0f, 0f, side * wing * 0.35f);
                var r0 = new Vector3(side * 0.04f * s, 0.02f * s, 0.10f * s);
                var r1 = new Vector3(side * 0.04f * s, 0.02f * s, -0.09f * s);
                var m0 = r0 + inner * new Vector3(side * span * 0.45f, 0f, rook ? 0.05f : 0.02f);
                var m1 = r1 + inner * new Vector3(side * span * 0.45f, 0f, rook ? -0.02f : 0.01f);
                var t0 = m0 + outer * new Vector3(side * span * 0.6f, 0f, rook ? -0.05f : -0.09f);
                var t1 = m1 + outer * new Vector3(side * span * (rook ? 0.5f : 0.58f), 0f, rook ? -0.03f : -0.06f);
                foreach (var n in new[] { Vector3.up, Vector3.down })
                {
                    TintFace(b, r0, r1, m1, m0, n, back);
                    TintFace(b, m0, m1, t1, t0, n, back);
                }
                // 尾
                var c = new Vector3(0f, 0.01f, -0.17f) * s;
                var e0 = c + new Vector3(side * (rook ? 0.085f : 0.05f), 0f, rook ? -0.17f : -0.15f);
                var e1 = c + new Vector3(side * 0.005f, 0f, rook ? -0.19f : -0.05f);
                foreach (var n in new[] { Vector3.up, Vector3.down })
                    TintFace(b, c + new Vector3(side * 0.03f, 0f, 0f), c, e1, e0, n, back);
            }
            return Shape(b, name);
        }

        /// <summary>留まったミヤマガラス。前は +z。足元が原点</summary>
        static Mesh PerchShape()
        {
            var b = new Bank { Texel = 1f };
            Blob(b, new Vector3(0f, 0.20f, 0f), new Vector3(0.085f, 0.095f, 0.19f), Quaternion.Euler(-28f, 0f, 0f), SwBlack);
            Blob(b, new Vector3(0f, 0.36f, 0.12f), new Vector3(0.055f, 0.06f, 0.075f), Quaternion.identity, SwBlack);
            Tint(b, new Vector3(0f, 0.35f, 0.22f), new Vector3(0.03f, 0.03f, 0.10f), Quaternion.Euler(8f, 0f, 0f), SwCarPaint);
            Tint(b, new Vector3(0f, 0.10f, -0.22f), new Vector3(0.09f, 0.025f, 0.22f), Quaternion.Euler(-24f, 0f, 0f), SwBlack);
            foreach (var x in new[] { -0.035f, 0.035f }) Tint(b, new Vector3(x, 0.055f, 0.02f), new Vector3(0.018f, 0.11f, 0.018f), Quaternion.identity, SwBlack);
            return Shape(b, "RookPerch");
        }

        /// <summary>座った猫。錆の混じった白黒。前は +z。turn は首の左右、nod は俯き</summary>
        static Mesh CatShape(string name, float turn, float nod)
        {
            var b = new Bank { Texel = 1f };
            Blob(b, new Vector3(0f, 0.13f, -0.06f), new Vector3(0.125f, 0.14f, 0.16f), Quaternion.identity, SwBlack);
            Blob(b, new Vector3(0f, 0.22f, 0.02f), new Vector3(0.09f, 0.17f, 0.10f), Quaternion.Euler(14f, 0f, 0f), SwBlack);
            Blob(b, new Vector3(0f, 0.20f, 0.065f), new Vector3(0.062f, 0.13f, 0.075f), Quaternion.Euler(8f, 0f, 0f), SwWhite);
            foreach (var x in new[] { -0.045f, 0.045f })
            {
                Tint(b, new Vector3(x, 0.09f, 0.11f), new Vector3(0.042f, 0.18f, 0.045f), Quaternion.identity, SwWhite);
                Tint(b, new Vector3(x, 0.018f, 0.135f), new Vector3(0.05f, 0.036f, 0.075f), Quaternion.identity, SwWhite);
            }
            var q = Quaternion.Euler(nod, turn, 0f);
            var h = new Vector3(0f, 0.405f, 0.055f);
            Blob(b, h, new Vector3(0.085f, 0.075f, 0.08f), q, SwBlack);
            Blob(b, h + q * new Vector3(0f, -0.022f, 0.052f), new Vector3(0.045f, 0.035f, 0.042f), q, SwWhite);
            foreach (var s in new[] { -1f, 1f })
            {
                var e = h + q * new Vector3(s * 0.05f, 0.05f, 0.005f);
                var tip = e + q * new Vector3(s * 0.016f, 0.075f, 0f);
                foreach (var n in new[] { 1f, -1f })
                    TintFace(b, e + q * new Vector3(-0.034f, 0f, 0f), e + q * new Vector3(0.034f, 0f, 0f), tip, tip, q * (Vector3.forward * n), SwBlack);
                Tint(b, h + q * new Vector3(s * 0.036f, 0.014f, 0.071f), new Vector3(0.024f, 0.018f, 0.012f), q, SwOchre);
            }
            // 柱の縁から垂らした尾
            Tint(b, new Vector3(0.12f, 0.03f, -0.02f), new Vector3(0.05f, 0.05f, 0.26f), Quaternion.Euler(0f, 24f, 0f), SwBlack);
            Tint(b, new Vector3(0.17f, 0.03f, 0.12f), new Vector3(0.045f, 0.045f, 0.12f), Quaternion.Euler(0f, -30f, 0f), SwWhite);
            return Shape(b, name);
        }

        static Mesh SheepShape(string name, int pose)
        {
            var b = new Banks();
            Sheep(b, Vector3.zero, 0f, pose, 91);
            return Shape(b.Swatch, name);
        }

        /// <summary>水に浮く鴨。drake なら緑の頭の雄</summary>
        static Mesh DuckShape(string name, bool drake)
        {
            var b = new Bank { Texel = 1f };
            Blob(b, new Vector3(0f, 0.06f, 0f), new Vector3(0.11f, 0.10f, 0.22f), Quaternion.Euler(-6f, 0f, 0f), drake ? SwChrome : SwLog);
            Blob(b, new Vector3(0f, 0.09f, 0.13f), new Vector3(0.08f, 0.09f, 0.10f), Quaternion.identity, drake ? SwOxblood : SwBench);
            Blob(b, new Vector3(0f, 0.24f, 0.19f), new Vector3(0.055f, 0.06f, 0.07f), Quaternion.identity, drake ? SwPlastic : SwLog);
            Tint(b, new Vector3(0f, 0.17f, 0.17f), new Vector3(0.06f, 0.12f, 0.06f), Quaternion.identity, drake ? SwPlastic : SwLog);
            Tint(b, new Vector3(0f, 0.225f, 0.28f), new Vector3(0.05f, 0.025f, 0.09f), Quaternion.identity, SwYellow);
            Tint(b, new Vector3(0f, 0.12f, -0.23f), new Vector3(0.08f, 0.04f, 0.12f), Quaternion.Euler(24f, 0f, 0f), drake ? SwBlack : SwLog);
            return Shape(b, name);
        }
    }
}
