using System;
using System.IO;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using ExpansionKele.Content.Customs;

namespace ExpansionKele.Global
{
    /// <summary>
    /// 「失重」状态：让目标的重量等级整体下降 <see cref="WeightReduction"/> 级，
    /// 从而延长所有依赖 <see cref="Content.Customs.NPCWeight"/> 的效果（例如浮空）。
    /// <para/>
    /// 为什么不做成 <see cref="ModBuff"/>：这里只需要一个可查询的标记，不需要图标与本地化；
    /// 做成 <see cref="GlobalNPC"/> 还能绕开 <see cref="NPC.buffImmune"/> ——
    /// 原版有大量敌人免疫了绝大多数减益，做成 buff 会静默失效。
    /// </summary>
    public class WeightlessGlobalNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        /// <summary>失重带来的重量等级减免。</summary>
        public const int WeightReduction = 1;

        /// <summary>永久失重的哨兵值。</summary>
        public const int Permanent = int.MaxValue;

        /// <summary>剩余失重帧数，&gt; 0 即处于失重。</summary>
        public int weightlessTimeRemaining;

        /// <summary>当前是否处于失重。</summary>
        public bool IsWeightless => weightlessTimeRemaining > 0;

        /// <summary>取指定 NPC 的失重组件。</summary>
        public static WeightlessGlobalNPC Get(NPC npc) => npc.GetGlobalNPC<WeightlessGlobalNPC>();

        /// <summary>
        /// 施加（或刷新）失重。已有失重时取剩余时长与本次时长的较大值，
        /// 语义与 buff 的重复施加一致。
        /// <para/>
        /// 蠕虫类（<see cref="NPC.realLife"/> 指向头部）会<b>整条链一起施加</b>：
        /// 浮空时长按头部重量换算，只给被扫中的体节失重的话，减免拿不到。
        /// </summary>
        /// <param name="npc">目标 NPC。</param>
        /// <param name="frames">持续帧数；传 <see cref="Permanent"/> 表示永久。</param>
        /// <returns>是否成功施加。</returns>
        public static bool Apply(NPC npc, int frames)
        {
            if (npc == null || frames <= 0 || !CanAffect(npc))
            {
                return false;
            }

            int headIndex = WormChain.GetHeadIndex(npc);
            if (headIndex < 0)
            {
                return ApplyTo(npc, frames);
            }

            bool applied = ApplyTo(Main.npc[headIndex], frames);
            applied |= WormChain.ForEachBody(headIndex, body => ApplyTo(body, frames));
            return applied;
        }

        /// <summary>对单个 NPC 施加失重。</summary>
        private static bool ApplyTo(NPC target, int frames)
        {
            if (frames <= 0 || !CanAffect(target))
            {
                return false;
            }

            WeightlessGlobalNPC state = Get(target);
            state.weightlessTimeRemaining = Math.Max(state.weightlessTimeRemaining, frames);
            SyncIfAuthoritative(target);
            return true;
        }

        /// <summary>按秒施加失重（内部按 60 帧/秒换算）。</summary>
        public static bool ApplySeconds(NPC npc, float seconds)
            => Apply(npc, (int)MathF.Round(seconds * 60f));

        /// <summary>施加永久失重，直到 <see cref="Release"/>。</summary>
        public static bool ApplyPermanent(NPC npc) => Apply(npc, Permanent);

        /// <summary>立即解除失重。</summary>
        public static void Release(NPC npc)
        {
            if (npc == null)
            {
                return;
            }

            WeightlessGlobalNPC state = Get(npc);
            if (!state.IsWeightless)
            {
                return;
            }

            state.weightlessTimeRemaining = 0;
            SyncIfAuthoritative(npc);
        }

        /// <summary>
        /// 用 <see cref="PostAI"/> 而不是 <see cref="PreAI"/> 倒计时：
        /// <c>NPCLoader.NPCAI</c> 里 <c>PostAI</c> 在 <c>PreAI</c> 的 if 之外（<c>NPCLoader.cs:291-306</c>），
        /// 所以浮空期间（<see cref="FloatingGlobalNPC.PreAI"/> 返回 false）失重仍会正常倒计时。
        /// </summary>
        public override void PostAI(NPC npc)
        {
            if (weightlessTimeRemaining <= 0 || weightlessTimeRemaining == Permanent)
            {
                return;
            }

            weightlessTimeRemaining--;
        }

        /// <summary>
        /// NPC 槽位是复用的，<see cref="GlobalNPC"/> 实例归同一槽位所有、字段不会自动清零。
        /// 不清这一下，新生成的敌人会继承上一个占位敌人的失重。
        /// </summary>
        public override void OnSpawn(NPC npc, IEntitySource source)
        {
            weightlessTimeRemaining = 0;
        }

        public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
        {
            binaryWriter.Write(weightlessTimeRemaining);
        }

        public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
        {
            weightlessTimeRemaining = binaryReader.ReadInt32();
        }

        /// <summary>只对敌对、存活、非城镇 / 无敌目标生效；Boss 同样可以失重。</summary>
        private static bool CanAffect(NPC npc)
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
