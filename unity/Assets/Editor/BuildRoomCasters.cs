using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 自室で描く回数を減らす。影つきの灯り（日・照り返し・天井・画面）は、影を落とす物を灯りごとに描き直すので、
    /// 小さな物が一つ増えるたびに描く回数が三つ四つ増える。場面 1 は 124 個のレンダラーのうち 111 個が影を落とし、描く回数の三分の二が影だった。
    ///
    /// - 襞が十枚ずつの箱になっているカーテンと、モニターの腕・柱・枠を、マテリアルごとに一つの mesh へまとめる（<see cref="MeshMerge"/>。元の物は切るだけで残す）
    /// - 影が読めない小さな物（メモリのチップと札、灰皿の吸い殻、壁に嵌まったドアなど）は影を落とさない。机の上の接地の暗がりは ContactShade が受け持つ
    /// - 置いてあるジャケットは革・金具・裏地・ジッパーの四回に分けて影を描いていた。革だけの影専用のレンダラーへ替える。形は革で決まるので影は変わらない
    ///
    /// 何度呼んでも同じになる。保存は呼ぶ側
    /// </summary>
    public static class BuildRoomCasters
    {
        /// <summary>ジャケットの影だけを落とす子の名前</summary>
        public const string ShadeName = "Shade";

        static readonly string[] Curtains = { "CurtainFront", "CurtainFrontWest", "CurtainRight" };

        public static string Apply(Transform room)
        {
            var log = new StringBuilder();
            var merged = 0;
            foreach (var name in Curtains) merged += Gather(room.Find(name), name, r => r.name.StartsWith("Fold"), log);
            merged += Gather(room.Find("Monitors"), "Monitors", r => Frame(r.name), log);
            var quiet = 0;
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.shadowCastingMode != ShadowCastingMode.On || !Quiet(room, r.transform)) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                EditorUtility.SetDirty(r);
                quiet++;
            }
            var shades = Shade(room.Find(PlaceProtagonist.FoldedName)) + Shade(room.Find(BuildConnect.HungName));
            return string.Format("まとめた小物 {0}、影を切った物 {1}、影を革だけにしたジャケット {2}", merged, quiet, shades);
        }

        /// <summary>前のまとめを解いてから、of に合う物だけをまとめ直す</summary>
        static int Gather(Transform holder, string name, System.Func<MeshRenderer, bool> of, StringBuilder log)
        {
            if (holder == null) return 0;
            MeshMerge.Unmerge(holder, of);
            return MeshMerge.Merge(holder, MergeRoom.Generated, name, r => !of(r), false, log, true);
        }

        /// <summary>モニターの動かない部分か。伏せてある窓の板（TerminalScreen が出す）を点けてしまわないよう、名前で選ぶ</summary>
        static bool Frame(string name)
        {
            return name == "Bezel" || name == "Post" || name.StartsWith("Arm") || name.StartsWith("Spine");
        }

        /// <summary>影を落とさなくても見分けの付かない物か</summary>
        static bool Quiet(Transform room, Transform t)
        {
            var top = t;
            while (top.parent != null && top.parent != room) top = top.parent;
            var leaf = t.name;
            if (top.name.StartsWith("Door") || top.name == "HallLamp") return true;
            if (top.name.StartsWith("Curtain")) return leaf == "Rail";
            switch (top.name)
            {
                case "Monitors": return leaf == "Face";
                case "MemoryHub": return leaf != "Case";
                case "Binder": return leaf != "Board";
                case "Ashtray": return leaf != "Dish";
                case "CigarettePack": return leaf != "Body" && leaf != "Lid";
            }
            return false;
        }

        static int Shade(Transform jacket)
        {
            if (jacket == null) return 0;
            var skin = jacket.GetComponent<MeshRenderer>();
            var shape = jacket.GetComponent<MeshFilter>();
            if (skin == null || shape == null || shape.sharedMesh == null || skin.sharedMaterials.Length < 2) return 0;
            var old = jacket.Find(ShadeName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(ShadeName);
            go.layer = jacket.gameObject.layer;
            go.transform.SetParent(jacket, false);
            go.AddComponent<MeshFilter>().sharedMesh = shape.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            // マテリアルが一つなら、mesh の一つ目の組（革）だけが描かれる
            r.sharedMaterial = skin.sharedMaterials[0];
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            skin.shadowCastingMode = ShadowCastingMode.Off;
            EditorUtility.SetDirty(skin);
            return 1;
        }
    }
}
