using UnityEditor;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>一度きりの動き（<see cref="PersonMotion.Act"/>）を確認するための、本物の体を持つ人と、前へ進むだけの動き</summary>
    sealed class ActRig
    {
        const string Model = "Assets/Models/rocketbox/Female_Adult_14/Female_Adult_14.fbx";

        public PersonMotion motion;
        public Animator animator;
        /// <summary>1 秒で前へ進み、右へ 40 度回る動き</summary>
        public AnimationClip forward;
        /// <summary>立ちの動きと歩きの動き。どちらも形は変わらない</summary>
        AnimationClip still;

        public static ActRig On(GameObject go)
        {
            var rig = new ActRig { still = Clip(0f, 0f), forward = Clip(1f, 40f) };
            var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model), go.transform);
            rig.animator = body.GetComponent<Animator>();
            rig.animator.applyRootMotion = false;
            rig.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            rig.motion = go.AddComponent<PersonMotion>();
            var so = new SerializedObject(rig.motion);
            so.FindProperty("animator").objectReferenceValue = rig.animator;
            so.FindProperty("body").objectReferenceValue = body.transform;
            so.FindProperty("idle").objectReferenceValue = rig.still;
            so.FindProperty("walk").objectReferenceValue = rig.still;
            var table = so.FindProperty("strides");
            table.arraySize = PersonMotion.Reaches.Length;
            for (var i = 0; i < table.arraySize; i++) table.GetArrayElementAtIndex(i).floatValue = 1.2f;
            so.ApplyModifiedPropertiesWithoutUndo();
            // 腰の場所を細かく見るので、立っている時の揺れは切っておく。揺れは PersonLifeTests で見る
            rig.motion.Life = 0f;
            return rig;
        }

        static AnimationClip Clip(float far, float turn)
        {
            var clip = new AnimationClip { frameRate = 30f };
            System.Action<string, float, float> put = (name, a, b) =>
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), name), AnimationCurve.Linear(0f, a, 1f, b));
            put("RootT.x", 0f, 0f);
            put("RootT.y", 1f, 1f);
            put("RootT.z", 0f, far);
            put("RootQ.x", 0f, 0f);
            put("RootQ.y", 0f, Mathf.Sin(turn * 0.5f * Mathf.Deg2Rad));
            put("RootQ.z", 0f, 0f);
            put("RootQ.w", 1f, Mathf.Cos(turn * 0.5f * Mathf.Deg2Rad));
            foreach (var muscle in HumanTrait.MuscleName) put(muscle, 0f, 0f);
            var st = AnimationUtility.GetAnimationClipSettings(clip);
            st.loopBlendOrientation = st.loopBlendPositionY = st.loopBlendPositionXZ = true;
            st.keepOriginalOrientation = st.keepOriginalPositionY = st.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, st);
            return clip;
        }

        public Vector3 Hips { get { return animator.GetBoneTransform(HumanBodyBones.Hips).position; } }

        public void Dispose()
        {
            motion.Close();
            Object.DestroyImmediate(still);
            Object.DestroyImmediate(forward);
        }
    }
}
