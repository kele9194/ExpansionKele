using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace ExpansionKele.Content.NPCs.TownNPC
{
    /// <summary>
    /// 百夜凛夜。移植自 RinyaJourney 的同名城镇 NPC，一期只保留城镇形态：
    /// 对话、商店占位、原版城镇 NPC 攻击。
    /// <para>
    /// 原实现的跟随战斗（Combat）与倒地复活（Dying）依赖 RinyaAttackManager、四个自定义弹幕、
    /// 减速法阵与支援棒道具，属于二期内容，尚未接入。
    /// </para>
    /// </summary>
    [AutoloadHead]
    public class HyakuyaRinya : ModNPC
    {
        /// <summary>商店内部名。商品尚未确定，<see cref="AddShops"/> 先注册空商店。</summary>
        public const string ShopName = "Shop";

        public override string Texture => "ExpansionKele/Content/NPCs/TownNPC/RinyaTownNPC";

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.Angler];
            NPCID.Sets.ExtraFramesCount[Type] = NPCID.Sets.ExtraFramesCount[NPCID.Angler];
            NPCID.Sets.AttackFrameCount[Type] = NPCID.Sets.AttackFrameCount[NPCID.Angler];
            NPCID.Sets.DangerDetectRange[Type] = 250;
            NPCID.Sets.AttackType[Type] = NPCID.Sets.AttackType[NPCID.Angler];
            NPCID.Sets.AttackTime[Type] = 60;
            NPCID.Sets.AttackAverageChance[Type] = 1;

            // 必须用 Type：SetStaticDefaults 阶段 base.NPC.type 尚未赋值（原实现此处写的是 base.NPC.type）。
            NPCID.Sets.MagicAuraColor[Type] = Color.Purple;

            // 未提供 _Shimmer 贴图，关掉微光转换，否则会去加载不存在的贴图。
            NPCID.Sets.ShimmerTownTransform[Type] = false;
        }

        public override void SetDefaults()
        {
            NPC.townNPC = true;
            NPC.friendly = true;
            NPC.width = 40;
            NPC.height = 56;
            NPC.aiStyle = NPCAIStyleID.Passive;
            NPC.damage = 10;
            NPC.defense = 5;
            NPC.lifeMax = 1126;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.knockBackResist = 0f;
            NPC.lavaImmune = true;
            NPC.npcSlots = 1f;

            AIType = NPCID.Angler;
            AnimationType = NPCID.Angler;
        }

        /// <summary>
        /// 生成条件待定。当前与 Cola 一致：世界里至少有一个城镇 NPC 时允许出现。
        /// </summary>
        public override bool CanTownNPCSpawn(int numTownNPCs)
        {
            return false;
        }

        public override string GetChat()
        {
            WeightedRandom<string> chat = new WeightedRandom<string>();

            chat.Add(Language.GetTextValue("Mods.ExpansionKele.NPCs.HyakuyaRinya.Chat.Line1"));
            chat.Add(Language.GetTextValue("Mods.ExpansionKele.NPCs.HyakuyaRinya.Chat.Line2"));
            chat.Add(Language.GetTextValue("Mods.ExpansionKele.NPCs.HyakuyaRinya.Chat.Line3"));

            return chat;
        }

        public override void SetChatButtons(ref string button, ref string button2)
        {
            button = Language.GetTextValue("LegacyInterface.28"); // 商店
        }

        public override void OnChatButtonClicked(bool firstButton, ref string shop)
        {
            if (firstButton)
            {
                shop = ShopName;
            }
        }

        public override void AddShops()
        {
            // TODO: 商品待定。先注册空商店，避免商店按钮点开时找不到目标商店。
            new NPCShop(Type, ShopName).Register();
        }

        public override void HitEffect(NPC.HitInfo hit)
        {
            for (int i = 0; i < 5; i++)
            {
                Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.PurpleTorch, hit.HitDirection, -1f, 0, default, 1f);
            }
        }

        public override void TownNPCAttackProj(ref int projType, ref int attackDelay)
        {
            projType = ProjectileID.MagicMissile;
            attackDelay = 4;
        }

        public override void TownNPCAttackProjSpeed(ref float multiplier, ref float gravityCorrection, ref float randomOffset)
        {
            multiplier = Main.zenithWorld ? 24f : 12f;
            gravityCorrection = 0f;
            randomOffset = 0f;
        }

        public override void TownNPCAttackCooldown(ref int cooldown, ref int randExtraCooldown)
        {
            cooldown = 30;
            randExtraCooldown = 20;
        }

        public override void TownNPCAttackStrength(ref int damage, ref float knockback)
        {
            damage = Main.zenithWorld ? 40 : 20;
            knockback = 3f;
        }
    }
}
