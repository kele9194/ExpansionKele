using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Guard
{
    /// <summary>
    /// 领主芯片（近卫系）：让近战武器在挥动时额外射出一道剑气，把射程延伸到远处。
    /// <list type="bullet">
    /// <item><b>装备</b>：+5% 近战伤害；近战武器每次挥动朝鼠标方向发射一道剑气，伤害为面板的 30%，
    /// 附带 20 点忽视防御，命中后附加 5 秒「着火了！」，速度 10，不穿透。</item>
    /// <item><b>未装备时放于背包并收藏</b>：+2% 近战伤害；剑气伤害降为面板的 10%，其余不变。</item>
    /// </list>
    /// <para/>
    /// 剑气方向完全由玩家决定（朝鼠标），不做自动索敌：自动瞄准会在打空时剥夺玩家的补救手段，
    /// 而“瞄得准收益高”才是这个芯片应有的操作回报。
    /// <para/>
    /// 触发点是 <see cref="GlobalItem.UseAnimation"/>（<c>Player.cs:42436</c>，只在实际开始挥动的那一帧调用一次），
    /// 因此不会因为挥动动画持续多帧而刷出成倍剑气。
    /// </summary>
    public class LordChip : ChipItemBase
    {
        /// <summary>装备档：常驻近战伤害加成（加算池）。</summary>
        public const float EquippedMeleeBonus = 0.05f;

        /// <summary>收藏档：常驻近战伤害加成（加算池）。</summary>
        public const float FavoritedMeleeBonus = 0.02f;

        /// <summary>装备档：剑气伤害占武器面板的比例。</summary>
        public const float EquippedSlashRatio = 0.3f;

        /// <summary>收藏档：剑气伤害占武器面板的比例。</summary>
        public const float FavoritedSlashRatio = 0.1f;

        /// <summary>剑气飞行速度（像素 / 帧）。</summary>
        public const float SlashSpeed = 14f;

        /// <summary>领主芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<LordChipPlayer>();

        protected override int SellPrice => Item.buyPrice(silver: 60);

        public override void AddRecipes()
        {
            // 狱石锭：肉前末期，填「蜂王之后、肉山之前」的空档。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<GuardBaseChip>(), 1)
                .AddIngredient(ItemID.HellstoneBar, 5)
                .AddTile(TileID.Anvils)
                .Register();
        }
    }

    /// <summary>领主芯片的状态：一档装备 / 一档收藏。</summary>
    public class LordChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<LordChip>();

        public override int Subclass => (int)GuardSubclass.Lord;

        /// <summary>本帧的剑气伤害比例（0 = 不发射）。</summary>
        public float SlashRatio
        {
            get
            {
                int level = Level;
                if (level >= 3)
                    return LordChip.EquippedSlashRatio;

                if (level >= 1)
                    return LordChip.FavoritedSlashRatio;

                return 0f;
            }
        }

        public override void PostUpdateMiscEffects()
        {
            int level = Level;
            if (level <= 0)
                return;

            // 剑气命中率取决于操作，基础属性给一份稳定收益。
            Player.GetDamage(DamageClass.Melee) += level >= 3
                ? LordChip.EquippedMeleeBonus
                : LordChip.FavoritedMeleeBonus;
        }

    }
}
