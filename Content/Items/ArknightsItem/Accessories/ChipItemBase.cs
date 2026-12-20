using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using ExpansionKele.Content.Customs;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories
{
    /// <summary>
    /// 芯片物品的公共外壳：统一 <c>SetDefaults</c>、装备 / 收藏标记、tooltip 转发。
    /// <para/>
    /// 子类只需实现 <see cref="GetChipPlayer"/> 与 <see cref="ModItem.AddRecipes"/>；
    /// 数值 / 稀有度不同时覆盖 <see cref="Rarity"/> / <see cref="SellPrice"/>。
    /// </summary>
    public abstract class ChipItemBase : ModItem
    {
        public override string LocalizationCategory => "Items.ArknightsItem.Accessories";

        /// <summary>本芯片对应的状态类。每个芯片一份，事件钩子写在那里。</summary>
        protected abstract ChipPlayerBase GetChipPlayer(Player player);

        /// <summary>物品稀有度，默认橙。</summary>
        protected virtual int Rarity => ItemRarityID.Orange;

        /// <summary>物品售价，默认 40 银。</summary>
        protected virtual int SellPrice => Item.buyPrice(silver: 40);

        /// <summary>是否有收藏档（tooltip 是否显示收藏说明）。模组没有收藏档，覆盖为 false。</summary>
        protected virtual bool HasFavoritedTier => true;

        /// <summary>把「本帧装备了该芯片」写进状态。模组覆盖它写 moduleEquipped。</summary>
        protected virtual void MarkEquipped(ChipPlayerBase state) => state.chipEquipped = true;

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.accessory = true;
            Item.rare = Rarity;
            Item.value = SellPrice;
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
            => MarkEquipped(GetChipPlayer(player));

        public override void UpdateInventory(Player player)
        {
            if (Item.favorited)
                GetChipPlayer(player).chipFavorited = true;
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            ChipPlayerBase state = GetChipPlayer(Main.LocalPlayer);

            // 有档位却被压成负值 ⇒ 被手持武器压制。带 SuppressedHint 的芯片靠这个信号换提示文案。
            bool suppressed = state.Level < 0 && (state.chipEquipped || state.chipFavorited);

            ChipPlayerBase.AddDynamicTooltips(
                tooltips,
                Mod,
                GetType().Name,
                state.Level,
                hasFavoritedTier: HasFavoritedTier,
                suppressed: suppressed);
        }
    }

    /// <summary>
    /// 芯片状态的公共部分：装备 / 收藏两档、档位合并、重置、tooltip 骨架。
    /// <para/>
    /// <b>有意不带 <c>moduleEquipped</c> 字段</b>：项目约定「模组未实现前不预留」，
    /// 带模组的芯片覆盖 <see cref="ModuleLevel"/> 自行持有字段（见 RapidFire）。
    /// </summary>
    public abstract class ChipPlayerBase : ModPlayer
    {
        /// <summary>本帧是否装备了该芯片。</summary>
        public bool chipEquipped;

        /// <summary>本帧是否有该芯片被收藏在背包里。</summary>
        public bool chipFavorited;

        /// <summary>对应芯片的物品类型。</summary>
        protected abstract int ChipType { get; }

        /// <summary>所属子职业编号（<c>ArknightsClass</c> 体系）；0 = 未登记。</summary>
        public virtual int Subclass => 0;

        /// <summary>芯片一侧档位：0 = 无，1 = 收藏，3 = 装备。</summary>
        public int ChipLevel => chipEquipped ? 3 : chipFavorited ? 1 : 0;

        /// <summary>模组一侧档位：默认 0（没有模组）；带模组的芯片覆盖为 0 / 4。</summary>
        public virtual int ModuleLevel => 0;

        /// <summary>
        /// 合并后的档位（0 / 1 / 3 / 4），武器压制时返回 -1。
        /// 调用方判空档必须用 <c>&lt;= 0</c>，-1 会掉进收藏分支。
        /// </summary>
        public int Level => ArkChipGrant.Override(
            Player,
            ChipType,
            Math.Max(ChipLevel, ModuleLevel));

        public bool IsEquipped => Level >= 3;

        public override void ResetEffects()
        {
            chipEquipped = false;
            chipFavorited = false;
        }

        /// <summary>
        /// 默认只显示当前生效的那一套（未激活时预览装备档），
        /// 按住 Shift 时同时展开装备与收藏两套完整效果。
        /// <para/>键名由芯片类名推导：<c>Mods.ExpansionKele.Items.ArknightsItem.Accessories.&lt;类名&gt;.&lt;字段&gt;</c>。
        /// </summary>
        /// <param name="hasFavoritedTier">没有收藏档的芯片（如模组）传 <see langword="false"/>。</param>
        /// <param name="suppressed">被手持武器压制时传 <see langword="true"/>，提示改用 <c>SuppressedHint</c>。</param>
        public static void AddDynamicTooltips(List<TooltipLine> tooltips, Mod mod, string chipName, int level,
            bool hasFavoritedTier = true, bool suppressed = false)
        {
            string baseKey = "Mods.ExpansionKele.Items.ArknightsItem.Accessories." + chipName + ".";

            bool expanded = Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift);

            string head = Language.GetTextValue(baseKey + (suppressed ? "SuppressedHint" : "InactiveHint"));
            string equipped = Language.GetTextValue(baseKey + "EquippedDetailed");
            string noStack = Language.GetTextValue(baseKey + "NoStackHint");

            string body;

            if (!hasFavoritedTier)
            {
                body = head + "\n" + equipped + "\n" + noStack;
            }
            else
            {
                string favorited = Language.GetTextValue(baseKey + "FavoritedDetailed");

                body = expanded
                    ? head + "\n" + equipped + "\n" + favorited + "\n" + noStack
                    : head + "\n" + (level == 1 ? favorited : equipped) + "\n" + noStack + "\n"
                        + Language.GetTextValue(baseKey + "ShiftHint");
            }

            tooltips.Add(new TooltipLine(mod, chipName + "Dynamic", body));
        }
    }
}
