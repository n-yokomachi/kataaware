using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 煙草を口元へ運ぶ右手の形（<see cref="SmokeArmPose"/>）を書く。
    /// 指の形と煙草を挟む所は場面1のモニターの映り込みの右手と同じ解き方（<see cref="PlaceProtagonist.SolveSmokingArm"/>）で場面5の主人公から解く。
    /// 主人公のモデルやボーンを変えた時に走らせ直す。場面は開くが保存しない。終わったら開いていたシーンを開き直す
    /// </summary>
    public static class BuildSmokeArm
    {
        public const string AssetPath = "Assets/Resources/" + SmokeArmPose.Path + ".asset";
        /// <summary>アセットと今解いた形を同じとみなす違いの上限</summary>
        const float SameDegrees = 0.5f;
        const float SameMillimetres = 0.5f;

        [MenuItem("HalfAware/Build the smoking arm", false, 252)]
        public static void Menu()
        {
            var log = new StringBuilder();
            Build(log);
            Debug.Log(log);
        }

        /// <summary>batchmodeから呼ぶ入口。書けなければ例外を投げて終了コードを0以外にする</summary>
        public static void Batch()
        {
            var log = new StringBuilder();
            var written = Build(log);
            Debug.Log(log);
            if (!written) throw new Exception("煙草を口元へ運ぶ右手の形を書けなかった: " + log);
        }

        /// <summary>場面5を開いてアセットを書く。書けたらtrue。書けなければ理由をlogへ書いてfalse</summary>
        public static bool Build(StringBuilder log)
        {
            if (EditorApplication.isPlaying) { log.AppendLine("再生中は書かない"); return false; }
            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty) { log.AppendLine("開いているシーンに未保存の変更がある: " + active.path); return false; }
            var back = active.path;
            try
            {
                EditorSceneManager.OpenScene(BuildRest.ScenePath, OpenSceneMode.Single);
                var flow = UnityEngine.Object.FindFirstObjectByType<SceneFlow>(FindObjectsInactive.Include);
                var pose = flow != null && flow.Player != null ? flow.Player.GetComponentInChildren<SeatedPose>(true) : null;
                SeatedPose.Bone[] fingers;
                Vector3 hold;
                Quaternion holdTurn;
                if (!Solve(pose, log, out fingers, out hold, out holdTurn)) return false;

                var asset = AssetDatabase.LoadAssetAtPath<SmokeArmPose>(AssetPath);
                if (asset == null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
                    asset = ScriptableObject.CreateInstance<SmokeArmPose>();
                    AssetDatabase.CreateAsset(asset, AssetPath);
                }
                asset.Set(fingers, hold, holdTurn, PlaceProtagonist.HoldFromEnd);
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();
                log.AppendLine("書いた " + AssetPath + " 指のボーン " + fingers.Length + " 本 挟む所 " + hold.ToString("F5") + " 向き " + holdTurn.ToString("F5"));
                return true;
            }
            finally
            {
                if (!string.IsNullOrEmpty(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
            }
        }

        /// <summary>
        /// 開いている場面の主人公poseから煙草を挟む指の形と挟む所を解く。解けなければ理由をlogへ書いてfalse。
        /// holdは手のボーンの向きの枠で見た挟む所（m）。holdTurnは手のボーンから見た煙草の向き
        /// </summary>
        public static bool Solve(SeatedPose pose, StringBuilder log, out SeatedPose.Bone[] fingers, out Vector3 hold, out Quaternion holdTurn)
        {
            fingers = null;
            hold = Vector3.zero;
            holdTurn = Quaternion.identity;
            var an = pose != null ? pose.Animator : null;
            var hand = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (hand == null) { log.AppendLine("主人公の右手のボーンが無い"); return false; }
            var arm = PlaceProtagonist.SolveSmokingArm(pose.gameObject, log);
            if (arm == null) { log.AppendLine("映り込みと同じ右手の形を解けなかった"); return false; }

            var count = HumanBodyBones.RightLittleDistal - HumanBodyBones.RightThumbProximal + 1;
            fingers = new SeatedPose.Bone[count];
            for (var i = 0; i < count; i++)
            {
                var bone = HumanBodyBones.RightThumbProximal + i;
                var t = an.GetBoneTransform(bone);
                var at = t != null ? arm.names.IndexOf(t.name) : -1;
                if (at < 0) { log.AppendLine("解いた形に指のボーンが無い: " + bone); return false; }
                fingers[i] = new SeatedPose.Bone { bone = bone, position = t.localPosition, rotation = arm.lips[at] };
            }
            // 挟む所は手のボーンの向きの枠で持つ。ボーンの縮尺を掛けない長さにする
            hold = Quaternion.Inverse(hand.rotation) * (hand.TransformPoint(arm.holdLocal) - hand.position);
            holdTurn = arm.holdTurn;
            return true;
        }

        /// <summary>
        /// アセットの形が開いている場面の主人公poseから今解いた形と同じか。違えば違いをlogへ書いてfalse。
        /// 主人公のモデルやボーンを変えた後に「HalfAware/Build the smoking arm」を走らせていないと違いが出る
        /// </summary>
        public static bool Matches(SeatedPose pose, StringBuilder log)
        {
            var asset = AssetDatabase.LoadAssetAtPath<SmokeArmPose>(AssetPath);
            if (asset == null) { log.AppendLine(AssetPath + " が無い"); return false; }
            SeatedPose.Bone[] fingers;
            Vector3 hold;
            Quaternion holdTurn;
            var note = new StringBuilder();
            if (!Solve(pose, note, out fingers, out hold, out holdTurn)) { log.Append(note); return false; }
            var had = asset.Fingers;
            if (had.Length != fingers.Length) { log.AppendLine("指のボーンの数が違う: アセット " + had.Length + " 今 " + fingers.Length); return false; }
            var bend = 0f;
            for (var i = 0; i < fingers.Length; i++)
            {
                if (had[i].bone != fingers[i].bone) { log.AppendLine("指のボーンの並びが違う: " + had[i].bone + " と " + fingers[i].bone); return false; }
                bend = Mathf.Max(bend, Quaternion.Angle(had[i].rotation, fingers[i].rotation));
            }
            var shift = Vector3.Distance(asset.Hold, hold) * 1000f;
            var lean = Quaternion.Angle(asset.HoldTurn, holdTurn);
            var reach = Mathf.Abs(asset.FromEnd - PlaceProtagonist.HoldFromEnd) * 1000f;
            if (bend < SameDegrees && lean < SameDegrees && shift < SameMillimetres && reach < SameMillimetres) return true;
            log.AppendLine("アセットと今解いた形の違い: 指の向き " + bend.ToString("F1") + " 度 煙草の向き " + lean.ToString("F1") + " 度 挟む所 " + shift.ToString("F1")
                + " mm 端までの長さ " + reach.ToString("F1") + " mm");
            return false;
        }
    }
}
