using System.Collections.Generic;
using ExpansionKele.Content.Projectiles.MagicProj;
using ExpansionKele.Content.Projectiles.MeleeProj;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;

namespace ExpansionKele.Global
{
    /// <summary>
    /// 统一抑制「武器弹幕命中时叠 <see cref="NPC.HitSound"/>」。
    /// <para/>
    /// TML 没有拦截受击音的钩子，唯一入口是在 <c>ModifyHitByProjectile</c>（早于
    /// <c>StrikeNPC</c>）里把 <see cref="NPC.HitSound"/> 临时置空，再在
    /// <c>OnHitByProjectile</c>（晚于 <c>StrikeNPC</c>）里恢复。
    /// <para/>
    /// 要加新武器：在 <see cref="HitSoundSuppressionSetup.PostSetupContent"/> 里
    /// 用 <see cref="Register"/> 注册它的弹幕类型即可，不需要再新建 GlobalNPC。
    /// </summary>
    public class HitSoundSuppressionGlobalNPC : GlobalNPC
    {
        /// <summary>需要抑制原版受击音的弹幕类型。</summary>
        private static readonly HashSet<int> SuppressedTypes = new();

        // 只恢复「确实被我们改过」的 NPC，避免覆盖别的模组动态设置的 HitSound。
        // 命中流程是同步的，存取之间不会插入另一个 NPC 的命中，所以用 whoAmI 做键是安全的。
        private static readonly Dictionary<int, SoundStyle?> SuppressedHitSound = new();

        /// <summary>注册一个命中时只出武器自己音效的弹幕类型。</summary>
        public static void Register(int projectileType)
        {
            if (projectileType > 0)
            {
                SuppressedTypes.Add(projectileType);
            }
        }

        public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
        {
            if (!SuppressedTypes.Contains(projectile.type))
            {
                return;
            }

            // 上一次异常路径没走到恢复的话，先复原，免得这个 NPC 永久失声。
            Restore(npc);

            SuppressedHitSound[npc.whoAmI] = npc.HitSound;
            npc.HitSound = null;
        }

        public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            Restore(npc);
        }

        private static void Restore(NPC npc)
        {
            if (SuppressedHitSound.Remove(npc.whoAmI, out SoundStyle? original))
            {
                npc.HitSound = original;
            }
        }
    }

    /// <summary>
    /// 所有需要抑制原版受击音的弹幕类型集中在这里注册。
    /// <para/>
    /// 用 <c>PostSetupContent</c> 而不是 <c>Load</c>：此时全部内容和类型 id 都已就绪，
    /// 不会依赖加载顺序。
    /// </summary>
    public class HitSoundSuppressionSetup : ModSystem
    {
        public override void PostSetupContent()
        {
            // 开辟明日的剑刃
            HitSoundSuppressionGlobalNPC.Register(ModContent.ProjectileType<TomorrowsEdgeSlash>());
            HitSoundSuppressionGlobalNPC.Register(ModContent.ProjectileType<ThanatosSlash>());

            // 气刃居合斩
            HitSoundSuppressionGlobalNPC.Register(ModContent.ProjectileType<IaiSpiritBladeSlash>());
            HitSoundSuppressionGlobalNPC.Register(ModContent.ProjectileType<IaiSpiritBladeCounterSlash>());

            // 重力自定义
            HitSoundSuppressionGlobalNPC.Register(ModContent.ProjectileType<GravityStaffBolt>());
            HitSoundSuppressionGlobalNPC.Register(ModContent.ProjectileType<GravityStaffSkillBolt>());
        }
    }
}
