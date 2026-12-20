using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ModLoader;
using ExpansionKele.Content.Audio;
using ExpansionKele.Content.Customs;
using ExpansionKele.Content.Projectiles.MagicProj;
using ExpansionKele.Global;

namespace ExpansionKele.Content.Items.Weapons.Magic
{
    /// <summary>
    /// 重力法杖的 SP 与技能状态机。
    /// <para/>
    /// 规则（与需求逐条对应）：
    /// <list type="bullet">
    /// <item>SP 上限 20，手持武器时每秒 +1。</item>
    /// <item>满 SP 后右键激活，持续 15 秒；激活期间停止充能。</item>
    /// <item>激活期间攻击伤害 ×1.75，攻速 ×1.33（攻速在物品侧实现）。</item>
    /// <item>激活期间左键改为扇形齐射：扫描鼠标方向 ±60°、600px 内的敌人。</item>
    /// <item>打数 3；扇形内只要有 <c>noGravity</c> 目标就变 5。</item>
    /// <item>目标不足打数时，空缺席位按 40% 概率分摊给已有目标（同 TE 的打单补偿）。</item>
    /// </list>
    /// </summary>
    public class GravityStaffPlayer : AutoSyncPlayer
    {
        /// <summary>技能阶段：冲刺 → 15 秒强化。</summary>
        public enum SkillPhase
        {
            Idle,
            DashOut,
            Buffered
        }

        /// <summary>SP 上限。</summary>
        public const int SpMax = 20;

        /// <summary>技能持续时间（帧）。</summary>
        public const int SkillDuration = 15 * 60;

        /// <summary>技能期间伤害倍率。</summary>
        public const float SkillDamageBonus = 1.6f;

        /// <summary>技能期间攻速倍率（物品 UseSpeedMultiplier 用）。</summary>
        public const float SkillUseSpeed = 1.3f;

        /// <summary>扫描半径（px）。</summary>
        public const float ScanRadius = 600f;

        /// <summary>扫描扇形总角度 120°，半角 60°。</summary>
        public const float ScanHalfAngle = MathHelper.Pi / 3f;

        /// <summary>齐射的初始方向覆盖的总角度。</summary>
        public const float SkillSpread = MathHelper.TwoPi / 3f;

        /// <summary>发射点距玩家中心（沿鼠标方向）。</summary>
        public const float SpawnDistance = 80f;

        /// <summary>基础打数。</summary>
        public const int BaseShots = 3;

        /// <summary>扇形内存在 noGravity 目标时追加的打数。</summary>
        public const int ExtraShots = 2;

        /// <summary>目标不足时，每个空缺席位分摊到已有目标的概率。</summary>
        public const float MissingSlotChance = 0.4f;

        /// <summary>冲刺帧数（1 秒）。</summary>
        public const int DashFrames = 60;

        /// <summary>冲刺距离（px）。速度由 <see cref="DashPlayer"/> 按距离反推。</summary>
        public const float DashDistancePx = 720f;

        /// <summary>扫掠走廊半径（冲刺方向左右各）。</summary>
        public const float SweepHalfWidth = 240f;

        /// <summary>每帧沿冲刺方向覆盖的步长（≈ 冲刺距离 / 帧数）。</summary>
        public const float SweepStep = DashDistancePx / DashFrames;

        /// <summary>扫掠浮空的基础时长（5 秒）。</summary>
        public const int FloatBaseFrames = 5 * 60;

        /// <summary>目标本身就是 noGravity 时的浮空时长（7.5 秒）。</summary>
        public const int FloatAerialFrames = 7 * 60 + 30;

        /// <summary>手持时翅膀时间消耗的减免比例。</summary>
        public const float WingTimeCostReduction = 0.5f;

        /// <summary>冲刺扫掠施加的失重时长（秒）。</summary>
        public const float WeightlessSeconds = 15f;

        /// <summary>当前 SP（0 ~ <see cref="SpMax"/>）。只在本地玩家维护。</summary>
        public float Sp;

        /// <summary>技能剩余帧数。只在本地玩家维护。</summary>
        public int SkillTimeLeft;

        /// <summary>技能是否生效。同步给其他端，用于充能条转黄等表现。</summary>
        [Sync]
        public bool SkillActive;

        private int _spTick;
        private Vector2 _returnCenter;

        /// <summary>上一帧的 <see cref="Player.wingTime"/>，用于算出本帧实际被扣掉的翅膀时间。</summary>
        private float _lastWingTime;

        /// <summary>当前技能阶段。</summary>
        public SkillPhase Phase { get; private set; } = SkillPhase.Idle;

        /// <summary>冲刺与折返期间不能射击。</summary>
        public bool CanFire => Phase == SkillPhase.Idle || Phase == SkillPhase.Buffered;

        /// <summary>玩家当前是否手持重力法杖。</summary>
        public bool HoldingStaff => Player.HeldItem.type == ModContent.ItemType<GravityStaff>();

