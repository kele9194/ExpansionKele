using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using ExpansionKele.Content.Buff;
using ExpansionKele.Content.Customs;
using ExpansionKele.Content.Customs.Arknights;
using ExpansionKele.Content.Items.ArknightsItem.Materials;

namespace ExpansionKele.Content.Items.ArknightsItem.Accessories.Guard
{
    /// <summary>
    /// 武者芯片（近卫系）：不能自然回血，靠攻击把生命打回来；血越少打得越快。
    /// <list type="bullet">
    /// <item><b>装备</b>：关闭自然回复（药水 / 护士照常）；近战每次挥动命中回复 4% 已损失生命；
    /// 生命损失 70% 时获得 +50% 近战攻速与 +50% 近战伤害（线性提升）。</item>
    /// <item><b>未装备时放于背包并收藏</b>：<b>不给回血、不禁疗</b>，只有坚忍：
    /// 生命损失 70% 时 +15% 近战攻速与 +15% 近战伤害。</item>
    /// </list>
    /// <para/>
    /// 禁疗只关 <c>lifeRegen</c>：方舟的「治疗」对应 TR 的持续回复链
    /// （篝火 / 心灯 / 蜂蜜 / 再生药水），而瞬发急救（治疗药水、护士、心形掉落）不属于同一维度，
    /// 也没有任何 mod 能干净地拦下来。
    /// </summary>
    public class MushaChip : ChipItemBase
    {
        /// <summary>装备档：一次挥动命中回复的「已损失生命」比例。</summary>
        public const float EquippedHealRatio = 0.04f;

        /// <summary>装备档：坚忍满额时的近战攻速倍率（乘算，0.5 = ×1.5）。</summary>
        public const float EquippedMaxGritSpeed = 0.50f;

        /// <summary>装备档：坚忍满额时的近战伤害加成（加算池）。</summary>
        public const float EquippedMaxGritDamage = 0.50f;

        /// <summary>收藏档：坚忍满额时的近战攻速倍率（乘算）。</summary>
        public const float FavoritedMaxGritSpeed = 0.15f;

        /// <summary>收藏档：坚忍满额时的近战伤害加成。</summary>
        public const float FavoritedMaxGritDamage = 0.15f;

        /// <summary>坚忍达到满额所需的「已损失生命比例」。</summary>
        public const float GritFullAtLossRatio = 0.70f;

        /// <summary>武者芯片的状态类。</summary>
        protected override ChipPlayerBase GetChipPlayer(Player player)
            => player.GetModPlayer<MushaChipPlayer>();

        protected override int Rarity => ItemRarityID.Pink;

        protected override int SellPrice => Item.buyPrice(silver: 60);

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            base.UpdateAccessory(player, hideVisual);

            MushaChipPlayer state = player.GetModPlayer<MushaChipPlayer>();

            // 被手持武器压制时连禁疗都不施加：否则会出现「芯片已被禁用，却仍在禁疗」。
            if (state.Suppressed)
                return;

            // 只续 2 帧：芯片靠「装备中」维持禁疗，卸下后立刻消失（不保留延迟）。
            // 与武器共用同一个 buff，AddBuff 对已有 buff 取最大值，所以不会缩短武器的 5 秒残留。
            player.AddBuff(ModContent.BuffType<NoRegen>(), 2);
        }

