using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ExpansionKele.Content.Buff
{
    /// <summary>
    /// 禁疗：持有者无法进行自然生命再生（药水 / 护士照常）。
    /// <para>这是一个通用 debuff：压制只看「是否带有这个 buff」，谁施加的、持续时间多长都不影响效果。</para>
    /// <list type="bullet">
    /// <item>芯片 / 饰品（装备中）：每帧续 2 帧 ⇒ 卸下后立刻消失。</item>
    /// <item>武器（手持中）：每帧续 5 秒 ⇒ 切走后残留最多 5 秒。</item>
    /// </list>
    /// </summary>
    public class NoRegen : ModBuff
    {
        public override string LocalizationCategory => "Buff";



        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.pvpBuff[Type] = true;
            Main.buffNoSave[Type] = true;
            Main.buffNoTimeDisplay[Type] = false;

            // 护士无法移除：这是武器 / 芯片的代价，不该被一次治疗洗掉。
            BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
        }

        /// <summary>
        /// 压制自然再生：只清<b>正值</b>。
        /// <para>中毒 / 燃烧 / 电击等 debuff 靠「负的 lifeRegen」扣血，一并清零会让玩家免疫所有持续伤害。</para>
        /// </summary>
        public static void SuppressLifeRegen(Player player)
        {
            // 星云套的生命回复层数会抵消负再生，禁疗时一并清掉。
            player.nebulaLevelLife = 0;

            if (player.lifeRegen > 0)
            {
                player.lifeRegen = 0;
            }

            player.lifeRegenTime = 0;

            if (player.lifeRegenCount > 0)
            {
                player.lifeRegenCount = 0;
            }
        }
    }

    /// <summary>
    /// 把 <see cref="NoRegen"/> 的压制接到生命再生计算里。
    /// <para>只写这一处：任何施加者（芯片 / 武器 / 未来的收割者等）都只负责施加 buff，不再各自清理 lifeRegen。</para>
    /// <para>钩子必须是 <c>UpdateLifeRegen</c>，不能是 <c>UpdateBadLifeRegen</c>：后者在
    /// <c>Player.UpdateBadLifeRegen</c> 的尾部（<c>Player.cs:16198</c>），之后蜂蜜 / 饱食 / 篝火 / 心灯
    /// 还会 <c>lifeRegen += N</c>，禁疗会被重新加回来。这个钩子（<c>Player.cs:16272</c>）在所有加成之后，
    /// 之后只剩 <c>lifeRegenTime</c> 档位与 <c>lifeRegenCount</c> 的累加，清 0 才是彻底的。</para>
    /// </summary>
    public class NoRegenPlayer : ModPlayer
    {
        public override void UpdateLifeRegen()
        {
            if (Player.HasBuff(ModContent.BuffType<NoRegen>()))
            {
                NoRegen.SuppressLifeRegen(Player);
            }
        }
    }
}
