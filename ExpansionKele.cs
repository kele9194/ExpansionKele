using System;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria.UI;
using Terraria.DataStructures;
using Terraria.GameContent.UI;
using Terraria.ModLoader.IO;
using Microsoft.Xna.Framework.Input;
using Terraria.Audio;
using ExpansionKele;
using Terraria;
using ExpansionKele.Content.Projectiles;
using ExpansionKele.Content.Bosses.ShadowOfRevenge;
using ExpansionKele.Content.Customs;
using ExpansionKele.Content.Customs.Commands;
using ExpansionKele.Content.Projectiles.RangedProj;
using ExpansionKele.Content.Projectiles.MeleeProj;
using ExpansionKele.Content.Projectiles.MagicProj;
using ExpansionKele.Content.Projectiles.GenericProj;
using ExpansionKele.Commons;
using ExpansionKele.Content.Bosses.BossKeleNew;
using ExpansionKele.Content.Items.Weapons.Melee;
using ExpansionKele.Content.Items.OtherItem;


namespace ExpansionKele
{
    public class ExpansionKele : Mod
    {
        public static Mod calamity;
        public static ModKeybind StarKeyBind;
        public static ModKeybind TrackingKeyBind { get; private set; } // 正确位置：类成员

        public static ModKeybind AutoAimingKeyBind{ get; private set; }

        /// <summary>按 P 键输出手持物品的使用时间 / 动画时间诊断信息。</summary>
        public static ModKeybind HeldItemStatsKeyBind { get; private set; }

        // 在类成员区域添加

        public static object Content { get; internal set; }
        // public static int[] projectileTypes;

        

        public static Texture2D sniperLaserTexture = ModContent.Request<Texture2D>("ExpansionKele/Content/StarySniper/SniperLaser").Value;

        /// <summary>
        /// 接收本模组的自定义包。所有 ModPacket 都汇聚到这里，靠包内首字节区分业务。
        /// </summary>
        public override void HandlePacket(BinaryReader reader, int whoAmI)
        {
            byte type = reader.ReadByte();

            // 玩家状态自动同步（AutoSyncPlayer）：用独立引导字节，不走下面的业务枚举。
            if (type == AutoSyncPlayer.PacketMagic)
            {
                AutoSyncPlayer.HandlePacket(whoAmI, reader);
                return;
            }

            switch ((DeathOfPlaceSystem.MessageType)type)
            {
                case DeathOfPlaceSystem.MessageType.ToggleRequest:
                    if (Main.netMode == NetmodeID.Server)
                        DeathOfPlaceSystem.OnToggleRequested(whoAmI);
                    break;

                case DeathOfPlaceSystem.MessageType.StateChanged:
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        DeathOfPlaceSystem.OnStateReceived(reader.ReadBoolean());
                    break;
            }
        }

        // 添加物品修改UI的按键绑定



