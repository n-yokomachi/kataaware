using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 煙草を口元へ運ぶ右手の形（場面5と場面7。<see cref="SmokeArm"/>）。煙草を挟む指の形と煙草を挟む所を持つ。
    /// 形は体のモデルごとに違う。組み立て（BuildSmokeArm）が場面1のモニターの映り込みの右手と同じ解き方で解いて書く。
    /// 値はこの一つのアセット（Resources/SmokeArmPose）だけが持つ。シーンのファイルには持たせない
    /// </summary>
    public sealed class SmokeArmPose : ScriptableObject
    {
        /// <summary>Resourcesの中の名</summary>
        public const string Path = "SmokeArmPose";

        [Tooltip("煙草を挟む指の形。右手の指のボーンの親から見た向き")]
        [SerializeField] SeatedPose.Bone[] fingers = new SeatedPose.Bone[0];
        [Tooltip("煙草を挟む所。手のボーンの向きの枠で見た位置（m）")]
        [SerializeField] Vector3 hold;
        [Tooltip("煙草の向き。手のボーンから見た向きで+yが唇の側の端から火の先へ向く")]
        [SerializeField] Quaternion holdTurn = Quaternion.identity;
        [Tooltip("挟む所から煙草の唇の側の端までの長さ（m）")]
        [SerializeField] float fromEnd = 0.03f;

        public SeatedPose.Bone[] Fingers { get { return fingers; } }
        public Vector3 Hold { get { return hold; } }
        public Quaternion HoldTurn { get { return holdTurn; } }
        public float FromEnd { get { return fromEnd; } }

        /// <summary>値を書く。組み立てから呼ぶ</summary>
        public void Set(SeatedPose.Bone[] fingers, Vector3 hold, Quaternion holdTurn, float fromEnd)
        {
            this.fingers = fingers;
            this.hold = hold;
            this.holdTurn = holdTurn;
            this.fromEnd = fromEnd;
        }
    }
}
