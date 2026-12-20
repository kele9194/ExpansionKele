using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Sniper
{
    /// <summary>
    /// 速射手芯片模组（二级芯片）：继承一级 <see cref="RapidFireChip"/> 的全部效果（数值相同），
    /// 并追加新维度「全队削防」——每击中目标一次 -1 点，上限 15 点。
    /// <para/>
    /// 模组不做收藏档：只有装备才生效。已有维度与芯片取强，新维度只有模组提供。
    /// </summary>
    public class RapidFireChipModule : ChipItemBase
    {
        /// <summary>模组与芯片共用同一个状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<RapidFireChipPlayer>();

        // 配方待定（暂无获取途径），固定价值 / 稀有度，避免 CalculateValueFromRecipes 走 fallback。
        protected override int SellPrice => Item.buyPrice(silver: 30);

        /// <summary>模组不做收藏档：只装备生效。</summary>
        protected override bool HasFavoritedTier => false;

        protected override void MarkEquipped(ChipPlayerBase state)
        {
            if (state is RapidFireChipPlayer rapidFire)
                rapidFire.moduleEquipped = true;
        }

        public override void UpdateInventory(Player player)
        {
            // 模组不做收藏档：收藏时不激活任何效果。
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            base.ModifyTooltips(tooltips);
            RapidFireChipPlayer.AddActiveStatusLine(tooltips, Mod);
        }
    }
}
