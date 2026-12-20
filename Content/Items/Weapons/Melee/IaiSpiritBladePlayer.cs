using ExpansionKele.Content.Audio;
using ExpansionKele.Content.Buff;
using ExpansionKele.Content.Customs;
using ExpansionKele.Content.Items.ArknightsItem.Accessories.Guard;
using ExpansionKele.Content.Projectiles.MeleeProj;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ModLoader;

namespace ExpansionKele.Content.Items.Weapons.Melee
{
    /// <summary>
    /// 气刃居合斩的全部状态机：SP 充能、右键纳刀、招架窗口与护盾反击。
    /// <list type="bullet">
    /// <item><b>SP</b>：每次挥动最多积累 1 点，上限 <see cref="SpMax"/>。</item>
    /// <item><b>纳刀</b>：SP 满后按右键进入，最长 <see cref="GuardDuration"/> 帧（4 秒），期间不能攻击；
    /// 再按一次右键、时间到、或被护盾反击都会结束招架并把 SP 清零。</item>
    /// <item><b>护盾</b>：纳刀期间 1 次，只会被「有来源伤害」消耗；消耗时对来源打出 4 连斩并立刻结束纳刀。</item>
    /// </list>
    /// <para>右键刻意不用 <c>Item.AltFunctionUse</c>：框架里返回 true 会置 <c>controlUseItem = true</c>
    /// （<c>Player.cs:25526</c>），必然带出一次武器使用动画 —— 与 <see cref="TomorrowsEdgePlayer"/> 同一处理。</para>
    /// <para>同步（<see cref="AutoSyncPlayer"/>）：只同步「是否纳刀 / 护盾是否就绪」两个布尔量，供其他端表现。
    /// 真正的结算（护盾消耗、反击弹幕）本来就在受击者本端执行，天然本端权威，不需要额外同步。</para>
    /// </summary>
    public class IaiSpiritBladePlayer : AutoSyncPlayer
    {
        /// <summary>SP 上限（层）。</summary>
        public const int SpMax = 8;

        /// <summary>纳刀最长时间：4 秒。</summary>
        public const int GuardDuration = 240;

        /// <summary>反击每刀的固定伤害倍率。
        /// 刻意不随纳刀时长变化：纳刀越长风险越高，但奖励不该同时更高，否则自然倾向是「能拖就拖」。</summary>
        public const float CounterRatio = 2.4f;

        /// <summary>反击击杀后的 SP 返还量（0 = 不返还，<see cref="SpMax"/> = 全额）。
        /// 先取部分返还：方舟原版的全额返还建立在低倍率 + 延迟之上，本武器倍率更高，直接给满容易循环过快。</summary>
        public const int KillRefundSp = 5;

        /// <summary>护盾触发后给予的无敌帧：80 帧（约 1.33 秒），与原版钛金闪避同档，用来接住同帧后续伤害并留出脱离窗口。</summary>
        public const int DodgeImmunityFrames = 80;

        /// <summary>当前 SP。</summary>
        public int Sp;

        /// <summary>纳刀剩余帧数；大于 0 即处于招架状态。</summary>
        public int GuardTimeLeft;

        /// <summary>纳刀期间是否还有一次护盾。</summary>
        public bool ShieldReady;

        /// <summary>本次挥动是否还能兑现 SP（一次挥动最多 +1）。</summary>
        private bool _spChance;

        /// <summary>反击结算窗口剩余帧数：从护盾触发到最后一刀消失。</summary>
        private int _counterWindow;

        /// <summary>本次反击是否击杀了敌人。</summary>
        private bool _counterKilled;

        private int _itemType = -1;

        /// <summary>本武器的物品类型（延迟缓存）。</summary>
        public int ItemType => _itemType > 0 ? _itemType : _itemType = ModContent.ItemType<IaiSpiritBlade>();

        /// <summary>当前是否手持本武器。</summary>
        public bool HoldingBlade => Player.HeldItem.type == ItemType;

        /// <summary>是否处于纳刀招架状态。</summary>
        public bool Guarding => GuardTimeLeft > 0;

