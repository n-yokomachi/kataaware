using System;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// モーションキャプチャーから移した動きの表。<c>Animation/Humanoid/Mocap</c> の .anim は体の根を動かさないので、
    /// 進む距離と向きの変わりはここから読む。取り込みの道具が書く
    /// </summary>
    public sealed class MocapTable : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public AnimationClip clip;
            public bool loop;
            [Tooltip("輪の動きが一周期で前へ進む距離。移した体での m")]
            public float stride;
            [Tooltip("始めから終わりまでに腰が動く量（m、始めの向きから見た右と前）と、体の向きの変わり（度、右が正）。移した体での値")]
            public Vector2 travel;
            public float turn;
            [Tooltip("二人の動きの二人目が、始めに立つ所（一人目から見た m）と向き（度）")]
            public Vector2 stand;
            public float yaw;
            [Tooltip("移した体の humanScale。別の体で使う時は、距離に humanScale の比を掛ける")]
            public float humanScale = 1f;

            public float Length { get { return clip != null ? clip.length : 0f; } }

            /// <summary>body で動かした時の、距離に掛ける比（m）。体の Transform の縮尺も含む</summary>
            public float Scale(Animator body) { return body.humanScale / humanScale * body.transform.lossyScale.y; }
        }

        public Entry[] entries = new Entry[0];

        /// <summary>動きの行。無ければ null</summary>
        public Entry Of(AnimationClip clip) { return Array.Find(entries, e => e.clip == clip); }

        /// <summary>名前（.anim のファイルの名前）の行。無ければ null</summary>
        public Entry Of(string name) { return Array.Find(entries, e => e.clip != null && e.clip.name == name); }
    }
}
