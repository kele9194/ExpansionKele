using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Sniper
{
    /// <summary>
    /// 神射手芯片，两种激活方式（装备优先，互斥）：
    /// <list type="bullet">
    /// <item><b>装备</b>：+5% 远程伤害、+6% 远程暴击率；对「低防目标」额外 +25% 暴击伤害。</item>
    /// <item><b>未装备时放于背包并收藏</b>：+1% 远程伤害、+2% 远程暴击率；对「低防目标」额外 +10% 暴击伤害。</item>
    /// </list>
    /// <para/>
    /// 「低防目标」= <c>npc.defense &lt; 本次弹幕伤害 × 40%</c>，不设上下限。
    /// 判定落在 <see cref="ExpansionKele.Global.MarksmanChipGlobalNPC"/>。
    /// </summary>
    public class MarksmanChip : ChipItemBase
    {
        /// <summary>装备：远程伤害加成。</summary>
        public const float EquippedRangedBonus = 0.05f;

        /// <summary>装备：远程暴击率加成（点，不是比例）。</summary>
        public const float EquippedCritBonus = 6f;

        /// <summary>装备：对低防目标的额外暴击伤害（2.0x → 2.25x）。</summary>
        public const float EquippedCritDamageBonus = 0.25f;

        /// <summary>仅收藏：远程伤害加成。</summary>
        public const float FavoritedRangedBonus = 0.01f;

        /// <summary>仅收藏：远程暴击率加成（点）。</summary>
        public const float FavoritedCritBonus = 2f;

        /// <summary>仅收藏：对低防目标的额外暴击伤害。</summary>
        public const float FavoritedCritDamageBonus = 0.10f;

        /// <summary>低防判定阈值：目标防御低于「本次伤害 × 该比例」即视为低防。</summary>
        public const float FragileDefenseRatio = 0.4f;

        /// <summary>神射手芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<MarksmanChipPlayer>();

        protected override int Rarity => ItemUtils.CalculateRarityFromRecipes(this);

        protected override int SellPrice => ItemUtils.CalculateValueFromRecipes(this);

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            base.UpdateAccessory(player, hideVisual);

            player.GetDamage(DamageClass.Ranged) += EquippedRangedBonus;
            player.GetCritChance(DamageClass.Ranged) += EquippedCritBonus;
        }

        public override void AddRecipes()
        {
            // 银与钨是互斥世界生成，直接写两条配方，不做 RecipeGroup。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<SniperBaseChip>(), 1)
                .AddIngredient(ItemID.Lens, 1)
                .AddIngredient(ItemID.SilverBar, 1)
                .AddTile(TileID.Anvils)
                .Register();

            CreateRecipe()
                .AddIngredient(ModContent.ItemType<SniperBaseChip>(), 1)
                .AddIngredient(ItemID.Lens, 1)
                .AddIngredient(ItemID.TungstenBar, 1)
                .AddTile(TileID.Anvils)
                .Register();
        }
    }

    /// <summary>
    /// 记录「该玩家是否戴着 / 收藏着神射手芯片」，供
    /// <see cref="ExpansionKele.Global.MarksmanChipGlobalNPC"/> 判断加成档次。
    /// 档位与近卫芯片统一为四档，模组档位已预留（模组物品尚未实现）。
    /// </summary>
    public class MarksmanChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<MarksmanChip>();

        public override int Subclass => (int)SniperSubclass.Marksman;

        public override void PostUpdateMiscEffects()
        {
            // 装备档（3 / 4）时，背包收藏的数值不再叠加；无档位自然也不生效。
            if (Level < 1 || Level >= 3)
                return;

            Player.GetDamage(DamageClass.Ranged) += MarksmanChip.FavoritedRangedBonus;
            Player.GetCritChance(DamageClass.Ranged) += MarksmanChip.FavoritedCritBonus;
        }

    }
}
