using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 車の計器の針が指す所。速さから速度計の割合を作る。エンジンの回り具合から回転計の割合を作る。どちらも0から1。
    /// 針は値へ少し遅れて付いていく。針そのもの（<see cref="GaugeNeedle"/>）へは <see cref="DriveDirector"/> が毎フレーム渡す。
    ///
    /// テストで丸ごと確認するために <see cref="ManualDrive"/> と同じくMonoBehaviourの外に出してある
    /// </summary>
    public sealed class DriveDials
    {
        /// <summary>止まったままエンジンだけが掛かっている時の回転計</summary>
        public const float IdleRev = 0.12f;
        /// <summary>帯の速さで走っている時の回転計</summary>
        public const float CruiseRev = 0.40f;
        /// <summary>アクセルを踏みきった時に回転計へ上乗せする分</summary>
        public const float GasRev = 0.14f;
        /// <summary>エンジンが掛かった瞬間に回転計へ上乗せする分。<see cref="FlareTime"/> の速さで消える</summary>
        public const float FlareRev = 0.22f;
        /// <summary>速度計の針の遅れ。秒</summary>
        public const float SpeedLag = 0.25f;
        /// <summary>回転計の針の遅れ。秒</summary>
        public const float RevLag = 0.12f;
        /// <summary>掛かった瞬間の上乗せが消える遅れ。秒</summary>
        public const float FlareTime = 0.45f;
        /// <summary>帯の速さに対する割合の上限。これより速くても回転計は上がらない</summary>
        public const float PaceMost = 1.5f;

        /// <summary>速度計の針が指している所。0から1</summary>
        public float Speed { get; private set; }

        /// <summary>回転計の針が指している所。0から1</summary>
        public float Rev { get; private set; }

        float flare;

        /// <summary>エンジンが掛かった瞬間に呼ぶ。回転計が一度上がってからアイドリングの所へ落ち着く</summary>
        public void Fire()
        {
            flare = FlareRev;
        }

        /// <summary>針を遅れなしでその値の所へ置く。黒の間に景色を入れ替えた時に使う</summary>
        public void Snap(float metresPerSecond, float pace, float pedal, float engine)
        {
            flare = 0f;
            Speed = GaugeNeedle.OfSpeed(metresPerSecond);
            Rev = RevOf(pace, pedal, engine);
        }

        /// <summary>
        /// 1フレーム進める。metresPerSecond は速さ。pace は帯の速さに対する割合。pedal はアクセル（0から1。ブレーキは0で渡す）。
        /// engine はエンジンの掛かり具合（0で止まっていて1で掛かっている）
        /// </summary>
        public void Tick(float dt, float metresPerSecond, float pace, float pedal, float engine)
        {
            if (dt <= 0f) return;
            flare = AlleySound.Ease(flare, 0f, dt, FlareTime);
            Speed = AlleySound.Ease(Speed, GaugeNeedle.OfSpeed(metresPerSecond), dt, SpeedLag);
            Rev = AlleySound.Ease(Rev, Mathf.Clamp01(RevOf(pace, pedal, engine) + flare * Mathf.Clamp01(engine)), dt, RevLag);
        }

        /// <summary>
        /// 回転計が落ち着く所。エンジンが止まっていれば0。掛かっていればアイドリングの所から速さに連れて帯の速さの所まで上がる。
        /// アクセルを踏んだ分だけ上乗せする
        /// </summary>
        public static float RevOf(float pace, float pedal, float engine)
        {
            var run = IdleRev + (CruiseRev - IdleRev) * Mathf.Clamp(pace, 0f, PaceMost) + GasRev * Mathf.Clamp01(pedal);
            return Mathf.Clamp01(run * Mathf.Clamp01(engine));
        }
    }
}
