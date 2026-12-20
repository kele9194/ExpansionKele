using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Sniper
{
    /// <summary>
    /// 重射手芯片（一级芯片）：越贴身的命中越重。
    /// <list type="bullet">
    /// <item><b>破甲</b>：20%~50% 比例破甲，只作用于装备者自己造成的伤害。</item>
    /// <item><b>击退</b>：1.5x ~ 3x。</item>
    /// <item><b>距离</b>：按命中时弹幕到玩家的距离插值 —— 240 像素内取近端满值，600 像素外取远端下限。</item>
    /// </list>
    /// <para/>
    /// 结算逻辑在 <see cref="ExpansionKele.Global.HeavyShooterChipGlobalNPC"/>。
    /// </summary>
    public class HeavyShooterChip : ChipItemBase
    {
        /// <summary>近端距离（像素）：再近也不会更强。</summary>
        public const float NearDistance = 240f;

        /// <summary>远端距离（像素）：再远也不会更弱。</summary>
        public const float FarDistance = 600f;

        /// <summary>装备档：近端 / 远端比例破甲。</summary>
        public const float EquippedNearPen = 0.50f;
        public const float EquippedFarPen = 0.20f;

        /// <summary>装备档：近端 / 远端击退倍率。</summary>
        public const float EquippedNearKnockback = 3f;
        public const float EquippedFarKnockback = 1.5f;

        /// <summary>收藏档：近端 / 远端比例破甲。</summary>
        public const float FavoritedNearPen = 0.25f;
        public const float FavoritedFarPen = 0.10f;

        /// <summary>收藏档：近端 / 远端击退倍率。</summary>
        public const float FavoritedNearKnockback = 2f;
        public const float FavoritedFarKnockback = 1.25f;

        /// <summary>装备档：远程伤害 / 远程暴击率加成。</summary>
        public const float EquippedRangedBonus = 0.04f;
        public const float EquippedCritBonus = 8f;

        /// <summary>收藏档：远程伤害 / 远程暴击率加成。</summary>
        public const float FavoritedRangedBonus = 0.01f;
        public const float FavoritedCritBonus = 2f;

        /// <summary>重射手芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<HeavyShooterChipPlayer>();

        protected override int SellPrice => Item.buyPrice(silver: 25);

        public override void AddRecipes()
        {
            // 肉后早期：基础芯片 + 一级锭（钴 / 钯），组由 Content/ExpansionKeleRecipe.cs 注册。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<SniperBaseChip>(), 1)
                .AddRecipeGroup("ExpansionKele:PrimaryBars", 5)
                .AddTile(TileID.Anvils)
                .Register();
        }
    }

    /// <summary>
    /// 重射手芯片的状态。档位与近卫芯片统一，模组档位预留。
    /// </summary>
    public class HeavyShooterChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<HeavyShooterChip>();

        public override int Subclass => (int)SniperSubclass.HeavyShooter;

        public override void PostUpdateMiscEffects()
        {
            int level = Level;
            if (level <= 0)
                return;

            bool equipped = level >= 3;
            Player.GetDamage(DamageClass.Ranged) += equipped
                ? HeavyShooterChip.EquippedRangedBonus
                : HeavyShooterChip.FavoritedRangedBonus;
            Player.GetCritChance(DamageClass.Ranged) += equipped
                ? HeavyShooterChip.EquippedCritBonus
                : HeavyShooterChip.FavoritedCritBonus;
        }

    }
}
