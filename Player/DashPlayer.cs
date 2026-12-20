using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs;
using ExpansionKele.Content.Projectiles.GenericProj;

namespace ExpansionKele
{
    /// <summary>
    /// 通用冲刺系统（玩家侧状态机）。
    /// <para/>
    /// 逻辑提取自灾厄 Exoblade 的右键冲刺（<c>ExobladeProj.DoBehavior_BonkDash</c>），拆成三段：
    /// <list type="number">
    /// <item><b>蓄力</b>：方向每帧跟随鼠标；不主动改速度（Exoblade 在这一段也不锁速度）。</item>
    /// <item><b>冲刺</b>：速度按 <c>|sin(π·p)|^k</c> 包络「慢-快-慢」，方向以
    /// <c>TurnStrength × p^TurnCurvePower</c> 的速率向鼠标渐近，即弱制导。</item>
    /// <item><b>收尾</b>：速度乘 <see cref="DashSettings.EndSpeedKeep"/>，交还原版移动。</item>
    /// </list>
    /// <para/>
    /// 状态与同步交给驱动弹幕（<see cref="DashDriverProjectile"/>）：计时存在弹幕 <c>ai</c> 上，
    /// 方向存在 <c>Projectile.velocity</c> 上，靠弹幕自带的网络同步，不用手写同步包。
    /// <para/>
    /// 速度写入在 <see cref="PreUpdateMovement"/>：它在走路/重力计算之后、<c>position += velocity</c>
    /// 之前，所以冲刺期间天然免疫走路输入与重力。
    /// </summary>
    public class DashPlayer : ModPlayer
    {
        /// <summary>冲刺所处的阶段。</summary>
        public enum DashPhase
        {
            /// <summary>未冲刺。</summary>
            Idle,
            /// <summary>蓄力/锁定方向阶段。</summary>
            Windup,
            /// <summary>冲刺阶段。</summary>
            Dashing
        }

        /// <summary>
        /// 一次冲刺的全部可调参数。默认值按 Exoblade 的曲线比例缩放，
        /// 但绝对速度按本模组尺度下调（Exoblade 的 60 是配合弹幕 3 倍更新用的，直接照搬会瞬移）。
        /// </summary>
        public struct DashSettings
        {
            /// <summary>蓄力帧数；0 表示跳过蓄力直接冲。</summary>
            public int WindupFrames;

            /// <summary>冲刺帧数（不含蓄力）。</summary>
            public int DashFrames;

            /// <summary>蓄力阶段的强制速度；0 表示不干预，保留原版移动。</summary>
            public float WindupSpeed;

            /// <summary>冲刺首尾速度（包络的最低点）。</summary>
            public float MinSpeed;

            /// <summary>冲刺峰值速度；<see cref="DistancePx"/> 大于 0 时会被反推覆盖。</summary>
            public float MaxSpeed;

            /// <summary>
            /// 目标冲刺距离（px）。大于 0 时由「距离 + 帧数 + 包络形状」反推
            /// <see cref="MaxSpeed"/>，调用方不必手算速度；0 表示直接用 <see cref="MaxSpeed"/>。
            /// </summary>
            public float DistancePx;

            /// <summary>最低速度占峰值速度的比例，用于反推和速度包络。</summary>
            public float MinSpeedRatio;

            /// <summary>速度包络的指数 k，越小中段加速越早到来；Exoblade 取 0.6。</summary>
            public float SpeedCurvePower;

            /// <summary>冲刺末期的最大转向速率（弧度/帧）。</summary>
            public float TurnStrength;

            /// <summary>转向速率随进度增长的指数；Exoblade 取 3。</summary>
            public float TurnCurvePower;

            /// <summary>冲刺结束时的速度保留比例；Exoblade 取 0.2。</summary>
            public float EndSpeedKeep;

            /// <summary>蓄力与冲刺期间是否维持无敌。</summary>
            public bool Invincible;

            /// <summary>是否根据本地鼠标实时修正方向（仅本地玩家生效）。</summary>
            public bool SteerToMouse;

            /// <summary>是否借用原版克苏鲁之盾残影。</summary>
            public bool DrawAfterimage;

            /// <summary>
            /// 冲刺期间忽视地形碰撞。开启后由本类自己积分位置、并在 <c>PostUpdate</c> 覆盖
            /// <see cref="Player.Center"/>，因为玩家没有官方的「关闭碰撞」开关。
            /// </summary>
            public bool IgnoreCollision;

            /// <summary>构造一份默认配置。</summary>
            public static DashSettings CreateDefault()
            {
                return new DashSettings
                {
                    WindupFrames = 12,
                    DashFrames = 30,
                    WindupSpeed = 0f,
                    MinSpeed = 4.8f,
                    MaxSpeed = 20f,
                    DistancePx = 0f,
                    MinSpeedRatio = 0.24f,
                    SpeedCurvePower = 0.6f,
                    TurnStrength = 0.04f,
                    TurnCurvePower = 3f,
                    EndSpeedKeep = 0.2f,
                    Invincible = false,
                    SteerToMouse = true,
                    DrawAfterimage = true,
                    IgnoreCollision = false
                };
            }
        }

