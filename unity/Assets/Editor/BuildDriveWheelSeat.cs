using UnityEngine;

namespace HalfAware.EditorTools
{
    public static partial class BuildDrive
    {
        // ---- 目が座席の真ん中に無い時の、ハンドルを握って座る形 ----------------
        //
        // エンディングの目は運転席の真ん中から窓の側へ寄せてある（BuildEnding.SeatAt）。
        // 腰を少し寄せ、残りは背を横へ倒して目に合わせる。手の握りは場面8のまま（ハンドルは動かない）

        /// <summary>腰から目までのうち、横へ倒れて動く長さのおおよそ。m。目のずれを倒す角へ直すのに使う。繰り返して解くので厳密でなくてよい</summary>
        const float LeanSpan = 0.45f;

        /// <summary>目に合わせる繰り返しの回数</summary>
        const int WheelSeatSteps = 8;

        /// <summary>
        /// ハンドルを握って座り、体の目が eye（世界の位置）に来る形を解く。場面8の握った形（<see cref="Sit"/>）から始め、
        /// 腰・足首・膝の狙いを窓の側へ hipShift（m）寄せる。横の残りは背を横へ倒して合わせ、上下と前後は腰を動かして合わせる。頭は立てたまま。
        /// 肘の狙い elbowR と elbowL は車の座標。
        /// lean は背を前へ倒す角。大きくすると首元が目の下から後ろへ離れる。
        /// twist は左の肩を後ろへ引く角、dropL は左の肩を下げる角。
        /// 解いた狙いを返す。体は解いた形のままにしておく（指も輪を握っている）
        /// </summary>
        internal static BodyPoser.Sit WheelSeatAt(GameObject her, Animator an, Transform car, Vector3 eye, float hipShift, Vector3 elbowR, Vector3 elbowL, float lean = DriveLean, float twist = 0f, float dropL = 0f)
        {
            var s = Sit(car, true);
            var shift = car.TransformVector(new Vector3(hipShift, 0f, 0f));
            s.hips += shift;
            s.ankleL += shift;
            s.ankleR += shift;
            s.kneePoleL += shift;
            s.kneePoleR += shift;
            s.elbowPoleR = car.TransformPoint(elbowR);
            s.elbowPoleL = car.TransformPoint(elbowL);
            s.lean = lean;
            s.twist = twist;
            s.dropL = dropL;
            s.sideKeep = 1f;
            for (var i = 0; i < WheelSeatSteps; i++)
            {
                BodyPoser.Stand(an);
                BodyPoser.Pose(an, s);
                // 横のずれは体の右の向きで測る（横へ倒す角は体の右が正）。車や体の向きに寄らない
                var miss = eye - BodyPoser.Eyes(an);
                var right = an.transform.right;
                var across = Vector3.Dot(miss, right);
                s.side += Mathf.Atan2(across, LeanSpan) * Mathf.Rad2Deg;
                s.hips += miss - right * across;
            }
            BodyPoser.Stand(an);
            BodyPoser.Pose(an, s);
            // 指の握りは場面8と同じ
            var skin = Skin(her);
            System.Func<Vector3, float> gap = w => WheelGap(car.InverseTransformPoint(w));
            for (var k = 0; k < 2; k++)
            {
                BodyPoser.Close(an, k == 0, GripClose);
                BodyPoser.Wrap(an, skin, k == 0, gap, GripFingerMost, GripThumbMost, null, true);
            }
            return s;
        }

        /// <summary>
        /// <see cref="WheelSeatAt"/> で解いた形の出来を1行にする。値を詰める時に読む。
        /// 尻の下は <see cref="Lowest"/> と同じ範囲を、寄せた腰に合わせてずらして数える。
        /// 扉の内張りより外の頂点は、体と着せた服（ジャケット）を分けて数える
        /// </summary>
        internal static string WheelSeatReport(GameObject her, Animator an, Transform car, Vector3 eye, BodyPoser.Sit s)
        {
            var hips = car.InverseTransformPoint(an.GetBoneTransform(HumanBodyBones.Hips).position);
            var miss = car.InverseTransformVector(BodyPoser.Eyes(an) - eye) * 1000f;
            var low = float.MaxValue;
            foreach (var p in Baked(her))
            {
                var c = car.InverseTransformPoint(p);
                if (Mathf.Abs(c.x - hips.x) > 0.27f || c.z < -0.19f || c.z > 0.31f) continue;
                if (c.y < low) low = c.y;
            }
            int body, worn;
            PastCard(her, car, out body, out worn);
            return string.Format("運転席の主人公: 腰のボーン ({0:0.000}, {1:0.000}, {2:0.000})、横へ {3:0.0} 度、目のずれ ({4:0.0}, {5:0.0}, {6:0.0}) mm、" +
                "ハンドルの中へ入った体の頂点 {7} 個、扉の内張りより外の頂点 体 {8} 個・服 {9} 個、尻の下 {10:0.000}（座面 {11:0.000}）",
                hips.x, hips.y, hips.z, s.side, miss.x, miss.y, miss.z, InWheel(her, car), body, worn, low, DriverSeatTop);
        }

        /// <summary>扉の内張りの面（<see cref="CardIn"/>）より外へ出た頂点の数。体の肌 body と、着せた服や肌に貼り付いた物 worn に分ける。頭の影は除く</summary>
        static void PastCard(GameObject her, Transform car, out int body, out int worn)
        {
            body = 0;
            worn = 0;
            foreach (var smr in her.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                var count = 0;
                var mesh = new Mesh();
                try
                {
                    smr.BakeMesh(mesh, true);
                    foreach (var v in mesh.vertices)
                        if (car.InverseTransformPoint(smr.transform.TransformPoint(v)).x > CardIn) count++;
                }
                finally
                {
                    Object.DestroyImmediate(mesh);
                }
                if (SkinPoint.Rides(smr)) worn += count;
                else body += count;
            }
        }
    }
}
