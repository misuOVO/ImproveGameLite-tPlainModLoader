using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using tContentPatch;
using tContentPatch.Content.UI;
using tContentPatch.Content.UI.ModSet;
using Terraria;
using Terraria.UI;

namespace ImproveGameLite
{
    /// <summary>
    /// 功能开关与参数, 保存在模组文件夹 setting.json
    /// </summary>
    public class Setting : ModSetting
    {
        public class Data
        {
            [JsonProperty("最大堆叠")] public int MaxStack = 9999;
            [JsonProperty("死亡不掉落墓碑")] public bool NoTombstone = true;
            [JsonProperty("渔夫任务无冷却")] public bool NoAnglerQuestCD = true;
            [JsonProperty("渔夫无冷却时换新任务")] public bool AnglerSwapQuest = false;
            [JsonProperty("无限增益")] public bool InfiniteBuff = true;
            [JsonProperty("无限增益排除负面")] public bool InfiniteBuffSkipDebuff = true;
            [JsonProperty("无限增益续期秒数")] public float InBuffRenewSec = 20f;
            [JsonProperty("钓鱼池无大小惩罚")] public bool NoPondPenalty = true;
            [JsonProperty("BOSS召唤物不消耗")] public bool NoConsumeSummon = true;
            [JsonProperty("鱼饵不消耗")] public bool NoConsumeBait = false;
            [JsonProperty("多重钓鱼")] public bool MultiFish = false;
            [JsonProperty("一键抛满线")] public bool AutoCastLine = false;
            [JsonProperty("游戏时钟")] public bool ClockDisplay = false;
            [JsonProperty("时钟快捷键")] public string ClockKey = "P";
            [JsonProperty("冻结时间")] public bool FreezeTime = false;
            [JsonProperty("时钟雨模式")] public int ClockRain = 0;      // 0=原版 1=强制下雨 2=强制停雨
            [JsonProperty("时钟雨量")] public float RainStrength = 0.5f; // 0~1, 时钟面板滑条控制
            [JsonProperty("鱼线数量")] public int FishLineCount = 3;
            [JsonProperty("水晶水果快速使用")] public bool FastCrystal = true;
            [JsonProperty("任务鱼可堆叠")] public bool QuestFishStack = true;
            [JsonProperty("伤害无波动")] public bool DamageNoVar = false;
            [JsonProperty("锁定晴天")] public bool NoRain = false;
            [JsonProperty("锁定雨天")] public bool LockRain = false;
            [JsonProperty("禁止沙尘暴")] public bool NoSandstorm = false;
            [JsonProperty("禁止血月")] public bool NoBloodMoon = false;
            [JsonProperty("禁止日食")] public bool NoEclipse = false;
            [JsonProperty("便携制作站")] public bool PortableStation = true;
            [JsonProperty("连锁挖矿")] public bool VeinMine = false;
            [JsonProperty("连锁挖矿上限")] public int VeinMineLimit = 100;
            [JsonProperty("晶塔放置无限制")] public bool PylonNoPlaceLimit = false;
            [JsonProperty("晶塔无需在旁边")] public bool PylonNoNear = false;
            [JsonProperty("晶塔无视NPC数量")] public bool PylonNoNPC = false;
            [JsonProperty("晶塔无视生物群系")] public bool PylonNoBiome = false;
            [JsonProperty("床随地设重生点")] public bool BedAnywhere = true;
            [JsonProperty("复活满血")] public bool RespawnFullHP = true;
            [JsonProperty("快速复活")] public bool QuickRespawn = true;
            [JsonProperty("快速复活秒数")] public float QuickRespawnSec = 1.5f;
            [JsonProperty("旅商永不离开")] public bool TravelNPCStay = true;
            [JsonProperty("商店固定最低价")] public bool ShopMinPrice = false;
            [JsonProperty("商店价格系数")] public float ShopPrice = 0.8f;
            [JsonProperty("减益用经典时长")] public bool ClassicDebuffTime = true;
            [JsonProperty("光照不被阻挡")] public bool LightNotBlocked = false;
            [JsonProperty("队内传送免虫洞药水")] public bool UnityNoPotion = true;
            [JsonProperty("拾取范围提升")] public bool BigGrabRange = true;
            [JsonProperty("拾取范围增量")] public int GrabRangePx = 128;
            [JsonProperty("放置挖掘范围提升")] public bool TileRangePlus = true;
            [JsonProperty("放置挖掘距离")] public int TileRange = 7;
            [JsonProperty("传送镜瞬发")] public bool InstantMirror = true;
            [JsonProperty("传送镜读条")] public int MirrorTime = 15;
            [JsonProperty("工具使用加速")] public bool FastTools = true;
            [JsonProperty("工具使用倍率")] public float FastToolsRate = 0.5f;
            [JsonProperty("阻止腐化猩红蔓延")] public bool NoBiomeSpread = false;
            [JsonProperty("刷怪倍率")] public int SpawnRateMult = 1;
            [JsonProperty("城镇NPC可住腐化猩红")] public bool NPCLiveInEvil = true;
            [JsonProperty("草药随时可收")] public bool HerbAlwaysReady = true;
            [JsonProperty("草药生长加速")] public bool HerbGrowFast = true;
            [JsonProperty("草药生长判定")] public int HerbGrowN = 1;
            [JsonProperty("旗帜一杀即得")] public bool BannerOneKill = true;
            [JsonProperty("大背包快捷键")] public string BigBagKey = "F";
            [JsonProperty("视野缩放限制突破")] public bool ZoomUnlimit = true;
            [JsonProperty("视野缩放范围倍数")] public float ZoomRange = 4f;
            [JsonProperty("大背包")] public List<BagItem> BigBagItems = new List<BagItem>();
            [JsonProperty("大背包每排列数")] public int BigBagColumns = 10;
        }

