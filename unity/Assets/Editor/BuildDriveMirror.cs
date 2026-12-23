using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>ルームミラーに映る後ろの景色（HalfAware/RearGlass）</summary>
    public static partial class BuildDrive
    {
        /// <summary>
        /// ルームミラーの鏡面。筐の暗い面のすぐ手前に、後ろの景色を描いた面（HalfAware/RearGlass）を一枚重ねる。
        /// 値は走っているあいだ <see cref="RearGlass"/> が渡す
        /// </summary>
        static void RearView(Transform car, Vector3 at, Quaternion lean, Vector2 size)
        {
            var w = size.x * 0.5f;
            var h = size.y * 0.5f;
            var mesh = Shape("RearGlass", 1f, b => b.Patch(
                new Vector3(-w, h, 0f), new Vector3(w, h, 0f), new Vector3(w, -h, 0f), new Vector3(-w, -h, 0f),
                Vector2.up, Vector2.one, Vector2.right, Vector2.zero));
            var old = car.Find("RearGlass");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var t = Piece(car, "RearGlass", mesh, Fresh("RearGlass", "HalfAware/RearGlass"));
            t.localPosition = at;
            t.localRotation = lean;
            var r = t.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            t.gameObject.AddComponent<RearGlass>();
        }

        /// <summary>帯ごとに、鏡の中を後ろへ去る灯りを決める。エンディングの車には渡さない（昼の道に街灯は無い）</summary>
        static void RearLamps(Transform car)
        {
            var glass = car.Find("RearGlass");
            if (glass == null) { Debug.LogWarning("ルームミラーの鏡面が無い"); return; }
            var so = new SerializedObject(glass.GetComponent<RearGlass>());
            var row = so.FindProperty("bands");
            row.arraySize = Bands;
            for (var i = 0; i < Bands; i++) Rear(row.GetArrayElementAtIndex(i), Color.black, 36f, 3.4f, 5.2f, 0f);
            Rear(row.GetArrayElementAtIndex(0), CityLampHue.linear * 1.6f, CityLampStep, CityLampAt - CityLampReach, 4.6f, 0.45f);
            Rear(row.GetArrayElementAtIndex(1), LampHue.linear * 2.2f, LampStep, LampAt - LampArm, 5.2f, 0.60f);
            // 市街は店の看板。最後の帯は、道の両脇が朝日を受けた麦
            row.GetArrayElementAtIndex(0).FindPropertyRelative("signs").floatValue = 0.9f;
            row.GetArrayElementAtIndex(Bands - 1).FindPropertyRelative("ground").colorValue = new Color(0.72f, 0.56f, 0.28f, 1f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Rear(SerializedProperty at, Color hue, float step, float side, float high, float wet)
        {
            at.FindPropertyRelative("hue").colorValue = hue;
            at.FindPropertyRelative("step").floatValue = step;
            at.FindPropertyRelative("side").floatValue = side;
            at.FindPropertyRelative("high").floatValue = high;
            at.FindPropertyRelative("wet").floatValue = wet;
            at.FindPropertyRelative("signs").floatValue = 0f;
            at.FindPropertyRelative("ground").colorValue = Color.clear;
        }

        /// <summary>名前のマテリアルを引く。無ければ作る。シェーダーは組み直すたびに結び直す</summary>
        static Material Fresh(string name, string shader)
        {
            var path = Materials + name + ".mat";
            var found = Shader.Find(shader);
            if (found == null) Debug.LogWarning(shader + " が見つからない");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(found) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = found;
            return m;
        }
    }
}
