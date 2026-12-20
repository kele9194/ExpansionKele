using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Guard
{
    /// <summary>
    /// 斗士芯片（近卫系）：以单次伤害换攻击频率，连续命中还能继续加速。
    /// <list type="bullet">
    /// <item><b>装备</b>：近战攻速 <b>+20%</b>、近战伤害 <b>−10%</b>（均走原版加算池）；叠层每层额外 <b>×1.03</b>（乘区，最多 5 层）。</item>
    /// <item><b>未装备时放于背包并收藏</b>：攻速 +10%、伤害 −5%；每层 ×1.01（最多 5 层）。</item>
    /// </list>
    /// <para/>
    /// 基础两项刻意用<b>加算</b>：和原版攻速 / 增伤同池，会被玩家已有的加成稀释，后期不会超模。
    /// 叠层用<b>乘算</b>：它是「叠满才有的奖励」，不应被稀释。
    /// <para/>
    /// 叠层 3 秒内没有新的命中就清空；不区分目标 —— 打任何敌人都能续层，
    /// 所以多部位 Boss 不会像「同目标叠层」那样被反复顶掉。
    /// </summary>
    public class FighterChip : ChipItemBase
    {
        /// <summary>装备档：近战攻速加成（加算池，0.20 = +20%）。</summary>
        public const float EquippedAttackSpeedBonus = 0.20f;

        /// <summary>收藏档：近战攻速加成（加算池）。</summary>
        public const float FavoritedAttackSpeedBonus = 0.10f;

        /// <summary>装备档：近战伤害惩罚（加算池，0.10 = −10%）。</summary>
        public const float EquippedDamagePenalty = 0.10f;

        /// <summary>收藏档：近战伤害惩罚（加算池）。</summary>
        public const float FavoritedDamagePenalty = 0.05f;

        /// <summary>装备档：每层叠加的攻速增量。</summary>
        public const float EquippedStackBonus = 0.03f;

        /// <summary>收藏档：每层叠加的攻速增量。</summary>
        public const float FavoritedStackBonus = 0.01f;

        /// <summary>叠层上限。</summary>
        public const int MaxStacks = 5;

        /// <summary>叠层刷新时长（帧）：3 秒。</summary>
        public const int StackDuration = 180;

        /// <summary>斗士芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<FighterChipPlayer>();

        public override void AddRecipes()
        {
            // 银与钨是互斥世界生成，直接写两条配方，不做 RecipeGroup。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<GuardBaseChip>(), 1)
                .AddIngredient(ItemID.SilverBar, 5)
                .AddTile(TileID.Anvils)
                .Register();

            CreateRecipe()
                .AddIngredient(ModContent.ItemType<GuardBaseChip>(), 1)
                .AddIngredient(ItemID.TungstenBar, 5)
                .AddTile(TileID.Anvils)
                .Register();
        }
    }

    /// <summary>斗士芯片的状态：一档装备 / 一档收藏 + 叠层。</summary>
    public class FighterChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<FighterChip>();

        public override int Subclass => (int)GuardSubclass.Fighter;

        /// <summary>当前叠层数（0 ~ <see cref="FighterChip.MaxStacks"/>）。</summary>
        public int Stacks { get; private set; }

        /// <summary>叠层剩余帧数，到 0 时清空。</summary>
        private int _stackTimer;

        public override void PostUpdateMiscEffects()
        {
            int level = Level;
            if (level <= 0)
                return;

            bool equipped = level >= 3;

            // 基础两项走原版加算池：与玩家已有的攻速 / 增伤同池，后期会被稀释，不会超模。
            Player.GetAttackSpeed(DamageClass.Melee) += equipped
                ? FighterChip.EquippedAttackSpeedBonus
                : FighterChip.FavoritedAttackSpeedBonus;

            Player.GetDamage(DamageClass.Melee) -= equipped
                ? FighterChip.EquippedDamagePenalty
                : FighterChip.FavoritedDamagePenalty;
        }

        public override void PostUpdate()
        {
            if (Level <= 0)
            {
                Stacks = 0;
                _stackTimer = 0;
                return;
            }

            if (Stacks == 0)
                return;

            if (--_stackTimer <= 0)
            {
                Stacks = 0;
                _stackTimer = 0;
            }
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (Level <= 0 || !target.active || target.friendly)
                return;

            // 只有近战命中才叠层：魔法 / 召唤 / 远程不应该给斗士攒层。
            if (!hit.DamageType.CountsAsClass(DamageClass.Melee))
                return;

            Stacks = System.Math.Min(Stacks + 1, FighterChip.MaxStacks);
            _stackTimer = FighterChip.StackDuration;
        }

        /// <summary>
        /// 叠层的<b>乘算</b>攻速：<c>1 + 每层增量 × 层数</c>。
        /// <para/>
        /// 基础的那 +20% 不在这里 —— 它走 <see cref="PostUpdateMiscEffects"/> 的加算池。
        /// 除数口径：返回值越大，useTime 越小、攻速越快。
        /// </summary>
        public override float UseSpeedMultiplier(Item item)
        {
            int level = Level;
            if (level <= 0 || Stacks == 0)
                return 1f;

            if (!item.DamageType.CountsAsClass(DamageClass.Melee))
                return 1f;

            float stackBonus = level >= 3
                ? FighterChip.EquippedStackBonus
                : FighterChip.FavoritedStackBonus;

            return 1f + stackBonus * Stacks;
        }
    }
}
