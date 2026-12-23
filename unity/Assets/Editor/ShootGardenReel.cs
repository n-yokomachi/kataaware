using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面10のモンタージュの三枚目に流す連続したコマ（<see cref="GardenReel"/>）を撮る。
    ///
    /// 村を夕方の庭にして場面6を頭から進める。女性の顔と主の目の隔たりが場面6の途切れる隔たりになってから音が細る秒だけ進めた所が最初のコマになる。
    /// そこから女性が歩き終えるまでを人の動きと同じ1/12秒ごとに撮る。最初のコマは場面6と同じく主の目から女性の顔を追った絵である。歩いてくる間に撮る目を顔へ近づける。
    /// 歩いてくる間に逆光の影を外し、縁の光と口元の灯りを下げて、顔を起こす灯りを上げる。最後のコマで女性の顔が初めて見える。
    /// 影と縁の光と口元の灯りは場面6の演出の値を書き替えて演出自身に描かせる。歩き終えた女性は体を主へ向け直す。
    /// 最後の数コマで女性の口角と瞼を少しずらして表情を緩める。直後に出る言葉に合わせるためで、笑顔にはしない。
    ///
    /// コマは320×180である。1枚のテクスチャ（<see cref="SheetPath"/>）に左上から右へ並べる。並びとコマの数と言葉を出し切る秒は<see cref="AssetPath"/>のアセットに書く。
    /// 葉の揺れは庭の時計に合わせて撮る。同じ場面を同じ値でもう一度撮った時の違いは葉の縁の画素だけになる。
    ///
    /// **場面は開くが保存しない。** 撮り終えたら前に開いていた場面へ戻す。開いている場面に未保存の変更がある時は撮らない。
    /// 途切れずに先まで進めるために演出の途切れる隔たりを0にする。これも保存しない
    /// </summary>
    public static class ShootGardenReel
    {
        const string SheetPath = "Assets/Textures/Reunion/reel_garden.png";
        const string AssetPath = "Assets/Resources/" + GardenReel.Path + ".asset";

        /// <summary>コマの大きさ。ゲームの粗い画面と同じ</summary>
        const int Wide = 320, High = 180;

        /// <summary>テクスチャの横に並べるコマの数</summary>
        const int Columns = 6;

        /// <summary>コマの数の上限。並べた1枚の縦が2048を超えない数</summary>
        const int Most = Columns * (2048 / High);

        /// <summary>女性が歩き終えてから撮るコマの数。体が主へ向いて立ち止まった形に落ち着くまで</summary>
        public static int Tail = 6;

        /// <summary>立ち止まった女性が体を主へ向け直す速さ。1コマあたりの度。歩いてきた向きと主の向きの差は40度近くある。1コマで回すと体が跳ぶ</summary>
        public static float Turn = 13f;

        /// <summary>逆光の影が外れ始める所と外れきる所。歩き終えるまでのコマの中の割合。顔が見えるのは歩き終える間際にする</summary>
        public static float RevealFrom = 0.25f, RevealTo = 0.95f;

        /// <summary>影が外れきった時に演出が色へ掛ける暗さ。1で影が無い。夕日を背にした顔なので影を少し残す</summary>
        public static float ShadeEnd = 0.85f;

        /// <summary>影が外れきった時の顔を起こす灯りの強さ。強くすると夕方の庭の中で顔だけが白く浮く</summary>
        public static float Fill = 0.9f;

        /// <summary>
        /// 最後のコマで撮る目と女性の目の隔たり。m。最初のコマは主の目の位置で撮る。歩いてくる間は主の目から女性の顔への線の上を顔へ近づける。
        /// 主の目の位置のままだと歩き終えた女性の顔が小さい。静止画の三枚目（<see cref="ReunionShots.GardenLean"/>）と同じ隔たりで終える
        /// </summary>
        public static float Close = ReunionShots.GardenLean;

        /// <summary>撮る目が顔へ近づき始める所と近づききる所。歩き終えるまでのコマの中の割合</summary>
        public static float CloseFrom = 0.1f, CloseTo = 1f;

        /// <summary>影が外れきった時の縁の光の強さ。場面6の強さに掛ける。静止画の三枚目は縁の光を切って撮っている</summary>
        public static float RimEnd = 0f;

        /// <summary>表情を緩めるコマの数。最後のコマで緩みきる。女性が立ち止まって体を主へ向ける間に当たる。0で緩めない</summary>
        public static int EaseFrames = 5;

        /// <summary>緩みきった時の強さ。口角と瞼のずらしの寸法に掛ける。2を超えると頬に皺が出て笑顔に見える</summary>
        public static float Ease = 1f;

        /// <summary>緩みきった時に上瞼を下げる寸法と下瞼を上げる寸法。m</summary>
        public static float LidDown = 0.0012f, LidUp = 0.0012f;

        /// <summary>
        /// 緩みきった時に口角を上げる寸法と外へ広げる寸法。m。場面10の片割れが名を呼ぶ所（BuildVillageReunionの表情のずらし）の2倍である。
        /// 庭の女性は素の口角が下がっている。片割れと同じ寸法では口が水平になるだけで険しさが残る
        /// </summary>
        const float CornerUp = 0.0036f, CornerOut = 0.002f;

        /// <summary>表情を緩める時にずらすボーン。口角の左右、上瞼の左右、下瞼の左右の順</summary>
        static readonly string[] FaceNames =
        {
            "Bip01 LMouthCorner", "Bip01 RMouthCorner", "Bip01 LEyeBlinkTop", "Bip01 REyeBlinkTop",
            "Bip01 LEyeBlinkBottom", "Bip01 REyeBlinkBottom",
        };

        /// <summary>一歩の秒。3歩で人の動きの1コマになる</summary>
        const float Dt = PersonMotion.Tick / 3f;

        /// <summary>結果の中で失敗を示す行の頭。<see cref="Batch"/>がこれを見て終了コードを失敗にする</summary>
        const string Problem = "問題: ";

        /// <summary>葉の揺れの時刻のずらし（Foliage.shader）。再生の外ではシェーダーの時刻が実時間で進む。撮る直前に庭の時計との差を書く</summary>
        static readonly int FloraShift = Shader.PropertyToID("_FloraShift");

        [MenuItem("HalfAware/Shoot the garden reel", false, 186)]
        public static void Menu()
        {
            Debug.Log(Shoot(null));
        }

        /// <summary>
        /// batchmodeから呼ぶ。-shots &lt;フォルダ&gt; を渡すと確認用の大きい絵と値の一覧をそこへ書く。
        /// -set 名前=値 を渡すと撮る時の値を替える（何個でも渡せる）
        /// </summary>
        public static void Batch()
        {
            string dir = null;
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-shots") dir = args[i + 1];
                else if (args[i] == "-set") Override(args[i + 1]);
            }
            var log = Shoot(dir);
            Debug.Log(log);
            if (dir != null)
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "reel.txt"), log);
            }
            if (log.Contains(Problem)) throw new Exception("連続したコマを撮れなかった");
        }

        /// <summary>「名前=値」の形でこのクラスの撮る時の値（<see cref="Close"/>など）を1つ替える。値を比べる時にbatchmodeから渡す</summary>
        static void Override(string pair)
        {
            var at = pair.IndexOf('=');
            var field = at > 0 ? typeof(ShootGardenReel).GetField(pair.Substring(0, at)) : null;
            if (field == null) throw new ArgumentException("-set の名前が無い: " + pair);
            field.SetValue(null, Convert.ChangeType(pair.Substring(at + 1), field.FieldType, System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>コマを撮ってテクスチャとアセットを書く。dirを渡すと960×540の絵も何枚かそこへ書く。結果の文を返す</summary>
        public static string Shoot(string dir)
        {
            if (EditorApplication.isPlaying) return Problem + "再生中は撮らない";
            for (var i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    return Problem + "開いている場面に未保存の変更がある。保存するか捨ててからもう一度: " + SceneManager.GetSceneAt(i).path;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var sb = new StringBuilder();
            var wasAsync = ShaderUtil.allowAsyncCompilation;
            var cells = new List<Color32[]>();
            var voiceSeconds = 0f;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                EditorSceneManager.OpenScene(BuildVillage.ScenePath, OpenSceneMode.Single);
                voiceSeconds = Take(dir, cells, sb);
            }
            catch (Exception e)
            {
                sb.AppendLine(Problem + "例外: " + e);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = wasAsync;
                Shader.SetGlobalFloat(FloraShift, 0f);
                TitleShots.Back(setup);
                GardenHandoff.Clear();
            }
            // テクスチャとアセットは場面を戻してから書く。村を開いたままアセットを保存しない
            if (cells.Count > 0 && !sb.ToString().Contains(Problem)) sb.AppendLine(Write(cells, voiceSeconds));
            return sb.ToString().TrimEnd();
        }

        /// <summary>開いた村で場面6を進めてコマを撮る。撮ったコマの画素をcellsへ積む。場面6で女性の口が動いていた秒を返す</summary>
        static float Take(string dir, List<Color32[]> cells, StringBuilder sb)
        {
            var d = Object.FindFirstObjectByType<GardenMemoryDirector>(FindObjectsInactive.Include);
            if (d == null) { sb.AppendLine(Problem + "村に場面6の進行が無い"); return 0f; }
            var so = new SerializedObject(d);
            var motion = (PersonMotion)so.FindProperty("womanMotion").objectReferenceValue;
            var mover = (Mover)so.FindProperty("woman").objectReferenceValue;
            var player = (PlayerController)so.FindProperty("player").objectReferenceValue;
            var hose = (GardenHose)so.FindProperty("hose").objectReferenceValue;
            var main = TitleShots.Main();
            if (motion == null || mover == null || player == null || main == null) { sb.AppendLine(Problem + "女性・主・カメラのどれかが無い"); return 0f; }
            var voiceSeconds = so.FindProperty("mouthSeconds").floatValue;
            var shadeDark = so.FindProperty("shadeDark");
            var shadeNear = so.FindProperty("shadeNear");
            var rim = so.FindProperty("rimIntensity");
            var mouth = so.FindProperty("mouthIntensity");
            var rimFull = rim.floatValue;
            var mouthFull = mouth.floatValue;
            var cut = d.CutDistance;
            // 途切れずに先まで進める。場面は保存しない
            so.FindProperty("cutDistance").floatValue = 0f;
            so.FindProperty("cutLatest").floatValue = 1e6f;
            so.ApplyModifiedPropertiesWithoutUndo();

            GardenHandoff.Pending = true;
            if (!GardenHandoff.Take()) { sb.AppendLine(Problem + "場面6として開けなかった"); return 0f; }
            d.Begin();
            d.Open();
            motion.Blinks = false;
            motion.Restart();
            GameObject eyeGo = null, lampGo = null;
            Transform[] faceBones = null;
            Vector3[] faceRest = null;
            try
            {
                motion.Late();
                if (hose != null) hose.Refresh();
                foreach (var smr in mover.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.forceMatrixRecalculationPerRender = true;
                var an = motion.GetComponentInChildren<Animator>();
                var head = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
                if (head == null) { sb.AppendLine(Problem + "女性の頭のボーンが無い"); return 0f; }
                faceBones = FaceBones(head, sb);
                faceRest = new Vector3[faceBones.Length];
                for (var i = 0; i < faceBones.Length; i++) if (faceBones[i] != null) faceRest[i] = faceBones[i].localPosition;
                var faceShift = FaceShift(faceBones);

                var facing = false;
                var soft = 0f;
                Action<bool> step = press =>
                {
                    d.Step(Dt, press);
                    if (facing)
                    {
                        // 歩き出した後は演出が根の向きを書かない。人の動きは立ち止まると体を根の向きへ回す。
                        // 歩いている間は根を体の向きに合わせておく。立ち止まってから根を主の目へ少しずつ回すと体が跳ばずに主へ向く
                        var yaw = motion.Body.eulerAngles.y;
                        if (motion.Current == PersonMotion.Gait.Stand)
                            yaw = Mathf.MoveTowardsAngle(mover.transform.eulerAngles.y, Yaw(mover.transform.position, player.Eye.position), Turn * Dt * PersonMotion.Fps);
                        mover.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    }
                    motion.Step(Dt);
                    motion.Late();
                    // 人の動きは瞼を毎回素の位置へ書く。その後でずらす
                    Place(faceBones, faceRest, faceShift, soft);
                    if (hose != null) hose.Refresh();
                    d.Mouth();
                    Physics.SyncTransforms();
                };
                // 名を呼ぶ一行を聞き返して庭を見る段へ進む。主人公の考えはすぐ送る。女性が気づいて歩いてくるのを途切れる隔たりまで待つ
                var guard = 0;
                while (!d.CanAsk && guard++ < 2000) step(false);
                step(true);
                while (d.Apart > cut && guard++ < 20000) step(d.Reading);
                if (d.Apart > cut || d.NoticeAt < 0f) { sb.AppendLine(Problem + "女性が途切れる隔たりまで来なかった。顔まで " + d.Apart.ToString("0.00") + " m"); return 0f; }
                // 場面6は途切れる隔たりから音が細る秒だけ進んで切れる
                for (var t = 0f; t < d.ThinSeconds; t += Dt) step(false);

                var left = Mathf.Max(0f, mover.Until - Walked(mover));
                var walking = Mathf.CeilToInt(left * PersonMotion.Fps);
                var frames = 1 + walking + Tail;
                var shadeAtCut = d.Shade;
                sb.AppendFormat("途切れたコマ: 庭 {0:0.00} 秒・顔まで {1:0.00} m・歩きの残り {2:0.00} 秒（{3} コマ）・コマの数 {4}", d.Garden, d.Apart, left, walking, frames).AppendLine();
                if (frames > Most) { sb.AppendLine(Problem + "コマの数が上限 " + Most + " を超える。歩きの残りが長い"); return 0f; }

                eyeGo = new GameObject("GardenReelEye") { hideFlags = HideFlags.HideAndDontSave };
                var cam = eyeGo.AddComponent<Camera>();
                cam.enabled = false;
                cam.CopyFrom(main);
                cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                // 顔を起こす灯りは静止画の三枚目（ReunionShots.Garden）と同じ色と置き方。上から当てて目の艶の返りを上瞼の下に隠す
                lampGo = new GameObject("GardenReelFill") { hideFlags = HideFlags.HideAndDontSave };
                var lamp = lampGo.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.range = 1.2f;
                lamp.color = new Color(1f, 0.9f, 0.78f);
                lamp.shadows = LightShadows.None;

                for (var i = 0; i < frames; i++)
                {
                    var along = walking <= 0 ? 1f : i / (float)walking;
                    var reveal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RevealFrom, RevealTo, along));
                    var close = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CloseFrom, CloseTo, along));
                    var shade = Mathf.Lerp(shadeAtCut, ShadeEnd, reveal);
                    soft = Ease * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(frames - 1 - EaseFrames, frames - 1, i));
                    if (i > 0)
                    {
                        // 影と縁の光と口元の灯りは演出の値を書き替えてから進める。色と灯りは演出が自分で書く
                        so.Update();
                        shadeDark.floatValue = shadeNear.floatValue = shade;
                        rim.floatValue = rimFull * Mathf.Lerp(1f, RimEnd, reveal);
                        mouth.floatValue = mouthFull * (1f - reveal);
                        so.ApplyModifiedPropertiesWithoutUndo();
                        facing = true;
                        for (var k = 0; k < 3; k++) step(false);
                        if (d.Current != GardenMemoryDirector.Beat.Garden) { sb.AppendLine(Problem + "コマ " + i + " で場面6が庭を見る段から外れた: " + d.Current); return 0f; }
                    }
                    var eye = player.Eye.position;
                    var face = head.position + Vector3.up * 0.07f;
                    var eyes = BodyPoser.Eyes(an);
                    var look = eyes + Vector3.down * 0.03f - eye;
                    lamp.intensity = Fill * reveal;
                    lamp.enabled = reveal > 0f;
                    lampGo.transform.position = eyes - look.normalized * 0.45f + Vector3.up * 0.45f;
                    // 最初のコマは場面6と同じく主の目から女性の顔を追う。歩いてくる間に顔へ近づける
                    var near = eyes - look.normalized * Mathf.Min(Close, look.magnitude);
                    eyeGo.transform.SetPositionAndRotation(Vector3.Lerp(eye, near, close),
                        Quaternion.Slerp(Quaternion.LookRotation(face - eye, Vector3.up), Quaternion.LookRotation(look, Vector3.up), close));
                    // 開いたばかりの場面の1枚目は壁や道が抜ける事がある。最初のコマの前に絵が落ち着くまで撮って捨てる
                    if (i == 0) Object.DestroyImmediate(TitleShots.Steady(cam));

                    Texture2D big = null, small = null;
                    try
                    {
                        Shader.SetGlobalFloat(FloraShift, d.Garden - Time.realtimeSinceStartup);
                        big = CheckDiveSky.Grab(cam, Wide * 3, High * 3);
                        int loose;
                        small = TitleShots.Shrink(big, out loose);
                        cells.Add(small.GetPixels32());
                        sb.AppendFormat("コマ {0:00}: 庭 {1:0.00} 秒・顔まで {2:0.00} m（上から見て {3:0.00} m）・撮る目から顔まで {4:0.00} m・影 {5:0.00}・顔の灯り {6:0.00}・{7}・体と主の向きの差 {8:0} 度・表情の緩み {10:0.00}・3×3が揃っていない塊 {9}",
                            i, d.Garden, d.Apart, new Vector2(face.x - eye.x, face.z - eye.z).magnitude, Vector3.Distance(eyeGo.transform.position, eyes), d.Shade, lamp.intensity, motion.Current,
                            Mathf.Abs(Mathf.DeltaAngle(motion.Body.eulerAngles.y, Yaw(motion.Body.position, eye))), loose, soft).AppendLine();
                        if (dir != null && (i == 0 || i == frames - 1 || i % 6 == 0))
                            CheckDiveSky.Save(big, Path.Combine(dir, "reel_" + i.ToString("00") + ".png"));
                    }
                    finally
                    {
                        if (small != null) Object.DestroyImmediate(small);
                        if (big != null) Object.DestroyImmediate(big);
                    }
                }
                return voiceSeconds;
            }
            finally
            {
                if (eyeGo != null) Object.DestroyImmediate(eyeGo);
                if (lampGo != null) Object.DestroyImmediate(lampGo);
                if (faceBones != null && faceRest != null) Place(faceBones, faceRest, null, 0f);
                // 再生の外では人の動きのグラフが場面を閉じても残る。ここで閉じる
                motion.Close();
            }
        }

        /// <summary>表情を緩める時にずらすボーンを<see cref="FaceNames"/>の順に探す。無いボーンは一覧に書いて飛ばす</summary>
        static Transform[] FaceBones(Transform head, StringBuilder sb)
        {
            var bones = new Transform[FaceNames.Length];
            foreach (var t in head.GetComponentsInChildren<Transform>(true))
            {
                var at = Array.IndexOf(FaceNames, t.name);
                if (at >= 0 && bones[at] == null) bones[at] = t;
            }
            for (var i = 0; i < bones.Length; i++)
                if (bones[i] == null) sb.AppendLine("顔のボーンが無い。このボーンはずらさない: " + FaceNames[i]);
            return bones;
        }

        /// <summary>
        /// 緩みきった時のずらしをボーンの親から見た向きで返す。顔の上と外は口角と上瞼の並びから決めるので頭が傾いていても同じ形になる。
        /// 口角か上瞼が無い時は何もずらさない
        /// </summary>
        static Vector3[] FaceShift(Transform[] bones)
        {
            var shift = new Vector3[bones.Length];
            if (bones[0] == null || bones[1] == null || bones[2] == null || bones[3] == null) return shift;
            var mouth = (bones[0].position + bones[1].position) * 0.5f;
            var side = (bones[1].position - bones[0].position).normalized;
            var up = (bones[2].position + bones[3].position) * 0.5f - mouth;
            up = (up - Vector3.Dot(up, side) * side).normalized;
            for (var i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                Vector3 moved;
                if (i < 2) moved = up * CornerUp + side * ((i == 0 ? -1f : 1f) * CornerOut);
                else if (i < 4) moved = -up * LidDown;
                else moved = up * LidUp;
                shift[i] = bones[i].parent.InverseTransformVector(moved);
            }
            return shift;
        }

        /// <summary>顔のボーンを素の位置からずらしのweight倍だけ動かした所へ置く。shiftが無ければ素の位置へ戻す</summary>
        static void Place(Transform[] bones, Vector3[] rest, Vector3[] shift, float weight)
        {
            for (var i = 0; i < bones.Length; i++)
                if (bones[i] != null) bones[i].localPosition = shift != null ? rest[i] + shift[i] * weight : rest[i];
        }

        /// <summary>fromからtoへの水平の向き。度</summary>
        static float Yaw(Vector3 from, Vector3 to)
        {
            return Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
        }

        /// <summary>歩きの線の上で今の足元に一番近い所の秒。足元の高さは床に合わせて変わるので水平だけで比べる</summary>
        static float Walked(Mover mover)
        {
            var here = mover.transform.localPosition;
            var best = mover.At;
            var least = float.MaxValue;
            for (var t = mover.At; t <= mover.Until; t += 0.01f)
            {
                // 置き場の選び方はMover.Playと同じ
                var gap = (mover.NextCue < 0 ? mover.Where(t) : mover.Where(t, t)) - here;
                gap.y = 0f;
                if (gap.sqrMagnitude >= least) continue;
                least = gap.sqrMagnitude;
                best = t;
            }
            return best;
        }

        /// <summary>コマを1枚のテクスチャに左上から右へ並べて書く。並びとコマの数と言葉を出し切る秒はアセットへ書く</summary>
        static string Write(List<Color32[]> cells, float voiceSeconds)
        {
            var rows = (cells.Count + Columns - 1) / Columns;
            var sheet = new Texture2D(Columns * Wide, rows * High, TextureFormat.RGB24, false, false);
            try
            {
                // 使わないコマは黒にする
                sheet.SetPixels32(new Color32[sheet.width * sheet.height]);
                for (var i = 0; i < cells.Count; i++)
                    // テクスチャは左下が原点なので上の段ほどyが大きい
                    sheet.SetPixels32(i % Columns * Wide, (rows - 1 - i / Columns) * High, Wide, High, cells[i]);
                sheet.Apply();
                CheckDiveSky.Save(sheet, SheetPath);
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
            // 読み込みの設定はタイトルや三枚の静止画と同じにする。大きさの上限だけを並べた1枚に合わせる
            TitleShots.Import(SheetPath);
            var importer = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
            if (importer != null)
            {
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
            if (picture == null) return Problem + "テクスチャを読み込めなかった " + SheetPath;
            var asset = AssetDatabase.LoadAssetAtPath<GardenReel>(AssetPath);
            if (asset == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
                asset = ScriptableObject.CreateInstance<GardenReel>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }
            asset.Set(picture, Columns, rows, cells.Count, voiceSeconds);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            return string.Format("書いた {0}（{1}×{2}。コマ {3}）と {4}（言葉を出し切る秒 {5}）", SheetPath, picture.width, picture.height, cells.Count, AssetPath, voiceSeconds);
        }
    }
}