        /// <summary>
        /// 纳刀状态（同步给其他端）。
        /// <para>不能直接同步 <see cref="GuardTimeLeft"/>：它每帧递减，全量同步会每帧发包。
        /// 这里只记录「是否在纳刀」这个开关值，只在开始 / 结束时变化。</para>
        /// </summary>
        [Sync]
        private bool _guardingSync;

        /// <summary>护盾是否还就绪（同步给其他端，同样是开关值）。</summary>
        [Sync]
        private bool _shieldReadySync;

        /// <summary>其他端视角下的纳刀状态（仅用于表现，不参与任何判定）。</summary>
        public bool GuardingSynced => _guardingSync;

        /// <summary>其他端视角下的护盾状态（仅用于表现，不参与任何判定）。</summary>
        public bool ShieldReadySynced => _shieldReadySync;

        /// <summary>由 <see cref="IaiSpiritBlade.Shoot"/> 在每次挥动开始时调用：授予本次挥动的 SP 与回血机会。</summary>
        public void GrantSwingChances()
        {
            _spChance = true;
            _healChance = true;
        }

        public override void PostUpdate()
        {
            if (Player.dead)
            {
                ClearGuard();
                return;
            }

            UpdateGuard();
            TickCounterWindow();
            HandleRightClick();
            MaintainNoRegenBuff();
        }

        /// <summary>纳刀倒计时：切武器立即结束，时间到自动恢复攻击。</summary>
        private void UpdateGuard()
        {
            if (!Guarding)
            {
                return;
            }

            // 切到别的武器时纳刀立即中断（否则会出现「拿着别的武器不能攻击」）。
            if (!HoldingBlade)
            {
                ClearGuard();
                return;
            }

            if (--GuardTimeLeft <= 0)
            {
                ClearGuard();
            }
        }

        public override void OnRespawn()
        {
            Sp = 0;
            _counterWindow = 0;
            _counterKilled = false;
            ClearGuard();
        }

        /// <summary>反击窗口结束的一刻结算「击杀返还 SP」。</summary>
        private void TickCounterWindow()
        {
            if (_counterWindow <= 0)
            {
                return;
            }

            if (--_counterWindow == 0 && _counterKilled)
            {
                Sp = KillRefundSp;
            }
        }

        /// <summary>由 <see cref="IaiSpiritBladeCounterSlash"/> 在击杀目标时调用。</summary>
        public void NotifyCounterKill()
        {
            if (_counterWindow > 0)
            {
                _counterKilled = true;
            }
        }

        /// <summary>
        /// 每次挥动最多 +1 SP：<see cref="_spChance"/> 由 Shoot 授予、命中时消耗，
        /// 所以一次挥动的弧光打到多个敌人也只算 1 点。
        /// </summary>
        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        {
            // 纳刀期间无法攻击，但残留弧光仍可能命中：不在这里累积 SP / 回血。
            if (Guarding || proj.owner != Player.whoAmI)
            {
                return;
            }

            if (proj.type != ModContent.ProjectileType<IaiSpiritBladeSlash>())
            {
                return;
            }

            // 一次挥动最多 +1 SP。
            if (_spChance)
            {
                _spChance = false;

                if (Sp < SpMax)
                {
                    Sp++;
                }
            }

            // 一次挥动最多回 1 次武者血（多目标也只 1 次）。
            TryMushaHealOnSwing();
        }

