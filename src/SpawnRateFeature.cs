using HarmonyLib;
using Terraria;

namespace ImproveGameLite
{
    /// <summary>
    /// 刷怪倍率: 1.4.5 的自然刷怪链 = Main.DoUpdateInWorld_Inner → NPC.SpawnNPC →
    /// Spawner.SpawnNPC (每玩家) → Spawner.TrySpawnAnNPC → Spawner.GetSpawnRate。
    /// GetSpawnRate 是 static, 返回 (out spawnRate, out maxSpawns) 两个速率值,
    /// postfix 乘倍率: spawnRate 除 N (越小刷得越快), maxSpawns 乘 N (同屏上限),
    /// 不走 IL transpiler。boss 召唤 (SpawnOnPlayer/SpawnBoss) 与城镇NPC (UpdateTime_SpawnTownNPCs)
    /// 不经过此路径, 不受影响。
    /// </summary>
    [HarmonyPatch("Terraria.NPC/Spawner", "GetSpawnRate")]
    internal static class Patch_SpawnRate
    {
        private static void Postfix(ref int spawnRate, ref int maxSpawns)
        {
            int m = Setting.data.SpawnRateMult;
            if (m <= 1) return;

            int r = spawnRate / m;
            spawnRate = r < 1 ? 1 : r;

            int ms = maxSpawns * m;
            maxSpawns = ms > 100 ? 100 : ms; // 硬上限: NPC 槽共 200, 留余量防刷爆
        }
    }
}
