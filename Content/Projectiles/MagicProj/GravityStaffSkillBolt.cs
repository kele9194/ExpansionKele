using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Audio;

namespace ExpansionKele.Content.Projectiles.MagicProj
{
    /// <summary>
    /// 重力法杖的技能弹：弱制导。
    /// <para/>
    /// <c>ai[0]</c> 存目标 whoAmI（-1 表示没有目标、直飞）。
    /// 制导强度按飞行进度从强到弱衰减（主要用来缓冲「初始方向均分」与真实目标方向的偏差）。
    /// 目标死亡或不存在时，每 <see cref="RetargetInterval"/> 帧在弹幕前方 ±45°、240px 内
    /// 重新寻找最近目标；找不到就保持当前方向直飞。
    /// </summary>
    public class GravityStaffSkillBolt : ModProjectile
    {
        /// <summary>残影数量。</summary>
        public const int TrailLength = 12;

        /// <summary>存活帧数。</summary>
        public const int LifeFrames = 120;

        /// <summary>刚发射时的每帧最大转向弧度。</summary>
        public const float StrongTurn = 0.22f;

        /// <summary>接近寿命末端时的每帧最大转向弧度。</summary>
        public const float WeakTurn = 0.02f;

        /// <summary>重寻目标的半径。</summary>
        public const float RetargetRadius = 240f;

        /// <summary>重寻的扇形半角（总 90°）。</summary>
        public const float RetargetHalfAngle = MathHelper.PiOver4;

        /// <summary>重寻间隔（帧）。</summary>
        public const int RetargetInterval = 10;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.TrailingMode[Type] = 2;
            ProjectileID.Sets.TrailCacheLength[Type] = TrailLength;
        }

        public override void SetDefaults()
        {
            Projectile.width = 14;
            Projectile.height = 14;

            Projectile.aiStyle = -1;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Magic;

            Projectile.penetrate = 1;
            Projectile.timeLeft = LifeFrames;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.light = 0.8f;

            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 10;
        }

        public override void OnSpawn(IEntitySource source)
        {
            // 记录初始寿命，用于计算制导衰减进度。
            Projectile.localAI[0] = Projectile.timeLeft;
        }

        public override void AI()
        {
            float progress = 1f - Projectile.timeLeft / Math.Max(1f, Projectile.localAI[0]);

            NPC target = GetTarget();
            if (target == null && Projectile.timeLeft % RetargetInterval == 0)
            {
                target = FindRetarget();
                Projectile.ai[0] = target?.whoAmI ?? -1;
            }

            if (target != null)
            {
                float speed = Projectile.velocity.Length();
                float turn = MathHelper.Lerp(StrongTurn, WeakTurn, progress);
                Vector2 desired = Projectile.Center.DirectionTo(target.Center);

                Projectile.velocity = Projectile.velocity.ToRotation()
                    .AngleTowards(desired.ToRotation(), turn)
                    .ToRotationVector2() * speed;
            }

            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;

            if (Main.rand.NextBool(2))
            {
                Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.MagicMirror, 0f, 0f, 100, default, 1.1f);
                dust.noGravity = true;
                dust.velocity *= 0.2f;
            }
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            SoundEngine.PlaySound(ExpansionKeleSounds.GravitySkillHit, Projectile.Center);
        }

        public override void OnKill(int timeLeft)
        {
            for (int i = 0; i < 6; i++)
            {
                Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.MagicMirror, 0f, 0f, 100, default, 1.2f);
                dust.noGravity = true;
                dust.velocity *= 1.4f;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = TextureAssets.Projectile[Type].Value;
            Vector2 origin = new Vector2(texture.Width / 2f, texture.Height / 2f);

            for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
            {
                if (Projectile.oldPos[i] == Vector2.Zero)
                {
                    continue;
                }

                float fade = 1f - i / (float)Projectile.oldPos.Length;
                Vector2 drawPos = Projectile.oldPos[i] + Projectile.Size / 2f - Main.screenPosition;
                Color color = lightColor * (0.45f * fade);

                Main.EntitySpriteDraw(texture, drawPos, null, color, Projectile.oldRot[i], origin, Projectile.scale * (0.6f + 0.4f * fade), SpriteEffects.None, 0);
            }

            return true;
        }

        /// <summary>读取 <c>ai[0]</c> 目标；无效时返回 null。</summary>
        private NPC GetTarget()
        {
            int who = (int)Projectile.ai[0];
            if (who < 0 || who >= Main.maxNPCs)
            {
                return null;
            }

            NPC npc = Main.npc[who];
            return npc.active && npc.CanBeChasedBy() ? npc : null;
        }

        /// <summary>在弹幕前方 ±45°、240px 内寻找最近的可选目标。</summary>
        private NPC FindRetarget()
        {
            float bestDist = RetargetRadius * RetargetRadius;
            NPC best = null;

            Vector2 forward = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            float cosHalf = (float)Math.Cos(RetargetHalfAngle);

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || !npc.CanBeChasedBy())
                {
                    continue;
                }

                Vector2 to = npc.Center - Projectile.Center;
                float dist = to.LengthSquared();
                if (dist > bestDist)
                {
                    continue;
                }
                if (Vector2.Dot(to.SafeNormalize(Vector2.UnitX), forward) < cosHalf)
                {
                    continue;
                }

                bestDist = dist;
                best = npc;
            }

            return best;
        }
    }
}
