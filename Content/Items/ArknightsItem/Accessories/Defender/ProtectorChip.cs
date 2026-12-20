using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Defender
{
    /// <summary>
    /// 铁卫芯片（重装系）：堆防御，并把挨到的伤害按比例反震回去。
    /// <list type="bullet">
    /// <item><b>装备</b>：+5 防御、最终防御 ×1.05；受到有来源的伤害后，
    /// 对攻击者造成「本次来源伤害 × 20%」的<b>真实伤害</b>（无视防御）。</item>
    /// <item><b>未装备时放于背包并收藏</b>：+2 防御、×1.02；反伤 10%。</item>
    /// </list>
    /// <para/>
    /// 不做数值上限：反伤由 <see cref="Player.HurtInfo.SourceDamage"/> 驱动，而致命一击时
    /// <see cref="ProtectorChipPlayer.PostHurt"/> 根本不会被调用（框架只在存活时回调），
    /// 所以「用必死伤害换巨额反伤」这条路天然被堵住。
    /// </summary>
    public class ProtectorChip : ChipItemBase
    {
        /// <summary>装备档：平加防御。</summary>
        public const int EquippedFlatDefense = 5;

        /// <summary>装备档：最终防御乘数（DefenseStat 的乘法落在 FinalMultiplier）。</summary>
        public const float EquippedDefenseMultiplier = 1.05f;

        /// <summary>收藏档：平加防御。</summary>
        public const int FavoritedFlatDefense = 2;

        /// <summary>收藏档：最终防御乘数。</summary>
        public const float FavoritedDefenseMultiplier = 1.02f;

        /// <summary>装备档：反伤占来源伤害（SourceDamage）的比例。</summary>
        public const float EquippedReflectRatio = 0.80f;

        /// <summary>收藏档：反伤占来源伤害的比例。</summary>
        public const float FavoritedReflectRatio = 0.30f;

        /// <summary>
        /// 两次反伤之间的最小间隔（帧）。设 0 即每次受击都反。
        /// 多段弹幕使用不同的 hurtCooldowns 槽，可以在极短时间内连续触发。
        /// </summary>
        public const int ReflectCooldownFrames = 5;

        /// <summary>真实伤害数字颜色（与 PrimalGuard 的紫色区分，这里用冷蓝白）。</summary>
        public static readonly Color ReflectTextColor = new Color(200, 220, 255);

        /// <summary>铁卫芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<ProtectorChipPlayer>();

        public override void AddRecipes()
        {
            // 铁 / 铅是互斥世界生成，照 FighterChip 的银/钨写法直接给两条配方。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<DefenderBaseChip>(), 1)
                .AddIngredient(ItemID.IronBar, 5)
                .AddTile(TileID.Anvils)
                .Register();

            CreateRecipe()
                .AddIngredient(ModContent.ItemType<DefenderBaseChip>(), 1)
                .AddIngredient(ItemID.LeadBar, 5)
                .AddTile(TileID.Anvils)
                .Register();
        }
    }

    /// <summary>铁卫芯片的状态：一档装备 / 一档收藏。</summary>
    public class ProtectorChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<ProtectorChip>();

        public override int Subclass => (int)DefenderSubclass.Protector;

        /// <summary>反伤间隔计时。</summary>
        private int _reflectCooldown;

        public override void PostUpdate()
        {
            if (_reflectCooldown > 0)
                _reflectCooldown--;
        }

        /// <summary>
        /// 防御写在 PostUpdateMiscEffects 而不是 UpdateAccessory：这里能读到压制后的 Level，
        /// 且晚于全部 UpdateEquips / PostUpdateEquips，是「所有防御加成算完」的确定位置。
        /// </summary>
        public override void PostUpdateMiscEffects()
        {
            int level = Level;
            if (level <= 0)
                return;

            bool equipped = level >= 3;

            // 先平加再乘算：DefenseStat 的 * 落在 FinalMultiplier，与其它乘区叠加。
            Player.statDefense += equipped
                ? ProtectorChip.EquippedFlatDefense
                : ProtectorChip.FavoritedFlatDefense;

            Player.statDefense *= equipped
                ? ProtectorChip.EquippedDefenseMultiplier
                : ProtectorChip.FavoritedDefenseMultiplier;
        }

        /// <summary>
        /// 反伤入口。<c>PostHurt</c> 只在玩家存活时调用（框架文档与源码一致），
        /// 所以不需要自己判断致死；同时它拿得到 <see cref="Player.HurtInfo.SourceDamage"/>。
        /// <para/>
        /// 只让受伤者本人执行：117 号包会让服务端与其它客户端也跑一遍 <c>Hurt</c>，
        /// 不做这层过滤就会反出好几份。
        /// </summary>
        public override void PostHurt(Player.HurtInfo info)
        {
            int level = Level;
            if (level <= 0)
                return;

            if (Player.whoAmI != Main.myPlayer)
                return;

            if (_reflectCooldown > 0)
                return;

            if (info.DamageSource is null || !NPCProjectileSourceTracker.HasSource(info.DamageSource))
                return;

            NPC target = NPCProjectileSourceTracker.ResolveNPC(info.DamageSource);
            if (target is null || !target.active || target.friendly || target.immortal || target.dontTakeDamage)
                return;

            // 基数用 SourceDamage 而不是 Damage：前者不含玩家防御/减伤，
            // 否则铁卫堆防御反而让反伤变低。
            float ratio = level >= 3
                ? ProtectorChip.EquippedReflectRatio
                : ProtectorChip.FavoritedReflectRatio;

            int damage = Math.Max(1, (int)Math.Round(info.SourceDamage * ratio));

            _reflectCooldown = ProtectorChip.ReflectCooldownFrames;
            Reflect(target, damage);
        }

        /// <summary>
        /// 真实伤害：手动构造 <see cref="NPC.HitInfo"/> 后走 <see cref="NPC.StrikeNPC(NPC.HitInfo, bool, bool)"/>。
        /// 这条路不经过 NPC 防御，也不会回调 <c>ModifyHitNPC</c> / <c>OnHitNPC</c>（不会递归）。
        /// 联机时必须自己补 <see cref="NetMessage.SendStrikeNPC"/>。
        /// </summary>
        private void Reflect(NPC target, int damage)
        {
            NPC.HitInfo hit = new NPC.HitInfo
            {
                Damage = damage,
                SourceDamage = damage,
                HitDirection = target.Center.X >= Player.Center.X ? 1 : -1,
                Knockback = 0f, // 别把敌人推离近战身位
                Crit = false,
                DamageType = DamageClass.Generic,
                HideCombatText = true,
            };

            target.StrikeNPC(hit);

            if (Main.netMode != NetmodeID.SinglePlayer)
                NetMessage.SendStrikeNPC(target, hit);

            if (!Main.dedServ)
                CombatText.NewText(target.getRect(), ProtectorChip.ReflectTextColor, damage, false, false);
        }
    }
}
