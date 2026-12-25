using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// 姿勢が変わらないあいだ、体の形の計算を省く。
    ///
    /// ブラウザ（WebGL2）では、ボーンで動く体（<see cref="SkinnedMeshRenderer"/>）の頂点を毎フレーム CPU で計算して送り直す。
    /// 主人公の体とジャケットと手首で 4 万頂点あり、椅子や運転席に座っているあいだは、同じ形を毎フレーム計算し直していた。
    /// 人の動き（<see cref="PersonMotion"/>）も一秒に 12 こまなので、五フレームのうち四フレームは前と同じ形になる。
    ///
    /// 姿勢が同じなら、その形を一枚の mesh に焼いて、ふつうのレンダラーで描く。続けて動いているあいだは元のレンダラーに任せる。
    /// 元のレンダラーの enabled は触らない（場面の側が、体を伏せるのに使う）。描くかどうかだけを forceRenderingOff で切る
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class StillSkin : MonoBehaviour
    {
        /// <summary>この数より多く続けて動いたら、焼くのをやめて元のレンダラーに任せる</summary>
        public const int MovingAfter = 2;
        /// <summary>この数だけ同じ姿勢が続いたら焼く</summary>
        public const int StillAfter = 3;

        /// <summary>true のあいだは焼かず、元のレンダラーに任せる。速さを比べる計測（WebBench の vary=skin）で使う</summary>
        public static bool Off;

        /// <summary>体ひとつぶんの、描き方の切り替え</summary>
        public struct Pace
        {
            /// <summary>続けて動いた数</summary>
            public int moving;
            /// <summary>続けて止まっていた数</summary>
            public int still;
            /// <summary>焼いた mesh で描いているか</summary>
            public bool baked;

            /// <summary>
            /// 一フレーム進める。焼き直しが要るなら true。
            /// 止まりが続いてから一度だけ動いたとき（こま送りの動き）は、焼いたまま形だけ替える
            /// </summary>
            public bool Step(bool moved)
            {
                if (moved)
                {
                    moving++;
                    still = 0;
                    if (!baked) return false;
                    if (moving < MovingAfter) return true;
                    baked = false;
                    return false;
                }
                moving = 0;
                still++;
                if (baked || still < StillAfter) return false;
                baked = true;
                return true;
            }

            public void Wake()
            {
                moving = 0;
                still = 0;
                baked = false;
            }
        }

        sealed class Piece
        {
            public SkinnedMeshRenderer skin;
            /// <summary>姿勢を決める Transform の番号（<see cref="bones"/>）</summary>
            public int[] uses;
            public float[] weights;
            public Pace pace;
            public bool shown;
            public Mesh mesh;
            public MeshRenderer view;
        }

        readonly List<Piece> pieces = new List<Piece>();
        Transform[] bones = new Transform[0];
        Vector3[] places = new Vector3[0];
        Quaternion[] turns = new Quaternion[0];
        bool[] moved = new bool[0];
        bool[] watched = new bool[0];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            SceneManager.sceneLoaded -= Enter;
            SceneManager.sceneLoaded += Enter;
        }

        static void Enter(Scene scene, LoadSceneMode mode)
        {
            var all = new List<SkinnedMeshRenderer>();
            // 長いスカートは布のボーンを加えるので、姿勢を見るボーンを数える前に組んでおく
            foreach (var root in scene.GetRootGameObjects())
                foreach (var skirt in root.GetComponentsInChildren<LongSkirt>(true)) skirt.Rig();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    // 切ってある物は、焼き直す元（CrowdIdle）と映り込みの写しなので、触らない
                    if (skin.enabled && skin.sharedMesh != null && skin.sharedMesh.isReadable && skin.bones.Length > 0) all.Add(skin);
            if (all.Count == 0) return;
            var go = new GameObject("StillSkin");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<StillSkin>().Take(all);
        }

        void Take(List<SkinnedMeshRenderer> all)
        {
            var index = new Dictionary<Transform, int>();
            var list = new List<Transform>();
            foreach (var skin in all)
            {
                var uses = new HashSet<int>();
                // ボーンと、そこから根までの親。根が動くだけ（歩く・乗り物が進む）なら形は変わらないので、
                // 体の描く物とボーンの共通の親で止める
                var top = Common(skin);
                foreach (var bone in skin.bones) Climb(bone, top, index, list, uses);
                Climb(skin.transform, top, index, list, uses);
                var piece = new Piece { skin = skin, uses = new int[uses.Count], weights = new float[skin.sharedMesh.blendShapeCount] };
                uses.CopyTo(piece.uses);
                pieces.Add(piece);
            }
            bones = list.ToArray();
            places = new Vector3[bones.Length];
            turns = new Quaternion[bones.Length];
            moved = new bool[bones.Length];
            watched = new bool[bones.Length];
        }

        static void Climb(Transform from, Transform top, Dictionary<Transform, int> index, List<Transform> list, HashSet<int> uses)
        {
            for (var t = from; t != null && t != top; t = t.parent)
            {
                int i;
                if (!index.TryGetValue(t, out i))
                {
                    i = list.Count;
                    index[t] = i;
                    list.Add(t);
                }
                if (!uses.Add(i)) return;
            }
        }

        /// <summary>描く物とすべてのボーンに共通の、いちばん近い親。無ければ null（根まで見る）</summary>
        static Transform Common(SkinnedMeshRenderer skin)
        {
            for (var t = skin.transform.parent; t != null; t = t.parent)
            {
                var all = true;
                foreach (var bone in skin.bones)
                    if (bone != null && !bone.IsChildOf(t)) { all = false; break; }
                if (all) return t;
            }
            return null;
        }

        void LateUpdate()
        {
            System.Array.Clear(watched, 0, watched.Length);
            foreach (var p in pieces)
            {
                if (p.skin == null) continue;
                // 画面にも影にも出ていない体は、元のレンダラーも計算しない。見る手間も省く。
                // 値の上書き（消えていく人など）は焼いた方へ写らないので、上書きのあるあいだは元のレンダラーに任せる
                var shown = !Off && p.skin.enabled && p.skin.gameObject.activeInHierarchy && !p.skin.HasPropertyBlock()
                    && (p.pace.baked ? p.view.isVisible : p.skin.isVisible);
                p.shown = shown;
                if (!shown) { Rest(p); continue; }
                foreach (var i in p.uses) watched[i] = true;
            }
            for (var i = 0; i < bones.Length; i++)
            {
                if (!watched[i]) { moved[i] = true; continue; }
                var t = bones[i];
                if (t == null) { moved[i] = false; continue; }
                var at = t.localPosition;
                var turn = t.localRotation;
                moved[i] = at != places[i] || !Same(turn, turns[i]);
                if (!moved[i]) continue;
                places[i] = at;
                turns[i] = turn;
            }
            foreach (var p in pieces)
            {
                if (p.skin == null || !p.shown) continue;
                var stirred = Weighs(p);
                foreach (var i in p.uses)
                    if (moved[i]) { stirred = true; break; }
                var was = p.pace.baked;
                if (p.pace.Step(stirred)) Bake(p);
                if (was != p.pace.baked) Swap(p, p.pace.baked);
                else if (was && p.view.sharedMaterial != p.skin.sharedMaterial) p.view.sharedMaterials = p.skin.sharedMaterials;
            }
        }

        static bool Same(Quaternion a, Quaternion b)
        {
            return a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w;
        }

        static bool Weighs(Piece p)
        {
            var changed = false;
            for (var i = 0; i < p.weights.Length; i++)
            {
                var w = p.skin.GetBlendShapeWeight(i);
                if (w == p.weights[i]) continue;
                p.weights[i] = w;
                changed = true;
            }
            return changed;
        }

        void Rest(Piece p)
        {
            if (p.pace.baked) Swap(p, false);
            p.pace.Wake();
        }

        static void Swap(Piece p, bool baked)
        {
            p.skin.forceRenderingOff = baked;
            if (p.view != null) p.view.enabled = baked;
        }

        static void Bake(Piece p)
        {
            var skin = p.skin;
            if (p.view == null)
            {
                p.mesh = new Mesh { name = skin.name + ".Still" };
                p.mesh.MarkDynamic();
                var go = new GameObject(skin.name + ".Still") { layer = skin.gameObject.layer };
                go.transform.SetParent(skin.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                p.view = go.AddComponent<MeshRenderer>();
                p.view.enabled = false;
            }
            skin.BakeMesh(p.mesh, true);
            p.mesh.RecalculateBounds();
            var v = p.view;
            v.sharedMaterials = skin.sharedMaterials;
            v.shadowCastingMode = skin.shadowCastingMode;
            v.receiveShadows = skin.receiveShadows;
            v.renderingLayerMask = skin.renderingLayerMask;
            v.lightProbeUsage = skin.lightProbeUsage;
            v.reflectionProbeUsage = skin.reflectionProbeUsage;
            v.probeAnchor = skin.probeAnchor;
        }

        void OnDestroy()
        {
            foreach (var p in pieces)
            {
                if (p.mesh != null) Destroy(p.mesh);
                if (p.view != null) Destroy(p.view.gameObject);
                if (p.skin != null) p.skin.forceRenderingOff = false;
            }
        }
    }
}
