using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Guard
{
    /// <summary>
    /// 强攻手芯片（近卫系）：周围的敌人越多，打它们越疼。
    /// <list type="bullet">
    /// <item><b>装备</b>：+6% 近战伤害；半径 500 像素内的敌人按「圈内人数」额外受伤：
    /// 1 人 +4%、2 人 +8%、3 人及以上 +12%。</item>
    /// <item><b>未装备时放于背包并收藏</b>：+2% 近战伤害；1 / 2 / 3 人及以上分别为 +2% / +4% / +6%。</item>
    /// </list>
    /// <para/>
    /// 设计意图：近战一次挥动本来就会命中相邻的多个敌人，按「人数」而非「距离」给档，
    /// 玩家看到的是「人越多越猛」而不是「越远越疼」，也与方舟强攻手「挡 3」的语义一致。
    /// </summary>
    public class CenturionChip : ChipItemBase
    {
        /// <summary>装备档：常驻近战伤害加成（加算池）。</summary>
        public const float EquippedMeleeBonus = 0.06f;

        /// <summary>收藏档：常驻近战伤害加成（加算池）。</summary>
        public const float FavoritedMeleeBonus = 0.02f;

        /// <summary>装备档：圈内 1 / 2 / 3 人及以上时，对圈内敌人的额外最终伤害。</summary>
        public const float EquippedCrowd1Bonus = 0.04f;
        public const float EquippedCrowd2Bonus = 0.08f;
        public const float EquippedCrowd3Bonus = 0.12f;

        /// <summary>收藏档：圈内 1 / 2 / 3 人及以上时的额外最终伤害。</summary>
        public const float FavoritedCrowd1Bonus = 0.02f;
        public const float FavoritedCrowd2Bonus = 0.04f;
        public const float FavoritedCrowd3Bonus = 0.06f;

        /// <summary>判定圈半径（像素）。</summary>
        public const float MarkRange = 320f;

        /// <summary>加成档位上限：3 人及以上统一按最高档。</summary>
        public const int MaxMarked = 3;

        /// <summary>强攻手芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<CenturionChipPlayer>();

        public override void AddRecipes()
        {
            // 蜂王掉落材料，所以这件的时期由蜂蜡决定（肉前后期）。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<GuardBaseChip>(), 1)
                .AddIngredient(ItemID.BeeWax, 4)
                .AddTile(TileID.Anvils)
                .Register();
        }
    }

    /// <summary>强攻手芯片的状态：一档装备 / 一档收藏。</summary>
    public class CenturionChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<CenturionChip>();

        public override int Subclass => (int)GuardSubclass.Centurion;

        public override void PostUpdateMiscEffects()
        {
            int level = Level;
            if (level <= 0)
                return;

            // 常驻增伤走加算池，与斗士 / 无畏者一致，后期随玩家属性自然稀释。
            Player.GetDamage(DamageClass.Melee) += level >= 3
                ? CenturionChip.EquippedMeleeBonus
                : CenturionChip.FavoritedMeleeBonus;
        }

        /// <summary>该 NPC 是否在圈内且可作为目标（挂在玩家周围的敌人）。</summary>
        public static bool IsMarkableTarget(Player player, NPC npc)
        {
            if (!IsMarkable(npc))
                return false;

            float rangeSq = CenturionChip.MarkRange * CenturionChip.MarkRange;
            return Vector2.DistanceSquared(player.Center, npc.Center) <= rangeSq;
        }

        /// <summary>圈内可攻击敌人的数量，封顶 <see cref="CenturionChip.MaxMarked"/>。</summary>
        public static int GetNearbyCount(Player player)
        {
            float rangeSq = CenturionChip.MarkRange * CenturionChip.MarkRange;
            int count = 0;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];

                if (!IsMarkable(npc))
                    continue;

                if (Vector2.DistanceSquared(player.Center, npc.Center) > rangeSq)
                    continue;

                count++;

                // 只区分「1 / 2 / 3 及以上」，数到上限就可以停。
                if (count >= CenturionChip.MaxMarked)
                    return CenturionChip.MaxMarked;
            }

            return count;
        }

        /// <summary>可参与排名的敌人：友好单位、假人、无敌与无伤目标都不算。</summary>
        private static bool IsMarkable(NPC npc)
            => npc.active && !npc.friendly && !npc.immortal && !npc.dontTakeDamage
                && npc.type != NPCID.TargetDummy;
    }
}
