using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面8の手動で運転する帯で、車が左右へ動いた量と向きの分だけ道と沿道と対向車の入れ物が逆へ動く</summary>
    public class DriveWorldVeerTests
    {
        GameObject root;
        DriveWorld world;
        Transform car;
        Transform road;
        Transform sides;
        Transform rush;

        [SetUp]
        public void Make()
        {
            root = new GameObject("Drive");
            root.hideFlags = HideFlags.HideAndDontSave;
            car = Child(root.transform, "Car");
            road = Child(root.transform, "Road");
            var tile = Child(road, "Tile0");
            sides = Child(Child(root.transform, "Roadsides"), "Band0");
            Child(sides, "Slice0");
            rush = Child(Child(root.transform, "Oncoming"), "Band0");
            Child(rush, "Slice0");
            // 沿道は道の右へ2m ずらして置いてあるとする。ずらした分は残る
            sides.localPosition = new Vector3(2f, 0f, 0f);
            world = root.AddComponent<DriveWorld>();
            var so = new SerializedObject(world);
            Fill(so.FindProperty("tiles"), tile);
            Fill(so.FindProperty("roadsides"), sides);
            Fill(so.FindProperty("oncoming"), rush);
            so.ApplyModifiedPropertiesWithoutUndo();
            world.Dress(0);
        }

        [TearDown]
        public void Clear()
        {
            Object.DestroyImmediate(root);
        }

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static void Fill(SerializedProperty row, Transform only)
        {
            row.arraySize = 1;
            row.GetArrayElementAtIndex(0).objectReferenceValue = only;
        }

        [Test]
        public void NothingMovesWhileTheCarKeepsItsLine()
        {
            world.Place();
            Assert.AreEqual(Vector3.zero, road.localPosition);
            Assert.AreEqual(new Vector3(2f, 0f, 0f), sides.localPosition, "組み立てた時の位置のまま");
            Assert.AreEqual(Quaternion.identity, road.localRotation);
        }

        [Test]
        public void MovingRightSlidesTheRoadLeft()
        {
            world.Place();
            world.Lateral = 1.5f;
            world.Place();
            Assert.AreEqual(-1.5f, road.localPosition.x, 1e-5f, "道は左へ");
            Assert.AreEqual(0.5f, sides.localPosition.x, 1e-5f, "沿道は組み立てた時の位置から同じだけ左へ");
            Assert.AreEqual(-1.5f, rush.localPosition.x, 1e-5f, "対向車も同じ");
            Assert.AreEqual(Vector3.zero, car.localPosition, "車は動かさない");
            Assert.AreEqual(Vector3.zero, root.transform.localPosition, "根も動かさない");
        }

        [Test]
        public void TurningRightSwingsTheRoadLeftAroundTheCar()
        {
            world.Place();
            world.Heading = 5f;
            world.Place();
            Assert.AreEqual(355f, road.localEulerAngles.y, 1e-3f, "道は左へ回る");
            // 車の100m 先の道の上の点は、車が右へ向いた分だけ左へ見える
            var ahead = road.TransformPoint(new Vector3(0f, 0f, 100f));
            Assert.Less(ahead.x, -8f);
            Assert.AreEqual(100f * Mathf.Cos(5f * Mathf.Deg2Rad), ahead.z, 1e-2f);
            Assert.AreEqual(Quaternion.identity, car.localRotation, "車は回さない");
        }

        [Test]
        public void GoingBackToTheLineRestoresTheBuiltPose()
        {
            world.Place();
            world.Lateral = 2f;
            world.Heading = -4f;
            world.Place();
            world.Lateral = 0f;
            world.Heading = 0f;
            world.Place();
            Assert.AreEqual(0f, road.localPosition.x, 1e-5f);
            Assert.AreEqual(2f, sides.localPosition.x, 1e-5f, "ずれが溜まらない");
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, sides.localRotation), 1e-3f);
        }
    }
}