        public override void Load()
        {
            
            if (ModLoader.HasMod("CalamityMod"))
            {
                calamity = ModLoader.GetMod("CalamityMod");
            }
            else
            {
                calamity = null;
            }

            StarKeyBind = KeybindLoader.RegisterKeybind(this, "StarSetBonusBuff", Keys.F);
            sniperLaserTexture = ModContent.Request<Texture2D>("ExpansionKele/Content/StarySniper/SniperLaser").Value;
            TrackingKeyBind = KeybindLoader.RegisterKeybind(this, "TrackingLocator", Keys.Y);
            AutoAimingKeyBind = KeybindLoader.RegisterKeybind(this, "AutoAiming", "MouseRight");
            HeldItemStatsKeyBind = KeybindLoader.RegisterKeybind(this, "HeldItemStats", Keys.P);

            ProjectileClassificationManager.InitializeProjectileClassifications();
            
            // 输出分类统计信息到日志
            Logger.Info($"抛射体分类统计: {ProjectileClassificationManager.GetClassificationStatistics()}");
            
            
            // projectileTypes = new int[]
            // {
            //     ModContent.ProjectileType<AAMissile>(),
            //     ModContent.ProjectileType<ColaProjectile>(),
            //     ModContent.ProjectileType<ColaProjectileLower>(),
            //     //ModContent.ProjectileType<FrostRayProjectile>(),
            //     ModContent.ProjectileType<FullMoonArrowProj>(),
            //     ModContent.ProjectileType<FullMoonEchoProj>(),
            //     ModContent.ProjectileType<FullMoonProjectile>(),
            //     ModContent.ProjectileType<IronCurtainCannonLaser>(),
            //     ModContent.ProjectileType<IronCurtainCannonProjectile>(),
            //     ModContent.ProjectileType<LifePercentageProjectile>(),
            //     ModContent.ProjectileType<MagicBlueProjectile>(),
            //     ModContent.ProjectileType<MagicCyanProjectile>(),
            //     ModContent.ProjectileType<MagicPurpleProjectile>(),
            //     ModContent.ProjectileType<MagicRedProjectile>(),
            //     ModContent.ProjectileType<MagicStarProjectile>(),
            //     ModContent.ProjectileType<NeutronProjectile>(),
            //     //ModContent.ProjectileType<ProtonCannonHoldOut>(),
            //     ModContent.ProjectileType<SharkyBullet>(),
            //     ModContent.ProjectileType<SharkyBulletPlus>(),
            //     //ModContent.ProjectileType<SoulCannonHoldOut>(),
            //     ModContent.ProjectileType<SpectralCurtainCannonProj>(),
            //     ModContent.ProjectileType<StingerProjectile>(),
            //     ModContent.ProjectileType<VortexMainProjectile>()
            //     //以后可以继续完善
            // };
            

            

            base.Load();
            
        }

        public override void Unload()
        {
            base.Unload();
            StarKeyBind = null;
            sniperLaserTexture = null;
            TrackingKeyBind = null;
            AutoAimingKeyBind = null;
            HeldItemStatsKeyBind = null;
            ProjectileHelper.CleanupLockData();
            // 其他卸载逻辑
        }

