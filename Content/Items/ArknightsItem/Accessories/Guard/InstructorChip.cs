using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Guard
{
    /// <summary>
    /// 教官芯片（近卫系，鞭子向）：鞭子本身是近战的一种，所以归在近卫里。
    /// <list type="bullet">
    /// <item><b>装备</b>：+5% 召唤伤害、+5% 鞭子攻速、+5% 鞭子范围；
    /// 用非召唤攻击（含鞭子）命中敌人后，敌人身上留下 5 秒标记，
    /// 期间所有召唤类弹幕对它造成的伤害 ×1.15。</item>
    /// <item><b>未装备时放于背包并收藏</b>：只有 +5% 召唤伤害；标记倍率降为 ×1.05。</item>
    /// </list>
    /// <para/>
    /// 标记挂在敌人身上（<see cref="ExpansionKele.Global.InstructorChipGlobalNPC"/>），
    /// 而不是玩家身上：这样“谁打的那只怪”和“谁受益”是同一个目标，玩家看得见、也能主动选。
    /// <para/>
    /// 鞭子攻速走 <c>GetAttackSpeed(DamageClass.Summon)</c>（<see cref="SummonMeleeSpeedDamageClass"/>
    /// 对 Summon 继承 Full、含攻速），鞭子范围走原版字段 <c>Player.whipRangeMultiplier</c>。
    /// </summary>
    public class InstructorChip : ChipItemBase
    {
        /// <summary>召唤伤害加成，装备与收藏共用同一个值。</summary>
        public const float SummonDamageBonus = 0.05f;

        /// <summary>装备档：鞭子攻速加成。</summary>
        public const float WhipSpeedBonus = 0.05f;

        /// <summary>装备档：鞭子范围加成。</summary>
        public const float WhipRangeBonus = 0.05f;

        /// <summary>装备档：标记期间的召唤伤害倍率。</summary>
        public const float EquippedBuffMultiplier = 1.15f;

        /// <summary>收藏档：标记期间的召唤伤害倍率。</summary>
        public const float FavoritedBuffMultiplier = 1.05f;

        /// <summary>标记持续时间（帧）：5 秒。重复触发只刷新，不叠加。</summary>
        public const int MarkDuration = 300;

        /// <summary>教官芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<InstructorChipPlayer>();

        protected override int Rarity => ItemRarityID.Pink;

        protected override int SellPrice => Item.buyPrice(silver: 70);

        public override void AddRecipes()
        {
            // 肉后中期：近卫基础芯片 + 二级锭（秘银 / 山铜），组由 Content/ExpansionKeleRecipe.cs 注册。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<GuardBaseChip>(), 1)
                .AddRecipeGroup("ExpansionKele:SecondaryBars", 5)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }

    /// <summary>教官芯片的状态：一档装备 / 一档收藏。</summary>
    public class InstructorChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<InstructorChip>();

        public override int Subclass => (int)GuardSubclass.Instructor;

        public override void PostUpdateMiscEffects()
        {
            int level = Level;
            if (level <= 0)
                return;

            // 召唤伤害：两档都吃。
            Player.GetDamage(DamageClass.Summon) += InstructorChip.SummonDamageBonus;

            // 鞭子攻速 / 范围：只有装备档。
            if (level < 3)
                return;

            Player.GetAttackSpeed(DamageClass.Summon) += InstructorChip.WhipSpeedBonus;
            Player.whipRangeMultiplier += InstructorChip.WhipRangeBonus;
        }

    }
}
