using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面8の朝の道。道のタイルと沿道の区切りを曲がった線に沿って横へずらして歪める</summary>
    public class DriveWorldBendTests
    {
        const int Count = 7;
        const float TileLength = 20f;

        /// <summary>沿道の区切りは道の右へ3mと上へ0.5mずらして置いてあるとする</summary>
        static readonly Vector3 SliceAt = new Vector3(3f, 0.5f, 0f);

        /// <summary>タイルの子の白線。区切りの中で右へ1.5mと前へ6mの所に30度回して置いてある</summary>
        static readonly Vector3 LineAt = new Vector3(1.5f, 0.01f, 6f);
        static readonly Quaternion LineTurn = Quaternion.Euler(0f, 30f, 0f);

        GameObject root;
        DriveWorld world;
        Transform road;
        Transform sides;
        Transform[] tiles;
        Transform[] grounds;
        Transform[] lines;
        Transform[] slices;
        Transform[] fields;
        Mesh surface;

        [SetUp]
        public void Make()
        {
            root = new GameObject("Drive");
            root.hideFlags = HideFlags.HideAndDontSave;
            road = Child(root.transform, "Road");
            tiles = Row(road, "Tile");
            // 道のタイルは舗装のメッシュを自分で持っている
            surface = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            foreach (var tile in tiles)
            {
                tile.gameObject.AddComponent<MeshFilter>().sharedMesh = surface;
                tile.gameObject.AddComponent<MeshRenderer>();
            }
            grounds = new Transform[Count];
            lines = new Transform[Count];
            for (var i = 0; i < Count; i++)
            {
                grounds[i] = Child(tiles[i], "Ground");
                lines[i] = Child(tiles[i], "Line");
                lines[i].localPosition = LineAt;
                lines[i].localRotation = LineTurn;
            }
            sides = Child(Child(root.transform, "Roadsides"), "Band0");
            slices = Row(sides, "Slice");
            fields = new Transform[Count];
            for (var i = 0; i < Count; i++)
            {
                slices[i].localPosition = SliceAt;
                fields[i] = Child(slices[i], "Field");
            }
            world = root.AddComponent<DriveWorld>();
            var so = new SerializedObject(world);
            var row = so.FindProperty("tiles");
            row.arraySize = Count;
            for (var i = 0; i < Count; i++) row.GetArrayElementAtIndex(i).objectReferenceValue = tiles[i];
            var bands = so.FindProperty("roadsides");
            bands.arraySize = 1;
            bands.GetArrayElementAtIndex(0).objectReferenceValue = sides;
            so.FindProperty("tileLength").floatValue = TileLength;
            so.ApplyModifiedPropertiesWithoutUndo();
            world.Dress(0);
        }

        [TearDown]
        public void Clear()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(surface);
        }

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static Transform[] Row(Transform parent, string name)
        {
            var row = new Transform[Count];
            for (var i = 0; i < Count; i++) row[i] = Child(parent, name + i);
            return row;
        }

        /// <summary>走り出した所から右へ曲がる道。140mで20度。前に並ぶタイルは全部この曲がりの中にある</summary>
        static RoadBend RightBend()
        {
            return new RoadBend(0f, 140f, 0f, 20f);
        }

        /// <summary>環の i 番目の区切りの前後の位置。走り出した所では最後の1枚だけ車の後ろへ回る</summary>
        static float Slot(int i)
        {
            return i == Count - 1 ? -TileLength : i * TileLength;
        }

        /// <summary>part の中の点 p が入れ物 box の中でどこにあるか</summary>
        static Vector3 In(Transform box, Transform part, Vector3 p)
        {
            return box.InverseTransformPoint(part.TransformPoint(p));
        }

        /// <summary>区切りの中で (x, y, z) にある点が曲がった線に沿って歪めた後に入れ物の中で来る所</summary>
        static Vector3 Sheared(RoadBend bend, int i, Vector3 p)
        {
            var near = bend.Shift(0f, Slot(i));
            var far = bend.Shift(0f, Slot(i) + TileLength);
            return new Vector3(p.x + near + (far - near) / TileLength * p.z, p.y, Slot(i) + p.z);
        }

        static void Same(Vector3 want, Vector3 got, string what)
        {
            Assert.Less(Vector3.Distance(want, got), 1e-4f, what + "。" + want + " のはずが " + got);
        }

        static void Same(Quaternion want, Quaternion got, string what)
        {
            Assert.Less(Quaternion.Angle(want, got), 1e-2f, what);
        }

        [Test]
        public void WithoutABendTheTilesStayInAStraightLine()
        {
            world.Rewind();
            for (var i = 0; i < Count; i++)
            {
                Same(new Vector3(0f, 0f, Slot(i)), tiles[i].localPosition, "タイル" + i);
                Assert.AreEqual(Quaternion.identity, tiles[i].localRotation);
                Assert.AreEqual(Vector3.one, tiles[i].localScale);
                Assert.AreEqual(LineAt, lines[i].localPosition, "子には触らない");
            }
        }

        [Test]
        public void TheTilesKeepTheirPlaceAlongTheRoadAndShiftSideways()
        {
            var bend = RightBend();
            world.Bend = bend;
            world.Rewind();
            for (var i = 0; i < Count; i++)
            {
                Assert.AreEqual(Slot(i), tiles[i].localPosition.z, 1e-4f, "タイル" + i + "の前後の位置は真っ直ぐな道と同じ");
                Assert.AreEqual(bend.Shift(0f, Slot(i)), tiles[i].localPosition.x, 1e-4f, "手前の端は曲がった線の上");
            }
            for (var i = 1; i < Count - 1; i++)
                Assert.Greater(tiles[i].localPosition.x, tiles[i - 1].localPosition.x, "右の曲がりでは先のタイルほど右にある");
            Assert.AreEqual(0f, tiles[Count - 1].localPosition.x, 1e-5f, "後ろのタイルは曲がる前の真っ直ぐな道の上");
        }

        [Test]
        public void EveryPointOfATileLandsOnTheShearedRoad()
        {
            var bend = RightBend();
            world.Bend = bend;
            world.Rewind();
            var points = new[]
            {
                new Vector3(-50f, 0f, 0f), new Vector3(50f, 0f, 0f), new Vector3(-50f, 0f, 20f), new Vector3(50f, 0f, 20f), new Vector3(4f, 0.3f, 7f),
            };
            for (var i = 0; i < Count; i++)
                foreach (var p in points)
                    Assert.Less(Vector3.Distance(Sheared(bend, i, p), In(road, grounds[i], p)), 2e-3f, "タイル" + i + "の " + p);
        }

        [Test]
        public void EachTileMeetsTheNextAcrossTheWholeWidth()
        {
            world.Bend = RightBend();
            world.Rewind();
            for (var i = 0; i < Count - 2; i++)
                foreach (var x in new[] { -60f, 0f, 60f })
                {
                    var end = In(road, grounds[i], new Vector3(x, 0f, TileLength));
                    var start = In(road, grounds[i + 1], new Vector3(x, 0f, 0f));
                    Assert.Less(Vector3.Distance(end, start), 3e-3f, "タイル" + i + "の奥の端と次の手前の端。横へ " + x + " m");
                }
        }

        [Test]
        public void AChildKeepsItsPlaceAndTurnOnTheTile()
        {
            var bend = RightBend();
            world.Bend = bend;
            world.Rewind();
            for (var i = 0; i < Count; i++)
            {
                Assert.Less(Vector3.Distance(Sheared(bend, i, LineAt), In(road, lines[i], Vector3.zero)), 2e-3f, "白線" + i + "の位置");
                // 白線の前へ1m進んだ点。組み立てた時の向きのまま歪む
                var tip = LineAt + LineTurn * Vector3.forward;
                Assert.Less(Vector3.Distance(Sheared(bend, i, tip), In(road, lines[i], Vector3.forward)), 2e-3f, "白線" + i + "の向き");
            }
        }

        [Test]
        public void ATilesOwnMeshIsDrawnByAChildWhileTheRoadBends()
        {
            var bend = RightBend();
            world.Bend = bend;
            world.Rewind();
            var p = new Vector3(5f, 0f, 20f);
            for (var i = 0; i < Count; i++)
            {
                Assert.IsFalse(tiles[i].GetComponent<MeshRenderer>().enabled, "タイル" + i + "自身は描かない。子の分の回転を受けられない");
                Assert.AreEqual(3, tiles[i].childCount, "地面と白線に代わりの子が加わる");
                var stand = tiles[i].GetChild(2);
                Assert.AreSame(surface, stand.GetComponent<MeshFilter>().sharedMesh);
                Assert.IsTrue(stand.GetComponent<MeshRenderer>().enabled);
                Assert.Less(Vector3.Distance(Sheared(bend, i, p), In(road, stand, p)), 2e-3f, "タイル" + i + "の舗装の点");
                Assert.AreEqual(1, slices[i].childCount, "メッシュを持たない区切りには作らない");
            }
            world.Bend = null;
            world.Rewind();
            for (var i = 0; i < Count; i++)
            {
                Assert.IsTrue(tiles[i].GetComponent<MeshRenderer>().enabled, "タイル" + i + "が自分で描く形へ戻る");
                Assert.AreEqual(2, tiles[i].childCount, "代わりの子は残さない");
            }
        }

        [Test]
        public void ASliceKeepsItsOffsetFromTheRoad()
        {
            var bend = RightBend();
            world.Bend = bend;
            world.Rewind();
            var p = new Vector3(40f, 0.2f, 5f);
            for (var i = 0; i < Count; i++)
            {
                Assert.AreEqual(SliceAt.x + bend.Shift(0f, Slot(i)), slices[i].localPosition.x, 1e-4f, "区切り" + i + "は道から右へ3mのまま");
                Assert.AreEqual(SliceAt.y, slices[i].localPosition.y, 1e-6f);
                Assert.Less(Vector3.Distance(Sheared(bend, i, p) + SliceAt, In(sides, fields[i], p)), 2e-3f, "区切り" + i + "の畑の点");
            }
        }

        [Test]
        public void WhereTheRoadIsStillStraightNothingMoves()
        {
            // 最初の曲がりが見えている道より先にある
            world.Bend = new RoadBend(500f, 140f, 0f, 20f);
            world.Rewind();
            var p = new Vector3(60f, 0f, 20f);
            for (var i = 0; i < Count; i++)
                Assert.Less(Vector3.Distance(new Vector3(p.x, 0f, Slot(i) + p.z), In(road, grounds[i], p)), 1e-3f, "タイル" + i);
        }

        [Test]
        public void TakingTheBendAwayPutsEverythingBack()
        {
            world.Bend = RightBend();
            world.Rewind();
            // 途中で別の曲がりへ替えても覚えた形は組み立てた時の物のまま
            world.Bend = new RoadBend(0f, 140f, 0f, -20f);
            world.Rewind();
            world.Bend = null;
            world.Rewind();
            for (var i = 0; i < Count; i++)
            {
                Same(new Vector3(0f, 0f, Slot(i)), tiles[i].localPosition, "タイル" + i);
                Same(Quaternion.identity, tiles[i].localRotation, "タイル" + i + "の向き");
                Same(Vector3.one, tiles[i].localScale, "タイル" + i + "の拡大");
                Same(Vector3.zero, grounds[i].localPosition, "地面" + i);
                Same(Quaternion.identity, grounds[i].localRotation, "地面" + i + "の向き");
                Same(LineAt, lines[i].localPosition, "白線" + i);
                Same(LineTurn, lines[i].localRotation, "白線" + i + "の向き");
                Same(new Vector3(SliceAt.x, SliceAt.y, Slot(i)), slices[i].localPosition, "区切り" + i + "の横のずらしも組み立てた時の値へ戻る");
                Same(Vector3.one, slices[i].localScale, "区切り" + i + "の拡大");
            }
        }

        /// <summary>沿道の区切りに載っている村の入口。区切りの中で左へ30 mと前へ9 mの所に20度回して置いてある</summary>
        static readonly Vector3 GateAt = new Vector3(-30f, 0f, 9f);
        static readonly Quaternion GateTurn = Quaternion.Euler(0f, 20f, 0f);

        Transform Gate(int slice)
        {
            var gate = Child(slices[slice], "Gate");
            gate.localPosition = GateAt;
            gate.localRotation = GateTurn;
            return gate;
        }

        [Test]
        public void AThingStoodApartIsPutBeyondTheRingWhereASliceWouldBegin()
        {
            var gate = Gate(5);
            world.Rewind();
            Assert.AreEqual(220f, world.Stand(gate, 205f), 1e-4f, "区切りの長さの倍数へ切り上げる");
            Same(SliceAt + GateAt + Vector3.forward * 220f, In(sides, gate, Vector3.zero), "環のいちばん奥（100 m）より先に置ける");
            Assert.AreNotSame(slices[5], gate.parent, "元の区切りからは外れる");
            Assert.AreEqual(Count + 1, sides.childCount);
            // 環は外した物を載せる区切りを数えない。数えると一周の長さが変わって並びが崩れる
            world.Rewind();
            for (var i = 0; i < Count; i++)
                Assert.AreEqual(Slot(i), slices[i].localPosition.z, 1e-4f, "区切り" + i + "の並びは外す前と同じ");
            Same(SliceAt + GateAt + Vector3.forward * 220f, In(sides, gate, Vector3.zero), "並べ直しても同じ所");
        }

        [Test]
        public void AThingStoodApartBendsWithTheRoadLikeTheSliceAtThatPlace()
        {
            var gate = Gate(5);
            var bend = RightBend();
            world.Bend = bend;
            world.Rewind();
            // 環の3番目の区切り（60 m先）と同じ所へ置く。そこの区切りに載っている時と同じ形に歪む
            Assert.AreEqual(60f, world.Stand(gate, 60f), 1e-4f);
            var tip = GateAt + GateTurn * Vector3.forward;
            Assert.Less(Vector3.Distance(Sheared(bend, 3, GateAt) + SliceAt, In(sides, gate, Vector3.zero)), 2e-3f, "位置");
            Assert.Less(Vector3.Distance(Sheared(bend, 3, tip) + SliceAt, In(sides, gate, Vector3.forward)), 2e-3f, "向き");
            // 元の区切りは入口が無いまま歪み続ける
            var p = new Vector3(40f, 0.2f, 5f);
            Assert.Less(Vector3.Distance(Sheared(bend, 5, p) + SliceAt, In(sides, fields[5], p)), 2e-3f, "元の区切りの畑の点");
        }

        [Test]
        public void StandRefusesWhatIsNotOnASliceOfTheBandOnShow()
        {
            var gate = Gate(5);
            world.Rewind();
            Assert.Less(world.Stand(null, 200f), 0f);
            Assert.Less(world.Stand(lines[0], 200f), 0f, "道のタイルの子は沿道の区切りに載っていない");
            Assert.Less(world.Stand(slices[2], 200f), 0f, "区切りそのものは外せない");
            Assert.AreEqual(Count, sides.childCount, "断った時は何も作らない");
            Assert.Greater(world.Stand(gate, 200f), 0f);
            Assert.Less(world.Stand(fields[1], 200f), 0f, "外せるのは1つだけ");
            Assert.AreSame(slices[1], fields[1].parent);
        }

        [Test]
        public void DressingAgainPutsTheThingBackOnItsSlice()
        {
            var gate = Gate(5);
            world.Bend = RightBend();
            world.Rewind();
            world.Stand(gate, 200f);
            world.Bend = null;
            world.Dress(0);
            world.Rewind();
            Assert.AreSame(slices[5], gate.parent);
            Same(GateAt, gate.localPosition, "区切りの中の位置");
            Same(GateTurn, gate.localRotation, "区切りの中の向き");
            Assert.AreEqual(Count, sides.childCount, "外した物を載せる区切りは残さない");
            for (var i = 0; i < Count; i++)
                Assert.AreEqual(Slot(i), slices[i].localPosition.z, 1e-4f, "区切り" + i);
        }

        [Test]
        public void TheCarMovingSidewaysStillSlidesTheWholeRoad()
        {
            world.Bend = RightBend();
            world.Lateral = 1.5f;
            world.Rewind();
            Assert.AreEqual(-1.5f, road.localPosition.x, 1e-5f, "道の入れ物は車が動いた分だけ逆へ動く");
            Assert.AreEqual(0f, tiles[0].localPosition.x, 1e-4f, "タイルは入れ物の中で曲がった線に沿ったまま");
        }
    }
}
