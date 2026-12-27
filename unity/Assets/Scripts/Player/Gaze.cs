using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 目を物へ向ける角度の決まり。調べた物や話す相手を画面の真ん中へ持ってくるのに使う（<see cref="PlayerController.Face"/>）。
    ///
    /// 角度は <see cref="PlayerController"/> の Yaw・Pitch と同じ取り方: x が左右（+z が 0 で東回りの度）、
    /// y が上下（度、下向きが正）。
    ///
    /// **目は体の前へ出ている**（<c>eyeLead</c>）。体ごと回ると目の置き場も体のまわりを回るので、
    /// 今の目の置き場から測った向きへ回すと、近い物ほど真ん中から外れる。左右は体の原点から測る（<see cref="Toward"/>）
    /// </summary>
    public static class Gaze
    {
        /// <summary>from から to を見る向き。重なっていれば 0</summary>
        public static Vector2 Angles(Vector3 from, Vector3 to)
        {
            var d = to - from;
            var flat = new Vector2(d.x, d.z).magnitude;
            if (flat < 1e-6f && Mathf.Abs(d.y) < 1e-6f) return Vector2.zero;
            return new Vector2(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(-d.y, flat) * Mathf.Rad2Deg);
        }

        /// <summary>
        /// 足元 foot（体の原点）に立ち、体の向き bodyYaw、目が体から見て eye（右・上・前、m）にあるとき、
        /// target を画面の真ん中に置く向き。
        /// turnsBody なら体ごと回るので、目の置き場も一緒に回る。首だけ振る（座っている）なら目の置き場は動かない
        /// </summary>
        public static Vector2 Toward(Vector3 foot, float bodyYaw, bool turnsBody, Vector3 eye, Vector3 target)
        {
            if (!turnsBody) return Angles(foot + Quaternion.Euler(0f, bodyYaw, 0f) * eye, target);
            // 体ごと回るなら、目は体の向きの線の上（横へ eye.x ずれた所）にある。
            // 体の原点から物への向きを、横のずれのぶんだけ戻せば、回ったあとの目から物がまっすぐ前に来る。
            // 目の置き場で測って回すのを繰り返すと、近い物ほど行き過ぎと戻りを繰り返して揃わない
            var flat = new Vector2(target.x - foot.x, target.z - foot.z);
            var far = flat.magnitude;
            var yaw = bodyYaw;
            if (far > 1e-4f)
            {
                yaw = Mathf.Atan2(flat.x, flat.y) * Mathf.Rad2Deg;
                if (Mathf.Abs(eye.x) > 1e-6f) yaw -= Mathf.Asin(Mathf.Clamp(eye.x / far, -1f, 1f)) * Mathf.Rad2Deg;
            }
            var a = Angles(foot + Quaternion.Euler(0f, yaw, 0f) * eye, target);
            // 物が目より体の近くにある（目の後ろ）ときは、測ると真後ろを向く。体の向きで答える
            a.x = yaw;
            return a;
        }

        /// <summary>
        /// 画面の高さ y（下の縁が 0、上の縁が 1）の所が、画面の真ん中から上へ何度の向きにあるか。fov は縦の画角。度。真ん中より下なら負
        /// </summary>
        public static float Rise(float y, float fov)
        {
            return Mathf.Atan((2f * y - 1f) * Mathf.Tan(Mathf.Clamp(fov, 1f, 179f) * 0.5f * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// eye から見て、target が画面の真ん中から degrees 度だけ上に見える時に、画面の真ん中に来る所。target の真下（degrees が負なら真上）で、
        /// 上から見た隔たりは target と同じ。ここへ目を向ける（<see cref="PlayerController.Face"/>）と、target は真ん中より上に見える
        /// </summary>
        public static Vector3 Under(Vector3 eye, Vector3 target, float degrees)
        {
            var d = target - eye;
            var flat = new Vector2(d.x, d.z).magnitude;
            if (flat < 1e-4f) return target;
            var up = Mathf.Clamp(Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg - degrees, -89f, 89f);
            return new Vector3(target.x, eye.y + flat * Mathf.Tan(up * Mathf.Deg2Rad), target.z);
        }

        /// <summary>
        /// 画面の真ん中から上へ degrees 度の向きが、画面のどの高さに見えるか（下の縁が 0、上の縁が 1）。<see cref="Rise"/> の逆。fov は縦の画角
        /// </summary>
        public static float Height(float degrees, float fov)
        {
            return 0.5f + Mathf.Tan(Mathf.Clamp(degrees, -89f, 89f) * Mathf.Deg2Rad) / (2f * Mathf.Tan(Mathf.Clamp(fov, 1f, 179f) * 0.5f * Mathf.Deg2Rad));
        }

        /// <summary>eye から見た物 thing の見かけの高さ。度。下の縁と上の縁の上下の角の差</summary>
        public static float Tall(Vector3 eye, Bounds thing)
        {
            // 上下の角は下向きが正なので、下の縁の角から上の縁の角を引く
            return Angles(eye, thing.center + Vector3.down * thing.extents.y).y - Angles(eye, thing.center + Vector3.up * thing.extents.y).y;
        }

        /// <summary>
        /// eye から見て、物 thing の上の縁を画面の高さ to に見せた時に、下の縁が見える画面の高さ（下の縁が 0、上の縁が 1）。fov は縦の画角。
        /// 帯の下の縁がこれより上にあると、物は帯に収まらない（<see cref="Between"/>）。左右の向きは物の真ん中
        /// </summary>
        public static float Foot(Vector3 eye, Bounds thing, float to, float fov)
        {
            return Height(Rise(to, fov) - Tall(eye, thing), fov);
        }

        /// <summary>
        /// eye から見て、物 thing を、画面の高さ from から to まで（下の縁が 0、上の縁が 1）の帯に見せる時に、画面の真ん中に来る所。fov は縦の画角。
        /// 帯に収まる物（見かけの高さ <see cref="Tall"/> が帯の高さ以下）は、下の縁を帯の下の縁に合わせる。
        /// 帯より高く見える物は、真ん中を帯の真ん中に合わせる。看板の字は板の真ん中に寄せてあるので、上と下の余白からはみ出す。
        /// 左右の向きは物の真ん中。画面の真ん中に枠を出したまま、読んでいる看板を枠の上の空きに見せるのに使う
        /// </summary>
        public static Vector3 Between(Vector3 eye, Bounds thing, float from, float to, float fov)
        {
            var low = Rise(from, fov);
            var high = Rise(to, fov);
            // 帯の高さちょうどの物を、数の誤差で収まらない側へ落とさない
            if (Tall(eye, thing) <= high - low + 1e-3f) return Under(eye, thing.center + Vector3.down * thing.extents.y, low);
            return Under(eye, thing.center, (low + high) * 0.5f);
        }

        /// <summary>
        /// 目を向ける動きの進み。k は経た秒を向ける秒で割った 0〜1。動き出しと止まりをなめらかにする（ease in と ease out）。
        ///
        /// **五次の曲線にする。** SmoothStep（三次）は速さこそ端で 0 になるが、加速は端でいきなり立ち上がって、
        /// いきなり止まる。五次（6k⁵ − 15k⁴ + 10k³）は加速も端で 0 なので、じわりと動き出し、じわりと止まる
        /// </summary>
        public static float Ease(float k)
        {
            k = Mathf.Clamp01(k);
            return k * k * k * (k * (k * 6f - 15f) + 10f);
        }

        /// <summary>速さに上限のある目の動き（<see cref="PlayerController.Follow"/>）の時計が、1フレームに進む上限。秒</summary>
        public const float StepMost = 0.05f;

        /// <summary>
        /// 速さに上限のある目の動きの時計を、このフレームに進める秒。
        ///
        /// 記憶の舞台を替えた直後の長いフレームでは dt が大きい。そのまま進めると向きが1フレームで大きく飛ぶ。
        /// <see cref="StepMost"/> までに抑えて、長いフレームの後も続きから回す
        /// </summary>
        public static float Step(float dt)
        {
            return Mathf.Clamp(dt, 0f, StepMost);
        }

        /// <summary>向き a と b の隔たり。度。左右は近い回り方で測り、上下と合わせた大きさ</summary>
        public static float Apart(Vector2 a, Vector2 b)
        {
            return new Vector2(Mathf.DeltaAngle(a.x, b.x), b.y - a.y).magnitude;
        }

        /// <summary>
        /// from から to へ、most 度までだけ回した向き。to までが most 度の内なら to。
        /// 追っている相手が1フレームで大きく動いても、目の回る速さの上限を超えさせない
        /// </summary>
        public static Vector2 Reach(Vector2 from, Vector2 to, float most)
        {
            var way = new Vector2(Mathf.DeltaAngle(from.x, to.x), to.y - from.y);
            var far = way.magnitude;
            if (far <= Mathf.Max(0f, most) || far < 1e-6f) return to;
            return from + way * (Mathf.Max(0f, most) / far);
        }

        /// <summary><see cref="Ease"/> がいちばん速く進む所（k = 0.5）の速さ。同じ秒を一定の速さで進む時の何倍か</summary>
        public const float EasePeak = 1.875f;

        /// <summary>
        /// angle 度を <see cref="Ease"/> で回す時に、いちばん速い所が毎秒 rate 度を超えない秒。least より短くはしない。
        /// 回る角度が大きいのに秒を変えないと、途中の絵が目で追えない
        /// </summary>
        public static float Seconds(float angle, float rate, float least)
        {
            if (rate <= 0f) return least;
            return Mathf.Max(least, Mathf.Abs(angle) * EasePeak / rate);
        }

        /// <summary>
        /// 左右の向き yaw を、toward から limit 度の所まで近づけた向き。もう limit 度の内にあれば yaw のまま。
        /// toward の左右どちらの側にあるかは変えない
        /// </summary>
        public static float Near(float yaw, float toward, float limit)
        {
            var off = Mathf.DeltaAngle(toward, yaw);
            limit = Mathf.Max(0f, limit);
            if (Mathf.Abs(off) <= limit) return yaw;
            return toward + Mathf.Sign(off) * limit;
        }

        /// <summary>
        /// from から to へ、k（0〜1）だけ寄せた向き。左右は近い回り方で回す。
        /// k は呼び手が時間から決める（端を滑らかにするなら <see cref="Ease"/> を掛けて渡す）
        /// </summary>
        public static Vector2 Blend(Vector2 from, Vector2 to, float k)
        {
            k = Mathf.Clamp01(k);
            return new Vector2(Mathf.LerpAngle(from.x, to.x, k), Mathf.Lerp(from.y, to.y, k));
        }

        /// <summary>
        /// 追っている相手が画面の真ん中から slack 度の内で動く間は目を動かさないための、追う先。
        /// now から want までが slack 度の内なら now、外なら want の slack 度だけ手前。
        /// 立っている相手は息と重心の移りで頭が 1〜4 cm 動く（<see cref="PersonMotion.Life"/>）。それに目が付いて行くと、
        /// 相手の頭が画面に張り付いて、背景と相手の足元のほうが揺れて見える
        /// </summary>
        public static Vector2 Slack(Vector2 now, Vector2 want, float slack)
        {
            var way = new Vector2(Mathf.DeltaAngle(now.x, want.x), want.y - now.y);
            var far = way.magnitude;
            slack = Mathf.Max(0f, slack);
            if (far <= slack) return now;
            return now + way * ((far - slack) / far);
        }

        /// <summary>
        /// 動いている相手を追うときの一フレーム分。lag 秒でおよそ 63% 詰める。
        /// 記憶の人はこまを落として段々に動く（<see cref="PersonMotion.Fps"/>）ので、そのまま貼り付けると目が跳ねる
        /// </summary>
        public static Vector2 Chase(Vector2 now, Vector2 want, float dt, float lag)
        {
            if (lag <= 0f) return want;
            return Blend(now, want, 1f - Mathf.Exp(-Mathf.Max(0f, dt) / lag));
        }
    }
}
