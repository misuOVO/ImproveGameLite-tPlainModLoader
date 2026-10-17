using HarmonyLib;
using Microsoft.Xna.Framework;
using tContentPatch;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Graphics.Light;

namespace ImproveGameLite
{
    /// <summary>
    /// 通用便利补丁集合 (参考 ImproveGame 对应配置):
    /// - 快速复活 (QuickRespawn): respawnTimer 压到 90 tick (1.5 秒), 挂 PatchPlayer.UpdatePostfix
    /// - 放置/挖掘范围提升 (TileRangePlus): tileRangeX/Y 提到 7 格
    /// - 旅商永不离开 (TravelNPCStay): 跳过 WorldGen.UnspawnTravelNPC
    /// - 商店固定最低价 (ShopMinPrice): GetShoppingSettings 返回后 PriceAdjustment 锁 0.8 (最开心档)
    /// - 减益经典时长 (ClassicDebuffTime): 专家/大师的减益时长加成回退为基础上时长
    /// - 光照不被阻挡 (LightNotBlocked): 光穿透物块/墙 (地下探险)
    /// - 队内传送免虫洞药水 (UnityNoPotion): HasUnityPotion 恒 true + TakeUnityPotion 不消耗
    /// - 拾取范围提升 (BigGrabRange): GetItemGrabRange +128px
    /// </summary>
    internal class QoLFeature : PatchPlayer
    {
        public override void UpdatePostfix(Player This, int playerI)
        {
            var d = Setting.data;

            // 快速复活 (仅本地/单人), 秒数可配置
            if (d.QuickRespawn && This.dead &&
                (Main.netMode == 0 || playerI == Main.myPlayer))
            {
                int limit = (int)(d.QuickRespawnSec * 60f);
                if (limit < 1) limit = 1;
                if (This.respawnTimer > limit)
                    This.respawnTimer = limit;
            }

            // 放置/挖掘距离: 原实现在 UpdatePostfix (帧末) 设 tileRangeX, 但原版 Player.Update
            // 开头 (每帧) 就把它重置回 5/3, 帧中的 ItemCheck/IsInTileInteractionRange 看到的仍是 5 格 → 无效。
            // 已改为独立补丁: ItemCheckWrapped prefix (帧内重置后) + GetRanges postfix (见下), 此处不再处理
        }
    }

    /// <summary>
    /// 放置/挖掘范围提升 — 时机修正: 原版 Player.Update 开头每帧重置 Player.tileRangeX/Y = 5/3,
    /// 帧末设置来不及; 改在 ItemCheckWrapped prefix (重置之后、ItemCheck 之前) 设置 static 字段,
    /// 覆盖放置/挖掘/右键交互的 IsInTileInteractionRange 检查
    /// </summary>
    [HarmonyPatch(typeof(Player), "ItemCheckWrapped")]
    internal static class Patch_TileRange_ItemCheck
    {
        private static void Prefix(Player __instance)
        {
            var d = Setting.data;
            if (d == null || !d.TileRangePlus) return;
            if (__instance == null || __instance.whoAmI != Main.myPlayer) return;
            Player.tileRangeX = d.TileRange;
            Player.tileRangeY = d.TileRange;
        }
    }

    /// <summary>
    /// 放置/挖掘范围提升 — 双保险: TileReachCheckSettings.GetRanges 是 1.4.5 范围检查的唯一出口
    /// (IsInTileInteractionRange 全部经过它), postfix 把结果提到配置值;
    /// 若使用 OverrideX/YReach (晶塔等固定范围) 则尊重原值不动
    /// </summary>
    [HarmonyPatch(typeof(TileReachCheckSettings), "GetRanges")]
    internal static class Patch_TileReach_GetRanges
    {
        private static void Postfix(TileReachCheckSettings __instance, ref int x, ref int y)
        {
            var d = Setting.data;
            if (d == null || !d.TileRangePlus) return;
            if (__instance.OverrideXReach.HasValue || __instance.OverrideYReach.HasValue) return;
            int want = d.TileRange;
            if (want < 1) return;
            if (x < want) x = want;
            if (y < want) y = want;
        }
    }

    /// <summary>旅商永不离开</summary>
    [HarmonyPatch(typeof(WorldGen), nameof(WorldGen.UnspawnTravelNPC))]
    internal static class Patch_TravelStay
    {
        private static bool Prefix()
        {
            if (!Setting.data.TravelNPCStay) return true;
            return false; // 跳过离场逻辑
        }
    }

    /// <summary>商店固定低价 (价格系数可配置, 0.8 为原版最开心档, 该值下晶塔必卖)</summary>
    [HarmonyPatch(typeof(ShopHelper), nameof(ShopHelper.GetShoppingSettings))]
    internal static class Patch_ShopPrice
    {
        private static void Postfix(ref ShoppingSettings __result)
        {
            if (Setting.data.ShopMinPrice)
                __result.PriceAdjustment = Setting.data.ShopPrice;
        }
    }

    /// <summary>专家/大师减益时长回退经典: 仅减益生效, 增益不动</summary>
    [HarmonyPatch(typeof(Player), "AddBuff_DetermineBuffTimeToAdd")]
    internal static class Patch_ClassicDebuff
    {
        private static void Postfix(int type, int time, ref int __result)
        {
            if (Setting.data.ClassicDebuffTime && type >= 0 && type < Main.debuff.Length &&
                Main.debuff[type] && __result > time)
                __result = time;
        }
    }

    /// <summary>光照不被物块/墙阻挡</summary>
    [HarmonyPatch(typeof(TileLightScanner), "LightIsBlocked")]
    internal static class Patch_LightNotBlocked
    {
        private static bool Prefix(ref bool __result)
        {
            if (!Setting.data.LightNotBlocked) return true;
            __result = false;
            return false;
        }
    }

    /// <summary>队内传送免虫洞药水: 有药水判定恒通过</summary>
    [HarmonyPatch(typeof(Player), nameof(Player.HasUnityPotion))]
    internal static class Patch_UnityHas
    {
        private static bool Prefix(ref bool __result)
        {
            if (!Setting.data.UnityNoPotion) return true;
            __result = true;
            return false;
        }
    }

    /// <summary>队内传送不消耗虫洞药水</summary>
    [HarmonyPatch(typeof(Player), nameof(Player.TakeUnityPotion))]
    internal static class Patch_UnityTake
    {
        private static bool Prefix() => !Setting.data.UnityNoPotion; // 开启则跳过消耗
    }

    /// <summary>拾取范围提升: WorldItem 重载 (地上掉落物)</summary>
    [HarmonyPatch(typeof(Player), nameof(Player.GetItemGrabRange), new System.Type[] { typeof(WorldItem) })]
    internal static class Patch_GrabRangeWorld
    {
        private static void Postfix(ref int __result)
        {
            if (Setting.data.BigGrabRange) __result += Setting.data.GrabRangePx;
        }
    }

    /// <summary>拾取范围提升: Item 重载</summary>
    [HarmonyPatch(typeof(Player), nameof(Player.GetItemGrabRange), new System.Type[] { typeof(Item) })]
    internal static class Patch_GrabRangeItem
    {
        private static void Postfix(ref int __result)
        {
            if (Setting.data.BigGrabRange) __result += Setting.data.GrabRangePx;
        }
    }
}
