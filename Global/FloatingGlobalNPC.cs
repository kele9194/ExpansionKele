using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using ExpansionKele.Content.Customs;

namespace ExpansionKele.Global
{
    /// <summary>
    /// 「浮空」状态：让敌人停在原地、停用自身 AI，按帧倒计时，到期自动恢复。
    /// <para/>
    /// 为什么不做成 buff：<c>BuffLoader.Update</c> 在 <c>NPC.AI()</c> 之前执行
    /// （<c>NPC.cs:73740</c> 的 <c>UpdateNPC_BuffSetFlags</c> 对比 <c>:73783</c> 的 <c>AI()</c>），
    /// buff 里写 <c>velocity</c> / <c>noGravity</c> 会被同一帧的 AI 覆盖；
    /// 而「停用 AI」只能靠 <see cref="PreAI"/> 返回 false（<c>NPCLoader.NPCAI</c>，<c>NPCLoader.cs:293</c>），
    /// buff 没有等价能力。
    /// </summary>
    public class FloatingGlobalNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        /// <summary>重量严格大于该等级（即 4 级及以上，面积 ≥ 6720）时，浮空时长减半。</summary>
        public const int HeavyWeightLevel = 3;

        /// <summary>超重敌人的时长系数。</summary>
        public const float HeavyDurationMultiplier = 0.5f;

        /// <summary>剩余浮空帧数，&gt; 0 即处于浮空。</summary>
        public int floatTimeRemaining;

        /// <summary>
        /// 浮空前 <see cref="NPC.noGravity"/> 的原值，到期时恢复用。
        /// 浮空期间重复施加不得改写 —— 那时 <c>noGravity</c> 已经被本组件改成 true。
        /// </summary>
        private bool _savedNoGravity;

        /// <summary>当前是否处于浮空。</summary>
        public bool IsFloating => floatTimeRemaining > 0;

        /// <summary>取指定 NPC 的浮空组件。</summary>
        public static FloatingGlobalNPC Get(NPC npc) => npc.GetGlobalNPC<FloatingGlobalNPC>();

        /// <summary>
        /// 按重量换算实际浮空时长：重量严格大于 <see cref="HeavyWeightLevel"/> 级时
        /// 乘 <see cref="HeavyDurationMultiplier"/>（向下取整）。
        /// </summary>
        public static int GetEffectiveDuration(NPC npc, int frames)
        {
            if (frames <= 0)
            {
                return 0;
            }
            if (NPCWeight.IsHeavierThan(npc, HeavyWeightLevel))
            {
                return (int)(frames * HeavyDurationMultiplier);
            }
            return frames;
        }

        /// <summary>
        /// 给 NPC 施加（或刷新）浮空。已有浮空时取剩余时长与本次时长的较大值，
        /// 语义与 buff 的重复施加一致。
        /// </summary>
        /// <param name="npc">目标 NPC。</param>
        /// <param name="frames">请求的浮空帧数；超重目标会在此处被减半。</param>
        /// <returns>是否成功施加；目标不可浮空或换算后时长为 0 时返回 false。</returns>
        public static bool Apply(NPC npc, int frames)
        {
            return Apply(npc, frames, frames);
        }

        /// <summary>
        /// 施加浮空；若目标在<b>进入浮空前</b>本来就是 <see cref="NPC.noGravity"/>，
        /// 使用 <paramref name="aerialFrames"/>，否则用 <paramref name="groundFrames"/>。
        /// 这样每帧刷新时不会把已经浮空的普通敌人误判成飞行单位。
        /// <para/>
        /// 蠕虫类（<see cref="NPC.realLife"/> 指向头部）会<b>整条链一起施加</b>：
        /// 扫掠走廊只会命中其中的几节，若剩下的体节没被冻住，它们会把冻住的那几节拖出形状。
        /// 时长统一按<b>头部</b>换算（头部通常是 boss、重量更高），保证各节同进同出。
        /// </summary>
        public static bool Apply(NPC npc, int groundFrames, int aerialFrames)
        {
            if (npc == null || !CanFloat(npc))
            {
                return false;
            }

            int headIndex = WormChain.GetHeadIndex(npc);

            NPC reference = npc;
            if (headIndex >= 0 && CanFloat(Main.npc[headIndex]))
            {
                reference = Main.npc[headIndex];
            }

            int duration = ComputeDuration(reference, groundFrames, aerialFrames);
            if (duration <= 0)
            {
                return false;
            }

            if (headIndex < 0)
            {
                return ApplyTo(npc, duration);
            }

            bool applied = ApplyTo(Main.npc[headIndex], duration);
            applied |= ApplyChain(headIndex, duration);
            return applied;
        }