        /// <summary>
        /// 单个条目定义: 可含布尔开关 (Get/Set) 与可选数值滑条 (Param*, GetP/SetP),
        /// 模组设置界面与 QuickSetting 联动共用
        /// </summary>
        internal class SwitchDef
        {
            public string Group;
            public string Text;
            public Func<Data, bool> Get;          // null = 纯滑条条目 (无开关)
            public Action<Data, bool> Set;
            public string ParamText;              // null = 无参数滑条
            public bool ParamIsInt;
            public float ParamMin;
            public float ParamMax;
            public Func<Data, float> GetP;
            public Action<Data, float> SetP;
            public string KeyText;                // null = 无按键绑定行
            public Func<Data, string> GetKey;
            public Action<Data, string> SetKey;
        }

        /// <summary>全部条目 (顺序即界面顺序; 分组名用于 QuickSetting 页签与设置界面前缀)</summary>
        internal static readonly SwitchDef[] Switches = new SwitchDef[]
        {
            new SwitchDef { Group = "物品与钓鱼", Text = "最大堆叠 (1=原版)",
                ParamText = "最大堆叠", ParamIsInt = true, ParamMin = 1, ParamMax = 9999,
                GetP = d => d.MaxStack, SetP = (d, v) => d.MaxStack = (int)v },
            new SwitchDef { Group = "物品与钓鱼", Text = "水晶/生命果快速使用 (连点+加速)", Get = d => d.FastCrystal, Set = (d, v) => d.FastCrystal = v },
            new SwitchDef { Group = "物品与钓鱼", Text = "任务鱼可堆叠", Get = d => d.QuestFishStack, Set = (d, v) => d.QuestFishStack = v },
            new SwitchDef { Group = "物品与钓鱼", Text = "伤害无波动 (固定伤害值)", Get = d => d.DamageNoVar, Set = (d, v) => d.DamageNoVar = v },
            new SwitchDef { Group = "物品与钓鱼", Text = "传送镜/手机/海螺瞬发", Get = d => d.InstantMirror, Set = (d, v) => d.InstantMirror = v,
                ParamText = "瞬发读条 (tick, 原版40)", ParamIsInt = true, ParamMin = 1, ParamMax = 60,
                GetP = d => d.MirrorTime, SetP = (d, v) => d.MirrorTime = (int)v },
            new SwitchDef { Group = "物品与钓鱼", Text = "工具使用加速 (镐锤斧)", Get = d => d.FastTools, Set = (d, v) => d.FastTools = v,
                ParamText = "使用时间倍率 (越小越快)", ParamMin = 0.25f, ParamMax = 1f,
                GetP = d => d.FastToolsRate, SetP = (d, v) => d.FastToolsRate = v },
            new SwitchDef { Group = "物品与钓鱼", Text = "钓鱼池无大小惩罚", Get = d => d.NoPondPenalty, Set = (d, v) => d.NoPondPenalty = v },
            new SwitchDef { Group = "物品与钓鱼", Text = "BOSS召唤物不消耗 (含草蛉/能量电池/松露虫)", Get = d => d.NoConsumeSummon, Set = (d, v) => d.NoConsumeSummon = v },
            new SwitchDef { Group = "物品与钓鱼", Text = "鱼饵不消耗 (全部鱼饵)", Get = d => d.NoConsumeBait, Set = (d, v) => d.NoConsumeBait = v },
            new SwitchDef { Group = "物品与钓鱼", Text = "多重钓鱼 (抛多线, 一咬全咬)", Get = d => d.MultiFish, Set = (d, v) => d.MultiFish = v,
                ParamText = "鱼线数量", ParamIsInt = true, ParamMin = 1, ParamMax = 10,
                GetP = d => d.FishLineCount, SetP = (d, v) => d.FishLineCount = (int)v },
            new SwitchDef { Group = "物品与钓鱼", Text = "一键抛满线 (手持鱼竿自动连抛至线数上限, 不自动收线)", Get = d => d.AutoCastLine, Set = (d, v) => d.AutoCastLine = v },
            new SwitchDef { Group = "物品与钓鱼", Text = "渔夫任务无冷却", Get = d => d.NoAnglerQuestCD, Set = (d, v) => d.NoAnglerQuestCD = v },
            new SwitchDef { Group = "物品与钓鱼", Text = null,
                ParamText = "大背包每排列数", ParamIsInt = true, ParamMin = 5, ParamMax = 20,
                GetP = d => d.BigBagColumns, SetP = (d, v) => d.BigBagColumns = (int)v },
            new SwitchDef { Group = "物品与钓鱼", Text = "无冷却时换新任务 (关=重复同一任务)", Get = d => d.AnglerSwapQuest, Set = (d, v) => d.AnglerSwapQuest = v },

            new SwitchDef { Group = "世界与天气", Text = "游戏时钟 (右上角显示游戏时刻, 可一键改时间)", Get = d => d.ClockDisplay, Set = (d, v) => d.ClockDisplay = v },
            new SwitchDef { Group = "世界与天气", Text = "冻结时间 (日夜停止流动, 时钟面板同步显示)", Get = d => d.FreezeTime, Set = (d, v) => d.FreezeTime = v },
            new SwitchDef { Group = "世界与天气", Text = "锁定晴天 (优先于锁雨)", Get = d => d.NoRain, Set = (d, v) => d.NoRain = v },
            new SwitchDef { Group = "世界与天气", Text = "锁定雨天 (持续小雨)", Get = d => d.LockRain, Set = (d, v) => d.LockRain = v },
            new SwitchDef { Group = "世界与天气", Text = "禁止沙尘暴", Get = d => d.NoSandstorm, Set = (d, v) => d.NoSandstorm = v },
            new SwitchDef { Group = "世界与天气", Text = "禁止血月", Get = d => d.NoBloodMoon, Set = (d, v) => d.NoBloodMoon = v },
            new SwitchDef { Group = "世界与天气", Text = "禁止日食", Get = d => d.NoEclipse, Set = (d, v) => d.NoEclipse = v },
            new SwitchDef { Group = "世界与天气", Text = "便携制作站 (背包内物品即制作站)", Get = d => d.PortableStation, Set = (d, v) => d.PortableStation = v },
            new SwitchDef { Group = "世界与天气", Text = "连锁挖矿 (挖掉后连锁同类, 单人)", Get = d => d.VeinMine, Set = (d, v) => d.VeinMine = v,
                ParamText = "单帧上限 (过大可能卡顿)", ParamIsInt = true, ParamMin = 1, ParamMax = 1000,
                GetP = d => d.VeinMineLimit, SetP = (d, v) => d.VeinMineLimit = (int)v },
            new SwitchDef { Group = "世界与天气", Text = "旅商永不离开", Get = d => d.TravelNPCStay, Set = (d, v) => d.TravelNPCStay = v },
            new SwitchDef { Group = "世界与天气", Text = "商店固定低价", Get = d => d.ShopMinPrice, Set = (d, v) => d.ShopMinPrice = v,
                ParamText = "价格系数 (0.8=必卖晶塔)", ParamMin = 0.5f, ParamMax = 1.2f,
                GetP = d => d.ShopPrice, SetP = (d, v) => d.ShopPrice = v },
            new SwitchDef { Group = "世界与天气", Text = "阻止腐化猩红蔓延", Get = d => d.NoBiomeSpread, Set = (d, v) => d.NoBiomeSpread = v },
            new SwitchDef { Group = "世界与天气", Text = "城镇NPC可住腐化猩红", Get = d => d.NPCLiveInEvil, Set = (d, v) => d.NPCLiveInEvil = v },
            new SwitchDef { Group = "世界与天气", Text = null,
                ParamText = "刷怪倍率 (1=原版, 越大刷得越快)", ParamIsInt = true, ParamMin = 1, ParamMax = 100,
                GetP = d => d.SpawnRateMult, SetP = (d, v) => d.SpawnRateMult = (int)v },

            new SwitchDef { Group = "晶塔", Text = "放置无限制 (可放多个同类)", Get = d => d.PylonNoPlaceLimit, Set = (d, v) => d.PylonNoPlaceLimit = v },
            new SwitchDef { Group = "晶塔", Text = "无需站在晶塔旁 (地图直接传)", Get = d => d.PylonNoNear, Set = (d, v) => d.PylonNoNear = v },
            new SwitchDef { Group = "晶塔", Text = "无视NPC数量要求", Get = d => d.PylonNoNPC, Set = (d, v) => d.PylonNoNPC = v },
            new SwitchDef { Group = "晶塔", Text = "无视生物群系 (猩红腐化可用)", Get = d => d.PylonNoBiome, Set = (d, v) => d.PylonNoBiome = v },

            new SwitchDef { Group = "生存与移动", Text = "死亡不掉落墓碑", Get = d => d.NoTombstone, Set = (d, v) => d.NoTombstone = v },
            new SwitchDef { Group = "生存与移动", Text = "无限增益", Get = d => d.InfiniteBuff, Set = (d, v) => d.InfiniteBuff = v,
                ParamText = "续期阈值 (秒, 剩余低于即续)", ParamMin = 1f, ParamMax = 60f,
                GetP = d => d.InBuffRenewSec, SetP = (d, v) => d.InBuffRenewSec = v },
            new SwitchDef { Group = "生存与移动", Text = "无限增益排除负面效果", Get = d => d.InfiniteBuffSkipDebuff, Set = (d, v) => d.InfiniteBuffSkipDebuff = v },
            new SwitchDef { Group = "生存与移动", Text = "床随地设置重生点", Get = d => d.BedAnywhere, Set = (d, v) => d.BedAnywhere = v },
            new SwitchDef { Group = "生存与移动", Text = "复活满血", Get = d => d.RespawnFullHP, Set = (d, v) => d.RespawnFullHP = v },
            new SwitchDef { Group = "生存与移动", Text = "快速复活", Get = d => d.QuickRespawn, Set = (d, v) => d.QuickRespawn = v,
                ParamText = "复活秒数 (原版15)", ParamMin = 0.5f, ParamMax = 15f,
                GetP = d => d.QuickRespawnSec, SetP = (d, v) => d.QuickRespawnSec = v },
            new SwitchDef { Group = "生存与移动", Text = "减益用经典时长 (专家不再加倍)", Get = d => d.ClassicDebuffTime, Set = (d, v) => d.ClassicDebuffTime = v },
            new SwitchDef { Group = "生存与移动", Text = "光照不被阻挡", Get = d => d.LightNotBlocked, Set = (d, v) => d.LightNotBlocked = v },
            new SwitchDef { Group = "生存与移动", Text = "队内传送免虫洞药水", Get = d => d.UnityNoPotion, Set = (d, v) => d.UnityNoPotion = v },
            new SwitchDef { Group = "生存与移动", Text = "拾取范围提升", Get = d => d.BigGrabRange, Set = (d, v) => d.BigGrabRange = v,
                ParamText = "增量 (像素, 原版约900)", ParamIsInt = true, ParamMin = 0, ParamMax = 500,
                GetP = d => d.GrabRangePx, SetP = (d, v) => d.GrabRangePx = (int)v },
            new SwitchDef { Group = "生存与移动", Text = "视野缩放限制突破 (+/- 键, 关回原版1~2倍)", Get = d => d.ZoomUnlimit, Set = (d, v) => d.ZoomUnlimit = v,
                ParamText = "缩放范围倍数 (4=1/4~4倍)", ParamMin = 2f, ParamMax = 20f,
                GetP = d => d.ZoomRange, SetP = (d, v) => d.ZoomRange = v },
            new SwitchDef { Group = "生存与移动", Text = "放置/挖掘范围提升", Get = d => d.TileRangePlus, Set = (d, v) => d.TileRangePlus = v,
                ParamText = "距离 (格, 原版5)", ParamIsInt = true, ParamMin = 5, ParamMax = 20,
                GetP = d => d.TileRange, SetP = (d, v) => d.TileRange = (int)v },

            new SwitchDef { Group = "农业", Text = "草药随时可收", Get = d => d.HerbAlwaysReady, Set = (d, v) => d.HerbAlwaysReady = v },
            new SwitchDef { Group = "农业", Text = "草药生长加速", Get = d => d.HerbGrowFast, Set = (d, v) => d.HerbGrowFast = v,
                ParamText = "生长判定参数 (1=必长, 50=原版)", ParamIsInt = true, ParamMin = 1, ParamMax = 50,
                GetP = d => d.HerbGrowN, SetP = (d, v) => d.HerbGrowN = (int)v },
            new SwitchDef { Group = "农业", Text = "旗帜一杀即得", Get = d => d.BannerOneKill, Set = (d, v) => d.BannerOneKill = v },

            // ===== 快捷键分区 (全部按键绑定行集中于此; 设置界面连续一块, QuickSetting 独立页签) =====
            new SwitchDef { Group = "快捷键", Text = null,
                KeyText = "大背包快捷键 (点击后按新键, Esc 取消; 开关大背包)",
                GetKey = d => d.BigBagKey, SetKey = (d, v) => d.BigBagKey = v },
            new SwitchDef { Group = "快捷键", Text = null,
                KeyText = "时钟快捷键 (点击后按新键, Esc 取消; 开关时钟面板)",
                GetKey = d => d.ClockKey, SetKey = (d, v) => d.ClockKey = v },
        };

