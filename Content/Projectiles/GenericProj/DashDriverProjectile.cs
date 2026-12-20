using System;
using Microsoft.Xna.Framework;
using Terraria;
using ExpansionKele.Content.Customs;

namespace ExpansionKele.Content.Projectiles.GenericProj
{
    /// <summary>
    /// 冲刺驱动弹幕：不可见、不造成伤害，只把冲刺状态挂在一颗同步弹幕上。
    /// <para/>
    /// 继承 <see cref="InvisiblePlayerProjectile"/>，因此自带「跟随玩家、玩家死亡自动销毁、
    /// 不绘制、不碰撞、不伤害」。这里只负责计时、转向和同步；
    /// 真正的速度写入在 <see cref="DashPlayer.PreUpdateMovement"/>，所以不会和弹幕重复写。
    /// <para/>
    /// 计时与方向存在 <c>Projectile.ai</c> / <c>Projectile.velocity</c> 上，随弹幕同步，
    /// 不需要 ModPlayer 的网络同步包。
    /// </summary>
    public class DashDriverProjectile : InvisiblePlayerProjectile
    {
        /// <summary>兜底存活上限（10 秒），正常情况由冲刺结束主动 Kill。</summary>
        protected override int MaxLifetime => 10 * 60;

        /// <summary>owner 端的手感参数；远端保持默认值即可，因为远端只跟同步计时。</summary>
        public DashPlayer.DashSettings Settings { get; private set; }

        /// <summary>由 <see cref="DashPlayer.TryStart"/> 在生成后调用一次。</summary>
        public void Initialize(DashPlayer.DashSettings settings, Vector2 direction)
        {
            Settings = settings;

            // ai[0] 冲刺帧 / ai[1] 已进行帧 / ai[2] 蓄力帧 —— 都会被同步。
            Projectile.ai[0] = settings.DashFrames;
            Projectile.ai[1] = 0f;
            Projectile.ai[2] = settings.WindupFrames;
            Projectile.velocity = direction.SafeNormalize(Vector2.UnitX);

            Projectile.netUpdate = true;
        }

        protected override void UpdatePlayerLogic()
        {
            int dashFrames = Math.Max(0, (int)Projectile.ai[0]);
            int windupFrames = Math.Max(0, (int)Projectile.ai[2]);
            int total = windupFrames + dashFrames;

            // ai 还没同步过来（远端首帧）时等一帧，不要凭默认值推进，也不要立刻自杀。
            if (total <= 0)
            {
                Projectile.localAI[0]++;
                if (Projectile.localAI[0] > 1f)
                {
                    Projectile.Kill();
                }
                return;
            }

            bool isOwner = Projectile.owner == Main.myPlayer;

            if (isOwner)
            {
                int elapsed = Math.Max(0, (int)Projectile.ai[1]);

                // 转向只由 owner 决断，结果写回 velocity 随弹幕同步。
                if (Settings.SteerToMouse)
                {
                    float progress = elapsed < windupFrames
                        ? 0f
                        : Math.Clamp((elapsed - windupFrames) / (float)Math.Max(1, dashFrames), 0f, 1f);
                    float turn = DashDriverCore.ComputeTurn(Settings, progress);
                    Projectile.velocity = DashDriverCore.SteerToMouse(OwnerPlayer, Projectile.velocity, turn);
                }

                Projectile.ai[1] = elapsed + 1;
                Projectile.netUpdate = true;

                if (elapsed + 1 >= total)
                {
                    Projectile.Kill();
                    return;
                }
            }
            else if ((int)Projectile.ai[1] >= total)
            {
                Projectile.Kill();
                return;
            }

            Projectile.rotation = Projectile.velocity.ToRotation();
            OwnerPlayer.direction = Projectile.velocity.X >= 0f ? 1 : -1;
        }

        protected override void OnPlayerProjectileKilled(int timeLeft)
        {
            Player player = OwnerPlayer;
            if (player != null)
            {
                DashPlayer.Get(player).EndDriver(Projectile.whoAmI);
            }
        }
    }
}
