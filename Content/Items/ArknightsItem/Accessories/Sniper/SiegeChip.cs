using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Sniper
{
    /// <summary>
    /// 攻城手芯片（一级芯片）：专打大体型目标。
    /// <list type="bullet">
    /// <item><b>装备</b>：+5% 远程伤害；对大型目标的额外增伤随体型（宽+高）从 60 到 300 由 0% 线性提升至 25%。</item>
    /// <item><b>未装备时放于背包并收藏</b>：+2% 远程伤害；同一区间内由 0% 提升至 10%。</item>
    /// </list>
    /// <para/>
    /// 结算逻辑在 <see cref="ExpansionKele.Global.SiegeChipGlobalNPC"/>。
    /// </summary>
    public class SiegeChip : ChipItemBase
    {
        /// <summary>装备档：远程伤害 / 对大体型目标的最高额外伤害。</summary>
        public const float EquippedRangedBonus = 0.05f;
        public const float EquippedMaxBonus = 0.25f;

        /// <summary>收藏档：远程伤害 / 对大体型目标的最高额外伤害。</summary>
        public const float FavoritedRangedBonus = 0.02f;
        public const float FavoritedMaxBonus = 0.10f;

        /// <summary>体型下界（<c>npc.width + npc.height</c>）：此处额外增伤为 0。</summary>
        public const int MinLargeSize = 60;

        /// <summary>体型上界：此处吃满额外增伤。</summary>
        public const int MaxLargeSize = 300;

        /// <summary>攻城手芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<SiegeChipPlayer>();

        protected override int Rarity => ItemRarityID.Pink;

        public override void AddRecipes()
        {
            // 肉后中期：基础芯片 + 二级锭（秘银 / 山铜），组由 Content/ExpansionKeleRecipe.cs 注册。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<SniperBaseChip>(), 1)
                .AddRecipeGroup("ExpansionKele:SecondaryBars", 5)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }

    /// <summary>
    /// 攻城手芯片的状态。档位与近卫芯片统一，模组档位预留。
    /// </summary>
    public class SiegeChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<SiegeChip>();

        public override int Subclass => (int)SniperSubclass.Siege;

        public override void PostUpdateMiscEffects()
        {
            int level = Level;
            if (level <= 0)
                return;

            Player.GetDamage(DamageClass.Ranged) += level >= 3
                ? SiegeChip.EquippedRangedBonus
                : SiegeChip.FavoritedRangedBonus;
        }

    }
}
