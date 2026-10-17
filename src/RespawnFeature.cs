using HarmonyLib;
using Terraria;
using Terraria.DataStructures;

namespace ImproveGameLite
{
    /// <summary>
    /// 重生相关三开关 (参考 ImproveGame BedEverywhere / QuickRespawn / RespawnWithFullHP)
    /// </summary>

    /// <summary>床随地设置重生点: 跳过原版"床被遮挡+房间合格"检查</summary>
    [HarmonyPatch(typeof(Player), nameof(Player.CheckSpawn))]
    internal static class Patch_CheckSpawn
    {
        private static bool Prefix(ref bool __result)
        {
            if (!Setting.data.BedAnywhere) return true;
            __result = true;
            return false;
        }
    }

    /// <summary>复活满血: 重生进入世界时直接回满</summary>
    [HarmonyPatch(typeof(Player), nameof(Player.Spawn))]
    internal static class Patch_SpawnFullHP
    {
        private static void Postfix(Player __instance)
        {
            if (!Setting.data.RespawnFullHP || Main.gameMenu) return;
            __instance.statLife = __instance.statLifeMax2;
        }
    }
}