        public override void PostUpdate()
        {
            // SP 与技能计时只由本地玩家推进；远端只吃 SkillActive 的同步值。
            if (Player.whoAmI != Main.myPlayer)
            {
                return;
            }

            switch (Phase)
            {
                case SkillPhase.Idle:
                    HandleRightClick();
                    ChargeSp();
                    break;
                case SkillPhase.DashOut:
                    UpdateDashOut();
                    break;
                case SkillPhase.Buffered:
                    UpdateBuffered();
                    break;
            }

            ReduceWingTimeCost();
        }

        /// <summary>
        /// 手持时翅膀消耗减半。
        /// <para/>
        /// 原版在 <see cref="Player.WingMovement"/> 里直接 <c>wingTime -= 1f</c>
        /// （<c>Player.cs:18538-18540</c>，悬停上浮时是 <c>-2f</c>，<c>:18406</c>），
        /// 调用点 <c>:22328</c> 早于 <c>PlayerLoader.PostUpdate</c>（<c>:23481</c>）；
        /// TML 没有能改消耗量的 hook（<c>VerticalWingSpeeds</c> 只改垂直速度），
        /// 所以只能在这里把本帧已经扣掉的量补回一半。
        /// </summary>
        private void ReduceWingTimeCost()
        {
            float consumed = _lastWingTime - Player.wingTime;

            // consumed 为负说明本帧是「重置回满」（落地 / 珠光宝气蚌），不该补。
            if (HoldingStaff && consumed > 0f)
            {
                Player.wingTime += consumed * WingTimeCostReduction;
            }

            _lastWingTime = Player.wingTime;
        }

        /// <summary>技能期间只让本武器吃到伤害加成。</summary>
        public override void ModifyWeaponDamage(Item item, ref StatModifier damage)
        {
            if (item.type == ModContent.ItemType<GravityStaff>() && SkillTimeLeft > 0)
            {
                damage *= SkillDamageBonus;
            }
        }

        /// <summary>手持时每秒 +1 SP。</summary>
        private void ChargeSp()
        {
            if (!HoldingStaff || Sp >= SpMax)
            {
                return;
            }

            _spTick++;
            if (_spTick >= 60)
            {
                _spTick = 0;
                Sp = Math.Min(SpMax, Sp + 1f);
            }
        }

        /// <summary>
        /// 右键激活。刻意不走 <c>Item.AltFunctionUse</c>：那会强制带出一次使用动画。
        /// </summary>
        private void HandleRightClick()
        {
            if (Sp < SpMax || !HoldingStaff)
            {
                return;
            }

            // 鼠标在 UI 上、或本帧右键已被方块 / 智能交互吃掉时不生效。
            if (Player.mouseInterface || Player.tileInteractionHappened || Main.SmartInteractShowingGenuine)
            {
                return;
            }

            if (!PlayerInput.Triggers.JustPressed.MouseRight)
            {
                return;
            }

            Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(new Vector2(Player.direction, 0f));

            DashPlayer.DashSettings settings = DashPlayer.DashSettings.CreateDefault();
            settings.WindupFrames = 0;
            settings.DashFrames = DashFrames;
            settings.DistancePx = DashDistancePx;
            settings.MinSpeedRatio = 0.24f;
            settings.SteerToMouse = false;
            settings.Invincible = true;
            settings.DrawAfterimage = true;
            settings.IgnoreCollision = true;
            settings.EndSpeedKeep = 1f;

            if (!DashPlayer.Get(Player).TryStart(settings, aim))
            {
                return;
            }

            Sp = 0;
            _spTick = 0;
            _returnCenter = Player.Center;
            Phase = SkillPhase.DashOut;
            SkillActive = true;
            SoundEngine.PlaySound(ExpansionKeleSounds.GravityDash, Player.Center);
        }

        /// <summary>去程：扫掠周围敌人并施加浮空；冲刺结束则直接回到起点。</summary>
        private void UpdateDashOut()
        {
            DashPlayer dash = DashPlayer.Get(Player);

            if (dash.IsDashing)
            {
                SweepAndFloat();
                return;
            }

            // 冲刺结束：直接回起点，开始 15 秒强化。
            Player.Center = _returnCenter;
            Player.velocity = Vector2.Zero;
            Player.fallStart = (int)(Player.position.Y / 16f);

            SkillTimeLeft = SkillDuration;
            Phase = SkillPhase.Buffered;
            SoundEngine.PlaySound(ExpansionKeleSounds.GravityDashBack, Player.Center);
        }

        /// <summary>折返结束后的 15 秒强化阶段。</summary>
        private void UpdateBuffered()
        {
            if (SkillTimeLeft > 0)
            {
                SkillTimeLeft--;
            }

            if (SkillTimeLeft <= 0)
            {
                SkillTimeLeft = 0;
                SkillActive = false;
                Phase = SkillPhase.Idle;
            }
        }

