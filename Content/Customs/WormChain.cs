using System;
using Terraria;

namespace ExpansionKele.Content.Customs
{
    /// <summary>
    /// 蠕虫（多段体）链的公共查询与遍历。
    /// <para/>
    /// 体节的 <see cref="NPC.realLife"/> 指向头部，头自身 <c>realLife == -1</c>。
    /// 对整链施加状态（浮空 / 失重）时必须覆盖全部体节 ——
    /// 只冻结其中几节，剩下的会把冻住的那截拖出形状。
    /// </summary>
    public static class WormChain
    {
        /// <summary>
        /// 取所属链的头部索引；非体节、索引越界或指向自己时返回 -1。
        /// </summary>
        public static int GetHeadIndex(NPC npc)
        {
            int headIndex = npc.realLife;
            return headIndex >= 0 && headIndex < Main.npc.Length && headIndex != npc.whoAmI
                ? headIndex
                : -1;
        }

        /// <summary>
        /// 对同一条链的所有活跃体节执行 <paramref name="action"/>（不含头部本身）。
        /// </summary>
        /// <returns>至少有一节执行成功时返回 true。</returns>
        public static bool ForEachBody(int headIndex, Func<NPC, bool> action)
        {
            bool any = false;
            for (int i = 0; i < Main.npc.Length; i++)
            {
                NPC body = Main.npc[i];
                if (!body.active || body.whoAmI == headIndex || body.realLife != headIndex)
                {
                    continue;
                }

                any |= action(body);
            }

            return any;
        }
    }
}
