using ExpansionKele.Content.Audio;
using ExpansionKele.Content.Customs;
using ExpansionKele.Content.Items.ArknightsItem.Accessories.Guard;
using ExpansionKele.Content.Projectiles.MeleeProj;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace ExpansionKele.Content.Items.Weapons.Melee
{
    /// <summary>
    /// 气刃居合斩（Iai Spirit Blade）。
    /// <para>能量剑形体：武器本体不参与近战判定（<c>noMelee</c>），
    /// 每次挥动生成一道 <see cref="IaiSpiritBladeSlash"/> 弧光，伤害类型仍为近战。</para>
    /// <para>SP 充能、右键纳刀与护盾反击的状态机在 <see cref="IaiSpiritBladePlayer"/>。</para>
    /// </summary>
    public class IaiSpiritBlade : ModItem, IChargeableItem
    {
        /// <summary>基础伤害（经 <see cref="ExpansionKele.ATKTool"/> 做跨模组平衡缩放）。</summary>
        public const int BaseDamage = 120;

        /// <summary>基础使用时间（帧）。</summary>
        public const int BaseUseTime = 25;

        public override string LocalizationCategory => "Items.Weapons";

        public override void SetDefaults()
        {
            Item.width = 40;
            Item.height = 40;
            Item.damage = ExpansionKele.ATKTool(BaseDamage);
            Item.DamageType = DamageClass.Melee;
            Item.knockBack = 6f;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.useTime = BaseUseTime;
            Item.useAnimation = BaseUseTime;
            Item.autoReuse = true;
            Item.noMelee = true;
            Item.shootsEveryUse = true;
            Item.shoot = ModContent.ProjectileType<IaiSpiritBladeSlash>();
            Item.UseSound = ExpansionKeleSounds.IaiSwing;
            Item.value = Item.buyPrice(gold: 10);
            Item.rare = ItemRarityID.Pink;
        }

        public override void AddRecipes()
        {
            // 精金锭 ×3 + 神圣锭 ×5 + 武士芯片 ×1，秘银砧。
            // 吃一颗武者芯片：两者效果互斥，配方把它们绑在一起。
            CreateRecipe()
                .AddIngredient(ItemID.AdamantiteBar, 3)
                .AddIngredient(ItemID.HallowedBar, 5)
                .AddIngredient(ModContent.ItemType<MushaChip>(), 1)
                .AddTile(TileID.MythrilAnvil)
                .Register();

            // 钛金锭版本：与精金版完全等量替换，同样绑定武士芯片。
            CreateRecipe()
                .AddIngredient(ItemID.TitaniumBar, 3)
                .AddIngredient(ItemID.HallowedBar, 5)
                .AddIngredient(ModContent.ItemType<MushaChip>(), 1)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }

        public override bool CanUseItem(Player player)
        {
            // 纳刀期间不能攻击；右键纳刀本身走 PlayerInput，不经过这里。
            return !player.GetModPlayer<IaiSpiritBladePlayer>().Guarding;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            // 每次挥动授予一次 SP 机会与一次回血机会，命中时各自兑现（最多 1 次）。
            player.GetModPlayer<IaiSpiritBladePlayer>().GrantSwingChances();

            // 与 TomorrowsEdge 本体同款：弧光挂在玩家身上按朝向展开。
            // ai[0] = 挥舞方向（含重力翻转）、ai[1] = 挥动时长、ai[2] = 物品缩放。
            Projectile.NewProjectile(source, player.MountedCenter, new Vector2(player.direction, 0f), type, damage, knockback,
                player.whoAmI, player.direction * player.gravDir, Item.useAnimation, player.GetAdjustedItemScale(Item));

            // 让其他客户端也看到这次挥动。
            NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
            return false;
        }

        float IChargeableItem.GetCurrentCharge()
        {
            IaiSpiritBladePlayer state = Main.LocalPlayer.GetModPlayer<IaiSpiritBladePlayer>();

            // 纳刀期间显示「流失进度」：从满线性掉到 0（黄色激发条），结束才真正清零。
            return state.Guarding
                ? IaiSpiritBladePlayer.SpMax * (state.GuardTimeLeft / (float)IaiSpiritBladePlayer.GuardDuration)
                : state.Sp;
        }

        float IChargeableItem.GetMaxCharge()
            => IaiSpiritBladePlayer.SpMax;

        // 纳刀（激发）期间充能条转黄。
        bool IChargeableItem.IsCharged
            => Main.LocalPlayer.GetModPlayer<IaiSpiritBladePlayer>().Guarding;
    }
}
