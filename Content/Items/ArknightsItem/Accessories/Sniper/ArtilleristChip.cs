using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Sniper
{
    /// <summary>
    /// 炮手芯片：每发弹幕第一次命中敌人时，在命中点炸出一圈范围伤害。
    /// <list type="bullet">
    /// <item><b>装备</b>：+10% 远程伤害；溅射按弹幕面板伤害的 25% 结算，半径 128 像素（≈ 8 格），主目标也吃。</item>
    /// <item><b>未装备时放于背包并收藏</b>：+3% 远程伤害；溅射比例降为 15%。</item>
    /// </list>
    /// <para/>
    /// 结算逻辑在 <see cref="ExpansionKele.Global.ArtilleristChipGlobalNPC"/>，
    /// 「每发弹幕只炸一次」的标记在 <see cref="ExpansionKele.Global.ArtilleristChipGlobalProjectile"/>。
    /// </summary>
    public class ArtilleristChip : ChipItemBase
    {
        /// <summary>装备档：远程伤害加成。</summary>
        public const float EquippedRangedBonus = 0.10f;

        /// <summary>收藏档：远程伤害加成。</summary>
        public const float FavoritedRangedBonus = 0.03f;

        /// <summary>装备档：溅射伤害占弹幕面板伤害的比例。</summary>
        public const float EquippedBlastRatio = 0.25f;

        /// <summary>收藏档：溅射伤害占弹幕面板伤害的比例。</summary>
        public const float FavoritedBlastRatio = 0.15f;

        /// <summary>炮手芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<ArtilleristChipPlayer>();

        protected override int Rarity => ItemRarityID.LightRed;

        protected override int SellPrice => Item.buyPrice(silver: 60);

        public override void AddRecipes()
        {
            // 肉后后期：基础芯片 + 三级锭（精金 / 钛金），组由 Content/ExpansionKeleRecipe.cs 注册。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<SniperBaseChip>(), 1)
                .AddRecipeGroup("ExpansionKele:TertiaryBars", 5)
                .AddTile(TileID.AdamantiteForge)
                .Register();
        }
    }

    /// <summary>
    /// 炮手芯片的状态。档位与近卫芯片统一，模组档位预留。
    /// </summary>
    public class ArtilleristChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<ArtilleristChip>();

        public override int Subclass => (int)SniperSubclass.Artillerist;

        public override void PostUpdateMiscEffects()
        {
            int level = Level;
            if (level <= 0)
                return;

            Player.GetDamage(DamageClass.Ranged) += level >= 3
                ? ArtilleristChip.EquippedRangedBonus
                : ArtilleristChip.FavoritedRangedBonus;
        }

    }
}
