using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 朝の村の人。看板から家並みまでの間に、遠くで暮らしている人を二人だけ見せる。
    /// <list type="bullet">
    /// <item><description>道の先を犬と歩いていく男。主人公が車を離れると歩き出し、家 A と家 B の間のフットパスへ折れて、奥の生け垣の陰で消える（<see cref="VillageStroll"/>）</description></item>
    /// <item><description>牧場の奥で羊を見て回る農夫。塀と池の向こうで、道からは 17 m より近づけない（<see cref="CrowdWalk"/>）</description></item>
    /// </list>
    /// どちらも声は出さず、主人公を見ない。朝の入れ物（Hours/Morning/Alive）に置くので、夕方の庭の記憶では出ない
    /// </summary>
    public static partial class BuildVillage
    {
        static void Folk(Transform parent, StringBuilder note)
        {
            var nan = float.NaN;

            // 犬と歩く男。車の横から 21 m 先に立っていて、主人公が歩き出すと歩き出す
            var way = new[]
            {
                new Vector3(-55.0f, 0f, -0.7f), new Vector3(-33.0f, 0f, -0.7f), new Vector3(-28.0f, 0f, 0.3f), new Vector3(-25.6f, 0f, 2.2f),
                new Vector3((PlotAEast + PlotBWest) * 0.5f, 0f, 3.8f), new Vector3((PlotAEast + PlotBWest) * 0.5f, 0f, BackHedge + 1.2f),
                new Vector3(PlotAEast - 7f, 0f, BackHedge + 1.6f),
            };
            var walker = BuildAlleyCrowd.Villager(parent, "Walker", "Male_Adult_13", 0.35f, Generated, Materials);
            walker.transform.localPosition = way[0];
            walker.transform.localRotation = Quaternion.LookRotation(way[1] - way[0], Vector3.up);
            var gait = new Mesh[5];
            for (var i = 0; i < gait.Length; i++) gait[i] = DogShape("Dog" + i, i - 1);
            var dog = new GameObject("Dog");
            dog.transform.SetParent(walker.transform, false);
            dog.transform.localPosition = new Vector3(-0.75f, 0f, 0.9f);
            var filter = dog.AddComponent<MeshFilter>();
            filter.sharedMesh = gait[0];
            var skin = dog.AddComponent<MeshRenderer>();
            skin.sharedMaterial = SwatchMat();
            skin.shadowCastingMode = ShadowCastingMode.On;
            var so = new SerializedObject(walker.AddComponent<VillageStroll>());
            var ps = so.FindProperty("points");
            ps.arraySize = way.Length;
            for (var i = 0; i < way.Length; i++) ps.GetArrayElementAtIndex(i).vector3Value = way[i];
            so.FindProperty("dog").objectReferenceValue = filter;
            Meshes(so.FindProperty("gait"), gait);
            var gateZ = NorthEdge + 0.2f;
            so.FindProperty("gate").objectReferenceValue = FootpathLeaf(parent, new Vector3(way[4].x - 0.55f, 0f, gateZ));
            so.FindProperty("gateAt").floatValue = CrowdWalk.Length(new[] { way[0], way[1], way[2], way[3], way[4] }) - (way[4].z - gateZ);
            so.ApplyModifiedPropertiesWithoutUndo();

            // 農夫。納屋の口から羊の間を通って牧場の東まで。止まる所で納屋の中、羊、池を見る
            var farmer = BuildAlleyCrowd.Villager(parent, "Farmer", "Delivery_Male_01", 0.7f, Generated, Materials);
            BuildAlleyCrowd.Roam(farmer,
                new[] { new Vector3(-67.9f, 0f, -18.1f), new Vector3(-64.6f, 0f, -17.4f), new Vector3(-60.2f, 0f, -17.4f) },
                new[] { 3.5f, 2.5f, 5f }, new[] { 180f, nan, 60f }, 0.95f);
            farmer.transform.localRotation = Quaternion.Euler(0f, 78f, 0f);
            note.AppendLine("村の人 2 人と犬 1 匹");
        }

        /// <summary>フットパスの小門の戸。at は蝶番（西の柱）の足元。閉まった形で +x へ伸びる</summary>
        static Transform FootpathLeaf(Transform parent, Vector3 at)
        {
            var b = new Bank { Texel = 1f };
            foreach (var y in new[] { 0.55f, 1.05f }) b.Box(new Vector3(0.55f, y, 0f), new Vector3(0.98f, 0.08f, 0.06f));
            foreach (var x in new[] { 0.09f, 1.01f }) b.Box(new Vector3(x, 0.80f, 0f), new Vector3(0.07f, 0.58f, 0.05f));
            var go = new GameObject("FootpathLeaf");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = Shape(b, "FootpathLeaf");
            // 柵と同じ板。色の升のマテリアルはつやがあり、横木の上の面が朝の光で白い線になった
            go.AddComponent<MeshRenderer>().sharedMaterial = Pictured("VillageBoards", "VillageBoards.png", Color.white, 0.05f);
            return go.transform;
        }

        /// <summary>白黒の牧羊犬。前は +z、足元が原点。step は歩きのこま（0〜3）、-1 なら立った形</summary>
        static Mesh DogShape(string name, int step)
        {
            var b = new Bank { Texel = 1f };
            Blob(b, new Vector3(0f, 0.40f, -0.04f), new Vector3(0.12f, 0.14f, 0.30f), Quaternion.identity, SwBlack);
            Blob(b, new Vector3(0f, 0.41f, 0.20f), new Vector3(0.125f, 0.155f, 0.13f), Quaternion.identity, SwWhite);
            var nod = step < 0 ? 0f : step % 2 * 0.02f;
            Blob(b, new Vector3(0f, 0.58f - nod, 0.36f), new Vector3(0.075f, 0.075f, 0.095f), Quaternion.identity, SwBlack);
            // 首。胸の白から頭の後ろまで
            Blob(b, new Vector3(0f, 0.51f - nod * 0.5f, 0.285f), new Vector3(0.082f, 0.085f, 0.125f), Quaternion.Euler(-48f, 0f, 0f), SwWhite);
            Tint(b, new Vector3(0f, 0.56f - nod, 0.45f), new Vector3(0.062f, 0.06f, 0.13f), Quaternion.Euler(8f, 0f, 0f), SwWhite);
            foreach (var s in new[] { -1f, 1f })
                Tint(b, new Vector3(s * 0.055f, 0.66f - nod, 0.33f), new Vector3(0.045f, 0.07f, 0.03f), Quaternion.Euler(0f, 0f, s * -18f), SwBlack);
            // 尾。先が白い
            Tint(b, new Vector3(0f, 0.36f, -0.40f), new Vector3(0.05f, 0.05f, 0.26f), Quaternion.Euler(-32f, 0f, 0f), SwBlack);
            Tint(b, new Vector3(0f, 0.27f, -0.54f), new Vector3(0.05f, 0.05f, 0.08f), Quaternion.Euler(-20f, 0f, 0f), SwWhite);
            // 脚。対角の二本が揃って前後へ振れる
            for (var i = 0; i < 4; i++)
            {
                var side = i % 2 == 0 ? -1f : 1f;
                var front = i < 2;
                var pair = (side < 0f) == front ? 0f : Mathf.PI;
                var swing = step < 0 ? 0f : Mathf.Sin(step * Mathf.PI * 0.5f + pair) * 26f;
                var hip = new Vector3(side * 0.07f, 0.34f, front ? 0.18f : -0.24f);
                var q = Quaternion.Euler(-swing, 0f, 0f);
                Tint(b, hip + q * new Vector3(0f, -0.10f, 0f), new Vector3(0.055f, 0.22f, 0.06f), q, front ? SwWhite : SwBlack);
                Tint(b, hip + q * new Vector3(0f, -0.26f, 0f), new Vector3(0.045f, 0.16f, 0.05f), q, SwWhite);
            }
            return Shape(b, name);
        }
    }
}