        /// <summary>冲刺起点，供「冲刺后回到原位」这类技能使用。</summary>
        public Vector2 StartPosition { get; private set; }

        /// <summary>当前驱动弹幕的槽位，-1 表示没有。</summary>
        private int _driverIndex = -1;

        /// <summary>本次冲刺的起点，<see cref="DashSettings.IgnoreCollision"/> 时用于积分位置。</summary>
        private Vector2 _dashStart;

        /// <summary>本次冲刺已经走到的位移量（相对 <see cref="_dashStart"/>）。</summary>
        private Vector2 _travelled;

        /// <summary>当前阶段；直接由驱动弹幕的计时推导。</summary>
        public DashPhase Phase
        {
            get
            {
                if (!TryGetDriver(out Projectile driver))
                {
                    return DashPhase.Idle;
                }
                return (int)driver.ai[1] < (int)driver.ai[2] ? DashPhase.Windup : DashPhase.Dashing;
            }
        }

        /// <summary>是否处于任意冲刺阶段。</summary>
        public bool IsActive => TryGetDriver(out _);

        /// <summary>是否处于冲刺（而非蓄力）阶段。</summary>
        public bool IsDashing
        {
            get
            {
                return TryGetDriver(out Projectile driver) && (int)driver.ai[1] >= (int)driver.ai[2];
            }
        }

        /// <summary>当前冲刺方向（单位向量）。</summary>
        public Vector2 Direction
        {
            get
            {
                if (!TryGetDriver(out Projectile driver))
                {
                    return Vector2.Zero;
                }
                Vector2 fallback = new Vector2(Player.direction == 0 ? 1f : Player.direction, 0f);
                return driver.velocity.SafeNormalize(fallback);
            }
        }

        /// <summary>冲刺进度 0→1；蓄力或空闲时为 0。</summary>
        public float Progress
        {
            get
            {
                if (!TryGetDriver(out Projectile driver))
                {
                    return 0f;
                }

                int dashFrames = (int)driver.ai[0];
                int windupFrames = Math.Max(0, (int)driver.ai[2]);
                int elapsed = Math.Max(0, (int)driver.ai[1]);

                if (dashFrames <= 0 || elapsed < windupFrames)
                {
                    return 0f;
                }
                return Math.Clamp((elapsed - windupFrames) / (float)dashFrames, 0f, 1f);
            }
        }

        /// <summary>取指定玩家的冲刺状态机。</summary>
        public static DashPlayer Get(Player player) => player.GetModPlayer<DashPlayer>();

        /// <summary>
        /// 启动一次冲刺。已有冲刺进行中、玩家死亡/幽灵状态时返回 false。
        /// </summary>
        /// <param name="settings">本次冲刺参数。</param>
        /// <param name="direction">初始冲刺方向；传 <see cref="Vector2.Zero"/> 时按玩家朝向。</param>
        public bool TryStart(DashSettings settings, Vector2 direction)
        {
            if (TryGetDriver(out _) || !Player.active || Player.dead || Player.ghost)
            {
                return false;
            }
            if (settings.DashFrames <= 0 || settings.WindupFrames < 0)
            {
                return false;
            }

            settings = ResolveDistance(settings);

            Vector2 fallback = new Vector2(Player.direction == 0 ? 1f : Player.direction, 0f);
            Vector2 dir = direction.SafeNormalize(fallback);

            // 下坐骑、断钩爪，并清掉摔落高度 —— 与 Exoblade 开冲前的处理一致。
            Player.mount?.Dismount(Player);
            Player.RemoveAllGrapplingHooks();
            Player.fallStart = (int)(Player.position.Y / 16f);

            Projectile driver = Projectile.NewProjectileDirect(
                Player.GetSource_FromThis(),
                Player.Center,
                dir,
                ModContent.ProjectileType<DashDriverProjectile>(),
                0,
                0f,
                Player.whoAmI);

            if (!(driver.ModProjectile is DashDriverProjectile state))
            {
                driver.Kill();
                return false;
            }

            state.Initialize(settings, dir);
            driver.netUpdate = true;

            _driverIndex = driver.whoAmI;
            _dashStart = Player.Center;
            _travelled = Vector2.Zero;
            StartPosition = Player.Center;
            return true;
        }

        /// <summary>
        /// 若设置了 <see cref="DashSettings.DistancePx"/>，用目标距离反推峰值速度。
        /// <para/>
        /// 冲刺距离 = 帧数 × 峰值速度 × (ratio + (1 - ratio) × 包络平均值)，
        /// 其中包络平均值是 <c>|sin(πp)|^k</c> 在一片帧数上的离散平均。
        /// </summary>
        private static DashSettings ResolveDistance(DashSettings settings)
        {
            if (settings.DistancePx <= 0f || settings.DashFrames <= 0)
            {
                return settings;
            }

            float ratio = Math.Clamp(settings.MinSpeedRatio, 0f, 1f);
            float averageWave = AverageWave(settings.SpeedCurvePower, settings.DashFrames);
            float factor = ratio + (1f - ratio) * averageWave;

            if (factor <= 0f)
            {
                return settings;
            }

            settings.MaxSpeed = settings.DistancePx / (settings.DashFrames * factor);
            settings.MinSpeed = settings.MaxSpeed * ratio;
            return settings;
        }

