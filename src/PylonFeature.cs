using HarmonyLib;
using Terraria.GameContent;

namespace ImproveGameLite
{
    /// <summary>
    /// 晶塔四开关 (参考 ImproveGame PylonModify + NoPylonRestrictions, 对应其 4 个配置项):
    /// 1. 放置不受限制: 原版世界内同类型晶塔唯一 (HasPylonOfType 拒绝二次放置),
    ///    该方法全模块仅放置预览/网络放置两处调用, postfix 恒 false 即可放多个同类
    /// 2. 无需在晶塔旁: IsPlayerNearAPylon (交互范围 597 号晶塔 tile) 恒 true,
    ///    地图点击晶塔菜单与传送起点检查均通过 = 地图任意处传送
    /// 3. 无视 NPC 数量: DoesPylonHaveEnoughNPCsAroundIt (HandleTeleportRequest 内校验) 恒 true
    /// 4. 无视生物群系: DoesPylonAcceptTeleportation 是传送环境总判定
    ///    (SceneMetrics 丛林/雪/沙漠/菇/神圣/猩红/腐化/微光), 恒 true 即猩红腐化晶塔通用
    /// 注意: 校验发生在 HandleTeleportRequest (单机也走 loopback 网络包), 单人语义;
    /// 联机时校验由服务端执行, 客户端配置不生效
    /// </summary>

    /// <summary>放置不受限制: 可放置多个同类型晶塔</summary>
    [HarmonyPatch(typeof(TeleportPylonsSystem), nameof(TeleportPylonsSystem.HasPylonOfType))]
    internal static class Patch_PylonHasType
    {
        private static void Postfix(ref bool __result)
        {
            // 原版: 世界已有该类型晶塔 → true → 放置被拒; 开关开启时强制 false = 允许多放
            if (__result && Setting.data.PylonNoPlaceLimit)
                __result = false;
        }
    }

    /// <summary>无需站在晶塔旁: 打开地图即可传送</summary>
    [HarmonyPatch(typeof(TeleportPylonsSystem), nameof(TeleportPylonsSystem.IsPlayerNearAPylon))]
    internal static class Patch_PylonNear
    {
        private static bool Prefix(ref bool __result)
        {
            if (!Setting.data.PylonNoNear) return true;
            __result = true;
            return false; // 跳过原方法 (交互范围检查)
        }
    }

    /// <summary>无视 NPC 数量要求 (夜晚/事件加成也一并无视)</summary>
    [HarmonyPatch(typeof(TeleportPylonsSystem), "DoesPylonHaveEnoughNPCsAroundIt")]
    internal static class Patch_PylonNPC
    {
        private static bool Prefix(ref bool __result)
        {
            if (!Setting.data.PylonNoNPC) return true;
            __result = true;
            return false;
        }
    }

    /// <summary>无视生物群系: 猩红/腐化晶塔在任何环境可传送</summary>
    [HarmonyPatch(typeof(TeleportPylonsSystem), "DoesPylonAcceptTeleportation")]
    internal static class Patch_PylonBiome
    {
        private static bool Prefix(ref bool __result)
        {
            if (!Setting.data.PylonNoBiome) return true;
            __result = true;
            return false;
        }
    }
}
