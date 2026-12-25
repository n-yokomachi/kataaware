using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>腰から吊るした長いスカートの形（<see cref="SkirtHang"/>）</summary>
    public class SkirtHangTests
    {
        static readonly float[] Heights = { 1.04f, 0.87f, 0.48f, 0.08f };
        static readonly float[] Radii = { 0.13f, 0.17f, 0.215f, 0.265f };

        static SkirtHang Make()
        {
            var r = new float[SkirtHang.Down + 1, SkirtHang.Around];
            for (var g = 0; g <= SkirtHang.Down; g++)
                for (var i = 0; i < SkirtHang.Around; i++) r[g, i] = Radii[g];
            return new SkirtHang(Heights, r);
        }

        static Vector3[] Waist()
        {
            var w = new Vector3[SkirtHang.Around];
            for (var i = 0; i < w.Length; i++) w[i] = SkirtHang.Way(i) * Radii[0] + Vector3.up * Heights[0];
            return w;
        }

        /// <summary>腿の付け根の丸みと、前へ出した片脚（膝と足首）。forward は足首の前への出</summary>
        static Vector3[] Leg(float forward)
        {
            var p = new Vector3[SkirtHang.Around + 2];
            for (var i = 0; i < SkirtHang.Around; i++) p[i] = SkirtHang.Way(i) * Radii[1] + Vector3.up * Heights[1];
            p[SkirtHang.Around] = new Vector3(0f, 0.5f, forward * 0.6f);
            p[SkirtHang.Around + 1] = new Vector3(0f, 0.12f, forward);
            return p;
        }

        static float[] Pads(Vector3[] points)
        {
            var pads = new float[points.Length];
            for (var i = SkirtHang.Around; i < pads.Length; i++) pads[i] = 0.05f;
            return pads;
        }

        static void Solve(SkirtHang hang, float forward, int ticks)
        {
            var points = Leg(forward);
            hang.Solve(Waist(), points, Pads(points), points.Length, 0.03f, ticks);
        }

        [Test]
        public void AtRestItKeepsTheShapeItWasMadeIn()
        {
            var hang = Make();
            Solve(hang, 0f, 0);
            Assert.AreEqual(1f, hang.Spread, 1e-4f);
            for (var g = 0; g <= SkirtHang.Down; g++)
                for (var i = 0; i < SkirtHang.Around; i++)
                {
                    var to = SkirtHang.Way(i) * Radii[g] + Vector3.up * Heights[g];
                    Assert.Less(Vector3.Distance(to, hang.nodes[g, i]), 0.004f, "段 " + g + " 向き " + i);
                }
        }

        [Test]
        public void ALegStretchesItStraightInsteadOfBendingItLikeATube()
        {
            var hang = Make();
            Solve(hang, 0.4f, 0);
            // 前の帯は、腿の付け根から裾まで折れ曲がらない
            var upper = hang.nodes[2, 0] - hang.nodes[1, 0];
            var lower = hang.nodes[3, 0] - hang.nodes[2, 0];
            Assert.Less(Vector3.Angle(upper, lower), 12f);
            // 足首は布の内に収まる
            var ankle = Leg(0.4f)[SkirtHang.Around + 1];
            var k = Mathf.InverseLerp(hang.nodes[2, 0].y, hang.nodes[3, 0].y, ankle.y);
            Assert.Greater(Vector3.Lerp(hang.nodes[2, 0], hang.nodes[3, 0], k).z, ankle.z);
            // 後ろの帯は、前へ出した脚に引かれて後ろへ張り出したりしない
            var back = SkirtHang.Around / 2;
            Assert.Greater(hang.nodes[3, back].z, -Radii[3] - 0.01f);
        }

        [Test]
        public void TheClothKeepsItsLengthAndItsHemDoesNotGrow()
        {
            var hang = Make();
            Solve(hang, 0.35f, 0);
            var hem = 0f;
            for (var i = 0; i < SkirtHang.Around; i++)
            {
                hem += Vector3.Distance(hang.nodes[3, i], hang.nodes[3, (i + 1) % SkirtHang.Around]);
                for (var g = 0; g < SkirtHang.Down; g++)
                {
                    var rest = new Vector2(Radii[g + 1] - Radii[g], Heights[g] - Heights[g + 1]).magnitude;
                    Assert.AreEqual(rest * hang.squeeze[i], Vector3.Distance(hang.nodes[g, i], hang.nodes[g + 1, i]), 1e-3f);
                }
            }
            Assert.Less(hang.Spread, 1f, "前へ張った分だけ脇を狭める");
            Assert.Less(hem, 2f * Mathf.PI * Radii[3] * 1.1f, "裾の回りの長さはほとんど変わらない");
        }

        [Test]
        public void ItFallsBackInAFewTicksWithoutSwingingPast()
        {
            var hang = Make();
            Solve(hang, 0.5f, 0);
            var was = hang.nodes[3, 0].z;
            for (var t = 0; t < 14; t++)
            {
                Solve(hang, 0f, 1);
                Assert.LessOrEqual(hang.nodes[3, 0].z, was + 1e-4f, "戻る途中で前へ振れ戻らない");
                Assert.Greater(hang.nodes[3, 0].z, Radii[3] - 0.006f, "元の所より内へ行き過ぎない");
                was = hang.nodes[3, 0].z;
                if (t == 3) Assert.Less(was, Radii[3] + 0.05f, "四こまで、ほとんど戻っている");
            }
            Assert.IsFalse(hang.Falling);
            Assert.AreEqual(Radii[3], was, 0.004f);
        }

        [Test]
        public void TheHemStaysAboveTheFloorWhenTheWaistSinks()
        {
            var hang = Make();
            var waist = Waist();
            var points = Leg(0.2f);
            for (var i = 0; i < waist.Length; i++) waist[i] += Vector3.down * 0.2f;
            for (var i = 0; i < SkirtHang.Around; i++) points[i] += Vector3.down * 0.2f;
            hang.Solve(waist, points, Pads(points), points.Length, 0.03f, 0);
            for (var i = 0; i < SkirtHang.Around; i++) Assert.GreaterOrEqual(hang.nodes[3, i].y, 0.03f - 1e-4f);
        }
    }
}