        public static Data data = new Data();

        /// <summary>本实例引用 (NeedSave 是实例属性, 静态开关创建处需要)</summary>
        private static Setting instance;

        /// <summary>上次真正写盘的时间 (ms), 用于节流</summary>
        private static long _lastSaveTick;
        /// <summary>节流期间有未落盘的改动, 下次调用必存</summary>
        private static bool _saveScheduled;

        /// <summary>
        /// 请求保存。框架的 Save() 只在设置界面点「保存」按钮时才落盘,
        /// 大背包物品这类运行时数据靠它 = 直接关游戏就丢; 所以这里标脏后立刻写盘 (500ms 节流)。
        /// </summary>
        internal static void MarkDirty()
        {
            if (instance == null) return;
            instance.NeedSave = true;
            _saveScheduled = true;
            SaveNow(false);
        }

        /// <summary>立即写盘 (force=true 跳过节流, 退出世界/退出游戏时用)</summary>
        internal static void SaveNow(bool force)
        {
            if (instance == null) return;
            long now = System.DateTime.UtcNow.Ticks / System.TimeSpan.TicksPerMillisecond;
            if (!force)
            {
                if (!_saveScheduled) return;
                if (now - _lastSaveTick < 500) return; // 节流: 留给下一次调用/退出兜底
            }
            _lastSaveTick = now;
            _saveScheduled = false;
            try
            {
                instance.NeedSave = true;
                instance.Save();
            }
            catch (System.Exception ex)
            {
                PondMod.LogRuntimeError("Setting.SaveNow: " + ex);
            }
        }

