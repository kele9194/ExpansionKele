using System;
using Terraria;
using ExpansionKele.Global;

namespace ExpansionKele.Content.Customs
{
    /// <summary>
    /// 敌人「重量」分档，唯一依据是碰撞箱面积（<see cref="NPC.width"/> × <see cref="NPC.height"/>）。
    /// <para/>
    /// 基准：<b>玩家站立碰撞箱</b> 20 × 42 = 840 记为 <b>1 级</b>；面积每翻一倍升一级，最低 0 级、上限 6 级。
    /// 区间一律左闭右开：<c>[下界(level), 下界(level + 1))</c>，
    /// 所以 840 恰好是 1 级，1679 仍是 1 级，1680 才升到 2 级。
    /// <para/>
    /// <b>Boss 额外 +1 级</b>：只作用于 <see cref="GetLevel(NPC)"/> 这条「实战重量」入口；
    /// <see cref="GetLevel(int)"/> 仍是纯面积换算，两者对 Boss 会差一级。
    /// <para/>
    /// <b>失重额外 -1 级</b>：同样只作用于 <see cref="GetLevel(NPC)"/>，见 <see cref="WeightlessGlobalNPC"/>。
    /// <para/>
    /// 这里只做「面积 → 等级」的纯换算，不含任何玩法逻辑；
    /// 「重量 ≥ 阈值时浮空时长减半」之类的分支由调用方用 <see cref="IsAtLeast"/> 自行判断。
    /// </summary>
    public static class NPCWeight
    {
        /// <summary>
        /// 1 级重量对应的基准面积 = 玩家站立碰撞箱 20 × 42 = 840（<see cref="Player.defaultWidth"/> × <see cref="Player.defaultHeight"/>）。
        /// 玩家自身即 1 级的下界，比玩家瘦小的敌人一律 0 级。
        /// </summary>
        public const int BaseArea = 20 * 42;

        /// <summary>最低重量等级。</summary>
        public const int MinLevel = 0;

        /// <summary>最高重量等级。</summary>
        public const int MaxLevel = 6;

        /// <summary>Boss 在面积换算结果上的额外重量等级。</summary>
        public const int BossLevelBonus = 1;

        /// <summary>
        /// 各等级的面积下界，下标即等级：0 / 840 / 1680 / 3360 / 6720 / 13440 / 26880。
        /// 高于 6 级下界的面积一律按 6 级处理。
        /// </summary>
        private static readonly int[] _areaLowerBounds = BuildLowerBounds();

        /// <summary>
        /// 生成各等级面积下界。<c>level = 0</c> 单独取 0，
        /// 之后每级 = 基准面积 << (level - 1)，即逐级 ×2。
        /// </summary>
        private static int[] BuildLowerBounds()
        {
            int[] bounds = new int[MaxLevel + 1];
            bounds[MinLevel] = 0;
            for (int level = 1; level <= MaxLevel; level++)
            {
                bounds[level] = BaseArea << (level - 1);
            }
            return bounds;
        }

        /// <summary>
        /// 取指定等级的面积下界（左闭）。<paramref name="level"/> 会被夹到
        /// <see cref="MinLevel"/>–<see cref="MaxLevel"/> 之内。
        /// </summary>
        public static int GetAreaLowerBound(int level)
        {
            return _areaLowerBounds[Math.Clamp(level, MinLevel, MaxLevel)];
        }

        /// <summary>取碰撞箱面积（<see cref="NPC.width"/> × <see cref="NPC.height"/>）。</summary>
        public static int GetArea(NPC npc) => GetArea(npc.width, npc.height);

        /// <summary>
        /// 取碰撞箱面积。宽 / 高为非正数时按 1 处理 ——
        /// 蠕虫体节、部分分段 Boss 会写 0 宽高，直接相乘会得到 0 面积。
        /// </summary>
        public static int GetArea(int width, int height)
        {
            return Math.Max(1, width) * Math.Max(1, height);
        }

        /// <summary>
        /// 按碰撞箱面积取「实战重量」等级：面积换算结果再叠加 <see cref="BossLevelBonus"/>（若为 Boss）、
        /// 减去失重减免（若处于失重），最后夹到 <see cref="MinLevel"/>–<see cref="MaxLevel"/>。
        /// </summary>
        public static int GetLevel(NPC npc)
        {
            int level = GetLevel(GetArea(npc));
            if (npc.boss)
            {
                level += BossLevelBonus;
            }
            if (WeightlessGlobalNPC.Get(npc).IsWeightless)
            {
                level -= WeightlessGlobalNPC.WeightReduction;
            }
            return Math.Clamp(level, MinLevel, MaxLevel);
        }

        /// <summary>
        /// 按面积取重量等级，结果恒在 <see cref="MinLevel"/>–<see cref="MaxLevel"/> 之间。
        /// 从高往低查表，命中第一个「面积 ≥ 该级下界」的等级。
        /// </summary>
        public static int GetLevel(int area)
        {
            for (int level = MaxLevel; level > MinLevel; level--)
            {
                if (area >= _areaLowerBounds[level])
                {
                    return level;
                }
            }
            return MinLevel;
        }

        /// <summary>
        /// 该敌人重量是否达到 <paramref name="level"/> 级及以上。
        /// 用于「等效重量大于某值则浮空时间减半」这类分支。
        /// </summary>
        public static bool IsAtLeast(NPC npc, int level) => GetLevel(npc) >= level;

        /// <summary>
        /// 该敌人重量是否严格大于 <paramref name="level"/> 级。
        /// 与 <see cref="IsAtLeast"/> 区分：需求里的「大于某值」按严格大于实现时用这个。
        /// </summary>
        public static bool IsHeavierThan(NPC npc, int level) => GetLevel(npc) > level;
    }
}
