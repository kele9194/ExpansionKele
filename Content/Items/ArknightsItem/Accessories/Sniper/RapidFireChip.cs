using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Sniper
{
    /// <summary>
    /// 速射手芯片（一级芯片）：贴方舟速射手的定义 —— 优先攻击空中单位。
    /// <list type="bullet">
    /// <item><b>装备</b>：+3% 远程伤害；对<b>空中目标</b>额外 +15% 远程伤害。</item>
    /// <item><b>未装备时放于背包并收藏</b>：+1% 远程伤害；对空中目标额外 +5% 远程伤害。</item>
    /// </list>
    /// <para/>
    /// 一族常量统一放在这里：芯片与模组（<see cref="RapidFireChipModule"/>）共用同一套数值，
    /// 由 <see cref="RapidFireChipPlayer.AerialLevel"/> 等维度属性决定实际生效哪一档。
    /// </summary>
    public class RapidFireChip : ChipItemBase
    {
        /// <summary>本族的本地化键前缀（档位名也定义在这个节点下，模组直接复用）。</summary>
        public const string ChipBaseKey = "Mods.ExpansionKele.Items.ArknightsItem.Accessories.RapidFireChip.";

        /// <summary>装备档（芯片 / 模组通用）：远程伤害加成。</summary>
        public const float EquippedRangedBonus = 0.03f;

        /// <summary>装备档（芯片 / 模组通用）：对空中目标的额外远程伤害。</summary>
        public const float EquippedAerialBonus = 0.15f;

        /// <summary>收藏档（芯片 / 模组通用）：远程伤害加成。</summary>
        public const float FavoritedRangedBonus = 0.01f;

        /// <summary>收藏档（芯片 / 模组通用）：对空中目标的额外远程伤害。</summary>
        public const float FavoritedAerialBonus = 0.05f;

        /// <summary>速射手芯片的状态类（与模组共用）。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<RapidFireChipPlayer>();

        protected override int Rarity => ItemUtils.CalculateRarityFromRecipes(this);

        protected override int SellPrice => ItemUtils.CalculateValueFromRecipes(this);

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<SniperBaseChip>(), 1)
                .AddIngredient(ItemID.WoodenArrow, 50)
                .AddTile(TileID.Anvils)
                .Register();
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            base.ModifyTooltips(tooltips);
            RapidFireChipPlayer.AddActiveStatusLine(tooltips, Mod);
        }
    }

    /// <summary>
    /// 速射手芯片一族的状态（芯片与模组共用）。
    /// <para/>
    /// 按<b>来源</b>分别取档：芯片一侧 0 / 1 / 3，模组一侧只有 0 / 4（模组不做收藏档）。
    /// 各效果维度自行组合：加伤取两者较强者，削防只认模组。
    /// </summary>
    public class RapidFireChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<RapidFireChip>();

        public override int Subclass => (int)SniperSubclass.RapidFire;

        /// <summary>本帧是否装备了速射手芯片模组。</summary>
        public bool moduleEquipped;

        /// <summary>模组一侧的档位：0 = 无，4 = 装备模组（模组只装备生效）。</summary>
        public override int ModuleLevel => moduleEquipped ? 4 : 0;

        /// <summary>加伤维度（远程伤害 + 对空增伤）：模组是芯片超集，取两者较强者。</summary>
        public int AerialLevel => Level;

        public override void ResetEffects()
        {
            base.ResetEffects();
            moduleEquipped = false;
        }

        public override void PostUpdateMiscEffects()
        {
            int aerial = AerialLevel;
            if (aerial <= 0)
                return;

            Player.GetDamage(DamageClass.Ranged) += aerial >= 3
                ? RapidFireChip.EquippedRangedBonus
                : RapidFireChip.FavoritedRangedBonus;
        }

        /// <summary>
        /// 往 tooltip 末尾追加一行「当前生效：XXX」（本地化）。
        /// <para/>
        /// 存在的意义是搭配时的真实结果无法由任何单件物品的 tooltip 描述（例如芯片与模组同时装备），
        /// 玩家不必去推导规则，直接看这行。
        /// </summary>
        public static void AddActiveStatusLine(List<TooltipLine> tooltips, Mod mod)
        {
            int aerial = Main.LocalPlayer.GetModPlayer<RapidFireChipPlayer>().AerialLevel;
            if (aerial == 0)
                return;

            string tierKey = aerial switch
            {
                4 => "TierEquippedModule",
                3 => "TierEquippedChip",
                _ => "TierFavoritedChip"
            };

            // 档位名统一定义在芯片节点下，模组直接复用同一个键。
            const string baseKey = "Mods.ExpansionKele.Items.ArknightsItem.Accessories.RapidFireChip.";

            tooltips.Add(new TooltipLine(mod, "RapidFireChipActive",
                Language.GetTextValue(baseKey + "ActiveStatus", Language.GetTextValue(baseKey + tierKey))));
        }
    }
}
