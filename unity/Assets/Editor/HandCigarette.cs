using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 一人称の右手の指に持たせる小さな煙草（場面 5 と場面 7）。形とマテリアルは場面 1 のモニターの映り込みの煙草
    /// （<see cref="PlaceProtagonist"/>（PlaceProtagonistMirrorArm.cs） の長さ・太さと MirrorCigarette* のマテリアル）を使い回す。
    /// 人差し指と中指の中節のあいだに挟み、先に火の色を入れる。指の骨の子に置くので、座った形でも腕の演出でも指に付いて動く。
    /// 映り込みと違って目のカメラが撮る層（Default）に置く。場面 5・7 にはモニターの映り込みが無いので二重には映らない。
    /// 出し入れは演出（RestDirector・NoticeDirector）がする。組み立てでは伏せておく
    /// </summary>
    public static class HandCigarette
    {
        public const string Name = "HandCigarette";
        /// <summary>火の先の置き場の名前。演出が煙を立てる所として探す</summary>
        public const string TipName = SmokePuffs.TipName;

        /// <summary>
        /// くわえた煙草（場面 8）の火の先。目から見た右・上・前（m）。計器の並びの右の端に重なり、画面の下の縁から 15% ほど上に来る。
        /// 正面に出すと、計器の前に立つ灰色の棒にしか見えず、燃料計も隠れる
        /// </summary>
        static readonly Vector3 LipTip = new Vector3(0.090f, -0.065f, 0.135f);
        /// <summary>
        /// くわえた煙草の向き。唇の右の端から、右前へ斜めに出す。横から見えるので、紙と火と灰の順が分かる。
        /// 唇の側の端は画面の下に隠し、カメラの近い面（0.1 m）より奥に収める（面に切られると中の空洞が見える）
        /// </summary>
        static readonly Vector3 LipAxis = new Vector3(0.055f, 0.018f, 0.032f);

        /// <summary>
        /// 紙と灰の境で燃える輪。紙の側へ入る長さと輪の長さ（m）、紙に対する太さ。
        /// 目からは火の先の面が見えない（向こうを向く）ので、横と後ろから赤が見えるように輪で巻く
        /// </summary>
        const float BurnBack = 0.0020f, BurnLength = 0.0032f, BurnWide = 1.03f;

        /// <summary>煙草の向きの混ぜ具合。指を横切る向き（体の右）、指先の向き、上</summary>
        const float AcrossFinger = 0.8f;
        const float AlongFinger = 0.45f;
        const float Lift = 0.2f;

        /// <summary>
        /// 主人公の右手に煙草を作る（あれば作り直す）。座った形（SeatedPose）を一度当てて、挟む所と向きを測ってから、骨の向きを元へ戻す。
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
            if (index == null || indexTip == null || middle == null || middleTip == null) { Debug.LogWarning("右手の指の骨が無い。手の煙草を作れない"); return null; }

            var old = index.Find(Name);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // 座った形で測る。骨の向きは測った後に戻す（組み立てで場面の骨を書き換えない）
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
                var go = Make(Name, index, hold, axis);
                return go;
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
            var hold = LipTip - axis * (PlaceProtagonist.CigaretteLength - PlaceProtagonist.HoldFromEnd);
            var go = Make(name, eye, eye.TransformPoint(hold), eye.TransformDirection(axis));
            var lips = go.AddComponent<LipCigarette>();
            var so = new SerializedObject(lips);
            so.FindProperty("tip").objectReferenceValue = go.transform.Find(TipName);
            so.FindProperty("ember").objectReferenceValue = go.transform.Find("Ember").GetComponent<Renderer>();
            so.FindProperty("emberEdge").objectReferenceValue = go.transform.Find("EmberEdge").GetComponent<Renderer>();
            so.FindProperty("ash").objectReferenceValue = go.transform.Find("Ash").GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
            return lips;
        }

        /// <summary>挟む所 hold から、唇の側の端が後ろ（−axis）、火の先が前（+axis）になるよう、映り込みの煙草と同じ部品で組む</summary>
        static GameObject Make(string name, Transform bone, Vector3 hold, Vector3 axis)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bone, false);
            go.transform.position = hold;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis);
            go.transform.localScale = Vector3.one;
            // 骨の大きさが 1 でないとき（模型の取り込みの倍率）でも、煙草は実寸にする
            var s = bone.lossyScale;
            if (s.x > 1e-6f && s.y > 1e-6f && s.z > 1e-6f) go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);

            var cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            var d = PlaceProtagonist.CigaretteRadius * 2f;
            var start = -PlaceProtagonist.HoldFromEnd;
            var length = PlaceProtagonist.CigaretteLength;
            var filterLength = PlaceProtagonist.FilterLength;
            var emberLength = PlaceProtagonist.EmberLength;
            var paperLength = length - filterLength - emberLength;
            var end = start + length;
            System.Action<string, float, float, float, string> part = (name, from, len, wide, path) =>
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) Debug.LogWarning("煙草のマテリアルが無い: " + path);
                var t = new GameObject(name).transform;
                t.SetParent(go.transform, false);
                t.localPosition = new Vector3(0f, from + len * 0.5f, 0f);
                t.localScale = new Vector3(wide, len * 0.5f, wide);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = cylinder;
                var r = t.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            };
            part("Filter", start, filterLength, d, PlaceProtagonist.MirrorFilterMaterial);
            part("Paper", start + filterLength, paperLength, d, PlaceProtagonist.MirrorPaperMaterial);
            part("Ash", end - emberLength, emberLength, d * 0.98f, PlaceProtagonist.MirrorAshMaterial);
            part("EmberEdge", end - emberLength - BurnBack, BurnLength, d * BurnWide, PlaceProtagonist.MirrorEmberMaterial);
            part("Ember", end - emberLength * 0.5f, emberLength * 0.5f + PlaceProtagonist.EmberProud, d * PlaceProtagonist.EmberCore, PlaceProtagonist.MirrorEmberMaterial);
            // 火の先。指先の煙（SmokePuffs の一筋）をここから立てる。大きさ 1 のまま置く（煙は置き場の子に作られる）
            var tip = new GameObject(TipName).transform;
            tip.SetParent(go.transform, false);
            tip.localPosition = new Vector3(0f, end + 0.002f, 0f);
            go.SetActive(false);
            return go;
        }
    }
}
