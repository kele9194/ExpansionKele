using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Guard
{
    /// <summary>
    /// 重剑手芯片（近卫系）：以血换血 —— 防御归零、血量翻倍、受伤即回血，同时把原防御折算成近战伤害。
    /// <list type="bullet">
    /// <item><b>装备</b>：+20% 近战伤害，并额外获得「原防御 × 0.3%」的近战伤害；近战攻速 −15%；
    /// 生命上限 ×2；防御归零；每次受伤后回复该次伤害的 15%（专家 20%、大师 25%）。</item>
    /// <item><b>未装备时放于背包并收藏</b>：+5% 近战伤害；每次受伤后回复该次伤害的 5%；
    /// 不碰防御、生命上限与攻速。</item>
    /// </list>
    /// <para/>
    /// 「防御 × 0.3% 转伤害」是为了补偿自带防御的装备：防御被归零后不再是纯亏损，
    /// 而是换成同等来源的输出，从而让重甲与轻甲构筑各有取舍而非单纯吃亏。
    /// <para/>
    /// 防御归零写两份：<c>statDefense *= 0f</c> 让面板显示 0（玩家看得见代价），
    /// <c>DefenseEffectiveness *= 0f</c> 兜底 —— 后者的每帧重置点独立于 <c>statDefense</c>，
    /// 因此不会被其它 <see cref="ModPlayer"/> 在 <c>PostUpdateEquips</c> 里加回防御而失效。
    /// </summary>
    public class CrusherChip : ChipItemBase
    {
        /// <summary>装备档：常驻近战伤害加成（加算池）。</summary>
        public const float EquippedMeleeBonus = 0.20f;

        /// <summary>装备档：每 1 点原防御转化的近战伤害加成。</summary>
        public const float EquippedDefenseToDamage = 0.003f;

        /// <summary>装备档：近战攻速惩罚。</summary>
        public const float EquippedAttackSpeedPenalty = 0.15f;

        /// <summary>装备档：生命上限倍率。</summary>
        public const int EquippedLifeMaxMultiplier = 2;

        /// <summary>装备档：受伤后回复该次伤害的比例（普通 / 专家 / 大师）。</summary>
        public const float EquippedHealRatioNormal = 0.15f;
        public const float EquippedHealRatioExpert = 0.20f;
        public const float EquippedHealRatioMaster = 0.25f;

        /// <summary>收藏档：常驻近战伤害加成（加算池）。</summary>
        public const float FavoritedMeleeBonus = 0.05f;

        /// <summary>收藏档：受伤后回复该次伤害的比例。</summary>
        public const float FavoritedHealRatio = 0.05f;

        /// <summary>重剑手芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<CrusherChipPlayer>();

        protected override int Rarity => ItemRarityID.Lime;

        protected override int SellPrice => Item.buyPrice(gold: 1);

        public override void AddRecipes()
        {
            // 叶绿锭：机械三王全破 + 丛林叶绿矿，卡在教官（秘银 / 山铜）与收割者（神圣锭）之间。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<GuardBaseChip>(), 1)
                .AddIngredient(ItemID.ChlorophyteBar, 5)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }

    /// <summary>重剑手芯片的状态：一档装备 / 一档收藏。</summary>
    public class CrusherChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<CrusherChip>();

        public override int Subclass => (int)GuardSubclass.Crusher;

        /// <summary>归零前的防御值。归零之后读不到，所以每帧在 <see cref="PostUpdateEquips"/> 里先存一份。</summary>
        public int CachedDefense { get; private set; }

        public override void ResetEffects()
        {
            base.ResetEffects();
            CachedDefense = 0;
        }

        public override void PostUpdateEquips()
        {
            int level = Level;
            if (level <= 0)
                return;

            if (level >= 3)
            {
                // 防御必须在归零前读出来，否则「防御转伤害」永远是 0。
                int rawDefense = (int)Player.statDefense;
                CachedDefense = rawDefense;

                Player.GetDamage(DamageClass.Melee) += CrusherChip.EquippedMeleeBonus
                    + rawDefense * CrusherChip.EquippedDefenseToDamage;
                Player.GetAttackSpeed(DamageClass.Melee) -= CrusherChip.EquippedAttackSpeedPenalty;
                Player.statLifeMax2 *= CrusherChip.EquippedLifeMaxMultiplier;

                // statDefense 是 DefenseStat 结构体（只有 implicit operator int），不能直接赋值，只能 *= 0f。
                Player.statDefense *= 0f;

                // 兜底：即使别的 ModPlayer 在本钩子之后把 statDefense 加回来，减免依然为 0。
                Player.DefenseEffectiveness *= 0f;
                return;
            }

            Player.GetDamage(DamageClass.Melee) += CrusherChip.FavoritedMeleeBonus;
        }

        public override void PostHurt(Player.HurtInfo info)
        {
            int level = Level;
            if (level <= 0 || info.Damage <= 0)
                return;

            float ratio = level >= 3
                ? Main.masterMode
                    ? CrusherChip.EquippedHealRatioMaster
                    : Main.expertMode
                        ? CrusherChip.EquippedHealRatioExpert
                        : CrusherChip.EquippedHealRatioNormal
                : CrusherChip.FavoritedHealRatio;

            // 收藏档的 5% 很容易被 (int) 截成 0，用概率取整保住小数部分。
            int heal = ValueUtils.ProbabilisticRound(info.Damage * ratio);
            if (heal > 0)
                Player.Heal(heal);
        }

    }
}
