using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 立った人の前かがみ。股関節で骨盤ごと折り、残りを胸で丸める。腰は釣り合いを取って少し後ろへ引く。
    ///
    /// 背骨だけを曲げる <see cref="ArmReach.Lean"/> で深くかがむと、骨盤が立ったまま背が弓なりに丸まり、板を曲げたように見える。
    /// 人は物を取る時も座った人へ寄る時も、背をあまり曲げずに腰から折れる。
    ///
    /// 骨盤を回すと脚も一緒に回るので、足を留めている人は、この後で脚を曲げ直す（<see cref="PersonMotion.Reground"/>）。
    /// <see cref="Of"/> で読んだ時の姿勢から計算するので、同じ姿勢には一度だけ掛ける
    /// </summary>
    public struct HipHinge
    {
        /// <summary>前かがみのうち股関節で折る割合と、その上限。度</summary>
        public const float HipShare = 0.62f, HipMost = 36f;
        /// <summary>真横まで倒した時に腰を後ろへ引く長さ。m</summary>
        public const float BackMost = 0.06f;

        Vector3 hinge, chest, upper, neck, right, forward;
        float sway;

        /// <summary>今の姿勢を読む。seated は椅子に掛けた割合で、掛けた人の腰は座面の上で動かさない</summary>
        public static HipHinge Of(Animator an, Transform body, float seated = 0f)
        {
            var left = an.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var other = an.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            return new HipHinge
            {
                hinge = (left.position + other.position) * 0.5f,
                chest = an.GetBoneTransform(HumanBodyBones.Chest).position,
                upper = an.GetBoneTransform(HumanBodyBones.UpperChest).position,
                neck = an.GetBoneTransform(HumanBodyBones.Neck).position,
                right = body.right,
                forward = Vector3.ProjectOnPlane(body.forward, Vector3.up).normalized,
                sway = BackMost * (1f - seated),
            };
        }

        /// <summary>かがむ前の背の傾き。股関節から首を結ぶ線が、真上から前へ倒れた角。度</summary>
        public float Tilt
        {
            get
            {
                var up = neck - hinge;
                return Mathf.Atan2(Vector3.Dot(up, forward), up.y) * Mathf.Rad2Deg;
            }
        }

        /// <summary>degrees の前かがみを、股関節と胸に分ける</summary>
        public static void Split(float degrees, out float hip, out float back)
        {
            hip = Mathf.Min(degrees * HipShare, HipMost);
            back = degrees - hip;
        }

        Vector3 Shift(float degrees, float down)
        {
            return -forward * (sway * Mathf.Sin(degrees * Mathf.Deg2Rad)) + Vector3.down * down;
        }

        /// <summary>
        /// 首から先に付いた point（肩など）が、degrees かがんで腰を down m 落とし、首を level 度起こした後に来る所。
        /// 腕を届かせるのに要る前かがみを、姿勢を変えずに探すのに使う
        /// </summary>
        public Vector3 Carried(Vector3 point, float degrees, float down, float level)
        {
            float hip, back;
            Split(degrees, out hip, out back);
            var fold = Quaternion.AngleAxis(hip, right);
            var curl = Quaternion.AngleAxis(back * 0.5f, right);
            var from = hinge + Shift(degrees, down);
            Vector3 c = from + fold * (chest - hinge), u = from + fold * (upper - hinge), n = from + fold * (neck - hinge), p = from + fold * (point - hinge);
            u = c + curl * (u - c);
            n = c + curl * (n - c);
            p = c + curl * (p - c);
            n = u + curl * (n - u);
            p = u + curl * (p - u);
            return n + Quaternion.AngleAxis(-level, right) * (p - n);
        }

        /// <summary>degrees かがんで、腰を down m 落とす</summary>
        public void Apply(Animator an, float degrees, float down)
        {
            float hip, back;
            Split(degrees, out hip, out back);
            var hips = an.GetBoneTransform(HumanBodyBones.Hips);
            var fold = Quaternion.AngleAxis(hip, right);
            hips.SetPositionAndRotation(hinge + fold * (hips.position - hinge) + Shift(degrees, down), fold * hips.rotation);
            var curl = Quaternion.AngleAxis(back * 0.5f, right);
            foreach (var b in new[] { HumanBodyBones.Chest, HumanBodyBones.UpperChest })
            {
                var t = an.GetBoneTransform(b);
                t.rotation = curl * t.rotation;
            }
        }
    }
}