        /// <summary>当前帧数下 <c>|sin(πp)|^k</c> 的离散平均值。</summary>
        private static float AverageWave(float power, int frames)
        {
            float sum = 0f;
            for (int i = 0; i < frames; i++)
            {
                float p = i / (float)frames;
                sum += (float)Math.Pow(Math.Abs(Math.Sin(MathHelper.Pi * p)), power);
            }
            return sum / frames;
        }

        /// <summary>立即中断冲刺并销毁驱动弹幕。</summary>
        public void Cancel()
        {
            if (TryGetDriver(out Projectile driver))
            {
                driver.Kill();
            }
            _driverIndex = -1;
        }

        public override void OnRespawn()
        {
            Cancel();
        }

        /// <summary>驱动弹幕销毁时调用；只清自己那一槽，避免误清新冲刺。</summary>
        internal void EndDriver(int projectileWhoAmI)
        {
            if (_driverIndex == projectileWhoAmI)
            {
                _driverIndex = -1;
            }
        }

        /// <summary>
        /// 冲刺期间在这里写速度：原版走路/重力已经算完，覆盖后当帧生效，
        /// 不会被输入或重力再污染。
        /// </summary>
        public override void PreUpdateMovement()
        {
            // 只有本地玩家需要写；远端玩家的位置由网络同步。
            if (Player.whoAmI != Main.myPlayer || !TryGetDriver(out Projectile driver))
            {
                return;
            }
            if (!(driver.ModProjectile is DashDriverProjectile state))
            {
                return;
            }

            DashSettings settings = state.Settings;
            int dashFrames = Math.Max(0, (int)driver.ai[0]);
            int windupFrames = Math.Max(0, (int)driver.ai[2]);
            int elapsed = Math.Max(0, (int)driver.ai[1]);
            int total = windupFrames + dashFrames;

            if (dashFrames <= 0 || elapsed >= total)
            {
                return;
            }

            Vector2 fallback = new Vector2(Player.direction == 0 ? 1f : Player.direction, 0f);
            Vector2 direction = driver.velocity.SafeNormalize(fallback);

            if (elapsed < windupFrames)
            {
                if (settings.WindupSpeed != 0f)
                {
                    Player.velocity = direction * settings.WindupSpeed;
                }
            }
            else
            {
                float progress = Math.Clamp((elapsed - windupFrames) / (float)dashFrames, 0f, 1f);
                float speed = DashDriverCore.ComputeSpeed(settings, progress);
                bool lastFrame = elapsed + 1 >= total;

                if (settings.IgnoreCollision)
                {
                    // 自己积分位置，绕开原版碰撞；真正的覆盖在 PostUpdate。
                    _travelled += direction * speed * (lastFrame ? settings.EndSpeedKeep : 1f);
                    Player.velocity = Vector2.Zero;
                }
                else
                {
                    Player.velocity = direction * speed;

                    // 最后一帧泄力，与 Exoblade 的 velocity *= 0.2 一致。
                    if (lastFrame)
                    {
                        Player.velocity *= settings.EndSpeedKeep;
                    }
                }
            }

            ApplyOwnerSupport(settings);
        }

        /// <summary>防摔、无敌、残影这类只和本地玩家有关的每帧维护。</summary>
        private void ApplyOwnerSupport(DashSettings settings)
        {
            Player.fallStart = (int)(Player.position.Y / 16f);

            if (settings.Invincible)
            {
                Player.immune = true;
                Player.immuneTime = Math.Max(Player.immuneTime, 2);
            }

            if (settings.DrawAfterimage)
            {
                Player.eocDash = 2;
                Player.armorEffectDrawShadowEOCShield = true;
            }
        }

        /// <summary>
        /// 无视碰撞的冲刺：位置在 <see cref="Player.Update"/> 跑完全部碰撞之后覆盖，
        /// 才能不被 <c>DryCollision</c> 推回。
        /// </summary>
        public override void PostUpdate()
        {
            if (Player.whoAmI != Main.myPlayer || !TryGetDriver(out Projectile driver))
            {
                return;
            }
            if (!(driver.ModProjectile is DashDriverProjectile state) || !state.Settings.IgnoreCollision)
            {
                return;
            }
            if (!IsDashing)
            {
                return;
            }

            Player.Center = _dashStart + _travelled;
        }

        /// <summary>取当前驱动弹幕；弹幕失效时顺手清掉槽位。</summary>
        private bool TryGetDriver(out Projectile driver)
        {
            driver = null;
            if (_driverIndex < 0 || _driverIndex >= Main.maxProjectiles)
            {
                return false;
            }

            Projectile candidate = Main.projectile[_driverIndex];
            if (!candidate.active || candidate.owner != Player.whoAmI || !(candidate.ModProjectile is DashDriverProjectile))
            {
                _driverIndex = -1;
                return false;
            }

            driver = candidate;
            return true;
        }
    }
}