        public override string Name => "功能开关";
        public override string Title => "更好的体验Lite: 功能开关";
        public override string FilePath => "setting.json";
        public override Type DataType => typeof(Data);

        public override void Load(object v)
        {
            instance = this;
            if (v is Data d) data = d;
            else
            {
                SetDefault();
                Save();
            }
        }

        public override void SetDefault() => data = new Data();

        public override object GetSaveData() => data;

        /// <summary>模组设置界面: 全部条目平铺 (带 [分组] 前缀)</summary>
        public override UIElement GetUI()
        {
            instance = this;

            var sv = new UIScrollViewer2();
            sv.Width.Set(0, 1f);
            sv.Height.Set(0, 1f);

            foreach (SwitchDef def in Switches)
                foreach (UIElement ui in CreateItemUIs(def, true))
                    sv.AddChild(ui);

            return sv;
        }

        /// <summary>
        /// 创建条目的全部 UI (开关和/或滑条, 不挂载到任何父级)。
        /// withGroupPrefix 用于模组设置界面平铺显示; QuickSetting 页签内不加前缀 (页签名已含分组)
        /// </summary>
        internal static List<UIElement> CreateItemUIs(SwitchDef def, bool withGroupPrefix)
        {
            var list = new List<UIElement>();
            string prefix = withGroupPrefix ? $"[{def.Group}] " : "";

            if (def.Get != null)
                list.Add(CreateSwitch(prefix + def.Text, def.Get, def.Set));
            if (def.ParamText != null)
                list.Add(CreateSlider(prefix + def.ParamText, def));
            if (def.KeyText != null)
                list.Add(new KeyBindRow(prefix + def.KeyText, def.GetKey, def.SetKey));

            return list;
        }

