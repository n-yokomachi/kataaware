using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 手動で運転する帯の車の動きの値。<see cref="DriveDirector"/> が毎フレーム値から作って渡すので、再生しながら Inspector で触れば効く
    /// </summary>
    public struct DriveTune
    {
        /// <summary>帯の速さ。m/s。帯に入った時の速さで、ハンドルの効きの基準にもなる</summary>
        public float cruise;
        /// <summary>アクセルを踏み続けた時の速さの上限。m/s</summary>
        public float top;
        /// <summary>アクセルもブレーキも踏まない時に落ち着く速さ。m/s。ブレーキを離すとここまで自分で進む</summary>
        public float creep;
        /// <summary>アクセルの加速。m/s²</summary>
        public float gas;
        /// <summary>ブレーキの減速。m/s²</summary>
        public float brake;
        /// <summary>何も踏まない時に <see cref="creep"/> へ近づく速さ。m/s²</summary>
        public float coast;
        /// <summary>ハンドルを切りきるまでの速さ。1秒あたりの量で、1なら切りきるまで1秒</summary>
        public float turn;
        /// <summary>切りきった時に車の向きが変わる速さ。度/秒</summary>
        public float yaw;
        /// <summary>ハンドルを離した時に車の向きが道の向きへ戻る速さ。度/秒</summary>
        public float align;
        /// <summary>道に対する車の向きの上限。度</summary>
        public float swing;
        /// <summary>道の中心。m。<see cref="ManualDrive.Lateral"/> と同じく舗装の左車線の位置から右へ測る</summary>
        public float centre;
        /// <summary>道の中心から、揺れが増えずに走れる幅。m。片側の値</summary>
        public float half;
        /// <summary>その外の、揺れながら走れる幅。m。奥へ入るほど外へ向けなくなり、いちばん奥より先へは出ない</summary>
        public float verge;
        /// <summary>道の外のいちばん奥で速さの上限から引く割合。0.5ならアクセルを踏み続けても上限の半分までしか出ない。0なら引かない</summary>
        public float drag;
        /// <summary>車の所の道の曲がりの強さ。1m進むと道の向きが変わる角。度/m。右へ曲がる道が正。真っ直ぐな道は0</summary>
        public float bend;
        /// <summary>曲がりの間にハンドルを離していると車が曲がりの外へ向く量。道の向きが変わる速さ（度/秒）に掛ける秒</summary>
        public float slip;
    }

    /// <summary>
    /// 手動で運転する帯の車の動き。アクセルとブレーキで速さを、ハンドルで道の上の左右の位置を動かす。
    ///
    /// 失敗は作らない。道の外へ出ると揺れが増えて速さが落ちる。奥へ入るほど外へ向けなくなるので麦の中へは入れない。ハンドルを離すと道の上へ戻る。
    /// 道が曲がっている間は車が曲がりの外へ流れる。ハンドルを曲がりの内へ切ると道の上に残れる。離したままでも外の縁で止まる。曲がりを抜けると道の上へ戻る。
    /// 何も踏まないと <see cref="DriveTune.creep"/> まで速さが落ち、そこからは自分で進み続ける。止まるにはブレーキを踏み続ける。
    ///
    /// <see cref="BandClock"/> と同じく MonoBehaviour の外に出してあるのは、テストで丸ごと確認するため
    /// </summary>
    public sealed class ManualDrive
    {
        /// <summary>これより小さい入力は踏んでいない・切っていないと読む。スティックの戻りきらない分を拾わない</summary>
        public const float Dead = 0.15f;

        /// <summary>道の外のいちばん奥で揺れに追加する倍率。道の上の揺れを1として、いちばん奥で1 + この値</summary>
        public const float RumbleGain = 0.8f;

        /// <summary>
        /// 道の外でハンドルを離した時に車が道の方へ向く角。向きの上限（<see cref="DriveTune.swing"/>）に対する割合で、いちばん奥での値。
        /// 奥へ入っているほど大きく道の方へ向き、道の上へ戻ると真っ直ぐになる
        /// </summary>
        public const float HomeShare = 0.25f;

        /// <summary>道の外で速さが上限を超えている時に落ちる強さ。m/s²。いちばん奥での値。浅い所では入った深さの分だけ弱い</summary>
        public const float VergeBrake = 4f;

        /// <summary>加速と減速をならす速さ。1秒あたり。目の傾き（<see cref="Surge"/>）が踏んだ瞬間に跳ねないようにする</summary>
        const float SurgeRate = 6f;

        /// <summary>速さ。m/s。0で止まっている</summary>
        public float Speed { get; private set; }

        /// <summary>左右の位置。m。舗装の左車線の位置から右へ測る</summary>
        public float Lateral { get; private set; }

        /// <summary>道に対して右へ向いた角。度</summary>
        public float Heading { get; private set; }

        /// <summary>ハンドルを切っている量。-1が左へ切りきり、1が右へ切りきり</summary>
        public float Wheel { get; private set; }

        /// <summary>ならした加速。m/s²。ブレーキで負になる。目の上下の傾きに使う</summary>
        public float Surge { get; private set; }

        /// <summary>路面の揺れに掛ける倍率。道の上は1で、道の外へ出るほど大きい</summary>
        public float Rumble { get { return 1f + RumbleGain * Mathf.Abs(Verge); } }

        /// <summary>
        /// 道の外へ入っている深さ。道の上は0。右の外のいちばん奥で1、左の外のいちばん奥で-1。
        /// 揺れの倍率（<see cref="Rumble"/>）と車体の傾きとハンドルの震えに使う
        /// </summary>
        public float Verge { get; private set; }

        /// <summary>ブレーキを踏んだまま止まっている秒。動き出すかブレーキを離すと0へ戻る</summary>
        public float Halted { get; private set; }

        /// <summary>アクセルを踏んだ秒の合計。操作の案内を消す目安に使う</summary>
        public float Gassed { get; private set; }

        /// <summary>最後に読んだペダル。正がアクセルで負がブレーキ。-1から1。踏んでいないと読んだ時は0</summary>
        public float Pedal { get; private set; }

        /// <summary>帯に入った時の形へ戻す。速さと左右の位置は受け取った値にする。向きは道の向きにする</summary>
        public void Reset(float speed, float lateral = 0f)
        {
            Speed = Mathf.Max(0f, speed);
            Lateral = lateral;
            Heading = 0f;
            Wheel = 0f;
            Surge = 0f;
            Verge = 0f;
            Halted = 0f;
            Gassed = 0f;
            Pedal = 0f;
        }

        /// <summary>
        /// 1フレーム進める。pedal は正がアクセルで負がブレーキ、steer は正が右。どちらも-1から1
        /// </summary>
        public void Tick(float dt, float pedal, float steer, DriveTune tune)
        {
            if (dt <= 0f) return;
            pedal = Mathf.Abs(pedal) < Dead ? 0f : Mathf.Clamp(pedal, -1f, 1f);
            steer = Mathf.Abs(steer) < Dead ? 0f : Mathf.Clamp(steer, -1f, 1f);
            Pedal = pedal;

            var off = Lateral - tune.centre;
            var deep = Deep(off, tune);
            var top = Top(deep, tune);
            var was = Speed;
            if (pedal < 0f) Speed = Mathf.MoveTowards(Speed, 0f, tune.brake * -pedal * dt);
            else if (pedal == 0f) Speed = Mathf.MoveTowards(Speed, tune.creep, tune.coast * dt);
            else if (Speed < top) Speed = Mathf.MoveTowards(Speed, top, tune.gas * pedal * dt);
            // 道の外では上限を超えた分の速さが落ちる。アクセルを踏んでいても落ちる
            if (Speed > top) Speed = Mathf.MoveTowards(Speed, top, VergeBrake * deep * dt);
            Surge = Mathf.Lerp(Surge, (Speed - was) / dt, 1f - Mathf.Exp(-SurgeRate * dt));
            Halted = Speed <= 0f && pedal < 0f ? Halted + dt : 0f;
            if (pedal > 0f) Gassed += dt;

            // 止まっている車は向きを変えられない。帯の速さの半分から上でハンドルが効ききる
            var grip = tune.cruise > 0f ? Mathf.Clamp01(Speed / (tune.cruise * 0.5f)) : 0f;
            Verge = Mathf.Sign(off) * deep;
            Wheel = Mathf.MoveTowards(Wheel, steer, tune.turn * dt);
            Heading += Wheel * tune.yaw * grip * dt;
            // 道が曲がると車は真っ直ぐ進もうとする。道に対する向きは曲がりの外へずれていく
            var veer = tune.bend * Speed;
            Heading -= veer * dt;
            // ハンドルを離すと道の向きへ戻る。道の外にいる時は道の方へ少し向いて道の上へ戻る。曲がりの間は戻りきらずに外へ向いた分が残る
            var home = -Mathf.Sign(off) * tune.swing * HomeShare * deep - veer * tune.slip;
            if (steer == 0f) Heading = Mathf.MoveTowards(Heading, home, tune.align * grip * dt);
            Heading = Mathf.Clamp(Heading, -tune.swing, tune.swing);
            // 道の外では、奥へ入るほど外へ向けなくなる。いちばん奥では道と平行までしか向けない
            if (deep > 0f && Heading * off > 0f)
                Heading = Mathf.Sign(Heading) * Mathf.Min(Mathf.Abs(Heading), tune.swing * (1f - deep));

            Lateral += Speed * Mathf.Sin(Heading * Mathf.Deg2Rad) * dt;
            var limit = tune.half + Mathf.Max(0f, tune.verge);
            off = Lateral - tune.centre;
            if (Mathf.Abs(off) <= limit) return;
            // 外の端で止めた時は、外へ向いた分の向きを消す。残すと端に張り付いたまま向きだけが外を向く
            Lateral = tune.centre + Mathf.Sign(off) * limit;
            if (Heading * off > 0f) Heading = 0f;
        }

        /// <summary>
        /// 道の外へ deep だけ入った所の速さの上限。m/s。道の上は <see cref="DriveTune.top"/> のまま。
        /// いちばん奥でも <see cref="DriveTune.creep"/> より下げない。止まると向きを変えられず道の上へ戻れない
        /// </summary>
        public static float Top(float deep, DriveTune tune)
        {
            var top = tune.top * (1f - Mathf.Clamp01(tune.drag) * Mathf.Clamp01(deep));
            return Mathf.Max(top, Mathf.Min(tune.creep, tune.top));
        }

        /// <summary>道の外へどれだけ入っているか。道の上は0、外の幅のいちばん奥で1</summary>
        static float Deep(float off, DriveTune tune)
        {
            var over = Mathf.Abs(off) - tune.half;
            if (over <= 0f) return 0f;
            return tune.verge > 0f ? Mathf.Clamp01(over / tune.verge) : 1f;
        }
    }
}
