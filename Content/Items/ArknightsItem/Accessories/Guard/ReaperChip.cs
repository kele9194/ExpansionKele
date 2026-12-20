using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Buff;
using ExpansionKele.Content.Customs;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;
using ExpansionKele.Global;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Guard
{
    /// <summary>
    /// 收割者芯片（近卫系）：不能自然回血，从敌人身上「收割」生命，并把对方打弱、把自己打强。
    /// <list type="bullet">
    /// <item><b>装备</b>：关闭自然回复（药水 / 护士照常）；
    /// 每次攻击最多对 2 个敌人各回复<b>已损生命 3%</b>；
    /// 命中后 10 秒内该敌人攻击与防御各 −15%，自身攻击与防御各 +15%（均可刷新）。</item>
    /// <item><b>未装备时放于背包并收藏</b>：不禁疗、不回血；命中后 10 秒内
    /// 敌人攻击 / 防御 −5%，自身攻击 / 防御 +5%。</item>
    /// </list>
    /// <para/>
    /// 回血基数是<b>已损生命</b>而不是最大生命 —— 满血时回不了，越残回得越多，
    /// 与武者（最大生命 2%，稳定续航）正好互补。
    /// </summary>
    public class ReaperChip : ChipItemBase
    {
        /// <summary>装备档：每次回血占「已损生命」的比例。</summary>
        public const float EquippedHealRatio = 0.03f;

        /// <summary>每次攻击最多计入回血的目标数。</summary>
        public const int MaxHealTargets = 2;

        /// <summary>装备档：敌人攻击 / 防御削减比例。</summary>
        public const float EquippedEnemyAttackReduction = 0.15f;
        public const float EquippedEnemyDefenseReduction = 0.15f;

        /// <summary>收藏档：敌人攻击 / 防御削减比例。</summary>
        public const float FavoritedEnemyAttackReduction = 0.05f;
        public const float FavoritedEnemyDefenseReduction = 0.05f;

        /// <summary>装备档：自身攻击 / 防御加成。</summary>
        public const float EquippedSelfAttackBonus = 0.15f;
        public const float EquippedSelfDefenseBonus = 0.15f;

        /// <summary>收藏档：自身攻击 / 防御加成。</summary>
        public const float FavoritedSelfAttackBonus = 0.05f;
        public const float FavoritedSelfDefenseBonus = 0.05f;

        /// <summary>增益 / 减益持续时间（帧）：10 秒。</summary>
        public const int EffectDuration = 600;

        /// <summary>收割者芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<ReaperChipPlayer>();

        protected override int Rarity => ItemRarityID.Pink;

        protected override int SellPrice => Item.buyPrice(silver: 80);

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            base.UpdateAccessory(player, hideVisual);

            // 只续 2 帧：装备中维持禁疗，卸下后立刻消失（不保留延迟）。
            // 与武者芯片共用同一个 debuff，AddBuff 对已有 buff 取最大值，不会互相缩短。
            player.AddBuff(ModContent.BuffType<NoRegen>(), 2);
        }

        public override void AddRecipes()
        {
            // 肉后中后期：近卫基础芯片 + 神圣锭（机械 Boss 掉落），秘银砧加工。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<GuardBaseChip>(), 1)
                .AddIngredient(ItemID.HallowedBar, 5)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }

    /// <summary>收割者芯片的状态：一档装备 / 一档收藏。</summary>
    public class ReaperChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<ReaperChip>();

        public override int Subclass => (int)GuardSubclass.Reaper;

        /// <summary>自身增益剩余帧数。</summary>
        public int SelfBuffTimer { get; private set; }

        /// <summary>
        /// 本刀剩余的回血额度（最多 <see cref="ReaperChip.MaxHealTargets"/> 个目标）。
        /// <para/>
        /// 由 <see cref="Global.ReaperChipGlobalItem"/> 在 <c>GlobalItem.UseAnimation</c> 里重置 ——
        /// 那个钩子每刀只执行一次，不依赖 <c>itemAnimation</c> 的逐帧递减。
        /// </summary>
        private int _healCharges;

        /// <summary>本刀已经回血过的目标；同一刀对同一个敌人只回一次。</summary>
        private readonly HashSet<int> _healedTargets = new();

        public override void PostUpdate()
        {
            if (SelfBuffTimer > 0)
                SelfBuffTimer--;
        }

        public override void PostUpdateMiscEffects()
        {
            int level = Level;
            if (level <= 0)
                return;

            if (SelfBuffTimer <= 0)
                return;

            bool equipped = level >= 3;

            Player.GetDamage(DamageClass.Melee) += equipped
                ? ReaperChip.EquippedSelfAttackBonus
                : ReaperChip.FavoritedSelfAttackBonus;

            // 百分比防御：statDefense 每帧由装备重算，这里 +15% 不会累积。
            float defenseRatio = equipped
                ? ReaperChip.EquippedSelfDefenseBonus
                : ReaperChip.FavoritedSelfDefenseBonus;

            Player.statDefense += (int)(Player.statDefense * defenseRatio);
        }

        public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (Level <= 0 || !target.active || target.friendly)
                return;

            if (!item.DamageType.CountsAsClass(DamageClass.Melee))
                return;

            OnMeleeHit(target);
        }

        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (Level <= 0 || !target.active || target.friendly)
                return;

            if (!proj.DamageType.CountsAsClass(DamageClass.Melee))
                return;

            OnMeleeHit(target);
        }

        /// <summary>
        /// 每次近战挥动开始时由 <see cref="Global.ReaperChipGlobalItem"/> 调用：
        /// 重置本刀的回血额度，并清掉上一刀的目标记忆。
        /// </summary>
        public void OnMeleeSwingStart()
        {
            _healCharges = ReaperChip.MaxHealTargets;
            _healedTargets.Clear();
        }

        /// <summary>
        /// 本体与弹幕共用的处理：先刷新削敌 / 自强化，再按本刀额度回血。
        /// <para/>
        /// 配额是「本刀最多 <see cref="ReaperChip.MaxHealTargets"/> 个<b>不同</b>目标」——
        /// 同一刀用本体打 A、弹幕打 B，两边都能回；同一刀反复打 A 只算一次。
        /// </summary>
        private void OnMeleeHit(NPC target)
        {
            bool equipped = Level >= 3;

            // 削敌 + 自身增益：两档都生效，每次命中都刷新。
            ReaperChipGlobalNPC.ApplyDebuff(
                target,
                equipped ? ReaperChip.EquippedEnemyDefenseReduction : ReaperChip.FavoritedEnemyDefenseReduction,
                equipped ? ReaperChip.EquippedEnemyAttackReduction : ReaperChip.FavoritedEnemyAttackReduction);

            SelfBuffTimer = ReaperChip.EffectDuration;

            if (!equipped)
                return;

            if (_healCharges <= 0)
                return;

            if (!_healedTargets.Add(target.whoAmI))
                return;

            _healCharges--;
            HealFromHit();
        }

        /// <summary>
        /// 按「已损生命」比例回复，<b>至少 1 点</b>。
        /// <para/>
        /// 下限不只是为了手感：满血时已损为 0，不给下限就永远看不到任何反馈，
        /// 根本无法区分「芯片没生效」和「已经满血」。
        /// 满血时 <see cref="Player.Heal"/> 会被上限截断，实际不会溢出。
        /// </summary>
        private void HealFromHit()
        {
            // 玩家生命是客户端权威的：服务端重复加血没有意义，也会白白多消耗一次随机数。
            if (Player.whoAmI != Main.myPlayer)
                return;

            int missing = Player.statLifeMax2 - Player.statLife;
            int heal = System.Math.Max(1, ValueUtils.ProbabilisticRound(missing * ReaperChip.EquippedHealRatio));

            Player.Heal(heal);
        }

    }
}