        private static UIElement CreateSwitch(string text, Func<Data, bool> get, Action<Data, bool> set)
        {
            var s = new UIItemSwitch(null, text);
            s.OnUpdate += _ =>
            {
                if (data == null) return;
                s.SetVal(get(data));
                if (s.IsMouseHovering) Main.instance.MouseText(text);
            };
            s.OnValUpdate += v =>
            {
                if (data == null || get(data) == v) return;
                set(data, v);
                if (instance != null) instance.NeedSave = true;
            };
            return s;
        }

        /// <summary>
        /// 参数行: 左侧滑条 + 右侧直接输入框。
        /// 输入框失焦 (回车/点击别处) 提交, 可输入超出滑条范围的值 (硬边界 0 ~ 1,000,000);
        /// 超范围值时滑条显示停在端点且不回写配置, 显示以输入框为准
        /// </summary>
        private static UIElement CreateSlider(string text, SwitchDef def)
        {
            UIElement row = new UIElement();
            row.Width.Set(0, 1f);
            row.Height.Pixels = 30; // 与开关行同高: QuickSetting 按固定行距排版, 高行会盖住下一个功能项

            // 自绘紧凑滑条 (LiteSlider): 所有绘制严格限制在行内, 不会溢出盖住相邻功能项文字。
            // 每帧直接读配置显示; 超范围值时滑块停靠端点而文字显示真实值; 拖动即写配置。
            LiteSlider s = new LiteSlider
            {
                Label = text,
                Min = def.ParamMin,
                Max = def.ParamMax,
                IsInt = def.ParamIsInt,
                Get = () => data == null ? 0f : def.GetP(data),
                Set = v =>
                {
                    if (data == null) return;
                    if (Math.Abs(def.GetP(data) - v) < 0.001f) return;
                    def.SetP(data, v);
                    if (instance != null) instance.NeedSave = true;
                }
            };
            s.Width.Set(0, 0.66f);
            s.Height.Pixels = 30;
            row.Append(s);

            UIItemTextBox box = new UIItemTextBox("", 16, null, ""); // 占位文字留空: 原「输入」二字与滑条行视觉重叠
            box.Width.Set(0, 0.34f);
            box.HAlign = 1f;
            box.TextBoxWidth = new StyleDimension(-8, 1f);

            box.OnUpdate += _ =>
            {
                if (data == null || box.Focus) return; // 正在输入时不覆盖
                float v = def.GetP(data);
                string want = def.ParamIsInt ? ((int)v).ToString() : v.ToString("0.##");
                if (box.GetText() != want) box.SetText(want);
            };
            box.OnLostFocus += () =>
            {
                if (data == null) return;
                string current = box.GetText();
                float parsed;
                if (!float.TryParse(current, out parsed))
                {
                    // 解析失败: 恢复为配置值
                    float v = def.GetP(data);
                    box.SetText(def.ParamIsInt ? ((int)v).ToString() : v.ToString("0.##"));
                    return;
                }
                // 硬边界 (远宽于滑条): 允许自定义超出滑条范围的值
                if (def.ParamIsInt)
                {
                    if (parsed < 0f) parsed = 0f;
                    if (parsed > 1000000f) parsed = 1000000f;
                    parsed = (int)parsed;
                }
                else
                {
                    if (parsed < 0.01f) parsed = 0.01f;
                    if (parsed > 1000000f) parsed = 1000000f;
                }

                if (Math.Abs(def.GetP(data) - parsed) >= 0.001f)
                {
                    def.SetP(data, parsed);
                    if (instance != null) instance.NeedSave = true;
                }
                string want = def.ParamIsInt ? ((int)parsed).ToString() : parsed.ToString("0.##");
                if (box.GetText() != want) box.SetText(want);
            };
            row.Append(box);

            return row;
        }
    }
}
