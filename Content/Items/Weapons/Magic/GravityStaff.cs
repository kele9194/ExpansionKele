using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Audio;
using ExpansionKele.Content.Customs;
using ExpansionKele.Content.Items.Materials;
using ExpansionKele.Content.Items.Placeables;
using ExpansionKele.Content.Projectiles.MagicProj;

namespace ExpansionKele.Content.Items.Weapons.Magic
{
    /// <summary>
    /// 「重力自定义」的武器本体。
    /// <para/>
    /// 普通状态：左键发射不可穿透的基础弹。
    /// SP 满后右键激活 15 秒：左键改为扇形齐射（伤害 / 攻速加成见 <see cref="GravityStaffPlayer"/>）。
    /// </summary>
    public class GravityStaff : ModItem, IChargeableItem
    {
        public override string LocalizationCategory => "Items.Weapons";

        public override void SetStaticDefaults()
        {
            Item.staff[Type] = true;
        }

        public override void SetDefaults()
        {
            Item.width = 40;
            Item.height = 40;

            Item.damage = 160;
            Item.DamageType = DamageClass.Magic;
            Item.mana = 6;

            Item.useTime = 35;
            Item.useAnimation = 35;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.noMelee = true;
            Item.autoReuse = true;
            Item.knockBack = 4f;

            Item.value = Item.sellPrice(gold: 1);
            Item.rare = ItemRarityID.Pink;
            Item.UseSound = ExpansionKeleSounds.GravityBaseAttack;

            Item.shoot = ModContent.ProjectileType<GravityStaffBolt>();
            Item.shootSpeed = 12f;
        }

        /// <summary>技能期间的攻速倍率（与饰品攻速叠乘）。</summary>
        public override float UseSpeedMultiplier(Player player)
        {
            return player.GetModPlayer<GravityStaffPlayer>().SkillTimeLeft > 0
                ? GravityStaffPlayer.SkillUseSpeed
                : 1f;
        }

        /// <summary>冲刺与折返期间不能使用武器。</summary>
        public override bool CanUseItem(Player player)
            => player.GetModPlayer<GravityStaffPlayer>().CanFire;

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            GravityStaffPlayer state = player.GetModPlayer<GravityStaffPlayer>();

            if (!state.CanFire)
            {
                return false;
            }

            if (state.SkillTimeLeft <= 0)
            {
                return true; // 普通状态：沿默认弹道发基础弹
            }

            state.FireSkillVolley(player, Item, damage, knockback);
            return false;
        }

        /// <summary>
        /// 充能条：平时显示 SP 进度；技能期间改为显示剩余时间（从满往下掉），
        /// 冲刺 / 折返阶段保持满条，与 TE / ISB 一致。
        /// </summary>
        float IChargeableItem.GetCurrentCharge()
        {
            GravityStaffPlayer state = Main.LocalPlayer.GetModPlayer<GravityStaffPlayer>();
            if (!state.SkillActive)
            {
                return state.Sp;
            }

            float left = state.Phase == GravityStaffPlayer.SkillPhase.Buffered
                ? state.SkillTimeLeft
                : GravityStaffPlayer.SkillDuration;
            return left / 60f;
        }

        float IChargeableItem.GetMaxCharge()
        {
            GravityStaffPlayer state = Main.LocalPlayer.GetModPlayer<GravityStaffPlayer>();
            return state.SkillActive ? GravityStaffPlayer.SkillDuration / 60f : GravityStaffPlayer.SpMax;
        }

        bool IChargeableItem.IsCharged
            => Main.LocalPlayer.GetModPlayer<GravityStaffPlayer>().SkillActive;

        /// <summary>
        /// 远古操纵机合成：坠落之星 ×5、赛格锭 ×3、石巨人碎片 ×3。
        /// </summary>
        public override void AddRecipes()
        {
            Recipe.Create(ModContent.ItemType<GravityStaff>())
                .AddIngredient(ItemID.FallenStar, 5)
                .AddIngredient(ModContent.ItemType<SigwutBar>(), 3)
                .AddIngredient(ModContent.ItemType<GolemShard>(), 3)
                .AddTile(TileID.LunarCraftingStation)
                .Register();
        }
    }
}