        /// <summary>
        /// 护盾：消耗一次完全闪避「有来源伤害」，同时对来源打出 4 连斩。
        /// <para>用 <c>ConsumableDodge</c> 而非 <c>FreeDodge</c>：护盾是一次性消耗品，
        /// 排在黑腰带 / 混乱之脑 / 钛金暗影闪避之后（<c>Player.cs:31480~31502</c>），
        /// 原版闪避会先吃掉这次攻击、护盾不消耗。</para>
        /// <para>坠落 / 溺死这类 <c>Dodgeable == false</c> 的伤害根本不会调用这里，
        /// 因此天然不会消耗护盾。</para>
        /// </summary>
        public override bool ConsumableDodge(Player.HurtInfo info)
        {
            if (!Guarding || !ShieldReady)
            {
                return false;
            }

            // 「有来源」直接看 DamageSource 的三个索引：
            // 不能用 TryGetCausingEntity —— 敌方弹幕的 DamageSource 是 ByProjectile(-1, whoAmI)
            // （Projectile.cs:11846），该方法会返回 Projectile 而不是发射者，导致弹幕永远不消耗护盾。
            PlayerDeathReason source = info.DamageSource;
            if (source is null || !NPCProjectileSourceTracker.HasSource(source))
            {
                return false;
            }

            ShieldReady = false;
            _shieldReadySync = false;
            ClearGuard();

            _counterWindow = IaiSpiritBladeCounterSlash.WindowFrames;
            _counterKilled = false;

            // 能定位到发射者才打反击；定位不到（无父源的弹幕 / PvP）仍然只闪避、不反击。
            NPC npc = NPCProjectileSourceTracker.ResolveNPC(source);
            if (npc is not null)
            {
                IaiSpiritBladeCounterSlash.Spawn(Player, Player.HeldItem, npc, CounterRatio);
            }

            // 闪避后的无敌区间：SetImmuneTimeForAllTypes 内部就是
            // immune = true; immuneTime = time; + 给全部 hurtCooldowns 槽赋值，
            // 所以无槽伤害（看 !immune）和带槽伤害（看 hurtCooldowns）都能挡住。
            // immuneNoBlink 可能被原版「无闪烁无敌」残留为 true（Player.cs:17350），必须手动清掉才有闪烁特效。
            Player.immuneNoBlink = false;
            Player.SetImmuneTimeForAllTypes(DodgeImmunityFrames);
            return true;
        }

        private void HandleRightClick()
        {
            if (Player.whoAmI != Main.myPlayer)
            {
                return;
            }

            bool rightPressed = PlayerInput.Triggers.JustPressed.MouseRight;

            // 纳刀中再按一次右键 = 主动取消（SP 同样清零）。
            // 这里不做 UI 过滤：鼠标在 UI 上时也应该能取消招架。
            if (Guarding)
            {
                if (rightPressed)
                {
                    ClearGuard();
                }

                return;
            }

            // 以下是「开始纳刀」的输入过滤：鼠标在 UI 上、或本帧右键已被方块 / 智能交互吃掉时不生效。
            if (Player.mouseInterface || Player.tileInteractionHappened || Main.SmartInteractShowingGenuine)
            {
                return;
            }

            if (!rightPressed)
            {
                return;
            }

            if (!HoldingBlade || Sp < SpMax)
            {
                return;
            }

            StartGuard();
        }

        private void StartGuard()
        {
            GuardTimeLeft = GuardDuration;
            ShieldReady = true;
            _guardingSync = true;
            _shieldReadySync = true;
            SoundEngine.PlaySound(ExpansionKeleSounds.IaiGuard, Player.Center);
        }

        private void ClearGuard()
        {
            GuardTimeLeft = 0;
            ShieldReady = false;
            _guardingSync = false;
            _shieldReadySync = false;

            // 纳刀结束（时间到 / 反击 / 主动取消 / 切武器）一律清空 SP：
            // 否则 SP 保持满可以立刻再次纳刀，等于无限刷新护盾。
            Sp = 0;
        }

        #region 武者被动（禁疗 / 坚忍 / 攻击回血）

        // ---- 数值 ----

        /// <summary>坚忍满额时的防御加成：+50% 防御（乘算，在所有防御加成之后应用）。</summary>
        public const float MaxGritEndurance = 0.5f;

        /// <summary>坚忍满额时的近战攻速倍率（乘算，0.5 = ×1.5）。</summary>
        public const float MaxGritSpeed = 0.5f;

        /// <summary>坚忍达到满额所需的「已损失生命比例」。</summary>
        public const float GritFullAtLossRatio = 0.7f;

