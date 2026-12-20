using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Audio;

namespace ExpansionKele.Content.Projectiles.MagicProj
{
    /// <summary>
    /// 重力法杖的基础弹：直线飞行、命中即消失（不可穿透）、撞墙消失。
    /// <para/>
    /// 后续若要体现「重力」主题，可以在 <see cref="AI"/> 里按需求给速度加分量；
    /// 现在保持纯直线，先确认弹速与体积的手感。
    /// </summary>
    public class GravityStaffBolt : ModProjectile
    {
        /// <summary>残影数量，与 <see cref="ProjectileID.Sets.TrailCacheLength"/> 保持一致。</summary>
        public const int TrailLength = 8;

        public override void SetStaticDefaults()
        {
            // 2 = 记录位置、旋转、朝向；默认 -1 不记录。
            ProjectileID.Sets.TrailingMode[Type] = 2;
            ProjectileID.Sets.TrailCacheLength[Type] = TrailLength;
        }

        public override void SetDefaults()
        {
            Projectile.width = 12;
            Projectile.height = 12;

            Projectile.aiStyle = -1;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Magic;

            // 不可穿透：命中第一个目标后消失。
            Projectile.penetrate = 1;

            Projectile.timeLeft = 300;
            Projectile.tileCollide = true;
            Projectile.ignoreWater = true;
            Projectile.light = 0.6f;

            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 10;
        }

        public override void AI()
        {
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;

            if (Main.rand.NextBool(2))
            {
                Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.MagicMirror, 0f, 0f, 100, default, 1f);
                dust.noGravity = true;
                dust.velocity *= 0.2f;
            }
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            SoundEngine.PlaySound(ExpansionKeleSounds.GravityBaseHit, Projectile.Center);
        }

        public override void OnKill(int timeLeft)
        {
            for (int i = 0; i < 8; i++)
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

            // 越靠后的残影越淡、越小；oldPos 记的是左上角，补半尺寸回中心。
            for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
            {
                if (Projectile.oldPos[i] == Vector2.Zero)
                {
                    continue;
                }

                float fade = 1f - i / (float)Projectile.oldPos.Length;
                Vector2 drawPos = Projectile.oldPos[i] + Projectile.Size / 2f - Main.screenPosition;
                Color color = lightColor * (0.4f * fade);

                Main.EntitySpriteDraw(texture, drawPos, null, color, Projectile.oldRot[i], origin, Projectile.scale * (0.6f + 0.4f * fade), SpriteEffects.None, 0);
            }

            return true;
        }
    }
}