        /// <summary>
        /// 按<b>施加前</b>的 <see cref="NPC.noGravity"/> 选时长基准，再交给重量换算。
        /// </summary>
        private static int ComputeDuration(NPC reference, int groundFrames, int aerialFrames)
        {
            FloatingGlobalNPC state = Get(reference);
            bool originallyAerial = state.IsFloating ? state._savedNoGravity : reference.noGravity;
            int frames = originallyAerial ? aerialFrames : groundFrames;
            return GetEffectiveDuration(reference, frames);
        }

        /// <summary>
        /// 对单个 NPC 施加浮空，已浮空时取剩余时长与本次时长的较大值。
        /// </summary>
        private static bool ApplyTo(NPC target, int duration)
        {
            if (duration <= 0 || !CanFloat(target))
            {
                return false;
            }

            FloatingGlobalNPC state = Get(target);
            if (!state.IsFloating)
            {
                state._savedNoGravity = target.noGravity;
            }

            state.floatTimeRemaining = Math.Max(state.floatTimeRemaining, duration);

            // 立刻生效，不等下一帧的 PreAI，避免施放当帧敌人还动一下。
            target.velocity = Vector2.Zero;
            target.noGravity = true;

            SyncIfAuthoritative(target);
            return true;
        }

        /// <summary>
        /// 把同一条蠕虫链的所有体节一起施加浮空（不含 <paramref name="headIndex"/> 本身）。
        /// </summary>
        private static bool ApplyChain(int headIndex, int duration)
        {
            return WormChain.ForEachBody(headIndex, body => ApplyTo(body, duration));
        }

        /// <summary>按秒施加浮空（内部按 60 帧/秒换算）。</summary>
        public static bool ApplySeconds(NPC npc, float seconds)
        {
            return Apply(npc, (int)MathF.Round(seconds * 60f));
        }

        /// <summary>立即解除浮空并恢复重力原值。</summary>
        public static void Release(NPC npc)
        {
            if (npc == null)
            {
                return;
            }

            FloatingGlobalNPC state = Get(npc);
            if (!state.IsFloating)
            {
                return;
            }

            state.floatTimeRemaining = 0;
            npc.noGravity = state._savedNoGravity;
            SyncIfAuthoritative(npc);
        }

        /// <summary>
        /// 浮空期间每帧拦截 AI：清速度、锁重力，然后返回 false 让 <c>VanillaAI</c> / <c>ModNPC.AI</c> 整体跳过。
        /// <c>PostAI</c> 仍会执行，但 <c>velocity</c> 已被清零，位置不会移动。
        /// </summary>
        public override bool PreAI(NPC npc)
        {
            if (floatTimeRemaining <= 0)
            {
                return true;
            }

            // 每帧重写：受击击退、其他 AI / 系统都可能改速度。
            npc.velocity = Vector2.Zero;
            npc.noGravity = true;

            floatTimeRemaining--;

            if (floatTimeRemaining <= 0)
            {
                npc.noGravity = _savedNoGravity;

                // 本帧仍不跑 AI，下一帧起恢复正常，避免刚恢复就被 AI 拉走。
                if (Main.netMode == NetmodeID.Server)
                {
                    npc.netUpdate = true;
                }
            }

            return false;
        }

        /// <summary>
        /// NPC 槽位是复用的（<c>Main.npc</c> 长度固定，死亡只是 <c>active = false</c>），
        /// 而本组件的实例归槽位所有，字段不会随死亡清零。不复位的话，
        /// 新生成的敌人会继承上一个占位敌人剩余的浮空帧数 —— 刚刷出来就静止几秒；
        /// <c>_savedNoGravity</c> 残留还会让浮空结束后把重力恢复成错误的值。
        /// </summary>
        public override void OnSpawn(NPC npc, IEntitySource source)
        {
            floatTimeRemaining = 0;
            _savedNoGravity = false;
        }

        public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
        {
            binaryWriter.Write(floatTimeRemaining);
            bitWriter.WriteBit(_savedNoGravity);
        }

        public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
        {
            floatTimeRemaining = binaryReader.ReadInt32();
            _savedNoGravity = bitReader.ReadBit();
        }

        /// <summary>
        /// 只对敌对、存活、非城镇 / 无敌目标生效。
        /// 多段体（<c>realLife &gt;= 0</c> 的体节）由 <see cref="Apply(NPC, int, int)"/> 自动整链施加，
        /// 调用方命中任意一节即可。
        /// </summary>
        private static bool CanFloat(NPC npc)
        {
            return npc.active
                && npc.life > 0
                && !npc.friendly
                && !npc.townNPC
                && !npc.immortal;
        }

        /// <summary>仅服务端 / 单人时触发同步，客户端单方面改状态没有意义。</summary>
        private static void SyncIfAuthoritative(NPC npc)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                npc.netUpdate = true;
            }
        }
    }
}
