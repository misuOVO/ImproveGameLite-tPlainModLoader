using System.Collections.Generic;
using HarmonyLib;
using Terraria;
using Terraria.ID;

namespace ImproveGameLite
{
    /// <summary>
    /// 召唤物/鱼饵不消耗 (参考 ImproveGame NoConsume_SummonItem):
    /// 1. 通用消耗: 1.4.5 预留了 Player.CanConsumeConsumableItem 钩子 (方法体仅 return true),
    ///    ItemCheck 用它的结果控制 stack-- (V_67), 返回 false = 使用不扣数量, 不影响使用本身;
    ///    ForceConsumption (强制消耗表) 在其后覆盖, 仅含 ID 11, 不与召唤物冲突
    /// 2. 鱼饵消耗 (松露虫钓光女): Player.ItemCheck_CheckFishingBobber_ConsumeBait
    ///    prefix 短路后重放原版的"查找鱼饵槽"逻辑, 只报告 baitTypeUsed 不扣 stack
    /// </summary>
    internal static class NoConsume
    {
        /// <summary>BOSS 召唤物 (抄自 ImproveGame Core/Lookups.cs BossSummonItems, 1.4.5 ID 不变);
        /// 松露虫不走 ItemCheck 消耗路径, 由鱼饵补丁特判; 向导巫毒娃娃原版即特殊消耗, 不在此列</summary>
        public static readonly HashSet<int> BossSummons = new HashSet<int>
        {
            ItemID.SlimeCrown,              // 史莱姆皇冠
            ItemID.SuspiciousLookingEye,    // 可疑眼球
            ItemID.WormFood,                // 腐化者食物 (世吞)
            ItemID.BloodySpine,             // 血腥脊椎 (克脑)
            ItemID.Abeemination,            // 蜂蜜块 (蜂后)
            ItemID.DeerThing,               // 鹿玩意儿 (肉山)
            ItemID.QueenSlimeCrystal,       // 史莱姆皇后水晶
            ItemID.MechanicalEye,           // 机械魔眼 (双子)
            ItemID.MechanicalWorm,          // 机械蠕虫 (毁灭者)
            ItemID.MechanicalSkull,         // 机械骷髅头
            ItemID.LihzahrdPowerCell,       // 蜥蜴能量电池 (石巨人)
            ItemID.CelestialSigil,          // 天界符 (月亮领主)
            ItemID.MechdusaSummon,          // 奥库瑞姆剃刀 (机械美杜莎)
            ItemID.EmpressButterfly,        // 七彩草蛉 (光之女皇)
        };
    }

    /// <summary>BOSS 召唤物不消耗 (含七彩草蛉/蜥蜴能量电池)</summary>
    [HarmonyPatch(typeof(Player), nameof(Player.CanConsumeConsumableItem))]
    internal static class Patch_NoConsumeSummon
    {
        private static bool Prefix(Item item, ref bool __result)
        {
            if (Setting.data == null || !Setting.data.NoConsumeSummon || item == null) return true;
            if (NoConsume.BossSummons.Contains(item.type))
            {
                __result = false;
                return false; // 跳过原判定: 使用不扣数量
            }
            return true;
        }
    }

    /// <summary>
    /// 召唤物免消耗的兜底守卫: 每帧 ItemCheck 前快照手持召唤物的堆叠, 结束时若本帧被扣则还原。
    /// 即使 CanConsumeConsumableItem 钩子因版本差异/补丁冲突失效, 消耗也会被还原 (双保险)。
    /// 干预条件极窄: 同帧、同槽位、同 type 且 stack 减少 —— 召唤物只有"被消耗"这一种合法扣减;
    /// 丢弃/交换/用完会改变槽位内容 (type 变 0 或换物), 不会被误恢复。
    /// </summary>
    [HarmonyPatch(typeof(Player), nameof(Player.ItemCheck))]
    internal static class Patch_NoConsumeSummonGuard
    {
        private static int _type;
        private static int _stack;

        private static void Prefix(Player __instance)
        {
            _type = 0;
            _stack = 0;
            var d = Setting.data;
            if (d == null || !d.NoConsumeSummon) return;
            if (__instance == null || __instance.inventory == null) return;
            if (__instance.whoAmI != Main.myPlayer) return;
            Item it = __instance.inventory[__instance.selectedItem];
            if (it == null || !NoConsume.BossSummons.Contains(it.type)) return;
            _type = it.type;
            _stack = it.stack;
        }

        private static void Postfix(Player __instance)
        {
            if (_type == 0 || __instance == null || __instance.inventory == null) return;
            Item it = __instance.inventory[__instance.selectedItem];
            if (it == null || it.type != _type) return;
            if (it.stack < _stack) it.stack = _stack; // 本帧被消耗 → 还原
            _type = 0;
        }
    }

    /// <summary>鱼饵不消耗: 松露虫在"BOSS召唤物不消耗"开启时同样免消耗 (用于钓光之女皇)</summary>
    [HarmonyPatch(typeof(Player), "ItemCheck_CheckFishingBobber_ConsumeBait")]
    internal static class Patch_NoConsumeBait
    {
        private static bool Prefix(Player __instance, Projectile bobber, ref int baitTypeUsed, ref bool __result)
        {
            var d = Setting.data;
            int baitType = (int)bobber.localAI[2]; // 浮标记录的鱼饵类型

            bool free = d.NoConsumeBait || (d.NoConsumeSummon && baitType == ItemID.TruffleWorm);
            if (!free)
            {
                baitTypeUsed = 0;
                return true; // 走原版 (正常消耗)
            }

            // 重放原版查找: 仅报告鱼饵类型, 不扣 stack (原版顺序: 鱼饵槽 54-57, 再背包 0-49)
            // 返回值语义: 调用方 PullFishingBobbers 以 true 表示"鱼饵可用, 可给渔获" (原版找到分支恒 true),
            // 短路跳过时必须显式设置 __result, 否则钓上来的鱼会消失
            baitTypeUsed = 0;
            Item[] inv = __instance.inventory;
            for (int i = 54; i < 58; ++i)
                if (inv[i].stack > 0 && inv[i].type == baitType)
                { baitTypeUsed = inv[i].type; __result = true; return false; }
            for (int i = 0; i < 50; ++i)
                if (inv[i].stack > 0 && inv[i].type == baitType)
                { baitTypeUsed = inv[i].type; __result = true; return false; }
            __result = false;
            return false; // 没找到: 等价原版"无鱼饵"分支 (原版返回 false 且不给渔获)
        }
    }
}
