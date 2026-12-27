using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>エンディングの車の鏡（HalfAware/RearGlass）に映る、帯ごとの道の脇の地面と道の色</summary>
    public static partial class BuildEndingLand
    {
        /// <summary>
        /// 鏡の中の地面と道と木立の色。sRGB。明けて走っている画面で、前の道の脇と道に見える色を拾った値。
        /// 木立があるのは、枝が道を覆う森とブナの並木だけ。帯の並び（<see cref="Route"/>）を替えても付いてくるように、景色から引く
        /// </summary>
        static void RearLook(Scene scene, out Color ground, out Color road, out Color trees)
        {
            trees = Color.clear;
            switch (scene)
            {
                case Scene.Forest: ground = Tone(116, 112, 70); road = Tone(130, 118, 92); trees = Tone(92, 110, 68); break;
                case Scene.Coast: ground = Tone(122, 134, 86); road = Tone(155, 137, 107); break;
                case Scene.Moor: ground = Tone(130, 112, 108); road = Tone(100, 101, 105); break;
                case Scene.Wheat: ground = Tone(164, 138, 80); road = Tone(134, 115, 86); break;
                case Scene.Pasture: ground = Tone(106, 110, 62); road = Tone(98, 90, 81); break;
                case Scene.Beech: ground = Tone(108, 72, 42); road = Tone(88, 60, 46); trees = Tone(84, 62, 34); break;
                // 前照灯は後ろの道を照らさないので、月明かりだけの色にする
                default: ground = Tone(36, 46, 42); road = Tone(38, 41, 52); break;
            }
        }

        static Color Tone(byte r, byte g, byte b)
        {
            return new Color32(r, g, b, 255);
        }

        /// <summary>車の三つの鏡面へ、帯の数だけ色を渡す。街灯と看板は無い。白線があるのは湖沿いの道だけで、道の真ん中（車の芯）を通る</summary>
        public static void Rear(Transform car)
        {
            foreach (var face in car.GetComponentsInChildren<RearGlass>(true))
            {
                var so = new SerializedObject(face);
                var row = so.FindProperty("bands");
                row.arraySize = Route.Length;
                for (var i = 0; i < Route.Length; i++)
                {
                    var at = row.GetArrayElementAtIndex(i);
                    BuildDrive.Rear(at, Color.black, 36f, 3.4f, 5.2f, 0f);
                    Color ground, road, trees;
                    RearLook(Route[i].scene, out ground, out road, out trees);
                    BuildDrive.RearGround(at, ground, road);
                    at.FindPropertyRelative("trees").colorValue = trees;
                    // 左の端の実線は無いので、鏡の外へ出す
                    if (Route[i].scene == Scene.Lake) BuildDrive.RearPaint(at, 1f, 0f, -100f);
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
