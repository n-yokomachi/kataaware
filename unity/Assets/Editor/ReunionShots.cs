using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 10 で今の景色に重ねる絵を、ゲームの見え方で前もって撮る（タイトルの背景の撮り方 <see cref="TitleShots"/> に倣う）。
    ///
    /// - (a) 場面 1 で端末の黒い画面に映った自分（口元・顎・首）。自室（<c>Room.unity</c>）を開き、端末の前に座らせ、
    ///   映り込み（<see cref="TerminalReflection"/>）を浮かべて、正面のモニターを近くから撮る
    /// - (b) 同じ構図の片割れの口元。(a) と行き来させる
    /// - (c) 前の晩に同じ椅子から見た庭。主人公が片割れの椅子に座った所で重ねる（<see cref="FamilyDirector"/>）
    /// - (d) 同じ椅子で、主人公と同じ形に開いて見下ろした片割れの両手。主人公が自分の両手を見ている所に重ねる
    /// - (e) 冒頭の回想（<c>Prologue.unity</c>）で、つないだ手が離れるこま。片割れの手を取った所に重ねる
    ///
    /// 場面の Player/Main Camera を写したカメラで 960×540 に撮り（render scale 1/3 で中は 320×180）、中の 320×180 を
    /// <c>Assets/Textures/Reunion/</c> に置く（最近傍で画面に敷けば同じ絵）。
    ///
    /// **場面は開くが保存しない。** 撮り終えたら前に開いていた場面へ戻す。開いている場面に未保存の変更があるときは撮らない。
    /// カメラと灯りは <c>HideAndDontSave</c> で作り、撮り終えたら捨てる
    /// </summary>
    public static class ReunionShots
    {
        public const string RoomPath = "Assets/Scenes/Room.unity";

        /// <summary>
        /// (a) の映り込みの煙草の時刻（<see cref="MirrorSmoking"/> の一巡りの中。秒）。吐き終えて煙草を脇に下ろした所。
        /// 口元とほくろが手に隠れない
        /// </summary>
        public static float MirrorClock = 5.6f;

        /// <summary>(a) の明るさの掛け目。映り込みのカメラの絵は暗い部屋の灯りだけで撮るので、口元と首が読める明るさへ上げる</summary>
        public static float MirrorGain = 1.0f;

        /// <summary>撮る絵の大きさ。ゲームの粗い画面と同じ 320×180</summary>
        const int Wide = 320, High = 180;

        /// <summary>
        /// (a)・(b) の写す範囲。目から下へ、鼻の下（3.5 cm）から胸の上（23 cm）まで（<see cref="TerminalReflection.Span"/> の Mouth）。目は入れない。
        /// 二枚とも同じ置き方で撮り、口元とほくろが画面の同じ所に同じ大きさで来るようにする
        /// </summary>
        static readonly Vector2 Span = TerminalReflection.Span(TerminalReflection.Extent.Mouth);

        /// <summary>(a)・(b) を撮る目の、顔の前への離れ（m）。目の高さから正面に置き、範囲の真ん中を少し見下ろす</summary>
        const float FrameDistance = 0.6f;

        /// <summary>
        /// 口 mouth の人を、顔の向き forward の正面、目の高さの FrameDistance 前から撮るようにカメラを置く。
        /// 範囲（<see cref="Span"/>）の真ん中を見て、範囲の高さが絵の縦いっぱい（少し余り）に収まる視野。
        /// 口元を基準に置くので、二枚の口元とほくろが画面の同じ所に同じ大きさで来る（目を基準にすると、座った写しと立った片割れで口の高さがずれた）
        /// </summary>
        static void Frame(Camera cam, Vector3 mouth, Vector3 forward)
        {
            forward.y = 0f;
            forward.Normalize();
            var centre = mouth + Vector3.down * MouthToCentre;
            var at = centre + Vector3.up * EyeAboveCentre + forward * FrameDistance;
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(centre - at, Vector3.up));
            cam.ResetProjectionMatrix();
            cam.nearClipPlane = 0.05f;
            cam.aspect = Wide / (float)High;
            cam.fieldOfView = 2f * Mathf.Atan((Span.y - Span.x) * 0.5f * 1.1f / Vector3.Distance(at, centre)) * Mathf.Rad2Deg;
        }

        /// <summary>口（両の口角の真ん中）から範囲の真ん中までの下がりと、範囲の真ん中から撮る目までの上がり（目の高さ）。m</summary>
        const float MouthToCentre = 0.065f, EyeAboveCentre = 0.13f;

        /// <summary>両の口角の骨の真ん中。骨が無ければ目から 6.5 cm 下</summary>
        static Vector3 Mouth(Animator an)
        {
            Transform l = null, r = null;
            foreach (var t in an.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Bip01 LMouthCorner") l = t;
                else if (t.name == "Bip01 RMouthCorner") r = t;
            }
            if (l != null && r != null) return (l.position + r.position) * 0.5f;
            return BodyPoser.Eyes(an) + Vector3.down * 0.065f;
        }

        /// <summary>絵を読み出す。flip なら左右を返し、gain を掛ける</summary>
        static Texture2D Read(RenderTexture rt, bool flip, float gain)
        {
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = was;
            var px = tex.GetPixels();
            var w = rt.width;
            var outPx = new Color[px.Length];
            for (var y = 0; y < rt.height; y++)
                for (var x = 0; x < w; x++)
                {
                    var c = px[y * w + (flip ? w - 1 - x : x)];
                    outPx[y * w + x] = new Color(Mathf.Clamp01(c.r * gain), Mathf.Clamp01(c.g * gain), Mathf.Clamp01(c.b * gain), 1f);
                }
            tex.SetPixels(outPx);
            tex.Apply();
            return tex;
        }

        static bool Black(Texture2D tex)
        {
            foreach (var c in tex.GetPixels32()) if (c.r > 24 || c.g > 24 || c.b > 24) return false;
            return true;
        }

        static string Save(Texture2D tex, string path)
        {
            try
            {
                CheckDiveSky.Save(tex, path);
                TitleShots.Import(path);
                return path + "（" + tex.width + "×" + tex.height + "）";
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        [MenuItem("HalfAware/Shoot the reunion montage", false, 185)]
        public static void ShootMenu()
        {
            Debug.Log(ShootAll());
        }

        [MenuItem("HalfAware/Shoot the reunion hands", false, 186)]
        public static void ShootHandsMenu()
        {
            Debug.Log(Shoot(TwinHands, Parting));
        }

        public static string ShootAll()
        {
            return Shoot(Mirror, Twin, Garden, TwinHands, Parting);
        }

        static string Shoot(params Func<string>[] shots)
        {
            if (EditorApplication.isPlaying) return "再生中は撮らない";
            for (var i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    return "開いている場面に未保存の変更がある。保存するか捨ててからもう一度: " + SceneManager.GetSceneAt(i).path;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var sb = new StringBuilder();
            sb.AppendLine("RenderTexture（どのアセットにも属さない）: 始め " + CheckVillage.LooseRenderTextures());
            var async = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Directory.CreateDirectory(Path.GetDirectoryName(BuildVillage.MirrorShotPath));
                foreach (var shot in shots) sb.AppendLine(shot());
            }
            catch (Exception e)
            {
                sb.AppendLine("例外: " + e);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                TitleShots.Back(setup);
                GardenHandoff.Clear();
                sb.AppendLine("RenderTexture（どのアセットにも属さない）: 終わり " + CheckVillage.LooseRenderTextures());
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>(a) 端末の黒い画面の映り込み</summary>
        static string Mirror()
        {
            EditorSceneManager.OpenScene(RoomPath, OpenSceneMode.Single);
            // 顔が大きく写る絵では、再生中と同じく接地の影を切る（撮影では ContactShade が動かない）
            ContactShade.Put(0f);
            var reflection = Object.FindFirstObjectByType<TerminalReflection>(FindObjectsInactive.Include);
            var seat = Object.FindFirstObjectByType<TerminalSeat>(FindObjectsInactive.Include);
            var player = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (reflection == null || seat == null || player == null) return "(a) 自室に映り込み・端末の座る所・Player のどれかが無い";
            var ss = new SerializedObject(seat);
            // 端末を調べた時と同じ形。端末の前に座り、両手を腿に置いた形（二つ目の座った形）、ジャケットは着ている
            player.PlaceAt(ss.FindProperty("seatSpot").vector3Value, ss.FindProperty("seatYaw").floatValue, 0f, 0f,
                ss.FindProperty("seatPitch").floatValue, ss.FindProperty("seatEyeHeight").floatValue);
            var chair = (Transform)ss.FindProperty("chair").objectReferenceValue;
            if (chair != null) chair.position = ss.FindProperty("chairSeated").vector3Value;
            var pose = (SeatedPose)ss.FindProperty("pose").objectReferenceValue;
            if (pose != null)
            {
                pose.Seated = true;
                pose.UseAlternate = true;
                pose.Bind();
                pose.Apply();
            }
            // 場面 1 でモニターを調べた時は、まだジャケットを着ていない（着るのはモニターの後）
            foreach (var g in Object.FindObjectsByType<Garment>(FindObjectsInactive.Include, FindObjectsSortMode.None)) g.Worn = false;
            // 窓から入る夕日を切る。橙の日が肌に当たると、(b) の片割れと同じ口元に見えないほど赤くなる
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (l.type == LightType.Directional || l.name == "SunBounce") l.enabled = false;
            // 映り込みの中の煙草の一巡りのうち、煙草を脇に下ろして吐き終えた所（口元とほくろが手に隠れない）。煙は消す
            if (reflection.Smoking != null)
            {
                reflection.Smoking.Rehearse(MirrorClock);
                foreach (var ps in reflection.Smoking.GetComponentsInChildren<ParticleSystem>(true)) ps.Clear(true);
            }
            reflection.Aim(player.Eye.position, 1f);
            // 映り込みのカメラ（主人公の写しと煙草だけを撮る）を、(b) と同じ置き方に据え直して、320×180 に直に撮る。
            // モニターの面に薄く重ねた形では、ほぼ黒い画面に暗い染みが残るだけで顔に見えなかった
            var pane = reflection.Panes[0];
            var rt = new RenderTexture(Wide, High, 16, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            string shot;
            try
            {
                var before = pane.camera.targetTexture;
                // 口は映り込みの煙草が煙を吐く唇の間（場面の主人公の頭のボーンから見た所。写しの頭も同じ所にある）
                var mouth = reflection.Smoking != null ? reflection.Smoking.Mouth : player.Eye.position + Vector3.down * 0.065f;
                Frame(pane.camera, mouth, Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f) * Vector3.forward);
                foreach (var p in reflection.Panes) if (p != null && p != pane && p.camera != null) p.camera.enabled = false;
                pane.camera.targetTexture = rt;
                // コンパイルの直後は、一度目の描画に不透明の物が写らず真っ黒になることがある。一度空描きしてから撮る
                reflection.RenderNow(false);
                reflection.RenderNow(false);
                // 鏡に映った形にする（左右を返す）。ほくろは画面の左に来る
                var picture = Read(rt, true, MirrorGain);
                if (Black(picture))
                {
                    Object.DestroyImmediate(picture);
                    shot = "真っ黒に写ったので保存しない。もう一度撮る";
                }
                else shot = Save(picture, BuildVillage.MirrorShotPath);
                pane.camera.targetTexture = before;
            }
            finally
            {
                rt.Release();
                Object.DestroyImmediate(rt);
            }
            return "(a) " + shot;
        }

        /// <summary>
        /// (b) 目の前の片割れの口元。(a) の映り込みと同じ構図（鼻の下から胸の上を、口元とほくろが画面の同じ所に来るように）。
        /// 村の朝のテラスに立たせ、顔を起こす灯りを点け、場面 10 の頬に触れる段と同じ表情で撮る。
        /// 片割れは模型ごと裏返した鏡像なので、正面から撮るとほくろは (a) の映り込みと同じ側（画面の左）に来る
        /// </summary>
        static string Twin()
        {
            EditorSceneManager.OpenScene(BuildVillage.ScenePath, OpenSceneMode.Single);
            // 顔が大きく写る絵では、再生中と同じく接地の影を切る（撮影では ContactShade が動かない）
            ContactShade.Put(0f);
            var d = Object.FindFirstObjectByType<ReunionDirector>(FindObjectsInactive.Include);
            if (d == null) return "(b) 村に場面 10 の進行が無い";
            var so = new SerializedObject(d);
            var twin = (PersonMotion)so.FindProperty("twin").objectReferenceValue;
            var reunion = (GameObject)so.FindProperty("reunion").objectReferenceValue;
            var lamp = (Light)so.FindProperty("faceLight").objectReferenceValue;
            if (twin == null || reunion == null) return "(b) 片割れが無い";
            try
            {
                reunion.SetActive(true);
                if (lamp != null) lamp.enabled = true;
                foreach (var smr in twin.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.forceMatrixRecalculationPerRender = true;
                // テラスの上、卓の東。西（プレイヤーの立つ側）を向く
                twin.transform.SetPositionAndRotation(new Vector3(0.9f, 0.1f, 16.4f), Quaternion.Euler(0f, 270f, 0f));
                twin.Watch(null);
                twin.Pose(ReunionDirector.CheekPose, 0f);
                twin.Lean(0f, 0f);
                // 置き方は表情を掛ける前の口で決める。口角を上げた後の口で決めると、その分だけ絵が下がって (a) のほくろとずれる
                twin.Sample(twin.Idle, 0.3f);
                var an = twin.GetComponentInChildren<Animator>();
                var mouth = Mouth(an);
                twin.Mood(ReunionDirector.TouchMood, 1f);
                twin.Sample(twin.Idle, 0.3f);
                var main = TitleShots.Main();
                if (main == null) return "(b) カメラが無い";
                GameObject go = null;
                var rt = new RenderTexture(Wide, High, 16, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    go = new GameObject("ReunionShotTwin") { hideFlags = HideFlags.HideAndDontSave };
                    var cam = go.AddComponent<Camera>();
                    cam.enabled = false;
                    cam.CopyFrom(main);
                    UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                    Frame(cam, mouth, twin.transform.forward);
                    cam.targetTexture = rt;
                    cam.Render();
                    return "(b) " + Save(Read(rt, false, 1f), BuildVillage.TwinShotPath);
                }
                finally
                {
                    if (go != null) Object.DestroyImmediate(go);
                    rt.Release();
                    Object.DestroyImmediate(rt);
                }
            }
            finally
            {
                twin.Close();
            }
        }

        /// <summary>(c) 前の晩に同じ椅子から見た庭。椅子に座った目の正面で、水を撒く女性が夕日を背にしている</summary>
        static string Garden()
        {
            EditorSceneManager.OpenScene(BuildVillage.ScenePath, OpenSceneMode.Single);
            var d = Object.FindFirstObjectByType<GardenMemoryDirector>(FindObjectsInactive.Include);
            if (d == null) return "(c) 村に場面 6 の進行が無い";
            var woman = d.WomanMotion;
            foreach (var smr in woman.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.forceMatrixRecalculationPerRender = true;
            var spray = (ParticleSystem)new SerializedObject(d).FindProperty("spray").objectReferenceValue;
            d.BeginRecall();
            try
            {
                const float Dt = 1f / 30f;
                woman.Blinks = false;
                woman.Restart();
                for (var t = 0f; t < 1.5f; t += Dt)
                {
                    d.RecallStep(Dt);
                    woman.Step(Dt);
                    woman.Late();
                    LongSkirt.FollowAll(Dt);
                }
                // 粒は再生していないと出ないので、水の弧が伸び切る所まで進めておく
                if (spray != null) spray.Simulate(2f, true, true, true);
                var seat = d.SeatSpot;
                var from = seat.position + Vector3.up * d.SeatEyeHeight + seat.forward * BuildVillage.SeatLead;
                return "(c) 椅子に座った目 " + from.ToString("F2") + " から → " + Shoot(from, seat.rotation, BuildVillage.SeatShotPath);
            }
            finally
            {
                woman.Close();
            }
        }

        /// <summary>(d) 前の晩に同じ椅子で見下ろした片割れの両手。手の置き所と目の向きは、主人公が自分の両手を見る所と同じ</summary>
        static string TwinHands()
        {
            EditorSceneManager.OpenScene(BuildVillage.ScenePath, OpenSceneMode.Single);
            var d = Object.FindFirstObjectByType<GardenMemoryDirector>(FindObjectsInactive.Include);
            if (d == null) return "(d) 村に場面 6 の進行が無い";
            d.BeginRecall();
            var host = GameObject.Find("/Village/" + BuildVillage.MemoryName + "/Host");
            var an = host != null ? host.GetComponent<Animator>() : null;
            var body = an != null ? BuildVillage.SeatedBody(host) : null;
            if (body == null) return "(d) 場面 6 の主の体が無い";
            // 場面 6 の主は座った形の一枚のメッシュで置いてあり、腕が動かない。伏せてあるボーンで動く体に替えて撮る
            foreach (var r in host.GetComponentsInChildren<MeshRenderer>(true)) if (r.name == BuildVillage.SeatedName) r.enabled = false;
            body.enabled = true;
            foreach (var smr in host.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.forceMatrixRecalculationPerRender = true;
            var chair = new Pose(d.HostSeat.position, Quaternion.Euler(0f, d.HostSeat.eulerAngles.y, 0f));
            foreach (var right in new[] { true, false }) new HandGuide(an, right).Apply(FamilyDirector.OwnHand(chair, right), 1f);
            var seat = d.SeatSpot;
            var from = seat.position + Vector3.up * d.SeatEyeHeight + seat.forward * BuildVillage.SeatLead;
            return "(d) 椅子に座った目 " + from.ToString("F2") + " から両手 → " + Shoot(from, Quaternion.LookRotation(FamilyDirector.HandsSeen(chair) - from, Vector3.up), BuildVillage.HandsShotPath);
        }

        /// <summary>(e) 冒頭の回想のカット 8 で、つないだ手が横切る人に払われて離れ、姉妹が振り向いて互いに手を伸ばすまで</summary>
        static string Parting()
        {
            var d = CheckPrologue.Open();
            if (d == null) return "(e) 冒頭の回想に進行が無い";
            var sb = new StringBuilder("(e) 離れる手 ");
            var full = Path.Combine(Path.GetTempPath(), "reunion_parting.png");
            try
            {
                for (var i = 0; i < BuildVillage.PartingShots; i++)
                {
                    var path = string.Format(BuildVillage.PartingShotPath, i + 1);
                    var said = CheckPrologue.Lift(d, PrologueBeats.From(PrologueCut.Parted) + PartingFrom + i / PrologueBeats.Fps, full, path);
                    TitleShots.Import(path);
                    sb.Append(path).Append("（").Append(said).Append("）");
                }
            }
            finally
            {
                d.Drop();
                Shader.SetGlobalFloat(LostColor.GlobalName, 0f);
                File.Delete(full);
            }
            return sb.ToString();
        }

        /// <summary>撮り始める、カット 8 の頭からの秒。横切る人が画に入る前の、つないだ手がよく見えるこまから始める</summary>
        const float PartingFrom = 0.67f;

        /// <summary>場面の目を写したカメラで撮り、中の 320×180 を path に置く</summary>
        static string Shoot(Vector3 at, Quaternion turn, string path)
        {
            var main = TitleShots.Main();
            if (main == null) return "カメラが無い";
            GameObject go = null;
            Texture2D shot = null, small = null;
            try
            {
                go = new GameObject("ReunionShotEye") { hideFlags = HideFlags.HideAndDontSave };
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.CopyFrom(main);
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                go.transform.SetPositionAndRotation(at, turn);
                shot = TitleShots.Steady(cam);
                int loose;
                small = TitleShots.Shrink(shot, out loose);
                CheckDiveSky.Save(small, path);
                TitleShots.Import(path);
                return string.Format("{0}（320×180。3×3 が揃っていない塊 {1}）", path, loose);
            }
            finally
            {
                if (small != null) Object.DestroyImmediate(small);
                if (shot != null) Object.DestroyImmediate(shot);
                if (go != null) Object.DestroyImmediate(go);
            }
        }
    }
}