        // ... existing code ...
        // ... existing code ...
                public override void PostSetupContent()
        {
            var downedShadowOfRevengeBoss = ModContent.GetInstance<DownedShadowOfRevengeBoss>();
            // 注册Boss到BossChecklist (v2.0.0+ 版本)
            if (ModLoader.HasMod("BossChecklist"))
            {
                Mod bossChecklist = ModLoader.GetMod("BossChecklist");
                
                // 注册ShadowOfRevenge Boss
                bossChecklist.Call(
                    "LogBoss",
                    this,
                    "ShadowOfRevenge",
                    9f,
                    (Func<bool>)(() => downedShadowOfRevengeBoss.downedShadowOfRevenge),
                    ModContent.NPCType<ShadowOfRevenge>(),
                    new Dictionary<string, object>() {
                        ["spawnItems"] = ModContent.ItemType<Content.Items.OtherItem.ShadowSilk>(),
                        ["spawnInfo"] = Language.GetText("Mods.ExpansionKele.Bosses.ShadowOfRevenge.ShadowOfRevenge.SpawnCondition")
                        
                    }
                );
                var downedBossKeleNew = ModContent.GetInstance<DownedBossKeleNew>();
                // 注册BossKeleNew
                bossChecklist.Call(
                    "LogBoss",
                    this,
                    "BossKeleNew",
                    18.5f,
                    (Func<bool>)(() =>downedBossKeleNew.downedBossKeleNew),
                    ModContent.NPCType<BossKeleNew>(),
                    new Dictionary<string, object>() {
                        ["spawnItems"] = ModContent.ItemType<Content.Items.OtherItem.LunarKeleNew>(),
                        ["spawnInfo"] = Language.GetText("Mods.ExpansionKele.Bosses.BossKeleNew.BossKeleNew.SpawnCondition")
                            
                    }

                );
            }
            if (ModLoader.TryGetMod("CalamityMod", out Mod calamityMod))
            {
                RegisterExemptProjectiles(calamityMod);
            }
        }
// ... existing code ...
// ... existing code ...
// ... existing code ...

        
        /// <summary>
        /// 根据灾厄模组是否存在计算武器伤害
        /// 规则：
        /// 1. 没有灾厄模组：使用 nonCalamityDamage
        /// 2. 有灾厄模组：
        ///    a. 如果 calamityDamage 不是默认值(0)：使用 calamityDamage
        ///    b. 如果 calamityDamage 是默认值：使用 nonCalamityDamage * calamityMultiplier
        /// </summary>
        /// <param name="nonCalamityDamage">无灾厄模组时的武器伤害</param>
        /// <param name="calamityDamage">有灾厄模组时的武器伤害（默认为0）</param>
        /// <param name="calamityMultiplier">灾厄倍率（默认为1.25f）</param>
        /// <returns>根据条件计算出的最终伤害值</returns>
        // ... existing code ...
        const float DefaultMultiplier = 1.15f;
public static int ATKTool(int nonCalamityDamage = 0, int calamityDamage = 0, float calamityMultiplier = DefaultMultiplier)
{
    
    // 检查是否安装了灾厄模组
    if (ModLoader.HasMod("CalamityMod"))
    {
        
        // 如果安装了灾厄模组
        if (calamityDamage != 0)
        {
            // 如果指定了灾厄伤害值，使用该值
            return calamityDamage;
        }
        else if (nonCalamityDamage != 0)
        {
            // 如果指定了非灾厄伤害值，使用非灾厄伤害值
            return (int)(nonCalamityDamage*calamityMultiplier);
        }
        else 
        {
            // 如果两个伤害值都为0，则将第一个数设为100001
            return 100001;
        }
    }
    else
    {
        // 如果没有安装灾厄模组
        if (nonCalamityDamage != 0)
        {
            // 如果指定了非灾厄伤害值，使用该值
            return nonCalamityDamage;
        }
        else if (calamityDamage != 0)
        {
            // 如果只指定了灾厄伤害值，使用灾厄伤害值（因为没有灾厄模组，所以直接返回）
            return (int)(calamityDamage/calamityMultiplier);
        }
        else
        {
            // 如果两个伤害值都为0，则将第一个数设为100001
            return 100001;
        }
    }

}

public static int DEFTool(int nonCalamityDefense, int calamityDefense)
{
    // 检查是否安装了灾厄模组
    if (ModLoader.HasMod("CalamityMod"))
    {
        // 如果安装了灾厄模组，使用灾厄防御值
        return calamityDefense;
    }
    else
    {
        // 如果没有安装灾厄模组，使用原版防御值
        return nonCalamityDefense;
    }
}
        // public override object Call(params object[] args)
        // {
        //     // 委托给 ExpansionKeleCallHandler 处理
        //     return ExpansionKeleCallHandler.HandleCall(this, args);
        // }
// ... existing code ...
    


        private void RegisterExemptProjectiles(Mod calamityMod)
        {
            // 调用灾厄的 ModCall 来注册豁免射弹
            // 你需要查看灾厄的 ModCalls.cs 文件确认是否有这个接口
            
            // 示例（如果灾厄提供了这样的接口）：
            
            // 或者批量注册
            int[] exemptProjectiles = new int[]
            {
                ModContent.ProjectileType<RinyaBladeHeld>(),
                ModContent.ProjectileType<RinyaProjectile>(),
                ModContent.ProjectileType<StoneBladeHeld>(),
                // ... 更多射弹
            };
            
            foreach (int projType in exemptProjectiles)
            {
                calamityMod.Call("RegisterPierceResistExemptProjectile", projType);
            }
        }
}
}