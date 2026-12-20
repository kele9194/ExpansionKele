using ExpansionKele.Content.Items.ArknightsItem.Accessories.Guard;
using ExpansionKele.Content.Items.Weapons.Melee;
using Terraria;
using Terraria.ModLoader;

namespace ExpansionKele.Content.Customs
{
    /// <summary>
    /// 武器与芯片的三态关系（见 <c>Docs/ChipWeaponExclusivity.md</c> §3）。
    /// <para>芯片侧把 <c>Level</c> 交给 <see cref="Override"/> 计算，武器不需要认识芯片的具体类型。</para>
    /// <list type="table">
    /// <item><term>&gt; 0</term><description>武器复刻该芯片：<c>Level</c> 取该档，忽略饰品</description></item>
    /// <item><term>== 0</term><description>与该武器无关：走饰品 / 收藏逻辑</description></item>
    /// <item><term>&lt; 0</term><description>武器压制：返回 <c>-1</c>，调用方应把它当成「无档位」</description></item>
    /// </list>
    /// <para>⚠️ 调用方判断「无档位」必须用 <c>&lt;= 0</c>：压制返回 <c>-1</c>，
    /// 用 <c>== 0</c> 会让 -1 掉进「收藏档」分支（曾经因此使手持武器时白送 15% 加成）。</para>
    /// </summary>
    public static class ArkChipGrant
    {
        private static int _mushaChipType = -1;
        private static int _iaiBladeType = -1;

        private static int MushaChipType
            => _mushaChipType > 0 ? _mushaChipType : _mushaChipType = ModContent.ItemType<MushaChip>();

        private static int IaiBladeType
            => _iaiBladeType > 0 ? _iaiBladeType : _iaiBladeType = ModContent.ItemType<IaiSpiritBlade>();

        /// <summary>
        /// 计算芯片的最终档位（含武器复刻 / 压制）。
        /// </summary>
        /// <param name="player">持有者。</param>
        /// <param name="chipType">芯片的物品类型。</param>
        /// <param name="accessoryLevel">只按饰品（装备 / 收藏）算出的档位。</param>
        /// <returns>&gt; 0 复刻档；0 无关；&lt; 0 压制。</returns>
        public static int Override(Player player, int chipType, int accessoryLevel)
        {
            if (player is null)
            {
                return accessoryLevel;
            }

            // 武者：气刃居合斩是武者系武器，自带禁疗 / 攻击回血 / 坚忍（md §6 的「重写」路线），
            // 手持时压制武者芯片，避免效果双份。
            if (chipType == MushaChipType && player.HeldItem.type == IaiBladeType)
            {
                return -1;
            }

            return accessoryLevel;
        }
    }
}
