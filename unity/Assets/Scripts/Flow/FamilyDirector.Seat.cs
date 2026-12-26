using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// お茶の間、片割れが主人公の隣の椅子に腰掛けている形と、立つ・座るの移り。
    /// 立ったまま話すと、見上げる主人公に給仕をしている人のように見えたので、同じ目の高さで話させる。
    ///
    /// 足は床に留めたまま、腰だけを椅子の上まで下ろす（<see cref="Settle"/>）。膝は <see cref="PersonMotion.Reground"/> が曲げ、
    /// スカートは腿の角を見て膝の上へ載る（<see cref="LongSkirt"/>）。<see cref="PersonMotion"/> は立ったつもりで息と首と瞬きを動かし続ける。
    /// 手の置き所は <see cref="Twin"/> の枠ごと腰と一緒に下がるので、立った時と同じ値のまま使える
    /// </summary>
    public sealed partial class FamilyDirector
    {
        [Header("片割れの椅子")]
        [Tooltip("お茶の間に片割れが掛ける椅子。足元が原点、+z が前。お茶を淹れる間の黒まで伏せる")]
        [SerializeField] Transform twinChair;
        [Tooltip("片割れが自分で飲むカップ（盆の子）")]
        [SerializeField] Transform twinCup;
        [Tooltip("腰を下ろす秒と、立ち上がる秒")]
        [SerializeField] float perchSeconds = 1.2f;
        [SerializeField] float riseSeconds = 1.0f;
        [Tooltip("腰掛けて話す片割れの顔と手元へ寄せる画角（度）と、寄せる秒")]
        [SerializeField] float talkView = 50f;
        [SerializeField] float talkSeconds = 1.6f;
        [Tooltip("二人の手首をつないだケーブルを、片割れの顔と一緒に見る画角（度）")]
        [SerializeField] float pairView = 62f;
        [Tooltip("片割れの記憶から戻った最初の画角（度）。記憶の終わりの女性の顔と、同じ大きさに見える角")]
        [SerializeField] float foundView = 40f;

        /// <summary>椅子の真ん中から、掛けた時の足元まで前へ。m</summary>
        const float PerchFeet = 0.46f;
        /// <summary>立った時の腰から、掛けた時の腰まで。後ろへと下へ。m。目の高さは座った主人公と揃う</summary>
        const float PerchBack = 0.43f, PerchDrop = 0.395f;
        /// <summary>掛けている間の前かがみの上限。度</summary>
        const float PerchBow = 40f;
        /// <summary>体は卓の方を向けて掛け、上体だけを主人公の方へひねる角。度。左が負</summary>
        const float PerchTwist = -20f;
        /// <summary>立つ・座る時に前へかがむ角。度。かがまずに腰を上げ下げすると、重さが足に載らず宙へ浮いて見える</summary>
        const float PerchLean = 32f;
        /// <summary>立ち上がった時に、膝の裏で椅子が後ろへ下がる長さ。m</summary>
        const float ChairSlide = 0.25f;
        /// <summary>顔を見る狙いを下げる長さの倍率（<see cref="LookFace"/>）。話す間は、膝の上のカップと手が画の下に入る。記憶から戻る所は、女性の顔と同じ高さに映る</summary>
        const float TalkLow = 1.4f, FoundLow = 1.2f;

        /// <summary>腰を下ろした割合。0 で立ち、1 で椅子の上</summary>
        float perch;
        /// <summary>掛けている（空いた手を膝の上に置く）間</summary>
        bool onSeat;
        /// <summary>掛け始めた時の、足元から見た腰。立ちの動きの小さな揺れを、掛けた分だけここへ寄せて止める</summary>
        bool hipsRead;
        Vector3 hipsAt;
        Quaternion hipsTurn;
        /// <summary>片割れが本当に見ている先</summary>
        Transform watching;
        /// <summary>掛けている間に <see cref="PersonMotion"/> へ渡す、頭が下がった分だけずらした見る先</summary>
        Transform aim;
        Vector3 lampAt;
        /// <summary>顔の灯りの元の明るさと、掛けている間に残す割合。椅子の所は朝日が顔に当たるので、灯りを重ねると白く飛んで表情が読めない</summary>
        float lampGlow;
        const float SeatLamp = 0.1f;
        /// <summary>
        /// 掛けている間だけ右の肩の前に灯す灯り。朝日は片割れの左から低く射すので、頭の影が右の肩に落ちる。
        /// 影の中は空の青だけで照らされ、水色の服に濃い青の染みが付いて見えた。影は残し、薄く、青みを抜く
        /// </summary>
        Light shoulderLight;
        /// <summary>肩の灯りの置き場（右の肩から、上体の枠で）と、明るさと届く所。目の玉と顔を照らしすぎないよう、肩のそばに弱く灯す</summary>
        static readonly Vector3 ShoulderLampAt = new Vector3(0.18f, 0.07f, 0.27f);
        const float ShoulderGlow = 0.065f, ShoulderRange = 0.9f;
        static readonly Color ShoulderColor = new Color(1f, 0.9f, 0.74f);
        Vector3 chairHome;

        void ReadSeat()
        {
            if (aim == null)
            {
                aim = new GameObject("FamilyAim").transform;
                aim.SetParent(transform, false);
            }
            watching = player.Eye;
            perch = 0f;
            onSeat = hipsRead = false;
            twin.LookBack = 0f;
            // 腰掛けて上体をひねる間、膝を卓の方へ向けたままにする
            twin.LegsStay = true;
            if (faceLight != null && lampAt == Vector3.zero)
            {
                lampAt = faceLight.transform.localPosition;
                lampGlow = faceLight.intensity;
            }
            if (twinChair != null && chairHome == Vector3.zero) chairHome = twinChair.position;
            if (twinCup != null && twinCupHome.rotation == default(Quaternion)) twinCupHome = new Pose(twinCup.localPosition, twinCup.localRotation);
        }

        void ShowChair(bool on)
        {
            if (twinChair == null) return;
            if (chairHome != Vector3.zero) twinChair.position = chairHome;
            twinChair.gameObject.SetActive(on);
        }

        /// <summary>掛けた時の足元</summary>
        Vector3 SeatFeet
        {
            get
            {
                var at = chairHome + twinChair.forward * PerchFeet;
                at.y = walkY;
                return at;
            }
        }

        float SeatYaw { get { return twinChair.eulerAngles.y; } }

        /// <summary>腰を下ろした分だけ、体が立った所からずれる量。世界の値</summary>
        Vector3 Perched
        {
            get
            {
                if (perch <= 0f) return Vector3.zero;
                var body = twin.Body != null ? twin.Body : twin.transform;
                return Quaternion.Euler(0f, body.eulerAngles.y, 0f) * Vector3.back * (PerchBack * perch) + Vector3.down * (PerchDrop * perch);
            }
        }

        /// <summary>前かがみの上限。掛けている間は浅い</summary>
        float StoopLimit { get { return Mathf.Lerp(BowMost, PerchBow, perch); } }

        /// <summary>
        /// 腰を椅子の上へ下ろす。立ちの動きの小さな揺れは、掛けた分だけ止める（止めないと、尻が座面の上を滑る）。
        /// <see cref="PersonMotion"/> が骨を置き直したこまごとに一度だけ、前かがみより前に呼ぶ
        /// </summary>
        void Settle(Animator an)
        {
            if (perch <= 0f) { hipsRead = false; return; }
            var hips = an.GetBoneTransform(HumanBodyBones.Hips);
            var yaw = Quaternion.Euler(0f, twin.Body.eulerAngles.y, 0f);
            var root = new Vector3(twin.Body.position.x, twin.transform.position.y, twin.Body.position.z);
            var back = Quaternion.Inverse(yaw);
            if (!hipsRead)
            {
                hipsRead = true;
                hipsAt = back * (hips.position - root);
                hipsTurn = back * hips.rotation;
            }
            hips.SetPositionAndRotation(Vector3.Lerp(hips.position, root + yaw * hipsAt, perch) + Perched, Quaternion.Slerp(hips.rotation, yaw * hipsTurn, perch));
        }

        /// <summary>
        /// 見る先と顔の灯りを、下がった頭に合わせる。<see cref="PersonMotion"/> は立った頭の所から見る先へ首を向けるので、
        /// 見る先の方を頭と逆へずらして渡す
        /// </summary>
        void Aims()
        {
            if (watching == null) return;
            if (perch > 0f)
            {
                aim.position = watching.position - Perched;
                if (twin.Watched != aim) twin.Watch(aim);
            }
            else if (twin.Watched == aim) twin.Watch(watching);
            if (faceLight == null) return;
            var root = twin.transform;
            var turn = Quaternion.Euler(0f, Mathf.LerpAngle(root.eulerAngles.y, ToEye(root.position + Perched), perch), 0f);
            faceLight.transform.position = root.position + Perched + turn * lampAt;
            faceLight.intensity = lampGlow * Mathf.Lerp(1f, SeatLamp, perch);
            LightShoulder();
        }

        void LightShoulder()
        {
            var on = perch > 0f && faceLight.enabled;
            if (shoulderLight == null)
            {
                if (!on) return;
                // 片割れだけを照らす組み合わせ（Rendering Layer）を引き継ぐため、顔の灯りを写して作る
                shoulderLight = Instantiate(faceLight, faceLight.transform.parent);
                shoulderLight.name = "ShoulderLight";
                shoulderLight.color = ShoulderColor;
                shoulderLight.range = ShoulderRange;
            }
            shoulderLight.enabled = on;
            if (!on) return;
            shoulderLight.transform.position = twinRight.guide.Shoulder + Torso().rotation * ShoulderLampAt;
            shoulderLight.intensity = ShoulderGlow * perch;
        }

        /// <summary>片割れの上体の枠。<see cref="Twin"/> を、上体をひねった分だけ回した物。胸や膝の上の手と、持っているカップに使う</summary>
        Pose Torso()
        {
            var at = Twin();
            return new Pose(at.position, at.rotation * Quaternion.Euler(0f, twin.LookedBack * perch, 0f));
        }

        /// <summary>片割れの両肩の真ん中。+x が見た目の右の肩、+z が胸の向く方。上体をひねった分も前へ倒した分も肩と一緒に動くので、胸に当てる手に使う</summary>
        Pose Breast()
        {
            Vector3 left = twinLeft.guide.Shoulder, right = twinRight.guide.Shoulder;
            return new Pose((left + right) * 0.5f, Quaternion.LookRotation(Vector3.Cross(Flat(right - left), Vector3.up), Vector3.up));
        }

        /// <summary>腰掛けて主人公を見ている片割れの、両目の真ん中。<see cref="Twin"/> の枠から見た頭の所に、目が顔の前へ出ている分を加える</summary>
        Vector3 SeatedFace()
        {
            var at = Twin();
            var head = at.position + at.rotation * new Vector3(0f, 1.613f, -0.06f);
            return head + Flat(player.Eye.position - head).normalized * 0.088f;
        }

        /// <summary>片割れの両目の真ん中。+z が見ている方。頭を置いた後に決まるので、これに付く持ち物は腕の前に動かす（<see cref="Late"/>）</summary>
        Pose TwinFace()
        {
            var at = stage.Face();
            return new Pose(at, Quaternion.Euler(0f, Bearing(Flat((watching != null ? watching : player.Eye).position - at)), 0f));
        }

        // ---- 座る・立つ ---------------------------------------------------------------

        /// <summary>すぐ後ろの椅子へ腰を下ろす。前へかがみながら腰を引いて下ろし、座ってから背を起こして主人公の方へ上体を開く</summary>
        IEnumerator SitsDown()
        {
            Face(SeatYaw);
            Run(Bow(PerchLean, 0.6f));
            yield return Wait(0.25f);
            onSeat = true;
            Reach(twinRight, LapRest(1f), perchSeconds * 0.9f);
            Reach(twinLeft, LapRest(-1f), perchSeconds * 0.9f);
            Run(Over(perchSeconds, k => perch = k));
            yield return Wait(perchSeconds * 0.55f);
            Sound(chairClip, chairVolume * 0.5f);
            yield return Wait(perchSeconds * 0.2f);
            Run(Bow(0f, 0.9f));
            twin.LookBack = PerchTwist;
            yield return Wait(0.6f);
        }

        /// <summary>立ち上がる。先に背を前へ倒して足に重さを載せ、膝を伸ばしながら背を起こす。椅子は膝の裏で後ろへ下がる</summary>
        IEnumerator StandsUp()
        {
            Run(Bow(PerchLean, 0.5f));
            twin.LookBack = 0f;
            yield return Wait(0.35f);
            Sound(chairClip, chairVolume * 0.5f);
            var from = twinChair.position;
            var to = from - twinChair.forward * ChairSlide;
            Run(Over(riseSeconds, k => { perch = 1f - k; twinChair.position = Vector3.Lerp(from, to, k); }));
            yield return Wait(riseSeconds * 0.5f);
            onSeat = false;
            Drop(twinRight, 0.7f);
            Drop(twinLeft, 0.7f);
            Run(Bow(0f, 0.8f));
            yield return Wait(riseSeconds * 0.5f + 0.05f);
        }

        /// <summary>画が切り替わる所で、初めから掛けている形にする</summary>
        void SitsAtOnce(float down)
        {
            twin.transform.SetPositionAndRotation(SeatFeet, Quaternion.Euler(0f, SeatYaw, 0f));
            spin = 0f;
            Face(SeatYaw);
            perch = 1f;
            onSeat = true;
            bowing++;
            bend = down;
            twin.LookBack = PerchTwist;
        }

        /// <summary>点を順に通り、横へ踏み替えて移りながら、体を主人公の方へ少しずつ回す。1 m ほどの所を進む向きへ回って歩かせると、短い間に二度向きを変えて体が振られる</summary>
        IEnumerator Rounds(params Vector3[] points)
        {
            var path = new List<Vector3> { twin.transform.position };
            foreach (var p in points) path.Add(new Vector3(p.x, twin.transform.position.y, p.z));
            var length = 0f;
            for (var i = 1; i < path.Count; i++) length += Flat(path[i] - path[i - 1]).magnitude;
            var yaw = twin.transform.eulerAngles.y;
            var goal = ToEye(path[path.Count - 1]);
            var seconds = length / SidleSpeed;
            leading = true;
            twin.KeepFacing = true;
            for (var t = 0f; t < seconds; t += delta)
            {
                var k = Steadily(t / seconds);
                twin.transform.position = Along(path, length * k, length);
                Swing(Mathf.LerpAngle(yaw, goal, k), delta);
                yield return null;
            }
            twin.transform.position = path[path.Count - 1];
            Face(goal);
            yield return Wait(2f * PersonMotion.Tick);
            twin.KeepFacing = false;
        }

        // ---- 膝の上の手とカップ ---------------------------------------------------------

        /// <summary>膝の上に置いた手。side は見た目の右が 1</summary>
        Hold LapRest(float side)
        {
            return Grip(Twin, new Vector3(side * 0.095f, 1.005f, 0.235f), new Vector3(-side * 0.28f, -0.1f, 0.95f), new Vector3(0f, 1f, 0.1f),
                new Vector3(side * 0.3f, -0.35f, -0.2f), 0.3f, 0.15f, 1f);
        }

        /// <summary>膝の上で両手を重ねる</summary>
        void LapFold(float seconds)
        {
            Reach(twinLeft, Grip(Twin, new Vector3(-0.01f, 1.0f, 0.215f), new Vector3(0.8f, -0.1f, 0.55f), new Vector3(0f, 1f, 0.1f), new Vector3(-0.2f, -0.4f, -0.2f), 0.3f, 0.2f, 1f), seconds);
            Reach(twinRight, Grip(Twin, new Vector3(0.015f, 1.028f, 0.227f), new Vector3(-0.8f, -0.1f, 0.5f), new Vector3(0f, 1f, 0.1f), new Vector3(0.2f, -0.4f, -0.2f), 0.4f, 0.2f, 1f), seconds);
        }

        /// <summary>自分のカップを両手で包んで持つ所（<see cref="Torso"/> の枠）。膝のすぐ上と、胸の前と、顎の下</summary>
        static readonly Vector3 CupInLap = new Vector3(0.027f, 1.115f, 0.278f), CupAtChest = new Vector3(0f, 1.20f, 0.266f), CupHugged = new Vector3(0f, 1.25f, 0.24f);
        /// <summary>口元へ運んだカップの底の真ん中（<see cref="TwinFace"/> の枠）。傾ける前と、傾けて飲む間</summary>
        static readonly Vector3 CupNearLips = new Vector3(0f, -0.145f, 0.075f), CupAtLips = new Vector3(0f, -0.129f, 0.062f);
        /// <summary>飲む間にカップを傾ける角。度</summary>
        const float SipTilt = 28f;
        /// <summary>自分のカップの取っ手を、包んだ両手の親指の間（自分の側）へ向ける向き。盆の上でも同じ</summary>
        static readonly Quaternion CupTurn = Quaternion.Euler(0f, 90f, 0f);
        /// <summary>主人公へカップを差し出す所。主人公の椅子から見た値</summary>
        static readonly Vector3 CupOffered = new Vector3(-0.29f, 0.93f, 0.38f);
        /// <summary>立ち上がった片割れが前へ回る道の途中。主人公の椅子から見た値。主人公の顔と膝から離し、自分の椅子の角をよける</summary>
        static readonly Vector3 PassAt = new Vector3(-0.463f, 0f, 0.46f);

        /// <summary>自分のカップ。+z が片割れから見て向こう</summary>
        Pose OwnCup() { return new Pose(twinCup.position, twinCup.rotation * Quaternion.Inverse(CupTurn)); }

        static readonly Vector3 CupThumb = new Vector3(-0.35f, 0.85f, 0.4f), CupTip = new Vector3(-0.3f, 0.7f, 0.6f);

        /// <summary>自分のカップの脇を包む手。side は見た目の右が 1</summary>
        Hold Cradled(float side)
        {
            return Wrapped(Grip(OwnCup, new Vector3(side * 0.048f, 0.021f, 0f), new Vector3(-side * 0.38f, 0.05f, 0.92f), new Vector3(side, -0.15f, -0.1f),
                new Vector3(side * 0.25f, -0.45f, -0.15f), 0.8f, 0.2f, 1f));
        }

        /// <summary>口元へ運んだカップを包む手。前腕を立てて、指を上へ向ける</summary>
        Hold Sipping(float side)
        {
            return Wrapped(Grip(OwnCup, new Vector3(side * 0.047f, 0.008f, -0.004f), new Vector3(-side * 0.2f, 0.95f, 0.2f), new Vector3(side, -0.1f, 0.2f),
                new Vector3(side * 0.15f, -0.45f, -0.1f), 0.78f, 0.2f, 1f));
        }

        static Hold Wrapped(Hold hold)
        {
            hold.wrap = 1f;
            hold.thumb = CupThumb;
            hold.tip = CupTip;
            return hold;
        }

        /// <summary>両手で包んだ自分のカップを、上体の枠の at へ運ぶ</summary>
        void HoldsCup(Vector3 at, float seconds)
        {
            Carry(twinCup, Torso, at, CupTurn, seconds);
            Reach(twinRight, Cradled(1f), seconds);
            Reach(twinLeft, Cradled(-1f), seconds);
        }

        /// <summary>盆の上の、自分のカップの置き場</summary>
        Pose twinCupHome;

        /// <summary>腰掛けたまま、卓の盆へ身を乗り出す。体は卓の方を向いているので、ひねりを戻してかがむ</summary>
        void LeansToTray(float seconds)
        {
            twin.LookBack = 0f;
            Run(Bow(PerchLean, seconds));
        }

        /// <summary>身を起こして、また上体を主人公の方へ開く</summary>
        void LeansBack(float seconds, float to = 0f)
        {
            twin.LookBack = PerchTwist;
            Run(Bow(to, seconds));
        }

        /// <summary>自分のカップを盆へ戻す。戻した手は次の行き先へ任せる</summary>
        IEnumerator PutsCupBack()
        {
            Watch(twinCup);
            LeansToTray(1.0f);
            Reach(twinLeft, LapRest(-1f), 0.8f);
            Reach(twinRight, CupTaken(twinCup, 0f), 0.8f);
            Carry(twinCup, () => PoseOf(tray), twinCupHome.position, twinCupHome.rotation, 1.15f, 0.04f);
            yield return Wait(1.3f);
        }

        /// <summary>盆から自分のカップを取って、両手で包む</summary>
        IEnumerator TakesOwnCup()
        {
            Watch(twinCup);
            LeansToTray(0.9f);
            Reach(twinRight, CupTaken(twinCup, 0f), 0.95f);
            yield return Wait(1.05f);
            LeansBack(1.0f);
            Watch(null);
            Carry(twinCup, Torso, CupInLap, CupTurn, 1.0f, 0.05f);
            Reach(twinRight, Cradled(1f), 0.9f);
            yield return Wait(0.25f);
            Reach(twinLeft, Cradled(-1f), 0.75f);
            yield return Wait(0.75f);
        }

        /// <summary>両手で包んだ自分のカップを口元へ運ぶ</summary>
        void SipsTogether()
        {
            Carry(twinCup, TwinFace, CupNearLips, CupTurn, 0.9f);
            Reach(twinRight, Sipping(1f), 0.9f);
            Reach(twinLeft, Sipping(-1f), 0.9f);
        }

        /// <summary>口元のカップを傾けて飲む</summary>
        void TipsCup() { Carry(twinCup, TwinFace, CupAtLips, Quaternion.Euler(-SipTilt, 0f, 0f) * CupTurn, 0.6f); }

        /// <summary>飲み終えた自分のカップを盆へ戻し、手を膝の上で重ねる</summary>
        IEnumerator ClearsCup()
        {
            yield return PutsCupBack();
            LeansBack(0.9f);
            Watch(null);
            LapFold(0.9f);
            yield return Wait(0.9f);
        }
    }
}
