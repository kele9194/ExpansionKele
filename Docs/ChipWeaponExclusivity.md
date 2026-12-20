# 芯片 × 职业武器：互斥与复刻

> 2026-11-26。v1.7 起芯片是饰品，效果与具体武器**解耦**；未来出「职业武器」（如 TE = 傀儡师）时需要处理它与同子职业芯片的关系。
> 当前状态：Sniper 4 个已统一档位；未实现的模组预留字段已全部删除，模组目前只有 `RapidFireChipModule` 一件。

## 1. 现状

### 1.1 档位编码

```csharp
public int Level => chipEquipped ? 3 : chipFavorited ? 1 : 0;
public bool IsEquipped => Level >= 3;
```

| 值 | 含义 |
| --- | --- |
| 0 | 无 |
| 1 | 收藏芯片 |
| 2 | （预留）收藏模组 |
| 3 | 装备芯片 |
| 4 | （预留）装备模组 |

- 判定纪律：装备档写 `>= 3`，收藏档写 `== 1`。
- 覆盖范围：Guard 13 个 + Sniper 4 个（Siege / HeavyShooter / Artillerist / Marksman）。
- **未实现的模组字段已全部删除**（2026-11-26）：17 个芯片不再声明 `moduleEquipped` / `moduleFavorited`，`Level` 只表达芯片两档。将来做模组时加回 `moduleEquipped` 并扩成 `moduleEquipped ? 4 : chipEquipped ? 3 : chipFavorited ? 1 : 0`。
- **`RapidFire` 是唯一带模组的芯片**：`ChipLevel`（0/1/3）+ `ModuleLevel`（0/4），加伤维度 = `Math.Max(ChipLevel, ModuleLevel)`，削防维度 = `ModuleLevel`。

### 1.2 时序（源码实测，v2026.08.3.0）

| 行号 | 发生的事 |
| --- | --- |
| `Player.cs:21275` | `ResetEffects()` → `ModPlayer.ResetEffects` |
| `Player.cs:21399` | `UpdateEquips(i)` |
| `Player.cs:12867` | `ItemLoader.UpdateAccessory` → `chipEquipped = true` |
| 之后 | `PostUpdateMiscEffects` / `ModifyHitNPC` 读 `Level` |

**结论：不能在 `ResetEffects` 里清 `chipEquipped`** —— 会被 `UpdateAccessory` 写回。屏蔽只能放在 `Level` 读口。

## 2. 决策规则

| 想改的 | 做法 |
| --- | --- |
| 什么都不改 | **复刻**（共享入口） |
| 只改数值 | **复刻 + 传参**（不要复制一份常量） |
| 改条件 / 时机 / 流程 | **禁用 + 重写**（武器侧实现，芯片侧只压制） |

**能共享入口就共享；要改结构就断开共享，且断开只在武器侧发生。**

复刻的三种程度：

| 程度 | 写法 | 后果 |
| --- | --- | --- |
| 共享入口 | 武器只回答档位，效果仍由芯片 `Level` 驱动 | 芯片改动自动跟随 —— 真·复刻 |
| 共享常量 | 引用 `XxxChip.EquippedYYY` | 数值跟随，判定两套 |
| 复制常量 | 再写一遍 `1.45f` | 已分叉，芯片调整后不同步 |

偷懒用第一种；第三种最危险。

### 2.1 模组设计规则（2026-11-26 定）

1. **模组不做收藏档**：只装备生效。未实现前连 `moduleEquipped` 也不保留（17 个芯片已删除）；做模组时只加 `moduleEquipped`。
2. **模组必须是芯片的超集**：在芯片已有的每个维度上，模组 **≥ 芯片装备档**；允许**等于**（模组可以只加新维度、不提高已有数值）。
3. 推论：`3` 与 `4` 在已有维度上的数值可以完全一致；`Level >= 3` 恒表示「装备档」。

| 项 | 变化 |
| --- | --- |
| `Level` 编码 | 当前（无模组）：`chipEquipped ? 3 : chipFavorited ? 1 : 0`；加模组后：`moduleEquipped ? 4 : chipEquipped ? 3 : chipFavorited ? 1 : 0` |
| tooltip 收藏判定 | `level == 1` |
| 模组物品 | `UpdateInventory` 不再置收藏标记 |

