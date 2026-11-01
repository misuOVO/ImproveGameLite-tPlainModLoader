# 更好的体验Lite (ImproveGameLite)

基于 **[tPlainModLoader](https://github.com/github-user-64/tPlainModLoader)** (1.4.5 分支) 对 **[ImproveGame 更好的体验](https://github.com/487666123/ImproveGame)** (tModLoader 1.4.4, 75k 行) 的**第一批 QoL 功能复刻**。

tPlainModLoader 只提供 Harmony 补丁 + UI + 设置框架, 因此 ImproveGame 中的部分功能无法直接移植; 本项目专注于其中"纯补丁"部分。

## 功能列表

**第一批 (框架预设补丁)**:

| 功能 | 实现方式 | 参考来源 (ImproveGame) |
| --- | --- | --- |
| 最大堆叠 9999 (原版单堆叠物品/钱币除外) | `PatchItem.SetDefaultsPostfix` | `Common/GlobalItems/ImproveItem.cs` |
| 死亡不掉落墓碑 | `PatchPlayer.CanDropTombstone` | `On_Player.DropTombstone` |
| 渔夫任务无冷却 (可选重复同一任务 / 换新任务) | `PatchMain.UpdatePostfix` | `MinorPatches.cs PostUpdateEverything` |
| 无限增益 (可选排除负面, 临期自动续) | `PatchPlayer.UpdateBuffsPostfix` | 自动续 buff 温和策略 |
| 钓鱼池无大小惩罚 | 自定义 Harmony (`Mod.AddPatch`) 打 `Projectile.GetFishingPondState` | `MinorPatches.cs On_Projectile.GetFishingPondState` |

**第二批 (自定义 Harmony 补丁)**:

| 功能 | 实现方式 | 参考来源 (ImproveGame) |
| --- | --- | --- |
| 水晶/生命果快速使用 (连点 + 15 tick) | `PatchItem.SetDefaultsPostfix` 内 | `ImproveItem.cs` autoReuse/useTime |
| 任务鱼可堆叠 (交任务不清空背包) | `PatchItem.SetDefaultsPostfix` 内 | `ImproveItem.cs` uniqueStack=false |
| 伤害无波动 (伤害>1 时固定值) | Harmony 打 `Main.DamageVar(float,float)` postfix | `MinorPatches.cs DisableDamageVar` |
| 锁定晴天 / 锁定雨天 | `PatchMain.UpdatePostfix` 字段锁定 | `WeatherController` |
| 禁止沙尘暴 / 血月 / 日食 | 同上 (沙尘暴在 1.4.5 移至 `GameContent.Events.Sandstorm`) | 同上 |
| 便携制作站 (背包物品即对应制作站) | Harmony prefix `Recipe.UpdateRecipeList` 注入 `Player.adjTile` | `On_Recipe.FindRecipes` 便携逻辑 |
| 连锁挖矿 (挖掉后 BFS 连锁同类, 上限 100, 单人) | Harmony 打 `Player.PickTile` prefix/postfix + `WorldGen.KillTile` | `VeinMiner` |

**第三批 (晶塔 + 实用补丁 + IL transpiler)**:

| 功能 | 实现方式 | 参考来源 (ImproveGame) |
| --- | --- | --- |
| 晶塔放置无限制 (可放多个同类) | postfix `TeleportPylonsSystem.HasPylonOfType` | `PylonModify` / `PylonPlaceNoRestriction` |
| 晶塔无需在旁边 (地图直接传送) | prefix `IsPlayerNearAPylon` | `PylonTeleNoNear` |
| 晶塔无视 NPC 数量 / 无视生物群系 (猩红腐化可用) | prefix `DoesPylonHaveEnoughNPCsAroundIt` / `DoesPylonAcceptTeleportation` | `PylonTeleNoNPC` / `PylonTeleNoBiome` |
| 床随地设重生点 | prefix `Player.CheckSpawn` | `MinorPatches.cs BedEverywhere` |
| 复活满血 / 快速复活 (1.5 秒) | postfix `Player.Spawn` / `respawnTimer` 压制 | `RespawnTweakPlayer` / `ImprovePlayer` |
| 旅商永不离开 | prefix `WorldGen.UnspawnTravelNPC` | `TravellingMerchantStay` |
| 商店固定最低价 (0.8, 晶塔必卖) | postfix `ShopHelper.GetShoppingSettings` → `PriceAdjustment` | `ModifyNPCHappiness` |
| 减益用经典时长 (专家不再加倍) | postfix `Player.AddBuff_DetermineBuffTimeToAdd` | `LongerExpertDebuff` |
| 光照不被阻挡 (穿墙光) | prefix `TileLightScanner.LightIsBlocked` | `LightNotBlocked` |
| 队内传送免虫洞药水 (不消耗+免持有) | prefix `HasUnityPotion` / `TakeUnityPotion` | `NoConditionTP` |
| 拾取范围 +128px | postfix `Player.GetItemGrabRange` (双重载) | `GrabRange` |
| 放置/挖掘范围 7 格 | prefix `Player.ItemCheckWrapped` (帧内时机修正) + postfix `TileReachCheckSettings.GetRanges` | `ModifyPlayerTileRange` |
| 视野缩放限制突破 (+/- 键, 原版钳 1~2 倍, 现可 1/N ~ N 倍; 关闭立即归位; 放大后光照数组按 1/zoom 扩容, 修复周边全黑"不加载") | Harmony prefix `Main.UpdateViewZoomKeys` + `SpriteViewMatrix.set_Zoom` + postfix `Lighting.UpdateEveryFrame` + transpiler `LegacyLighting` (Rebuild/PreRenderPhase/ProcessArea/AddLight 尺寸基准 Camera.UnscaledSize → 按 1/zoom 放大) | — |
| 传送镜/手机/海螺瞬发 (15 tick) | `SetDefaultsPostfix` 压 useTime | `MagicMirrorInstantTp` |
| 工具使用加速 (镐锤斧减半) | `SetDefaultsPostfix` | `ExtraToolSpeed` |
| 阻止腐化/猩红蔓延 (动态开关) | transpiler `WorldGen.UpdateWorld` 两处 `AllowedToSpreadInfections` 注入 | `NoBiomeSpread` IL |
| 城镇NPC可住腐化/猩红 | postfix `WorldGen.GetTileTypeCountByCategory` (TotalGoodEvil→0) | `LiveInCorrupt` IL |
| 草药随时可收 (免开花) | prefix `IsHarvestableHerbWithSeed` + `IsAlchemyPlantHarvestable` | `AlchemyGrassAlwaysBlooms` |
| 草药生长加速 (1/50→必长) | transpiler `WorldGen.GrowAlch` 6 处 `genRand.Next(50)` 门 | `AlchemyGrassGrowsFaster` IL |
| 旗帜一杀即得 | `BannerSystem.AddNPCKillBy` 期间 `KillsToBanner` 临时=1 | `BannerRequirement` |

**第四批 (消耗控制 + 钓鱼)**:

| 功能 | 实现方式 | 参考来源 (ImproveGame) |
| --- | --- | --- |
| BOSS召唤物不消耗 (含草蛉/能量电池) | prefix `Player.CanConsumeConsumableItem` (1.4.5 预留钩子) + ID 表 | `Lookups.cs NoConsume_SummonItem` | (1.0.1 加固: `CanConsumeConsumableItem` 参数改为方法原名排除索引参数兼容问题 + 新增 `ItemCheck` 帧快照兜底守卫——任何路径的消耗当帧还原, 双保险)
| 鱼饵不消耗 (含松露虫特判) | prefix `ItemCheck_CheckFishingBobber_ConsumeBait` 重放查找 | 鱼饵消耗路径 |
| 多重钓鱼 (抛多线, 一咬全咬 + 数量滑条) | prefix `ItemCheck_PullFishingBobbers` 放行抛竿 + 复制 `ai[1]/localAI[1]/localAI[2]` 咬钩三元组 | 无 (1.4.5 新机制利用) |
| 一键抛满线 (独立开关: 手持鱼竿自动连续抛线至"鱼线数量"上限后停止; 只自动抛, 不自动收)  (瞬发, 每帧一竿数帧内抛完)| `Player.Update` prefix 注入 `controlUseItem` + `releaseUseItem`` (同帧 ItemCheck 自然走抛竿路径, 放行复用多重钓鱼 prefix; 修复: ItemCheck 判定需 releaseUseItem 按下沿, 只注入 controlUseItem 会被帧末 `releaseUseItem=!controlUseItem` 卡死; 悬停 UI 自动跳过) | — |
| 时钟面板天气控制 ([下雨]/[停雨] 按钮 + 雨量滑条 0~100%; 再点激活中的按钮恢复原版天气; 优先于锁定晴天/锁雨) | `WeatherFeature.UpdatePostfix` 按 `ClockRain` 三态直控 `Main.raining/rainTime/maxRaining` | 无 |
| 快捷键分区 (设置界面末尾「[快捷键]」连续区块 + QuickSetting 独立页签; 含大背包快捷键/时钟快捷键, 后续新键都归此组) | `Setting.Switches` Group="快捷键" 集中 + `GroupIcons` 页签图标 | — |
| 时钟面板事件行 ([血月]/[日食] 开关按钮: 白天开血月自动跳黄昏、夜里开日食自动跳正午, 再点关闭; [月相] 按钮循环显示满月/亏凸/下弦/残月/新月/蛾眉/上弦/盈凸并点击切换) | 直写 `Main.bloodMoon`/`Main.eclipse`/`Main.moonPhase` (世界状态) | 无 |
| 一天进度滑条 (0~100%, 0%=04:30 黎明, 60%=19:30 黄昏; 拖动实时改时间, 与冻结搭配可手动逐帧定位; 血月夜里拖滑条=快进夜晚) | `GameHour()/24` 换算回写 `Main.time`/`Main.dayTime` | 日晷/月晷 |
| 时钟面板入侵行 ([哥布林]/[海盗]/[火星人] 按钮, 进行中同类按钮高亮; 点进行中的按钮 = 停止入侵, 点其他 = 开新入侵; 已有其他类型入侵时提示) | 原版入口 `Main.StartInvasion(type)` (1=哥布林 3=海盗 4=火星人, 忽略 invasionDelay; 需生命上限≥200); 停止直接清字段不走击退结算 (不误记成就) | 无 |
| 时钟面板月夜事件行 ([南瓜月]/[霜月] 按钮: 原版波次/进度条初始化齐全, 白天点击自动跳黄昏, 再点停止; [史莱姆雨] 按钮: 白天也可开, 再点停止) | 原版入口 `Main.startPumpkinMoon()`/`startSnowMoon()`/`stopMoonEvent()` + `StartSlimeRain`/`StopSlimeRain` | 无 |
| 游戏时钟 (「世界与天气」开关; 右上角小面板 24 小时制显示游戏时刻, 可拖动, [X] 关闭并持久化; 四个预设按钮一键改时间: 午夜 00:00 / 黎明 04:30 / 中午 12:00 / 黄昏 19:30; 时间换算按 1.4.5 实测: 昼 0~54000/夜 0~32400, 恒 3600 单位/小时) | `PatchMain` 自绘面板 (`Main.time`/`Main.dayTime`) | 汉化增强包的时钟 |
| 冻结时间 (「世界与天气」开关 + 时钟面板 [冻结]/[解冻] 按钮, 时钟文字变橙提示; 冻结中改时间预设仍生效) | prefix 跳过 `Main.UpdateTime` (世界时间推进统一入口: 日夜/月相/血月日食判定/事件计时全停) | 无 |
| 刷怪倍率 1~100x (速率+NPC上限) | postfix `NPC.Spawner.GetSpawnRate` (spawnRate/N, maxSpawns×N, 上限100) | NPC 刷新率调整 |

**第五批 (大背包)**:

| 功能 | 实现方式 | 参考来源 (ImproveGame) |
| --- | --- | --- |
| 大背包 200 格 (快捷键开关, 满时自动收纳, 材料/制作站直接参与制作) | `PatchMain` UI + `ItemSlot` 原版绘制交互; 纵向滚动 (按行对齐 + 自绘滚动条); `Player.GetItem` postfix 收剩余; `Recipe.CollectItemsToCraftWithFrom` / `CraftingRequests.Consume` / `CanCraftLocally` 补丁; `UpdateRecipeList` 注入 `adjTile` | 储存管理器 |

所有开关在 **模组设置界面** (tPlainModLoader 的 ModSet UI, 可滚动, `[分类]` 前缀分组) 中切换, 保存于模组文件夹 `setting.json`, 改完即生效 (transpiler 类"蔓延/草药生长"读运行时配置, 同样即时生效)。

## 数值参数自定义

除布尔开关外, **11 项功能带可拖动的数值滑条** (整数/浮点), 两处界面 (模组设置 / QuickSetting 联动) 均可调:

| 参数 | 范围 (默认) | 说明 |
| --- | --- | --- |
| 最大堆叠 | 1 ~ 9999 (9999) | 1 = 原版 (相当于关闭) |
| 连锁挖矿单帧上限 | 1 ~ 1000 (100) | 过大可能卡顿, 超 500 需谨慎 |
| 拾取范围增量 | 0 ~ 500 px (128) | 在原版抓取距离上叠加 |
| 放置/挖掘距离 | 5 ~ 20 格 (7) | 原版 5 格 |
| 传送镜瞬发读条 | 1 ~ 60 tick (15) | 原版约 40 tick |
| 工具使用倍率 | 0.25 ~ 1.0 (0.5) | 镐/锤/斧使用时间乘该系数, 越小越快 |
| 快速复活秒数 | 0.5 ~ 15 秒 (1.5) | 原版 15 秒 |
| 商店价格系数 | 0.5 ~ 1.2 (0.8) | 0.8 = 原版最开心档 (晶塔必卖价) |
| 草药生长判定 | 1 ~ 50 (1) | 原版 1/50 概率, 1 = 必生长 |
| 无限增益续期阈值 | 1 ~ 60 秒 (20) | 剩余时长低于该值自动续期 |
| 多重钓鱼鱼线数量 | 1 ~ 10 (3) | 多重钓鱼开启时允许抛出的目标浮标数 |
| 刷怪倍率 | 1 ~ 100 (1) | 1 = 原版; 同时提高刷怪频率 (spawnRate÷N) 与同屏上限 (maxSpawns×N, 硬上限 100 只)。只影响自然刷怪, boss 召唤与城镇NPC不受影响 |

滑条直接读写 `setting.json` 对应数值字段, 与开关一样即时生效; 旧版本 setting.json 缺少这些字段时自动使用默认值。

每个参数行右侧带 **直接输入框**: 失焦 (回车或点击别处) 即提交, 可输入**超出滑条范围**的数字 (硬边界 0 ~ 1,000,000, 整数参数自动取整)。超范围时滑条显示停在最近端点、以输入框数值为准, 拖动滑条会恢复为范围内值。例: 连锁挖矿想挖 5000 个、鱼线想要 20 条, 直接在输入框输入即可 (超大值请自行评估卡顿风险)。

## 召唤物 / 鱼饵不消耗

- **BOSS召唤物不消耗** (默认开): 所有 Boss 召唤物使用后不扣数量 —— 史莱姆皇冠/可疑眼球/腐化食物/血腥脊椎/蜂蜜块/鹿玩意儿/史后水晶/机械三王/蜥蜴能量电池 (石巨人)/天界符/奥库瑞姆剃刀/**七彩草蛉 (光之女皇)**。
  实现: 1.4.5 预留的 `Player.CanConsumeConsumableItem` 钩子 (返回 false = 使用不扣 stack), ID 表抄自 ImproveGame `Lookups.cs`。
- **松露虫**是钓光之女皇的鱼饵, 走的是鱼饵消耗路径而非使用消耗 —— 在"BOSS召唤物不消耗"开启时自动免消耗; 也可开 **鱼饵不消耗** 让全部鱼饵不消耗。
  实现: `Player.ItemCheck_CheckFishingBobber_ConsumeBait` prefix 短路后重放原版的鱼饵槽查找, 只报告鱼饵类型不扣数量。
  注: 该方法的返回值是"鱼饵可用 (可给渔获)"信号, 短路时必须显式设 `__result = true`, 否则鱼会被吞掉 —— 已在实现中处理。

## 多重钓鱼

- **多重钓鱼** (默认关, 带鱼线数量滑条 1~10, 默认 3, 可输入到 1000):
  - **抛多线**: 原版规则是"有浮标在场时挥竿 = 收线, 不能再抛" (`ItemCheck_TryStartUse` 内
    `ItemCheck_PullFishingBobbers` 返回 false 阻止使用)。本功能在其 prefix 中, 当在场浮标数
    **少于目标线数**时短路放行 —— 玩家连按使用键即可抛出第 2、3…条线; 达到目标数后挥竿恢复原版收线行为 (拉回全部并出货)。
  - **一咬全咬**: 任一浮标咬钩 (`ai[1] < 0 && localAI[1] != 0`, 即已 roll 出渔获), 把咬钩三元组
    `ai[1]` (拉扯倒计时) + `localAI[1]` (渔获类型) + `localAI[2]` (鱼饵类型) 复制给其余浮标 ——
    挥竿收线时全部出货 (同一渔获复制 N 份)。
- 玩法: 开启 → 扔竿后连按使用键抛满 N 条线 → 任一条咬钩时其余全部同步咬钩 → 挥竿一网打尽。
- 多人游戏下浮标状态复制只在本地执行 (`netUpdate` 已置), 建议以单人/主机体验为准。
- 说明: 早期版本的"自动钓鱼 (咬钩自动收线)"与"自动补线"因收线驱动方式在实机下无效, 已按反馈移除;
  收线仍是原版手动挥竿, 鱼饵不消耗/松露虫补丁在收线时照常生效。

## 大背包

- **快捷键开关** (默认 **F**, 可在设置里"大背包快捷键"行点击后按任意键改绑, Esc 取消):
  开关大背包界面 (聊天框/箱子/告示牌输入时不触发): 每行格数可配 (默认 10 列), **200 格**;
  屏幕装不下时**纵向滚动** —— 面板右侧滚动条可拖动/点轨道跳转, 悬停面板可用**滚轮**逐行滚动。
- **交互完全是原版背包逻辑** (直接调 `ItemSlot.Draw/LeftClick/RightClick`, context = 背包物品):
  左键拿整组/放/交换/自动堆叠, 右键取一半, 鼠标上拿着物品悬停高亮, 关闭界面时手上物品自动收回大背包 (放不下则掉在脚下)。
- **自动收纳**: 拾取时先走原版 `Player.GetItem` 放玩家背包, **背包装不下的剩余部分**由 postfix 收进
  大背包 —— 背包满时新拾取全部进大背包, 未满时也无感; 大背包也满则照旧掉在地上。
- **直接参与制作** (开着背包使用制作界面时):
  - **材料**: `Recipe.CollectItemsToCraftWithFrom` postfix 把大背包计入 1.4.5 新配方系统的
    `_ownedItems` 材料缓存并重算配方组假计数 (木头组等同样可用), 材料检查/可制作次数自动生效;
  - **消耗**: `CraftingRequests.Consume` prefix 从大背包先扣 (配方组成员同样), 不足部分交原版从背包/箱子扣,
    不会重复扣或漏扣;
  - **制作站**: 大背包内的工作台/铁砧/熔炉/卫星杯垫等一切 `createTile` 物品恒作为制作站
    (注入 `Player.adjTile`, 不依赖"便携制作站"开关 —— 便携开关只管玩家背包)。
- **标题栏按钮** (无标题文字, 整行可按住拖动; 列数极少时面板自动加宽保证按钮放得下):
  - **[整理]**: 同类 (类型+前缀相同) 自动合并堆叠, 再按类型 id 排序, 空格沉底 (静默执行)。
  - **[存箱]**: 把大背包里与**周围箱子 (玩家 30 格内) 已有的同类物品**自动合并进箱子堆叠
    (只并入箱子已有同 id+前缀的堆叠, 不往空位塞) (静默执行)。
  - **[入仓]**: 一键把玩家背包物品放进大背包 —— 每件先并入大背包同 id+前缀的可叠加堆叠,
    剩余放大背包空格, 大背包满即止, 放不下的留在玩家背包。
  - **[入包]**: 大背包物品放回玩家背包 —— 每件先并入背包里同 id+前缀的**可叠加堆叠**,
    剩余部分再从**第 1 格 (快捷栏) 往后**放空格, 背包装满即止, 放不下的留在大背包。
  - **[X]** (最右上角, 悬停红色): 关闭大背包 (手上物品自动收回, 与快捷键一致)。
  - 以上按钮均只操作 0~53 格 (快捷栏+背包), 不碰钱币/弹药自动格; 有改动立即写盘。
- 存档: 物品以 `type/stack/prefix` 精简三元组存在 `setting.json` 的 `大背包` 字段, 进入世界时重建;
  **任何变动 (界面操作/拾取/合成/整理/存箱) 都立即写盘落盘** —— 框架的保存按钮只写开关数据,
  大背包绕过它直接调 `Setting.SaveNow()` (500ms 节流 + 退出游戏兜底), **直接关游戏也不丢物品**。
- 注意: 走 `CanCraftLocally` 判定, 大背包材料全部经本地路径合成; 多人游戏下拾取与合成均为本地玩家逻辑,
  建议单人/主机体验; 死亡不影响大背包 (存在 mod 存档, 不进世界背包掉落)。

## QuickSetting 联动

安装了官方 **[QuickSetting](https://github.com/github-user-64/tPlainModLoader/tree/1.4.5/Mods/QuickSetting)** (快捷设置面板 mod) 后, 本模组会自动把 39 个开关按 **5 个页签** 注册进它的快速设置窗口:

| 页签 | 图标 | 内容 |
| --- | --- | --- |
| 物品与钓鱼 | 铁剑 | 堆叠/水晶/任务鱼/伤害/瞬发镜/工具加速/钓鱼池/召唤物鱼饵不消耗/多重钓鱼/渔夫 |
| 世界与天气 | 云瓶 | 天气锁定与禁止/便携制作站/连锁挖矿/旅商/商店价/蔓延/NPC入住 |
| 晶塔 | 魔镜 | 晶塔 4 开关 |
| 生存与移动 | 生命水晶 | 墓碑/增益/床/复活/减益/光照/传送/拾取/范围 |
| 农业 | 凝胶 | 草药 2 项/旗帜 |

实现为反射调用 `QuickSetting.AddItem(Texture2D, name, UIElement)` (与 SundryTool 官方示例同一套路, 见 `src/ModLinkage/ModQuickSetting.cs`):

- **未安装 QuickSetting 时静默跳过**, 不影响本模组任何功能;
- 两个模组都装上后, 游戏内按 QuickSetting 自己的开关键即可快速开关这些功能;
- 联动可用 `ModQuickSetting.IsLinkage = false` 关闭 (源码级);
- 设置数据仍以 `setting.json` 为准, 两处界面 (模组设置 / QuickSetting) 读写同一份数据, 互通。

## 构建

环境: Linux/Windows 均可, 需要 .NET SDK 8+ (Linux 可用 `tools/dotnet-install.sh` 安装到 `~/.dotnet`)。

```bash
dotnet build -c Release
```

产物**直接输出到实际 Mod 目录** `~/下载/Mods/ImproveGameLite/`(与 SundryTool/WandsTool 等现成 mod 并列, 结构/格式一致: 单行 JSON + BOM, key 采用 `StaticTile.` 前缀惯例):

```
/home/misu/下载/Mods/ImproveGameLite/
├── ImproveGameLite.dll   (PE32 x86)
├── info.json
├── loadConfig.json
└── ico.png               (80x80 封面, tools/make_ico.py 生成)
```

整个文件夹即为可安装的模组; 拷入 tPlainModLoader 的 `Mods/` 目录 (或直接把该目录作为其 Mods) 启用即可。如需改输出位置, 修改 `ImproveGameLite.csproj` 中的 `OutputPath`。

## 编译环境说明 (dll/ 目录如何来)

mod 编译需要针对 **Windows 版 Terraria 1.4.5.8 (XNA 4.0)** 而非本机 Linux 版 (FNA), `dll/` 内文件来源:

| 文件 | 来源 |
| --- | --- |
| `Terraria_v1.4.5.8_ref.exe` | 本机 Linux Terraria.exe 经 `tools/XnaDoctor` 手术: FNA 类型引用重定向到 XNA (仅编译期替身) |
| `ReLogic_ref.dll` | 同上 (来自 tModLoader Libraries/ReLogic) |
| `Microsoft.Xna.Framework*.dll` | 微软官方 XNA Framework 4.0 Redistributable (`xnafx40_redist.msi`) 内提取, 强名称 token `842cf8be1de50553` 与 tContentPatch.dll 完全一致 |
| `tContentPatch.dll` `0Harmony.dll` `Newtonsoft.Json.dll` `CommandHelp.dll` | tPlainModLoader 官方 Release `v1-beta16-t1.4.5.8` |

重建手术替身 (如需):

```bash
cd tools/XnaDoctor && dotnet run
# 需要 XNA dll 在 /tmp/opencode/xna40 或自行调整 Program.cs 中的路径
```

> 注意: 产物 dll 引用 `Microsoft.Xna.Framework 4.0.0.0`, 运行时需要 Windows 游戏进程能提供 XNA (游戏自带或 GAC)。本项目仅在 Linux 上验证到**编译通过**, 运行测试请在 Windows 的 tPlainModLoader 中进行。

## 限制与风险

- **联机不做同步**: 堆叠上限要求双方配置一致; 渔夫任务状态、无限增益为本地行为, 多人不保证服务器权威一致。
- **建议单人使用**。
- `setting.json` 修改即时生效, 但**不要在 tPlainModLoader 内反复热重载**本模组 (Harmony 补丁重载问题), 变更后建议重启加载器 (加载器 README 自述问题)。
- 1.4.5 移除了 `DamageClass`, 堆叠功能以"原版 maxStack=1 的物品不动"作为近战排除的等价策略 (原版近战武器本就单堆叠)。

## 后续规划 (待动工)

已完成三批共 31 项 (41 个开关分组)。基于对 ImproveGame 全仓的系统梳理 (A 组纯补丁 60+ 项), 下一批候选 (均无新物品/无网络依赖):

- 死亡保留增益 (`Player.UpdateDead` 快照恢复, 需反编译 buff 清除段)
- 召唤物/投掷武器/电线不消耗 (使用后扣 stack 的挂点待定)
- 随身旗帜/随身增益站 (`SceneMetrics` 写入)
- 专家/大师复活时间缩短、摔落保护 (`Player.noFallDmg` 每帧)
- 弹药不消耗 (`Player.PickAmmo` 的 `dontConsume` 入参 prefix 改写, 已核对)
- 鱼饵不消耗 (`ItemCheck_CheckFishingBobber_ConsumeBait`, 已核对)
- 无限飞行 (`wingTime`+`wings`, 已核对)、冲刺无 CD (`dashDelay`, 已核对)
- 满渔力 (`PlayerFishingConditions.FinalFishingLevel`, 已核对)、免费商店 (`Item.GetStoreValue`, 已核对)
- 摇树必掉水果、南瓜/生命果生长加速、图鉴快速解锁、护士一键治疗、怪物金币倍率

已核对确认的 1.4.5 变化 (可用 `tools/SymbolCheck` 复查):
- `PlayerSleepingHelper.DoesPlayerHaveReasonToActUpInBed` 已移除 → "睡觉不受限制"需另找打断入口
- **失焦暂停机制已从 1.4.5 移除** (`Main.hasFocus` 字段不存在, `DoUpdate` 无失焦早退, 仅 `ThrottleWhenInactive` 降帧) → "失焦继续运行"无需补丁
- `Recipe.FindRecipes` 已不存在 → 配方刷新入口为 `Recipe.UpdateRecipeList` (打开背包时由 `Main.DrawInventory` 调用), 便携制作站已据此实现
- `Item.netID` 不存在 (vanilla) → 任务鱼判定用 `Item.type` 匹配 `Main.anglerQuestItemNetIDs`
- `Sandstorm` 移至 `Terraria.GameContent.Events`; `PlayerSleepingHelper` 移至 `Terraria.GameContent`; `ShopHelper` 移至 `Terraria.GameContent`; `TileLightScanner` 在 `Terraria.Graphics.Light`
- `Player.PickTile` 为 4 参 (多 `dealDamageAsIfBaseNumberIs`); `Main.DamageVar` 为 2 参 `(float dmg, float luck)`; `Tile` 用 `nactive()`/`type` 访问
- 晶塔校验集中在 `TeleportPylonsSystem.HandleTeleportRequest` (NPC/环境两项 private 判定); 放置唯一限制为 `HasPylonOfType` (世界同类唯一)
- 旗帜系统重构为 `Terraria.GameContent.BannerSystem` (阈值仍读 `ItemID.Sets.KillsToBanner`)
- `Player.tileRangeX/Y` 为 static 字段; `Main.CanUpdateGameplay` 是加载期开关与失焦无关

## 构建 (Build)

环境: .NET SDK 8+ (目标框架 `net472`, 由 NuGet 包 `Microsoft.NETFramework.ReferenceAssemblies` 提供, Windows / Linux 均可编译):

```bash
dotnet build -c Release
```

编译期引用位于 `dll/` (**不入库**, 版权归各自所有者, 需自行准备**):

| 文件 | 来源 |
| --- | --- |
| `Terraria_v1.4.5.8_ref.exe`、`ReLogic_ref.dll` | 由游戏本体 v1.4.5.8 生成的引用程序集 (仅 public API) |
| `Microsoft.Xna.Framework*.dll` | XNA Framework 4.0 (游戏运行时自带) |
| `tContentPatch.dll` | tPlainModLoader 发行包 |
| `0Harmony.dll` | HarmonyX (随加载器分发) |
| `Newtonsoft.Json.dll` | 游戏目录 |

构建输出到 csproj 的 `OutputPath` (默认 `下载/Mods/ImproveGameLite/`, 可自行改为任意 mod 目录), 并自动把 `Resource/info.json`、`Resource/loadConfig.json`、`Resource/ico.png` 拷贝到输出根目录 — 即成品 mod 文件夹。

## 许可

MIT License, 详见 [LICENSE](LICENSE)。功能参考 [ImproveGame](https://github.com/487666123/ImproveGame) (MIT), 致谢见文末。

## 致谢

- [ImproveGame](https://github.com/487666123/ImproveGame) (MIT License, © ImproveGame Team) — 功能设计与逻辑参考
- [tPlainModLoader](https://github.com/github-user-64/tPlainModLoader) (MIT) — 加载器与 tContentPatch 框架
- [tPlainMod](https://github.com/AmourLing/tPlainMod) — mod 工程结构范本

MIT © 2026

## 相关项目

- [tPlainModLoader](https://github.com/github-user-64/tPlainModLoader)
- [流光叠影 · LightsAndShadows-TPML](https://github.com/misuOVO/LightsAndShadows-TPML)
- [光之女皇 视觉重铸 · EmpressVisualReforge](https://github.com/misuOVO/EmpressVisualReforge)

