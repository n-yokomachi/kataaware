using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 一人称の煙草。右手の指に持たせる物（場面 5 と場面 7）と、運転席でくわえる物（場面 8）。形と絵は HandCigaretteShape.cs が作り、三つの場面で同じ太さと色にする。
    /// 場面 1 のモニターの映り込みの煙草（PlaceProtagonistMirrorArm.cs）は遠くに小さく映るので、別に作る。
    /// 手の煙草は人差し指と中指の中節のあいだに挟む。指のボーンの子に置くので、座った形でも腕の演出でも指に付いて動く。
    /// 出し入れは演出（RestDirector・NoticeDirector・DriveDirector）がする。組み立てでは伏せておく
    /// </summary>
    public static partial class HandCigarette
    {
        public const string Name = "HandCigarette";
        /// <summary>火の先の置き場の名前。演出が煙を立てる所として探す</summary>
        public const string TipName = SmokePuffs.TipName;

        /// <summary>
        /// くわえた煙草（場面 8）の火の先。目から見た右・上・前（m）。計器の並びの右の端に重なり、画面の下の縁から 15% ほど上に来る。
        /// 正面に出すと、計器の前に立つ灰色の棒にしか見えず、燃料計も隠れる。近いほど太く映るので、口元の実際の距離より前へ出す
        /// </summary>
        static readonly Vector3 LipTip = new Vector3(0.100f, -0.077f, 0.165f);
        /// <summary>
        /// くわえた煙草の向き。唇の右の端から、右前へ斜めに出す。横から見えるので、紙と火と灰の順が分かる。
        /// 唇の側の端は画面の下に隠し、カメラの近い面（0.1 m）より奥に収める（面に切られると中の空洞が見える）
        /// </summary>
        static readonly Vector3 LipAxis = new Vector3(0.055f, 0.018f, 0.032f);
        /// <summary>くわえた煙草に寄せるジッポの火。目から見た右・上・前（m）。火の先のすぐ下の奥</summary>
        public static readonly Vector3 LipFlame = LipTip + new Vector3(-0.010f, -0.020f, 0.030f);

        /// <summary>煙草の向きの混ぜ具合。指を横切る向き（体の右）、指先の向き、上</summary>
        const float AcrossFinger = 0.8f;
        const float AlongFinger = 0.45f;
        const float Lift = 0.2f;

        /// <summary>
        /// 主人公の右手に煙草を作る（あれば作り直す）。座った形（SeatedPose）を一度当てて、挟む所と向きを測ってから、ボーンの向きを元へ戻す。
        /// 返すのは煙草の根（伏せてある）
        /// </summary>
        public static GameObject Build(Transform protagonist)
        {
            if (protagonist == null) return null;
            var an = protagonist.GetComponentInChildren<Animator>(true);
            if (an == null || !an.isHuman) { Debug.LogWarning("主人公の Animator が無い。手の煙草を作れない"); return null; }
            var index = an.GetBoneTransform(HumanBodyBones.RightIndexIntermediate);
            var indexTip = an.GetBoneTransform(HumanBodyBones.RightIndexDistal);
            var middle = an.GetBoneTransform(HumanBodyBones.RightMiddleIntermediate);
            var middleTip = an.GetBoneTransform(HumanBodyBones.RightMiddleDistal);
            if (index == null || indexTip == null || middle == null || middleTip == null) { Debug.LogWarning("右手の指のボーンが無い。手の煙草を作れない"); return null; }

            var old = index.Find(Name);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // 座った形で測る。ボーンの向きは測った後に戻す（組み立てで場面のボーンを書き換えない）
            var bones = an.GetComponentsInChildren<Transform>(true);
            var keepPos = new Vector3[bones.Length];
            var keepRot = new Quaternion[bones.Length];
            for (var i = 0; i < bones.Length; i++) { keepPos[i] = bones[i].localPosition; keepRot[i] = bones[i].localRotation; }
            Vector3 hold, axis;
            try
            {
                var pose = protagonist.GetComponentInChildren<SeatedPose>(true);
                if (pose != null) { pose.Bind(); pose.Apply(); }
                // 人差し指と中指の付け根寄り（中節の根の関節）のあいだに挟む。指先の側より指が開いていて、挟んだ形に見える
                hold = (index.position + middle.position) * 0.5f;
                var finger = ((indexTip.position - index.position) + (middleTip.position - middle.position)).normalized;
                // 煙草は指を横切って体の外（右）へ出し、少し指先の側と上へ振る。指に沿わせると一人称の目からは端しか見えない
                var side = Vector3.ProjectOnPlane(protagonist.right, finger).normalized;
                axis = (side * AcrossFinger + finger * AlongFinger + Vector3.up * Lift).normalized;
                return Make(Name, index, Nestle(an, SkinPoint.BodyOf(an), hold, axis), axis, HandLength, Paper(false));
            }
            finally
            {
                for (var i = 0; i < bones.Length; i++) { bones[i].localPosition = keepPos[i]; bones[i].localRotation = keepRot[i]; }
            }
        }

        /// <summary>
        /// 目 eye の前にくわえた煙草を作る（場面 8。あれば作り直す）。返すのは伏せてある <see cref="LipCigarette"/>。ジッポの火の光は呼んだ側が付ける
        /// </summary>
        public static LipCigarette Lips(Transform eye)
        {
            const string name = "LipCigarette";
            var old = eye.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var axis = LipAxis.normalized;
            var hold = LipTip - axis * (LipLength - PlaceProtagonist.HoldFromEnd);
            var go = Make(name, eye, eye.TransformPoint(hold), eye.TransformDirection(axis), LipLength, Paper(true));
            var lips = go.AddComponent<LipCigarette>();
            var so = new SerializedObject(lips);
            so.FindProperty("tip").objectReferenceValue = go.transform.Find(TipName);
            so.FindProperty("ember").objectReferenceValue = go.transform.Find("Ember").GetComponent<Renderer>();
            so.FindProperty("ash").objectReferenceValue = go.transform.Find("Ash").GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
            return lips;
        }

        /// <summary>挟む所 hold から、唇の側の端が後ろ（−axis）、火の先が前（+axis）になるよう組む。length は唇の側の端から火の先まで（m）。paper は紙と灰のマテリアル</summary>
        static GameObject Make(string name, Transform bone, Vector3 hold, Vector3 axis, float length, Material paper)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bone, false);
            go.transform.position = hold;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis);
            go.transform.localScale = Vector3.one;
            // ボーンの大きさが 1 でないとき（模型の取り込みの倍率）でも、煙草は実寸にする
            var s = bone.lossyScale;
            if (s.x > 1e-6f && s.y > 1e-6f && s.z > 1e-6f) go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);

            var start = -PlaceProtagonist.HoldFromEnd;
            var burn = start + length - BurnLength;
            Part(go.transform, "Body", start, ProcMesh.Save(Body(length - BurnLength), Generated + name + "Body.asset"), paper);
            Part(go.transform, "Ash", burn, ProcMesh.Save(Ash(), Generated + "HandCigaretteAsh.asset"), paper);
            Part(go.transform, "Ember", burn, ProcMesh.Save(Ember(), Generated + "HandCigaretteEmber.asset"), Fire());
            // 火の先。指先の煙（SmokePuffs の一筋）をここから立てる。大きさ 1 のまま置く（煙は置き場の子に作られる）
            var tip = new GameObject(TipName).transform;
            tip.SetParent(go.transform, false);
            tip.localPosition = new Vector3(0f, start + length + 0.001f, 0f);
            go.SetActive(false);
            return go;
        }

        static void Part(Transform root, string name, float at, Mesh mesh, Material mat)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.localPosition = new Vector3(0f, at, 0f);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
    }
}