**为什么不要纯数值模组**：条件触发型芯片（如 `DreadnoughtChip`：圈内只剩 1 个敌人 ×1.15）的收益是「条件 × 倍率」。纯数值模组只是把 Boss 战的极值放大（+15% → +25%），杂兵战仍是 0%。可调的应该是**覆盖率**（判定半径 / 触发条件 / 持续时间），它们有明确上限。

## 3. 接口：三态覆盖

`Content/Customs/ArkChipGrant.cs`

| 返回值 | 含义 | 结果 |
| --- | --- | --- |
| `> 0` | 武器复刻该芯片 | `Level` 取该档，**忽略饰品** |
| `== 0` | 与该武器无关 | 走饰品 / 收藏逻辑 |
| `< 0` | 武器压制 | `Level = 0` |

```csharp
public static int Override(Player player, int chipType, int accessoryLevel)
```

芯片侧只改 `Level`：

```csharp
public int Level => ArkChipGrant.Override(
    Player,
    ModContent.ItemType<SwordmasterChip>(),
    chipEquipped ? 3 : chipFavorited ? 1 : 0);   // 将来加模组：moduleEquipped ? 4 : ...
```

- 下游结算不用动（它们只看 `Level` / `IsEquipped`）。
- 切到「重写」：`Override` 返回 `-1`，新逻辑写进武器的 `ModPlayer`，芯片侧零改动。

## 4. 坑

1. ✅ ~~`MarksmanChip` 直读字段 / 三个狙击芯片 `IsEquipped => chipEquipped`~~ —— 2026-11-26 已统一为走 `Level`。
2. **17 个芯片都要改**（`RapidFire` 另算：它的压制要覆盖 `ChipLevel` 与 `ModuleLevel` 两条）：该方案不减少文件数，只是把「禁用 + 复刻」合到同一处。
3. **感知**：芯片被压制玩家会当成 bug ⇒ 芯片 tooltip 写「手持 XX 时本芯片不生效」，武器 tooltip 写「复刻 XXX 芯片」。
4. **复刻 = 白送一个饰品槽**：净收益大于纸面数值，建议复刻档取**收藏档**而非装备档。
5. **`MarksmanChip` 特例**：装备档面板加成写在 `ModItem.UpdateAccessory`，不经 `Level`，压制时不会撤销。

## 5. 状态残留：Level 归零不会撤回

| 状态 | 载体 | 切武器后 |
| --- | --- | --- |
| `InstructorChipGlobalNPC.MarkTimer` / `MarkMultiplier` | 敌人 | 旧倍率继续计时 |
| `ReaperChipGlobalNPC.debuffTimer` | 敌人 | 减益继续 |
| `PrimalGuardGlobalNPC` 引爆值 | 敌人 | 继续累计 |
| `LiberatorBuff` | 玩家 | 继续存在 |
| `ArtilleristChipGlobalProjectile` 标记 | 弹幕 | 继续有效 |

策略：**允许自然过期**，不做切武器那一帧的清理，写进 tooltip 说明。

## 6. 为什么「复用」比重写麻烦

- 复用 = **双向耦合**（武器伸手进芯片的判定体系）；重写 = **单向依赖**（芯片只需知道被谁压掉）。
- 复用省「写效果代码」，代价是「适配 17 份既定实现」（各自的闸门与效果钩子不同）。
- 一旦确认要变体，复用的投入全部作废 ⇒ TE 这类有独立机制（替身、阶段、致命伤）的武器，**从一开始就走重写**。

## 7. 待办

- [ ] `PuppeteerChip` 尚未实现，`ArkChipGrant` 先留 `TODO` 分支。
- [ ] 决定 TE 走「复刻标准傀儡师」还是「独立变体」。
- [x] 2026-11-26：Sniper 4 个芯片的档位写法与 Guard 统一（`Siege` / `HeavyShooter` / `Artillerist` / `Marksman`）。
- [x] 2026-11-26：清除 17 个芯片的模组预留字段（`moduleEquipped` / `moduleFavorited`）与 `2` 档分支；`RapidFire` 改为两来源档。
- [ ] `Docs/` 是否加入 `build.txt` 的 `buildIgnore`。