        /// <summary>
        /// 去程扫掠：沿冲刺方向的一条走廊，左右各 <see cref="SweepHalfWidth"/>。
        /// 用「上一帧中心 → 本帧中心」的线段做胶囊判定，保证帧之间没有缝隙。
        /// </summary>
        private void SweepAndFloat()
        {
            DashPlayer dash = DashPlayer.Get(Player);
            Vector2 fallback = new Vector2(Player.direction == 0 ? 1f : Player.direction, 0f);
            Vector2 forward = dash.Direction.SafeNormalize(fallback);

            Vector2 previous = Player.Center - forward * SweepStep;
            float halfWidthSq = SweepHalfWidth * SweepHalfWidth;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || !npc.CanBeChasedBy())
                {
                    continue;
                }

                if (DistanceToSegmentSq(npc.Center, previous, Player.Center) > halfWidthSq)
                {
                    continue;
                }

                // 先失重再浮空：浮空时长按重量换算，顺序反了就拿不到减免。
                WeightlessGlobalNPC.ApplySeconds(npc, WeightlessSeconds);
                FloatingGlobalNPC.Apply(npc, FloatBaseFrames, FloatAerialFrames);
            }
        }

        /// <summary>点到线段的最近距离平方。</summary>
        private static float DistanceToSegmentSq(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 segment = end - start;
            float lengthSq = segment.LengthSquared();
            if (lengthSq <= 0.0001f)
            {
                return Vector2.DistanceSquared(point, start);
            }

            float t = Math.Clamp(Vector2.Dot(point - start, segment) / lengthSq, 0f, 1f);
            Vector2 closest = start + segment * t;
            return Vector2.DistanceSquared(point, closest);
        }

        /// <summary>
        /// 技能齐射：扫描扇形目标 → 决定打数 → 打单补偿 → 在 120° 内均分发射。
        /// </summary>
        public void FireSkillVolley(Player player, Item item, int damage, float knockback)
        {
            Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(new Vector2(player.direction, 0f));

            List<NPC> targets = FindTargets(player, aim, out bool hasNoGravity);
            int shotCount = hasNoGravity ? BaseShots + ExtraShots : BaseShots;

            // 每个目标先给一发；空缺席位按概率补发到已有目标。
            // 弹幕数量因此不固定：目标越少，实际发射数越少。
            List<int> assigned = new List<int>(shotCount);
            foreach (NPC target in targets)
            {
                assigned.Add(target.whoAmI);
            }
            for (int i = targets.Count; i < shotCount; i++)
            {
                if (targets.Count > 0 && Main.rand.NextFloat() < MissingSlotChance)
                {
                    assigned.Add(targets[Main.rand.Next(targets.Count)].whoAmI);
                }
            }

            if (assigned.Count == 0)
            {
                // 没有目标也至少发一发，朝鼠标方向直飞（飞行中仍会重寻）。
                assigned.Add(-1);
            }

            Vector2 spawn = player.MountedCenter + aim * SpawnDistance;
            int boltType = ModContent.ProjectileType<GravityStaffSkillBolt>();

            for (int i = 0; i < assigned.Count; i++)
            {
                // 以鼠标方向为中心，在 120° 内按实际弹幕数均匀散开。
                float offset = -SkillSpread / 2f + SkillSpread * (i + 0.5f) / assigned.Count;
                Vector2 dir = aim.RotatedBy(offset);

                Projectile.NewProjectile(
                    player.GetSource_ItemUse(item),
                    spawn,
                    dir * item.shootSpeed,
                    boltType,
                    damage,
                    knockback,
                    player.whoAmI,
                    assigned[i]);
            }
        }

        /// <summary>
        /// 扫描鼠标方向 ±60°、600px 内的敌人，按距离从近到远取至多 5 个；
        /// 同时报告扇形内是否存在 noGravity 目标。
        /// </summary>
        private static List<NPC> FindTargets(Player player, Vector2 aim, out bool hasNoGravity)
        {
            hasNoGravity = false;

            List<NPC> result = new List<NPC>();
            float cosHalfAngle = (float)Math.Cos(ScanHalfAngle);

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || !npc.CanBeChasedBy())
                {
                    continue;
                }

                Vector2 toNpc = npc.Center - player.Center;
                if (toNpc.LengthSquared() > ScanRadius * ScanRadius)
                {
                    continue;
                }
                if (Vector2.Dot(toNpc.SafeNormalize(Vector2.UnitX), aim) < cosHalfAngle)
                {
                    continue;
                }

                result.Add(npc);
                if (npc.noGravity)
                {
                    hasNoGravity = true;
                }
            }

            result.Sort((a, b) =>
                Vector2.DistanceSquared(a.Center, player.Center)
                    .CompareTo(Vector2.DistanceSquared(b.Center, player.Center)));

            int cap = BaseShots + ExtraShots;
            if (result.Count > cap)
            {
                result.RemoveRange(cap, result.Count - cap);
            }

            return result;
        }
    }
}
