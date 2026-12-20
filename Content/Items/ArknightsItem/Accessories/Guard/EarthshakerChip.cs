using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;
using ExpansionKele.Content.Projectiles.MeleeProj;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Guard
{
    /// <summary>
    /// 撼地者芯片（近卫系）：近战命中时在目标脚下炸开地裂，波及周围敌人。
    /// <list type="bullet">
    /// <item><b>装备</b>：+10% 近战伤害；每次挥动命中时，在命中点产生半径 120 像素的范围伤害，
    /// 伤害为面板的 50%，<b>不含</b>被近战直接命中的那个目标。</item>
    /// <item><b>未装备时放于背包并收藏</b>：+4% 近战伤害；范围伤害降为面板的 20%，其余不变。</item>
    /// </list>
    /// <para/>
    /// 基础属性给得比其他近卫芯片高一档（+8%），因为范围伤害对单体目标完全无效，
    /// 打 Boss 时这一档就是全部收益。
    /// <para/>
    /// 每次挥动只触发一次：近战一次挥动会对多个目标调用 <see cref="OnHitNPC"/>，
    /// 不做去重的话砍到 3 个敌人会炸出 3 份范围伤害。
    /// </summary>
    public class EarthshakerChip : ChipItemBase
    {
        /// <summary>装备档：常驻近战伤害加成（加算池）。</summary>
        public const float EquippedMeleeBonus = 0.10f;

        /// <summary>收藏档：常驻近战伤害加成（加算池）。</summary>
        public const float FavoritedMeleeBonus = 0.04f;

        /// <summary>装备档：溅射伤害占武器面板的比例。</summary>
        public const float EquippedBlastRatio = 0.5f;

        /// <summary>收藏档：溅射伤害占武器面板的比例。</summary>
        public const float FavoritedBlastRatio = 0.2f;

        /// <summary>撼地者芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<EarthshakerChipPlayer>();

        protected override int Rarity => ItemRarityID.LightRed;

        protected override int SellPrice => Item.buyPrice(gold: 1);

        public override void AddRecipes()
        {
            // 精金 / 钛金：肉后中后期，群怪密度开始上升，范围伤害价值最高。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<GuardBaseChip>(), 1)
                .AddRecipeGroup("ExpansionKele:TertiaryBars", 5)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }

    /// <summary>撼地者芯片的状态：一档装备 / 一档收藏。</summary>
    public class EarthshakerChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<EarthshakerChip>();

        public override int Subclass => (int)GuardSubclass.Earthshaker;

        /// <summary>本次挥动是否已经炸过，用于避免多目标命中时重复触发。</summary>
        private bool _triggeredThisSwing;

        /// <summary>本帧的溅射伤害比例（0 = 不触发）。</summary>
        public float BlastRatio
        {
            get
            {
                int level = Level;
                if (level >= 3)
                    return EarthshakerChip.EquippedBlastRatio;

                if (level >= 1)
                    return EarthshakerChip.FavoritedBlastRatio;

                return 0f;
            }
        }

        public override void PostUpdate()
        {
            // 用 ItemAnimationJustStarted 而不是 itemAnimation <= 0：
            // 连续挥动时 itemAnimation 可能在同一帧内归零又被重置，
            // PostUpdate 跑在 ItemCheck 之后，读到的已经是新值，会漏掉那个 0。
            if (Player.ItemAnimationJustStarted)
                _triggeredThisSwing = false;
        }

        public override void PostUpdateMiscEffects()
        {
            int level = Level;
            if (level <= 0)
                return;

            // 溅射对单体无效，这一档是打 Boss 时的全部收益，所以给得比其他芯片高。
            Player.GetDamage(DamageClass.Melee) += level >= 3
                ? EarthshakerChip.EquippedMeleeBonus
                : EarthshakerChip.FavoritedMeleeBonus;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            float ratio = BlastRatio;
            if (ratio <= 0f || _triggeredThisSwing)
                return;

            if (!hit.DamageType.CountsAsClass(DamageClass.Melee))
                return;

            Item held = Player.HeldItem;
            if (held.IsAir)
                return;

            int damage = (int)(Player.GetWeaponDamage(held) * ratio);
            if (damage <= 0)
                return;

            _triggeredThisSwing = true;

            Projectile.NewProjectile(
                Player.GetSource_ItemUse(held),
                target.Center,
                Vector2.Zero,
                ModContent.ProjectileType<EarthshakerBlastProjectile>(),
                damage,
                0f,
                Player.whoAmI,
                ai0: target.whoAmI);
        }

    }
}
