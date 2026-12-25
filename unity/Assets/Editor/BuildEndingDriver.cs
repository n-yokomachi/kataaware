using System.Text;
using UnityEditor;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 運転席の主人公の体。場面8と同じ体（<see cref="PlaceProtagonist.Body"/>）を Player の下に置き、
    /// ハンドルの9時と3時を握って座った形にする。頭は一人称のカメラに映さない。
    ///
    /// 目は座席の真ん中から窓の側へ <see cref="EndingView.lean"/> だけ寄せてある。まっすぐ座らせると頭が目からずれ、
    /// 左を向いた時に自分の肩や胸の中が映る。腰を <see cref="DriverShift"/> だけ寄せ、残りは背を窓の側へ倒して目に合わせる（<see cref="BuildDrive.WheelSeatAt"/>）。
    /// 走っている間のハンドルと両手は <see cref="EndingDriver"/> が動かす
    /// </summary>
    public static partial class BuildEnding
    {
        /// <summary>
        /// 腰と脚を座席の真ん中から窓の側へ寄せる量。m。この値で背はほぼまっすぐ立つ。
        /// 小さくすると背が窓の側へ倒れて左の肩が目に近づき、片割れを見る絵の隅を肩が大きく占める。大きくすると腰が扉へ近づく
        /// </summary>
        const float DriverShift = 0.25f;

        /// <summary>
        /// 背を前へ倒す角。度。場面8（20 度）のままでは、左の片割れを見下ろした時に開いた首元の縁が画面の隅に映る。
        /// 小さくすると首の穴から体の中が見える
        /// </summary>
        const float DriverLean = 46f;
        /// <summary>左の肩を後ろへ引く角と下げる角。度。片割れを見る時に、左の袖が片割れの膝に掛からず画面の端に収まる</summary>
        const float DriverTwist = 16f, DriverDropL = 10f;

        /// <summary>右の肘を寄せる所（車の座標）。扉の内張り（<see cref="BuildDrive.CardIn"/>）より内に置く</summary>
        static readonly Vector3 DriverElbowR = new Vector3(0.74f, 0.95f, 0.10f);

        /// <summary>左の肘を寄せる所（車の座標）。体が窓の側へ寄る分、場面8（x 0.03）より窓の側に置く</summary>
        static readonly Vector3 DriverElbowL = new Vector3(0.20f, 0.95f, 0.10f);

        /// <summary>走っている間にハンドルが自分で動く幅。度。場面8の自動で走る帯（DriveDirector の wheelDrift）と同じ値</summary>
        const float DriverWheelDrift = 2.5f;

        /// <summary>ハンドルが動く速さ。走った1mあたり。場面8（DriveDirector の wheelDriftRate）と同じ値</summary>
        const float DriverWheelDriftRate = 0.045f;

        /// <summary>
        /// 革の艶に掛ける値。1 は元の革（場面8など）と同じ。
        /// 片割れを見る拍では左の袖が画面の端から端へ延びるので、元の艶のままでは、夕日の帯で袖に太い光の筋が通り、目が片割れより先に袖へ行く
        /// </summary>
        const float DriverGloss = 0.72f;

        /// <summary>主人公の体を運転席に座らせ、ハンドルを回す部品を繋ぐ。<see cref="DriveWorld"/> を使うので Wire の後に呼ぶ</summary>
        static void Driver(Transform root, Transform car, PlayerController rig, StringBuilder note)
        {
            var player = rig.transform;
            var her = PlaceProtagonist.Body(player, BuildDrive.EyeLead, note);
            // 歩かないので、歩きの動きの部品は要らない
            var motion = her.GetComponent<BodyMotion>();
            if (motion != null) Object.DestroyImmediate(motion);
            Matte(her, note);
            var an = her.GetComponent<Animator>();
            // Player の根は目の高さにある（目の高さは0）。体の根はその分だけ下げる
            her.transform.localPosition += Vector3.down * PlayerController.StandingEyeHeight;

            var eye = player.TransformPoint(new Vector3(0f, 0f, BuildDrive.EyeLead));
            var sit = BuildDrive.WheelSeatAt(her, an, car, eye, DriverShift, DriverElbowR, DriverElbowL, DriverLean, DriverTwist, DriverDropL);
            note.AppendLine(BuildDrive.WheelSeatReport(her, an, car, eye, sit));

            var pose = her.AddComponent<SeatedPose>();
            var pso = new SerializedObject(pose);
            pso.FindProperty("animator").objectReferenceValue = an;
            pso.ApplyModifiedPropertiesWithoutUndo();
            // WheelHands は二つ目の形を当てている間だけ手を動かす。どちらの形でも同じ見た目になるよう、両方へ書く
            var held = BodyPoser.Capture(an);
            BodyPoser.Write(pose, "seated", held);
            BodyPoser.Write(pose, "alternate", held);

            // 動きを止めるとボーンが素の形へ戻るので、握った形の値を持っておき、止めてから書き戻す（片割れと同じ）。
            // 再生していない時の撮影でも握った形で映る
            var bones = her.GetComponentsInChildren<Transform>(true);
            var at = new Vector3[bones.Length];
            var turn = new Quaternion[bones.Length];
            for (var i = 0; i < bones.Length; i++) { at[i] = bones[i].localPosition; turn[i] = bones[i].localRotation; }
            an.enabled = false;
            for (var i = 0; i < bones.Length; i++) { bones[i].localPosition = at[i]; bones[i].localRotation = turn[i]; }

            var wheel = car.Find(WheelHands.WheelName);
            var world = root.GetComponent<DriveWorld>();
            if (wheel == null) note.AppendLine("車に " + WheelHands.WheelName + " が無いので、ハンドルと手は動かない");
            if (world == null) note.AppendLine("DriveWorld が無いので、ハンドルと手は動かない");
            var driver = her.AddComponent<EndingDriver>();
            var so = new SerializedObject(driver);
            so.FindProperty("pose").objectReferenceValue = pose;
            so.FindProperty("wheel").objectReferenceValue = wheel;
            so.FindProperty("world").objectReferenceValue = world;
            so.FindProperty("drift").floatValue = DriverWheelDrift;
            so.FindProperty("driftRate").floatValue = DriverWheelDriftRate;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>着ている革の艶を <see cref="DriverGloss"/> だけ抑える。元の革のマテリアルはほかの場面も使うので、写しだけを替える</summary>
        static void Matte(GameObject her, StringBuilder note)
        {
            var leather = AssetDatabase.LoadAssetAtPath<Material>(RocketboxJacket.LeatherPath(BuildRocketboxProtagonist.Chosen));
            if (leather == null) { note.AppendLine("ジャケットの革のマテリアルが無いので、袖の艶は元のまま"); return; }
            var path = Materials + "DriverLeather.mat";
            var matte = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (matte == null)
            {
                matte = new Material(leather);
                AssetDatabase.CreateAsset(matte, path);
            }
            else matte.CopyPropertiesFromMaterial(leather);
            matte.name = "DriverLeather";
            matte.SetFloat("_Smoothness", leather.GetFloat("_Smoothness") * DriverGloss);
            EditorUtility.SetDirty(matte);
            foreach (var r in her.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                var hit = false;
                for (var i = 0; i < mats.Length; i++)
                    if (mats[i] == leather) { mats[i] = matte; hit = true; }
                if (hit) r.sharedMaterials = mats;
            }
        }
    }
}