        /// <summary>切走武器后禁疗仍持续的时间：5 秒。</summary>
        public const int NoRegenAfterSwitchFrames = 5 * 60;

        /// <summary>本次挥动是否还能回一次武者血（一次挥动最多 1 次）。</summary>
        private bool _healChance;

        // ---- 坚忍 ----

        /// <summary>
        /// 坚忍进度（0~1）：已损失生命比例线性映射，到 <see cref="GritFullAtLossRatio"/> 时满额。
        /// </summary>
        public float GritRatio
        {
            get
            {
                if (Player.dead || Player.statLifeMax2 <= 0)
                {
                    return 0f;
                }

                float lostRatio = 1f - Player.statLife / (float)Player.statLifeMax2;
                return MathHelper.Clamp(lostRatio / GritFullAtLossRatio, 0f, 1f);
            }
        }

        /// <summary>
        /// 坚忍的防御：+50% 防御，交给 <see cref="DefenseModifier"/> 在「所有防御加成算完之后」统一乘算
        /// （应用点在 <see cref="DefenseModifierPlayer.PostUpdateMiscEffects"/>，所以这里在 <c>PostUpdateEquips</c> 里登记即可）。
        /// <para>用防御而不是乘算减伤：防御是减法减伤，收益随敌方单次伤害<b>递减</b>，
        /// 低血时 Boss 的大额伤害依旧很痛 —— 「低血不该能久留」的约束靠这一点维持。</para>
        /// </summary>
        public override void PostUpdateEquips()
        {
            if (!HoldingBlade)
            {
                return;
            }

            float grit = GritRatio;
            if (grit > 0f)
            {
                DefenseModifier.MultiplyDefense(Player, 1f + grit * MaxGritEndurance);
            }
        }

        /// <summary>
        /// 坚忍的攻速：走 <c>UseSpeedMultiplier</c>（乘算），不污染 GetAttackSpeed 的加算池。
        /// </summary>
        public override float UseSpeedMultiplier(Item item)
        {
            if (item.IsAir || item.type != ItemType)
            {
                return 1f;
            }

            float grit = GritRatio;
            return grit <= 0f ? 1f : 1f + grit * MaxGritSpeed;
        }

        // ---- 禁疗 ----

        /// <summary>
        /// 维持武者禁疗 buff：手持时每帧续满 <see cref="NoRegenAfterSwitchFrames"/>，
        /// 切走后自然倒数 5 秒才消失（芯片那边只续 2 帧，卸下即取消）。
        /// <para>压制逻辑本身在 <see cref="NoRegenPlayer"/>，这里只负责施加。</para>
        /// </summary>
        private void MaintainNoRegenBuff()
        {
            if (HoldingBlade)
            {
                Player.AddBuff(ModContent.BuffType<NoRegen>(), NoRegenAfterSwitchFrames);
            }
        }

        // ---- 攻击回血 ----

        /// <summary>普攻回血：一次挥动最多 1 次（额度由 <see cref="GrantSwingChances"/> 授予）。</summary>
        private void TryMushaHealOnSwing()
        {
            if (!_healChance)
            {
                return;
            }

            _healChance = false;
            HealByMushaRule();
        }

        /// <summary>
        /// 武者回血：按 <see cref="MushaChipPlayer.ComputeMushaHeal"/>（已损 × 4%，至少 1 点）。
        /// <para>生命是客户端权威的：只在本地玩家结算。</para>
        /// </summary>
        private void HealByMushaRule()
        {
            if (Player.whoAmI != Main.myPlayer)
            {
                return;
            }

            Player.Heal(MushaChipPlayer.ComputeMushaHeal(Player));
        }

        /// <summary>
        /// 反击回血：4 连斩<b>每一刀都等效一次普攻回血</b>（每刀 4% 已损）。
        /// <para>与普攻共用 <see cref="MushaChipPlayer.ComputeMushaHeal"/> 的同一套数值。</para>
        /// </summary>
        public void HealFromCounterHit() => HealByMushaRule();

        #endregion
    }
}