        public override void AddRecipes()
        {
            // 肉后早期：近卫基础芯片 + 一级锭（钴 / 钯），组由 Content/ExpansionKeleRecipe.cs 注册。
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<GuardBaseChip>(), 1)
                .AddRecipeGroup("ExpansionKele:PrimaryBars", 5)
                .AddTile(TileID.Anvils)
                .Register();
        }
    }

    /// <summary>武者芯片的状态：一档装备 / 一档收藏。</summary>
    public class MushaChipPlayer : ChipPlayerBase
    {
        protected override int ChipType => ModContent.ItemType<MushaChip>();

        public override int Subclass => (int)GuardSubclass.Musha;

        /// <summary>是否被手持武器压制（此时任何档位效果都不生效）。</summary>
        public bool Suppressed => Level < 0;

        /// <summary>
        /// 当前可用的回血额度（0 或 1）。
        /// <para/>
        /// 由 <see cref="Global.MushaChipGlobalItem"/> 在 <c>GlobalItem.UseAnimation</c> 里授予 ——
        /// 那个钩子由 <c>Player.ItemCheck_StartActualUse</c> → <c>ApplyItemAnimation</c> 调用，
        /// <b>只在实际开始挥动的那一帧执行一次</b>，是「一次 useAnimation」最可靠的信号，
        /// 按住攻击也不会漏，也不依赖 <c>itemAnimation</c> 的逐帧递减。
        /// </summary>
        private int _healCharges;

        /// <summary>每次挥动授予 1 次回血额度。覆盖而不是累加，所以最多存 1 次。</summary>
        public void GrantSwingHealCharge() => _healCharges = 1;

        /// <summary>
        /// 禁疗：由 <see cref="NoRegen"/> + <see cref="NoRegenPlayer"/> 统一处理，这里只负责施加 buff
        /// （见 <see cref="MushaChip.UpdateAccessory"/>）。
        /// </summary>
        public override void PostUpdateMiscEffects()
        {
            int level = Level;
            if (level <= 0)
                return;

            // 坚忍的伤害走加算池；攻速走 UseSpeedMultiplier（乘算），见下方。
            float gritDamage = ComputeGritRatio() * (level >= 3
                ? MushaChip.EquippedMaxGritDamage
                : MushaChip.FavoritedMaxGritDamage);

            if (gritDamage > 0f)
                Player.GetDamage(DamageClass.Melee) += gritDamage;
        }

        /// <summary>
        /// 坚忍进度（0~1）：已损失生命比例线性映射，
        /// 到 <see cref="MushaChip.GritFullAtLossRatio"/> 时满额。
        /// </summary>
        private float ComputeGritRatio()
        {
            if (Player.dead || Player.statLifeMax2 <= 0)
                return 0f;

            float lostRatio = 1f - Player.statLife / (float)Player.statLifeMax2;
            return MathHelper.Clamp(lostRatio / MushaChip.GritFullAtLossRatio, 0f, 1f);
        }

        /// <summary>
        /// 坚忍攻速走 <c>CombinedHooks.TotalUseSpeedMultiplier</c>：
        /// 它等于 <c>PlayerLoader.UseSpeedMultiplier × ItemLoader.UseSpeedMultiplier × GetWeaponAttackSpeed</c>，
        /// 所以在这里返回 &gt;1 就是在<b>加算攻速之上再做一次乘算</b>，
        /// 既不会污染 <c>GetAttackSpeed</c> 的加算池，也不会和武器自己的乘算互相覆盖。
        /// </summary>
        public override float UseSpeedMultiplier(Item item)
        {
            int level = Level;
            if (level <= 0 || item.IsAir || !item.CountsAsClass(DamageClass.Melee))
                return 1f;

            float grit = ComputeGritRatio();
            if (grit <= 0f)
                return 1f;

            float maxSpeed = level >= 3
                ? MushaChip.EquippedMaxGritSpeed
                : MushaChip.FavoritedMaxGritSpeed;

            return 1f + grit * maxSpeed;
        }

        /// <summary>
        /// 近战本体命中：一次挥动最多回 1 次（同一刀打到多个敌人也只 1 次）。
        /// </summary>
        public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (!CanHeal(target))
                return;

            if (!item.DamageType.CountsAsClass(DamageClass.Melee))
                return;

            if (!TryConsumeHealCharge())
                return;

            HealFromHit();
        }

        /// <summary>
        /// 近战弹幕命中（剑气 / 投刀 / <c>noMelee</c> 的近战武器）。
        /// <para/>
        /// 与本体的额度共享，所以「本体 + 剑气」一刀合计仍只回 1 次；
        /// 一发弹幕穿透多个敌人也只会消耗那 1 次额度。
        /// </summary>
        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (!CanHeal(target))
                return;

            if (!proj.DamageType.CountsAsClass(DamageClass.Melee))
                return;

            if (!TryConsumeHealCharge())
                return;

            HealFromHit();
        }

        /// <summary>消耗一次回血额度；没有额度时返回 <see langword="false"/>。</summary>
        private bool TryConsumeHealCharge()
        {
            if (_healCharges <= 0)
                return false;

            _healCharges--;
            return true;
        }

        /// <summary>回血的通用前置：装备档生效 + 目标是可攻击的活敌人。</summary>
        private bool CanHeal(NPC target)
            => IsEquipped && target.active && !target.friendly;

        /// <summary>
        /// 按「已损失生命」比例回复，<b>至少 1 点</b>。
        /// <para/>
        /// 与坚忍同属「越残越强」的设计：半血时与旧的最大生命 2% 持平，
        /// 高于半血更弱、濒死时更强。
        /// <para/>
        /// 下限不只是手感：满血时已损为 0，不给下限就永远看不到任何反馈，
        /// 无法区分「芯片没生效」和「已经满血」。
        /// </summary>
        private void HealFromHit()
        {
            // 玩家生命是客户端权威的：服务端重复加血没有意义，也会白白多消耗一次随机数。
            if (Player.whoAmI != Main.myPlayer)
                return;

            Player.Heal(ComputeMushaHeal(Player));
        }

        /// <summary>
        /// 武者回血量：按「已损失生命 × <see cref="MushaChip.EquippedHealRatio"/>」，至少 1 点。
        /// <para>抽成静态方法是为了让武者武器（气刃居合斩的反击）复用同一套数值，避免两份常量分叉。</para>
        /// </summary>
        public static int ComputeMushaHeal(Player player)
        {
            int missing = player.statLifeMax2 - player.statLife;
            return System.Math.Max(1, ValueUtils.ProbabilisticRound(missing * MushaChip.EquippedHealRatio));
        }

    }
}
