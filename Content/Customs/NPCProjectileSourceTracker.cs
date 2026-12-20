using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace ExpansionKele.Content.Customs
{
    /// <summary>
    /// 追踪弹幕的发射 NPC，用于「被弹幕打中时反查是谁打的」。
    /// <para>
    /// 原理：TML 在 <c>Projectile.OnSpawn</c> 时把 <see cref="IEntitySource"/> 交出来。
    /// 原版 <c>NPC.cs</c> 里 182 处 <c>Projectile.NewProjectile</c> 都被 patch 补上了
    /// <c>GetSpawnSource_ForProjectile()</c>（<c>NPC.cs:74004</c> → <c>GetSource_FromAI()</c>），
    /// 所以原版 Boss 弹幕普遍带 <see cref="EntitySource_Parent"/>，父实体就是发射它的 NPC。
    /// </para>
    /// <para>
    /// 参考实现：RhodesArchive 的 <c>ProjectileSourceTracker</c>（本模组额外加了一层父弹幕追溯）。
    /// </para>
    /// <para>
    /// 二次弹幕（弹幕再发弹幕）的父实体是 <see cref="Projectile"/>，直接查不到 NPC，
    /// 因此额外记录「子弹幕 → 父弹幕」，最多向上追 <see cref="MaxParentDepth"/> 层。
    /// </para>
    /// </summary>
    public class NPCProjectileSourceTracker : GlobalProjectile
    {
        /// <summary>最多向上追溯的父弹幕层数。</summary>
        private const int MaxParentDepth = 2;

        /// <summary>弹幕 whoAmI → 发射它的 NPC。</summary>
        private static readonly Dictionary<int, NPC> NPCSourceMap = new();

        /// <summary>弹幕 whoAmI → 发射它的父弹幕（同时记 type 用于校验槽位复用）。</summary>
        private static readonly Dictionary<int, (int WhoAmI, int Type)> ParentMap = new();

        public override void OnSpawn(Projectile projectile, IEntitySource source)
        {
            // 槽位复用：先清掉上一个占用该 whoAmI 的弹幕留下的记录。
            NPCSourceMap.Remove(projectile.whoAmI);
            ParentMap.Remove(projectile.whoAmI);

            if (source is not EntitySource_Parent parent)
            {
                return;
            }

            if (parent.Entity is NPC npc && npc.active)
            {
                NPCSourceMap[projectile.whoAmI] = npc;
            }
            else if (parent.Entity is Projectile parentProj)
            {
                ParentMap[projectile.whoAmI] = (parentProj.whoAmI, parentProj.type);
            }
        }

        public override void OnKill(Projectile projectile, int timeLeft)
        {
            NPCSourceMap.Remove(projectile.whoAmI);
            ParentMap.Remove(projectile.whoAmI);
        }

        /// <summary>尝试获取发射指定弹幕的 NPC（自身直接源优先，否则向上追溯父弹幕）。</summary>
        /// <returns>找到存活 NPC 时返回 <see langword="true"/>。</returns>
        public static bool TryGetSourceNPC(Projectile projectile, out NPC npc)
        {
            npc = null;

            if (projectile is null)
            {
                return false;
            }

            Projectile current = projectile;

            for (int depth = 0; depth <= MaxParentDepth; depth++)
            {
                if (NPCSourceMap.TryGetValue(current.whoAmI, out NPC found))
                {
                    if (found is not null && found.active)
                    {
                        npc = found;
                        return true;
                    }

                    // 源 NPC 已失效，清理记录。
                    NPCSourceMap.Remove(current.whoAmI);
                }

                if (!TryGetParentProjectile(current, out Projectile parent))
                {
                    break;
                }

                current = parent;
            }

            return false;
        }

        /// <summary>伤害是否「有来源」：NPC 直伤、弹幕、或 PvP 玩家。</summary>
        public static bool HasSource(PlayerDeathReason source)
            => source.SourceNPCIndex >= 0
                || source.SourceProjectileLocalIndex >= 0
                || source.SourcePlayerIndex >= 0;

        /// <summary>
        /// 把伤害来源解析成 NPC。
        /// <para>NPC 直伤直接取 <c>SourceNPCIndex</c>；弹幕则通过本类反查发射者 ——
        /// 原版 Boss 弹幕大多带 <c>EntitySource_FromAI</c> 父源，可以追到。</para>
        /// </summary>
        /// <returns>无法确定来源时返回 <see langword="null"/>。</returns>
        public static NPC ResolveNPC(PlayerDeathReason source)
        {
            int npcIndex = source.SourceNPCIndex;
            if (npcIndex >= 0 && npcIndex < Main.maxNPCs && Main.npc[npcIndex].active)
            {
                return Main.npc[npcIndex];
            }

            int projIndex = source.SourceProjectileLocalIndex;
            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
            {
                Projectile proj = Main.projectile[projIndex];
                if (proj.active && TryGetSourceNPC(proj, out NPC npc))
                {
                    return npc;
                }
            }

            return null;
        }

        /// <summary>
        /// 取父弹幕；弹幕 id 会跨客户端不一致且槽位会复用，
        /// 因此用 (whoAmI, type) 双校验：type 不符就视为原弹幕已被顶替。
        /// </summary>
        private static bool TryGetParentProjectile(Projectile child, out Projectile parent)
        {
            parent = null;

            if (!ParentMap.TryGetValue(child.whoAmI, out var record))
            {
                return false;
            }

            if (record.WhoAmI < 0 || record.WhoAmI >= Main.maxProjectiles)
            {
                ParentMap.Remove(child.whoAmI);
                return false;
            }

            Projectile candidate = Main.projectile[record.WhoAmI];
            if (!candidate.active || candidate.type != record.Type)
            {
                ParentMap.Remove(child.whoAmI);
                return false;
            }

            parent = candidate;
            return true;
        }
    }
}
