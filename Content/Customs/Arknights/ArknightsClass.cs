namespace ExpansionKele.Content.Customs.Arknights
{
    /// <summary>
    /// 方舟八大职业。编号只用于「职业 × 16」的基址换算，<b>不要重排</b>。
    /// <para/>每个职业最多 15 个子职业：子职业编号 = 职业基址 + 1~15，
    /// 超过 15 会撞进下一个职业的基址，加分支前先确认没超。
    /// </summary>
    public enum ArknightsClass : int
    {
        None,
        Vanguard,      // 先锋
        Guard,         // 近卫
        Defender,      // 重装
        Sniper,        // 狙击
        Caster,        // 术师
        Medic,         // 医疗
        Supporter,     // 辅助
        Specialist,    // 特种
    }

    /// <summary>
    /// 先锋子职业。括号内为官方英文分支名。
    /// </summary>
    public enum VanguardSubclass : int
    {
        Unassigned = 0,
        Base = (int)(ArknightsClass.Vanguard) * 16 + 0x00,   // = 16
        Pioneer = Base + 1,          // 尖兵（官方 Pioneer）
        Charger = Base + 2,          // 冲锋手（官方 Charger）
        StandardBearer = Base + 3,   // 执旗手（官方 Standard Bearer）
        Tactician = Base + 4,        // 战术家（官方 Tactician）
        Agent = Base + 5,            // 情报官（官方 Agent）
        Strategist = Base + 6,       // 策士（官方 Strategist）

        // Base + 7 空置：它不是官方分支，留给以后的新分支，避免编号漂移。
    }

    /// <summary>
    /// 近卫子职业。括号内为官方英文分支名。
    /// </summary>
    public enum GuardSubclass : int
    {
        Unassigned = 0,
        Base = (int)(ArknightsClass.Guard) * 16 + 0x00,   // = 32
        Centurion = Base + 1,      // 强攻手（官方 Centurion）
        Dreadnought = Base + 2,    // 无畏者（官方 Dreadnought）
        Fighter = Base + 3,        // 斗士（官方 Fighter）
        ArtsFighter = Base + 4,    // 术战者（官方 Arts Fighter）
        Lord = Base + 5,           // 领主（官方 Lord）
        Swordmaster = Base + 6,    // 剑豪（官方 Swordmaster）
        Musha = Base + 7,          // 武者（官方 Soloblade）
        Reaper = Base + 8,         // 收割者（官方 Reaper）
        Instructor = Base + 9,     // 教官（官方 Instructor）
        Liberator = Base + 10,     // 解放者（官方 Liberator）
        Crusher = Base + 11,       // 重剑手（官方 Crusher）
        Earthshaker = Base + 12,   // 撼地者（官方 Earthshaker）
        PrimalGuard = Base + 13,   // 本源近卫（官方 Primal Guard）
        Mercenary = Base + 14,     // 佣兵（官方 Mercenary）
    }

    /// <summary>
    /// 重装子职业。括号内为官方英文分支名。
    /// </summary>
    public enum DefenderSubclass : int
    {
        Unassigned = 0,
        Base = (int)(ArknightsClass.Defender) * 16 + 0x00,   // = 48
        Protector = Base + 1,        // 铁卫（官方 Protector）
        Guardian = Base + 2,         // 守护者（官方 Guardian）
        Juggernaut = Base + 3,       // 不屈者（官方 Juggernaut）
        ArtsProtector = Base + 4,    // 驭法铁卫（官方 Arts Protector）
        Duelist = Base + 5,          // 决战者（官方 Duelist）
        Fortress = Base + 6,         // 要塞（官方 Fortress）
        SentryProtector = Base + 7,  // 哨戒铁卫（官方 Sentry Protector）
        PrimalProtector = Base + 8,  // 本源铁卫（官方 Primal Protector）
    }

    /// <summary>
    /// 狙击子职业。括号内为官方英文分支名。
    /// <para/>成员名与项目文件名一致，和官方名不完全对应（见注释）。
    /// </summary>
    public enum SniperSubclass : int
    {
        Unassigned = 0,
        Base = (int)(ArknightsClass.Sniper) * 16 + 0x00,   // = 64
        RapidFire,      // 速射手（官方 Marksman）
        Marksman,       // 神射手（官方 Deadeye）
        HeavyShooter,   // 重射手（官方 Heavyshooter）
        Artillerist,    // 炮手（官方 Artilleryman）
        Thrower,        // 投掷手（官方 Flinger）
        Siege,          // 攻城手（官方 Besieger）
        Spread,         // 散射手（官方 Spreadshooter）
        Hunter = Base + 8,       // 猎手（官方 Hunter）
        Loopshooter = Base + 9,  // 回环射手（官方 Loopshooter）
        Skybreaker = Base + 10,  // 裂空炮手（官方 Skybreaker）
    }

    /// <summary>
    /// 术师子职业（官方 9 个分支）。括号内为官方英文分支名。
    /// </summary>
    public enum CasterSubclass : int
    {
        Unassigned = 0,
        Base = (int)(ArknightsClass.Caster) * 16 + 0x00,   // = 80
        CoreCaster = Base + 1,         // 中坚术师（官方 Core Caster）
        SplashCaster = Base + 2,       // 扩散术师（官方 Splash Caster）
        BlastCaster = Base + 3,        // 轰击术师（官方 Blast Caster）
        ChainCaster = Base + 4,        // 链术师（官方 Chain Caster）
        MechAccordCaster = Base + 5,   // 驭械术师（官方 Mech-Accord Caster）
        PhalanxCaster = Base + 6,      // 阵法术师（官方 Phalanx Caster）
        MysticCaster = Base + 7,       // 秘术师（官方 Mystic Caster）
        PrimalCaster = Base + 8,       // 本源术师（官方 Primal Caster）
        ShaperCaster = Base + 9,       // 塑灵术师（官方 Shaper Caster）
    }

    /// <summary>
    /// 医疗子职业（官方 7 个分支）。括号内为官方英文分支名。
    /// </summary>
    public enum MedicSubclass : int
    {
        Unassigned = 0,
        Base = (int)(ArknightsClass.Medic) * 16 + 0x00,   // = 96
        Medic = Base + 1,              // 医师（官方 Medic）
        MultiTargetMedic = Base + 2,   // 群愈师（官方 Multi-target Medic）
        Therapist = Base + 3,          // 疗养师（官方 Therapist）
        WanderingMedic = Base + 4,     // 行医（官方 Wandering Medic）
        IncantationMedic = Base + 5,   // 咒愈师（官方 Incantation Medic）
        ChainMedic = Base + 6,         // 链愈师（官方 Chain Medic）
        Watchman = Base + 7,           // 守望者（官方 Watchman）
    }

    /// <summary>
    /// 辅助子职业（官方 8 个分支）。括号内为官方英文分支名。
    /// </summary>
    public enum SupporterSubclass : int
    {
        Unassigned = 0,
        Base = (int)(ArknightsClass.Supporter) * 16 + 0x00,   // = 112
        DecelBinder = Base + 1,        // 凝滞师（官方 Decel Binder）
        Hexer = Base + 2,              // 削弱者（官方 Hexer）
        Summoner = Base + 3,           // 召唤师（官方 Summoner）
        Bard = Base + 4,               // 吟游者（官方 Bard）
        Artificer = Base + 5,          // 工匠（官方 Artificer）
        Ritualist = Base + 6,          // 巫役（官方 Ritualist）
        Abjurer = Base + 7,            // 护佑者（官方 Abjurer）
        SupportiveRanger = Base + 8,   // 游击手（官方 Supportive Ranger）
    }

    /// <summary>
    /// 特种子职业（官方已收录 11 个分支）。括号内为官方英文分支名。
    /// </summary>
    public enum SpecialistSubclass : int
    {
        Unassigned = 0,
        Base = (int)(ArknightsClass.Specialist) * 16 + 0x00,   // = 128
        PushStroker = Base + 1,     // 推击手（官方 Push Stroker）
        Hookmaster = Base + 2,      // 钩索师（官方 Hookmaster）
        Executor = Base + 3,        // 处决者（官方 Executor）
        Ambusher = Base + 4,        // 伏击客（官方 Ambusher）
        Geek = Base + 5,            // 怪杰（官方 Geek）
        Merchant = Base + 6,        // 行商（官方 Merchant）
        Trapmaster = Base + 7,      // 陷阱师（官方 Trapmaster）
        Dollkeeper = Base + 8,      // 傀儡师（官方 Dollkeeper）
        Alchemist = Base + 9,       // 炼金师（官方 Alchemist）
        Skyranger = Base + 10,      // 巡空者（官方 Skyranger）
        Dispatcher = Base + 11,     // 调度者（官方英文名待核）
    }
}
