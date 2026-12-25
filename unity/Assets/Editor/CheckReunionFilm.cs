using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 10 を動く絵とボーンの表にする。静止画では、関節の揺れ・手の道筋・止まった後の動きが分からない。
    ///
    /// <c>-film</c> を渡すと、片割れが出てきてから終わりまでの全部の一歩（<see cref="Dt"/>）を、段ごとの mp4 と一つの表（bones.tsv）に書く。
    /// 動く絵は、左が主人公の目から、右が片割れを横から。右のカメラは片割れの根と一緒に平行に動くだけで、揺れには付いていかない。
    /// 表はボーンの位置と向き（世界、四元数）で、クラウドで一こまごとの動きを測るのに使う
    /// </summary>
    public static partial class CheckReunion
    {
        sealed partial class Run
        {
            const int FilmWide = 640, FilmHigh = 360;

            static readonly HumanBodyBones[] Filmed =
            {
                HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
                HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
                HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
            };

            string filmDir, filmName;
            StreamWriter table;
            MediaEncoder reel;
            Texture2D pane;
            Camera filmEye, filmSide;
            Vector3 filmAcross;
            float filmFloor;

            /// <summary>動く絵と表を dir へ書き始める</summary>
            public void Film(string dir)
            {
                Directory.CreateDirectory(dir);
                filmDir = dir;
                table = new StreamWriter(Path.Combine(dir, "bones.tsv"), false, new UTF8Encoding(false));
                var sb = new StringBuilder("t\tbeat\tpart\tticks\tline\tbend\tstretch\tsink\troll\tbow");
                foreach (var a in Arms) sb.Append('\t').Append(a).Append(".w\t").Append(a).Append(".k");
                sb.Append("\teye\troot\tbody");
                foreach (var who in new[] { "m", "r" }) foreach (var b in Filmed) sb.Append('\t').Append(who).Append('.').Append(b);
                table.WriteLine(sb.ToString());
                pane = new Texture2D(FilmWide * 2, FilmHigh, TextureFormat.RGBA32, false, false);
                filmEye = Eyepiece("CheckReunionFilmEye");
                filmSide = Eyepiece("CheckReunionFilmSide");
            }

            static readonly string[] Arms = { "twinRight", "twinLeft", "heroineRight", "heroineLeft" };

            static Camera Eyepiece(string name)
            {
                var cam = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
                cam.enabled = false;
                return cam;
            }

            void EndFilm()
            {
                if (reel != null) reel.Dispose();
                reel = null;
                if (table != null) table.Dispose();
                table = null;
                foreach (var cam in new[] { filmEye, filmSide }) if (cam != null) Object.DestroyImmediate(cam.gameObject);
                if (pane != null) Object.DestroyImmediate(pane);
            }

            static object Peek(object on, string field)
            {
                return on.GetType().GetField(field, Inside | System.Reflection.BindingFlags.Public).GetValue(on);
            }

            static string At(Vector3 p) { return string.Format(CultureInfo.InvariantCulture, "{0:0.0000} {1:0.0000} {2:0.0000}", p.x, p.y, p.z); }

            static string At(Transform t)
            {
                if (t == null) return "";
                var q = t.rotation;
                return At(t.position) + string.Format(CultureInfo.InvariantCulture, " {0:0.0000} {1:0.0000} {2:0.0000} {3:0.0000}", q.x, q.y, q.z, q.w);
            }

            static void Bones(StringBuilder sb, GameObject who)
            {
                var an = who != null && who.activeInHierarchy ? who.GetComponentInChildren<Animator>(true) : null;
                foreach (var b in Filmed) sb.Append('\t').Append(an != null ? At(an.GetBoneTransform(b)) : "");
            }

            /// <summary>一歩の終わりに、表へ一行と動く絵へ一枚を書く</summary>
            void Filming()
            {
                if (table == null || !D.Running || twin == null) return;
                var late = family != null && (family.Running || family.Finished);
                var part = late ? family.At.ToString() : "";
                var sb = new StringBuilder();
                sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.000}\t{1}\t{2}\t{3}\t{4}", played, D.Current, part, twin.Ticks, late && family.Line != null ? family.Line.Replace("\n", " ") : "");
                foreach (var f in new[] { "bend", "stretch", "sink", "roll", "bow" }) sb.AppendFormat(CultureInfo.InvariantCulture, "\t{0:0.00##}", late ? (float)Peek(family, f) : 0f);
                foreach (var a in Arms)
                {
                    var arm = late ? Peek(family, a) : null;
                    var seconds = arm != null ? (float)Peek(arm, "seconds") : 0f;
                    sb.AppendFormat(CultureInfo.InvariantCulture, "\t{0:0.000}\t{1:0.000}", arm != null ? (float)Peek(arm, "weight") : 0f,
                        seconds > 0f ? Mathf.Clamp01((float)Peek(arm, "clock") / seconds) : 1f);
                }
                sb.Append('\t').Append(At(player.Eye)).Append('\t').Append(At(twin.transform)).Append('\t').Append(At(twin.Body));
                Bones(sb, twin.gameObject);
                Bones(sb, heroine);
                table.WriteLine(sb.ToString());

                var name = string.Format("{0:0}_{1}{2}", (int)D.Current, D.Current, part.Length > 0 ? "_" + part : "");
                if (name != filmName)
                {
                    filmName = name;
                    if (reel != null) reel.Dispose();
                    var h264 = new H264EncoderAttributes { gopSize = 30, numConsecutiveBFrames = 2, profile = VideoEncodingProfile.H264High };
                    reel = new MediaEncoder(Path.Combine(filmDir, string.Format("{0:000}_{1}.mp4", (int)played, name)),
                        new VideoTrackEncoderAttributes(h264) { frameRate = new MediaRational(Mathf.RoundToInt(1f / Dt)), width = FilmWide * 2, height = FilmHigh, targetBitRate = 3000000 });
                    var to = twin.transform.position - player.Eye.position;
                    to.y = 0f;
                    filmAcross = Vector3.Cross(Vector3.up, to.sqrMagnitude > 1e-4f ? to.normalized : Vector3.forward);
                    filmFloor = twin.transform.position.y;
                }
                var main = GameObject.Find("Player/Main Camera").GetComponent<Camera>();
                foreach (var cam in new[] { filmEye, filmSide })
                {
                    cam.CopyFrom(main);
                    cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                }
                filmEye.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
                var mid = new Vector3(twin.transform.position.x, filmFloor + 0.95f, twin.transform.position.z);
                filmSide.transform.SetPositionAndRotation(mid + filmAcross * 2.1f + Vector3.up * 0.25f, Quaternion.LookRotation(-filmAcross * 2.1f - Vector3.up * 0.25f, Vector3.up));
                filmSide.fieldOfView = 52f;
                // 生け垣や椅子の背が間に入っても、片割れが見えるように手前を切る
                filmSide.nearClipPlane = 1.1f;
                Pane(filmEye, 0);
                Pane(filmSide, FilmWide);
                pane.Apply();
                reel.AddFrame(pane);
            }

            void Pane(Camera cam, int left)
            {
                var shot = CheckDiveSky.Grab(cam, FilmWide, FilmHigh);
                pane.SetPixels32(left, 0, FilmWide, FilmHigh, shot.GetPixels32());
                Object.DestroyImmediate(shot);
            }
        }
    }
}
