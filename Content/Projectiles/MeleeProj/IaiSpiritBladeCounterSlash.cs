using ExpansionKele.Content.Audio;
using ExpansionKele.Content.Items.Weapons.Melee;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace ExpansionKele.Content.Projectiles.MeleeProj
{
    /// <summary>
    /// 气刃居合斩的招架反击斩：一次生成 4 个实例，各自延迟、角度错开，合计打出 4 刀。
    /// <para>由 <c>IaiSpiritBladePlayer.ConsumableDodge</c> 在护盾挡住「有来源伤害」的那一帧调用
    /// <see cref="Spawn"/> 生成；目标通过 <c>ai[1]</c> 传入（照 <see cref="ThanatosSlash"/> 的贴怪做法）。</para>
    /// <para>参数：<c>ai[0]</c> = 伤害倍率、<c>ai[1]</c> = 目标 whoAmI、<c>ai[2]</c> = 序号 0~3。</para>
    /// </summary>
    public class IaiSpiritBladeCounterSlash : ModProjectile
    {
        /// <summary>每次反击的刀数。</summary>
        public const int SlashCount = 4;

        /// <summary>相邻两刀的间隔（帧）。</summary>
        /// <remarks>
        /// <c>CounterAttack.ogg</c> 全长 1.067s（64 帧）、0.12s 起声；4 击是连续不断开的斩击声，
        /// 无法从波形上分出四个离散点，所以按「有效段 ~0.9s 内均匀 4 击」取 16 帧一刀。
        /// </remarks>
        public const int SlashInterval = 16;

        /// <summary>音频起声延迟（0.12s ≈ 7 帧）：第 1 刀压着音频响起。</summary>
        public const int AudioLeadIn = 7;

        /// <summary>单道剑影的存活帧数。</summary>
        public const int SlashVisualLife = 10;

        /// <summary>整段反击从生成到最后一刀消失的帧数（玩家侧据此结算 SP 返还）。</summary>
        public const int WindowFrames = AudioLeadIn + (SlashCount - 1) * SlashInterval + SlashVisualLife;

        /// <summary>绘制尺寸（像素）：贴图 320×320，缩放由 <see cref="DrawSize"/> 反算。</summary>
        public const float DrawSize = 120f;

        /// <summary>剑影基准朝向（度）：0 = 贴图原角度。</summary>
        private const float SlashRotationDegrees = 105f;

        /// <summary>相邻两道剑影的朝向差（度）：4 道合计错开 ±45°。</summary>
        private const float AngleStepDegrees = 30f;

        /// <summary>绘制用弧度值（const 不能调用 MathHelper.ToRadians，故单独缓存）。</summary>
        private static readonly float SlashRotation = MathHelper.ToRadians(SlashRotationDegrees);

        private static readonly float AngleStep = MathHelper.ToRadians(AngleStepDegrees);

        /// <summary>本实例的激活帧（1-based）：第 <c>DelayOf(index)</c> 帧开始命中与绘制。</summary>
        private static int DelayOf(int index) => AudioLeadIn + index * SlashInterval + 1;

        // 借 ThoughtsCrossBladeMiniProjectile 的剑影贴图 —— 纯白底，颜色全部来自 PreDraw。
        public override string Texture => "ExpansionKele/Content/Projectiles/MeleeProj/ThoughtsCrossBladeMiniProjectile";

        public override void SetDefaults()
        {
            Projectile.width = (int)DrawSize;
            Projectile.height = (int)DrawSize;
            Projectile.aiStyle = -1;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.noEnchantmentVisuals = true;

            // 实际存活帧数由 Spawn 按序号覆写（延迟 + SlashVisualLife）。
            Projectile.timeLeft = SlashVisualLife;
        }

        public override void AI()
        {
            Projectile.velocity = Vector2.Zero;

            // 1-based 帧计数：1 表示 AI 第一次执行。
            Projectile.localAI[0] += 1f;
            int frame = (int)Projectile.localAI[0];
            int index = (int)Projectile.ai[2];

            // 跟着被反击的目标走；目标死了就停在原地淡出。
            int targetIndex = (int)Projectile.ai[1];
            if (targetIndex >= 0 && targetIndex < Main.maxNPCs)
            {
                NPC target = Main.npc[targetIndex];
                if (target.active)
                {
                    Projectile.Center = target.Center;
                }
            }

            // 整段反击只有第 1 个实例播一次音频（音频本身就是 4 连斩）。
            if (index == 0 && frame == DelayOf(0))
            {
                SoundEngine.PlaySound(ExpansionKeleSounds.IaiCounterAttack, Projectile.Center);
            }
        }

        public override bool? CanHitNPC(NPC target)
        {
            if (Projectile.localAI[1] > 0f)
            {
                return false; // 每个实例只打一刀
            }

            if (Projectile.localAI[0] < DelayOf((int)Projectile.ai[2]))
            {
                return false; // 延迟未到
            }

            // 只结算被指定的那一个目标，避免判定框波及旁边的敌人。
            return target.whoAmI == (int)Projectile.ai[1];
        }

        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            // ai[0] 是本次反击的伤害倍率；为 0 时兜底 1 倍，避免异常传入把伤害抹平。
            float multiplier = Projectile.ai[0] > 0f ? Projectile.ai[0] : 1f;
            modifiers.SourceDamage *= multiplier;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            Projectile.localAI[1] = 1f;

            for (int i = 0; i < 4; i++)
            {
                Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.FireworksRGB, Main.rand.NextVector2Circular(4f, 4f), 100, new Color(0xC4, 0x3B, 0x36), 1f);
                dust.noGravity = true;
            }

            // 反击每刀回血；击杀另上报返还 SP。
            if (Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers && Main.player[Projectile.owner].active)
            {
                IaiSpiritBladePlayer state = Main.player[Projectile.owner].GetModPlayer<IaiSpiritBladePlayer>();
                state.HealFromCounterHit();

                if (target.life <= 0)
                {
                    state.NotifyCounterKill();
                }
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            int frame = (int)Projectile.localAI[0];
            int index = (int)Projectile.ai[2];
            int activeFrame = DelayOf(index);

            // 延迟未到不画。
            if (frame < activeFrame)
            {
                return false;
            }

            float progress = MathHelper.Clamp((frame - activeFrame) / (float)SlashVisualLife, 0f, 1f);
            float fade = 1f - progress;

            Texture2D texture = TextureAssets.Projectile[Type].Value;
            Vector2 center = Projectile.Center - Main.screenPosition;
            Vector2 origin = new Vector2(texture.Width / 2f, texture.Height / 2f);

            // 贴图 320×320 ⇒ 视觉尺寸 50×50。
            float scale = DrawSize / texture.Width;

            // 四道剑影以 105° 为中心错开：60° / 90° / 120° / 150°。
            float rotation = SlashRotation + (index - (SlashCount - 1) * 0.5f) * AngleStep;

            // 深红刀身 + 白色刃口，与本体剑光的三色一致。
            Color blade = new Color(0xA0, 0x30, 0x30) * fade;
            Color core = new Color(0xD8, 0xD9, 0xCD) * (fade * 0.85f);

            Main.EntitySpriteDraw(texture, center, null, blade, rotation, origin, scale, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(texture, center, null, core, rotation, origin, scale * 0.55f, SpriteEffects.None, 0);

            return false;
        }

        /// <summary>
        /// 生成一整段反击：4 个实例各自延迟 <see cref="AudioLeadIn"/> + i × <see cref="SlashInterval"/> 帧。
        /// </summary>
        /// <param name="player">反击者。</param>
        /// <param name="weapon">本次使用的武器（决定基础伤害、击退与伤害来源）。</param>
        /// <param name="target">被反击的 NPC。</param>
        /// <param name="damageRatio">每刀相对武器面板的伤害倍率。</param>
        public static void Spawn(Player player, Item weapon, NPC target, float damageRatio)
        {
            if (Main.dedServ || target is null || !target.active)
            {
                return;
            }

            int type = ModContent.ProjectileType<IaiSpiritBladeCounterSlash>();
            int damage = player.GetWeaponDamage(weapon);

            for (int i = 0; i < SlashCount; i++)
            {
                Projectile proj = Projectile.NewProjectileDirect(
                    player.GetSource_ItemUse(weapon),
                    target.Center, Vector2.Zero, type, damage, weapon.knockBack,
                    player.whoAmI, damageRatio, target.whoAmI, i);

                proj.timeLeft = AudioLeadIn + i * SlashInterval + SlashVisualLife;
                proj.localAI[0] = 0f;
            }
        }
    }
}
