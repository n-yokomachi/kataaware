using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 立って歩く人の長いスカートを、脚のボーンから外して腰から吊るす。形は <see cref="SkirtHang"/>。
    ///
    /// 組み立てたメッシュのスカートは、腿と脛のボーンに付いている。脚を踏み出すと布も膝で折れ、腰から裾までがゴムの管のように曲がって見える。
    /// 代わりに、体の根の子として布のボーンを並べ（<see cref="SkirtHang.Around"/> の向き × <see cref="SkirtHang.Down"/> 段）、スカートの頂点をそれに付け替える。
    /// メッシュのアセットは書き換えず、初めて使う時に写しを作る。
    ///
    /// 布は、体のボーンが置き終わった後に、体が動いたこまでだけ置き直す。再生中は自分で行い（<see cref="PersonMotion"/> と <see cref="FamilyDirector"/> より後）、
    /// エディタの確認の道具は <see cref="FollowAll"/> を呼ぶ。
    /// 腿が前へ上がって椅子に掛ける時は、布を腿の上に載せて膝から垂らす形へ移る（<see cref="SkirtHang.Lap"/>）。座ったままの人の、焼いた形（場面 6 の主など）には付けない
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(90)]
    public sealed class LongSkirt : MonoBehaviour
    {
        /// <summary>体の SkinnedMeshRenderer。無ければ子から、頂点の一番多い物を探す</summary>
        [SerializeField] SkinnedMeshRenderer skin;
        /// <summary>服と脚のサブメッシュの番号</summary>
        [SerializeField] int cloth = 4, legs = 3;

        /// <summary>服の UV の縦がこれより小さい所がスカート（組み立ての決まり。袖と身頃はこれより上）</summary>
        const float SkirtUv = 0.4999f;
        /// <summary>上の縁から布を吊るす所までと、頂点を付け替え始める所まで。m</summary>
        const float FromTop = 0.012f, Joint = 0.004f;
        /// <summary>節の高さ。腿の付け根と膝のボーンからの隔たり。m</summary>
        const float HipBelow = 0.048f, KneeBelow = 0.019f;
        /// <summary>上下の段を混ぜる幅の半分。m</summary>
        const float HipBlend = 0.05f, KneeBlend = 0.10f;
        /// <summary>片脚で布を押す点の数と、その太さ。太さはかかとの角が布から出ない幅。m</summary>
        const int LegPoints = 24;
        const float LegPad = 0.024f;
        /// <summary>腿の点の、付け根から膝までの割合。太さは付け根の側ほど太い</summary>
        static readonly float[] ThighAt = { 0.3f, 0.5f, 0.7f, 0.85f };
        /// <summary>裾を床から離しておく高さ。m</summary>
        const float HemGap = 0.03f;

        /// <summary>頂点一つの、メッシュの所と、付いているボーン</summary>
        struct Point
        {
            public Vector3 at;
            public BoneWeight on;
        }

        Animator an;
        Transform root;
        Mesh own;
        Transform[] strips;
        SkirtHang hang;
        Vector3[] waistRest, waist, points;
        float[] pads;
        Vector3[] ring;
        Point[] shins;
        Transform[] bones;
        Matrix4x4[] binds, now;
        int[] used;
        int hips;
        Vector3[] thighs;
        int[] thighOn;
        float floor;
        readonly Vector3[] seen = new Vector3[8];
        Transform[] watched;
        bool rigged, failed, fresh = true;
        float clock;

        void Awake() { if (Application.isPlaying) Rig(); }

        void OnEnable() { fresh = true; }

        void LateUpdate() { if (Application.isPlaying) Follow(Time.deltaTime); }

        void OnDestroy()
        {
            if (own == null) return;
            if (Application.isPlaying) Destroy(own);
            else DestroyImmediate(own);
        }

        /// <summary>次は、遅れを持たずに今の脚へ合わせて置く。人を離れた形へ一度に移した時に呼ぶ</summary>
        public void Fresh() { fresh = true; }

        /// <summary>
        /// 体のボーンが置かれた後の一フレーム分。体が動いたか、布がまだ下がる途中なら、布を置き直す
        /// </summary>
        public void Follow(float dt)
        {
            if (!Rig()) return;
            clock += dt;
            var moved = Moved();
            var ticks = Mathf.FloorToInt(clock * PersonMotion.Fps + 0.01f);
            if (!moved && !fresh && (!hang.Falling || ticks == 0)) return;
            clock = 0f;
            Read();
            hang.Solve(waist, points, pads, points.Length, floor + HemGap, fresh ? 0 : Mathf.Max(1, ticks));
            hang.Lap(Bone(1), Bone(2), Bone(3), Bone(4), points, pads, ring.Length + thighs.Length, points.Length, floor + HemGap);
            fresh = false;
            Lay();
        }

        /// <summary>開いているシーンの、起きている人すべての布を置き直す。エディタの確認の道具が、人の動きの後に呼ぶ</summary>
        public static void FollowAll(float dt)
        {
            foreach (var s in FindObjectsByType<LongSkirt>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) s.Follow(dt);
        }

        /// <summary>体の根から見て、腰と脚が動いたか</summary>
        bool Moved()
        {
            var changed = false;
            for (var i = 0; i < watched.Length; i++)
            {
                var at = root.InverseTransformPoint(watched[i].position);
                if ((at - seen[i]).sqrMagnitude < 1e-10f) continue;
                seen[i] = at;
                changed = true;
            }
            return changed;
        }

        /// <summary><see cref="watched"/> の i 番のボーンの、体の根から見た所</summary>
        Vector3 Bone(int i) { return root.InverseTransformPoint(watched[i].position); }

        void Read()
        {
            var to = root.worldToLocalMatrix;
            foreach (var b in used) now[b] = to * bones[b].localToWorldMatrix * binds[b];
            for (var i = 0; i < waist.Length; i++) waist[i] = now[hips].MultiplyPoint3x4(waistRest[i]);
            var n = 0;
            foreach (var p in ring) points[n++] = now[hips].MultiplyPoint3x4(p);
            for (var i = 0; i < thighs.Length; i++) points[n++] = now[thighOn[i]].MultiplyPoint3x4(thighs[i]);
            foreach (var p in shins)
            {
                var at = now[p.on.boneIndex0].MultiplyPoint3x4(p.at) * p.on.weight0;
                if (p.on.weight1 > 0f) at += now[p.on.boneIndex1].MultiplyPoint3x4(p.at) * p.on.weight1;
                if (p.on.weight2 > 0f) at += now[p.on.boneIndex2].MultiplyPoint3x4(p.at) * p.on.weight2;
                if (p.on.weight3 > 0f) at += now[p.on.boneIndex3].MultiplyPoint3x4(p.at) * p.on.weight3;
                points[n++] = at;
            }
        }

        /// <summary>帯のボーンを、節と節の間へ置く</summary>
        void Lay()
        {
            for (var g = 0; g < SkirtHang.Down; g++)
                for (var i = 0; i < SkirtHang.Around; i++)
                {
                    var t = strips[g * SkirtHang.Around + i];
                    t.localPosition = hang.nodes[g, i];
                    t.localRotation = Along(hang.nodes[g, i], hang.nodes[g + 1, i], hang.outward[g, i]);
                    t.localScale = new Vector3(1f, hang.squeeze[g, i], 1f);
                }
        }

        static Quaternion Along(Vector3 from, Vector3 to, Vector3 outward)
        {
            var up = (from - to).normalized;
            return Quaternion.LookRotation(Vector3.ProjectOnPlane(outward, up), up);
        }

        // ---- 組み立て ----------------------------------------------------------------

        /// <summary>布のボーンとメッシュの写しを用意する。二度目からは何もしない。スカートの無い体なら false</summary>
        public bool Rig()
        {
            if (rigged) return true;
            if (failed) return false;
            failed = true;
            if (skin == null)
                foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (s.sharedMesh != null && (skin == null || s.sharedMesh.vertexCount > skin.sharedMesh.vertexCount)) skin = s;
            an = GetComponentInChildren<Animator>(true);
            if (skin == null || an == null || skin.sharedMesh == null || !skin.sharedMesh.isReadable || skin.sharedMesh.subMeshCount <= Mathf.Max(cloth, legs)) return false;
            root = an.transform;
            var mesh = skin.sharedMesh;
            var toRoot = root.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            var fromRoot = toRoot.inverse;
            bones = skin.bones;
            binds = mesh.bindposes;
            var verts = mesh.vertices;
            var uv = mesh.uv;
            var on = mesh.boneWeights;
            var at = new Vector3[verts.Length];
            for (var i = 0; i < verts.Length; i++) at[i] = toRoot.MultiplyPoint3x4(verts[i]);

            var sheet = Members(mesh, cloth);
            var skirt = sheet.FindAll(i => uv[i].y < SkirtUv);
            if (skirt.Count == 0) return false;
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var i in skirt)
            {
                top = Mathf.Max(top, at[i].y);
                bottom = Mathf.Min(bottom, at[i].y);
            }
            top -= FromTop;
            hips = Find(HumanBodyBones.Hips);
            int leftThigh = Find(HumanBodyBones.LeftUpperLeg), rightThigh = Find(HumanBodyBones.RightUpperLeg);
            int leftShin = Find(HumanBodyBones.LeftLowerLeg), rightShin = Find(HumanBodyBones.RightLowerLeg);
            if (hips < 0 || leftThigh < 0 || rightThigh < 0 || leftShin < 0 || rightShin < 0) return false;

            var heights = new[] { top, toRoot.MultiplyPoint3x4(Origin(leftThigh)).y - HipBelow, toRoot.MultiplyPoint3x4(Origin(leftShin)).y - KneeBelow, bottom + 0.01f };
            float front = float.MinValue, back = float.MaxValue;
            foreach (var i in skirt)
            {
                if (Mathf.Abs(at[i].y - top) > FromTop + 0.0005f) continue;
                front = Mathf.Max(front, at[i].z);
                back = Mathf.Min(back, at[i].z);
            }
            var center = new Vector3(0f, 0f, (front + back) * 0.5f);
            var radius = new float[SkirtHang.Down + 1, SkirtHang.Around];
            var rest = new Vector3[SkirtHang.Down + 1, SkirtHang.Around];
            for (var g = 0; g <= SkirtHang.Down; g++)
            {
                var r = Profile(at, skirt, center, heights[g], g == 0 ? FromTop + 0.0005f : g == SkirtHang.Down ? 0.02f : 0.04f);
                for (var i = 0; i < SkirtHang.Around; i++)
                {
                    radius[g, i] = r[i];
                    rest[g, i] = center + SkirtHang.Way(i) * r[i] + Vector3.up * heights[g];
                }
            }
            hang = new SkirtHang(heights, radius);

            // 布を押す点。腰まわりは骨盤に付け、腿はボーンの間に並べ、膝から下は脚のメッシュから離れた頂点を選ぶ
            var round = new List<Vector3>();
            foreach (var y in new[] { heights[1] + 0.075f, heights[1] })
            {
                var r = Profile(at, skirt, center, y, 0.03f);
                for (var i = 0; i < SkirtHang.Around; i++) round.Add(fromRoot.MultiplyPoint3x4(center + SkirtHang.Way(i) * (r[i] - 0.004f) + Vector3.up * y));
            }
            ring = round.ToArray();
            waistRest = new Vector3[SkirtHang.Around];
            for (var i = 0; i < SkirtHang.Around; i++) waistRest[i] = fromRoot.MultiplyPoint3x4(rest[0, i]);
            thighs = new Vector3[ThighAt.Length * 2];
            thighOn = new int[thighs.Length];
            var pad = new List<float>();
            for (var i = 0; i < ring.Length; i++) pad.Add(0f);
            for (var i = 0; i < thighs.Length; i++)
            {
                var left = i < ThighAt.Length;
                var u = ThighAt[i % ThighAt.Length];
                thighOn[i] = left ? leftThigh : rightThigh;
                thighs[i] = Vector3.Lerp(Origin(thighOn[i]), Origin(left ? leftShin : rightShin), u);
                pad.Add(0.100f - 0.028f * u);
            }
            var picked = new List<Point>();
            floor = float.MaxValue;
            var shin = Members(mesh, legs);
            foreach (var i in shin) floor = Mathf.Min(floor, at[i].y);
            foreach (var side in new[] { -1f, 1f })
                foreach (var i in Spread(at, shin.FindAll(v => at[v].x * side > 0f), LegPoints))
                {
                    picked.Add(new Point { at = verts[i], on = on[i] });
                    pad.Add(LegPad);
                }
            shins = picked.ToArray();
            pads = pad.ToArray();
            points = new Vector3[pads.Length];
            waist = new Vector3[SkirtHang.Around];

            var needed = new HashSet<int> { hips, leftThigh, rightThigh };
            foreach (var p in shins)
            {
                if (p.on.weight0 > 0f) needed.Add(p.on.boneIndex0);
                if (p.on.weight1 > 0f) needed.Add(p.on.boneIndex1);
                if (p.on.weight2 > 0f) needed.Add(p.on.boneIndex2);
                if (p.on.weight3 > 0f) needed.Add(p.on.boneIndex3);
            }
            used = new int[needed.Count];
            needed.CopyTo(used);
            now = new Matrix4x4[bones.Length];
            watched = new[]
            {
                bones[hips], bones[leftThigh], bones[rightThigh], bones[leftShin], bones[rightShin],
                an.GetBoneTransform(HumanBodyBones.LeftFoot), an.GetBoneTransform(HumanBodyBones.RightFoot),
            };

            // 帯のボーンと、その束ねた姿勢。エディタで開いたシーンには残さない
            var keep = Application.isPlaying ? HideFlags.None : HideFlags.DontSave;
            strips = new Transform[SkirtHang.Down * SkirtHang.Around];
            var allBones = new Transform[bones.Length + strips.Length];
            var allBinds = new Matrix4x4[allBones.Length];
            bones.CopyTo(allBones, 0);
            binds.CopyTo(allBinds, 0);
            for (var g = 0; g < SkirtHang.Down; g++)
                for (var i = 0; i < SkirtHang.Around; i++)
                {
                    var n = g * SkirtHang.Around + i;
                    var go = new GameObject("Skirt" + g + "_" + i) { hideFlags = keep };
                    var t = strips[n] = go.transform;
                    t.SetParent(root, false);
                    t.localPosition = rest[g, i];
                    t.localRotation = Along(rest[g, i], rest[g + 1, i], SkirtHang.Way(i));
                    allBones[bones.Length + n] = t;
                    allBinds[bones.Length + n] = Matrix4x4.TRS(t.localPosition, t.localRotation, Vector3.one).inverse * toRoot;
                }

            // 上の縁より下の服を、隣り合う二本の帯と上下の段へ付け替える。羽織ったシャツの裾も、下の布と一緒に動かす
            foreach (var i in sheet)
            {
                var p = at[i];
                if (p.y >= top - Joint) continue;
                var turn = Mathf.Repeat(Mathf.Atan2(p.x - center.x, p.z - center.z) / (2f * Mathf.PI), 1f) * SkirtHang.Around;
                var a = Mathf.FloorToInt(turn) % SkirtHang.Around;
                var b = (a + 1) % SkirtHang.Around;
                var over = turn - Mathf.Floor(turn);
                var hip = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(heights[1] + HipBlend, heights[1] - HipBlend, p.y));
                var knee = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(heights[2] + KneeBlend, heights[2] - KneeBlend, p.y));
                // 二つの混ぜる幅は重ならないので、一つの頂点が跨ぐのは二段まで
                var lower = knee > 0f ? 2 : 1;
                var share = lower == 2 ? knee : hip;
                on[i] = Four(
                    bones.Length + (lower - 1) * SkirtHang.Around + a, (1f - share) * (1f - over),
                    bones.Length + (lower - 1) * SkirtHang.Around + b, (1f - share) * over,
                    bones.Length + lower * SkirtHang.Around + a, share * (1f - over),
                    bones.Length + lower * SkirtHang.Around + b, share * over);
            }
            own = Instantiate(mesh);
            own.name = mesh.name + ".Skirt";
            own.hideFlags = keep;
            own.boneWeights = on;
            own.bindposes = allBinds;
            skin.sharedMesh = own;
            skin.bones = allBones;
            failed = false;
            rigged = true;
            return true;
        }

        int Find(HumanBodyBones which)
        {
            return System.Array.IndexOf(bones, an.GetBoneTransform(which));
        }

        /// <summary>束ねた姿勢でのボーンの所。メッシュの値</summary>
        Vector3 Origin(int bone) { return binds[bone].inverse.MultiplyPoint3x4(Vector3.zero); }

        static List<int> Members(Mesh mesh, int sub)
        {
            var list = new List<int>();
            var had = new HashSet<int>();
            foreach (var i in mesh.GetIndices(sub))
                if (had.Add(i)) list.Add(i);
            return list;
        }

        /// <summary>高さ y のまわり（±within）の頂点の、向きごとの中心からの隔たりの平均</summary>
        static float[] Profile(Vector3[] at, List<int> of, Vector3 center, float y, float within)
        {
            var sum = new float[SkirtHang.Around];
            var count = new int[SkirtHang.Around];
            const float half = Mathf.PI / SkirtHang.Around * 1.3f;
            foreach (var i in of)
            {
                if (Mathf.Abs(at[i].y - y) >= within) continue;
                var d = at[i] - center;
                var a = Mathf.Atan2(d.x, d.z);
                var r = Mathf.Sqrt(d.x * d.x + d.z * d.z);
                for (var k = 0; k < SkirtHang.Around; k++)
                {
                    var off = Mathf.Repeat(a - k * 2f * Mathf.PI / SkirtHang.Around + Mathf.PI, 2f * Mathf.PI) - Mathf.PI;
                    if (Mathf.Abs(off) >= half) continue;
                    sum[k] += r;
                    count[k]++;
                }
            }
            for (var k = 0; k < SkirtHang.Around; k++) sum[k] = count[k] > 0 ? sum[k] / count[k] : 0f;
            for (var k = 0; k < SkirtHang.Around; k++)
                if (count[k] == 0) sum[k] = Mathf.Max(sum[(k + 1) % SkirtHang.Around], sum[(k + SkirtHang.Around - 1) % SkirtHang.Around]);
            return sum;
        }

        /// <summary>of の中から、互いに離れた頂点を count 個選ぶ。一番低い所から始め、選んだ物から一番遠い頂点を順に加える</summary>
        static List<int> Spread(Vector3[] at, List<int> of, int count)
        {
            var chosen = new List<int>();
            if (of.Count == 0) return chosen;
            var next = of[0];
            foreach (var i in of) if (at[i].y < at[next].y) next = i;
            var gap = new float[of.Count];
            for (var k = 0; k < gap.Length; k++) gap[k] = float.MaxValue;
            while (chosen.Count < count)
            {
                chosen.Add(next);
                var most = 0f;
                var last = at[next];
                for (var k = 0; k < gap.Length; k++)
                {
                    gap[k] = Mathf.Min(gap[k], (at[of[k]] - last).sqrMagnitude);
                    if (gap[k] <= most) continue;
                    most = gap[k];
                    next = of[k];
                }
                if (most <= 0f) break;
            }
            return chosen;
        }

        /// <summary>四つの付き先を、強い順に並べる</summary>
        static BoneWeight Four(int a, float wa, int b, float wb, int c, float wc, int d, float wd)
        {
            var on = new[] { a, b, c, d };
            var by = new[] { wa, wb, wc, wd };
            System.Array.Sort(by, on);
            return new BoneWeight
            {
                boneIndex0 = on[3], weight0 = by[3], boneIndex1 = on[2], weight1 = by[2],
                boneIndex2 = on[1], weight2 = by[1], boneIndex3 = on[0], weight3 = by[0],
            };
        }
    }
}
