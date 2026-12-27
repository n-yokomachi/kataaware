using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>ルームミラーと扉の鏡に映る後ろの景色（HalfAware/RearGlass）</summary>
    public static partial class BuildDrive
    {
        /// <summary>
        /// ルームミラーの鏡面。筐の暗い面のすぐ手前に、後ろの景色を描いた面（HalfAware/RearGlass）を一枚重ねる。
        /// 値は走っているあいだ <see cref="RearGlass"/> が渡す
        /// </summary>
        static void RearView(Transform car, Vector3 at, Quaternion lean, Vector2 size)
        {
            Reflect(car, "RearGlass", Fresh("RearGlass", "HalfAware/RearGlass"), at, lean, size);
        }

        /// <summary>
        /// 扉の鏡の鏡面。灯りを受ける一枚の絵では、朝の麦畑でも地面が灰色で、夜の街の灯りも映らないので、ルームミラーと同じ式で描く。
        /// 消失点は車の側へ寄せる。側ごとに寄せる向きが違うので、マテリアルを分ける
        /// </summary>
        static void WingViews(Transform car)
        {
            for (var s = 0; s < 2; s++)
            {
                var side = s == 0 ? -1f : 1f;
                var turn = WingTurn(side);
                var name = s == 0 ? "WingGlassL" : "WingGlassR";
                var mat = Fresh(name, "HalfAware/RearGlass");
                mat.SetVector("_View", new Vector4(WingGlass.x / WingGlass.y, side * -0.12f, 0.60f, 0f));
                EditorUtility.SetDirty(mat);
                Reflect(car, name, mat, WingAt(side) + turn * new Vector3(0f, 0f, -0.0390f), turn, WingGlass);
            }
        }

        /// <summary>後ろの景色を描く面を一枚置く。面は -z（運転席の側）を向く</summary>
        static void Reflect(Transform car, string name, Material mat, Vector3 at, Quaternion lean, Vector2 size)
        {
            var w = size.x * 0.5f;
            var h = size.y * 0.5f;
            var mesh = Shape(name, 1f, b => b.Patch(
                new Vector3(-w, h, 0f), new Vector3(w, h, 0f), new Vector3(w, -h, 0f), new Vector3(-w, -h, 0f),
                Vector2.up, Vector2.one, Vector2.right, Vector2.zero));
            var old = car.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var t = Piece(car, name, mesh, mat);
            t.localPosition = at;
            t.localRotation = lean;
            var r = t.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            t.gameObject.AddComponent<RearGlass>();
        }

        /// <summary>白線の位置。車の芯から右へ m。破線は道の真ん中、実線は道の左の端（<see cref="PaintMesh"/> と揃える）</summary>
        const float RearLane = LaneOffset, RearEdge = LaneOffset - RoadHalf + 0.18f;

        /// <summary>帯ごとに、鏡の中を後ろへ去る灯りと白線、道の色を決める。エンディングの車は <see cref="BuildEndingLand"/> が決める</summary>
        public static void RearLamps(Transform car)
        {
            var faces = car.GetComponentsInChildren<RearGlass>(true);
            if (faces.Length != 3) Debug.LogWarning("鏡面の数が合わない（ルームミラーと左右の扉で 3 のはずが " + faces.Length + "）");
            foreach (var face in faces) RearLamps(face);
        }

        static void RearLamps(RearGlass face)
        {
            var so = new SerializedObject(face);
            var row = so.FindProperty("bands");
            row.arraySize = Bands;
            for (var i = 0; i < Bands; i++) Rear(row.GetArrayElementAtIndex(i), Color.black, 36f, 3.4f, 5.2f, 0f);
            Rear(row.GetArrayElementAtIndex(0), CityLampHue.linear * 1.6f, CityLampStep, CityLampAt - CityLampReach, 4.6f, 0.45f);
            Rear(row.GetArrayElementAtIndex(1), LampHue.linear * 2.2f, LampStep, LampAt - LampArm, 5.2f, 0.60f);
            for (var i = 0; i < 2; i++) RearPaint(row.GetArrayElementAtIndex(i), 1f, RearLane, RearEdge);
            // 市街は店の看板。最後の帯は土の道で、両脇が朝日を受けた麦
            row.GetArrayElementAtIndex(0).FindPropertyRelative("signs").floatValue = 0.9f;
            RearGround(row.GetArrayElementAtIndex(Bands - 1), new Color(0.72f, 0.56f, 0.28f), new Color(0.50f, 0.385f, 0.27f));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>帯一つぶんの街灯。看板と、地面・道の色と、白線は無しに戻す</summary>
        public static void Rear(SerializedProperty at, Color hue, float step, float side, float high, float wet)
        {
            at.FindPropertyRelative("hue").colorValue = hue;
            at.FindPropertyRelative("step").floatValue = step;
            at.FindPropertyRelative("side").floatValue = side;
            at.FindPropertyRelative("high").floatValue = high;
            at.FindPropertyRelative("wet").floatValue = wet;
            at.FindPropertyRelative("signs").floatValue = 0f;
            at.FindPropertyRelative("ground").colorValue = Color.clear;
            at.FindPropertyRelative("road").colorValue = Color.clear;
            at.FindPropertyRelative("trees").colorValue = Color.clear;
            RearPaint(at, 0f, RearLane, RearEdge);
        }

        /// <summary>道の脇の地面と道の色を、鏡の前に見える色で渡す。霧の色から寄せた灰色を使わない</summary>
        public static void RearGround(SerializedProperty at, Color ground, Color road)
        {
            ground.a = road.a = 1f;
            at.FindPropertyRelative("ground").colorValue = ground;
            at.FindPropertyRelative("road").colorValue = road;
        }

        /// <summary>白線の濃さと、破線と左の端の実線の位置（車の芯から右へ m）</summary>
        public static void RearPaint(SerializedProperty at, float paint, float lane, float edge)
        {
            at.FindPropertyRelative("paint").floatValue = paint;
            at.FindPropertyRelative("lane").floatValue = lane;
            at.FindPropertyRelative("edge").floatValue = edge;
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
