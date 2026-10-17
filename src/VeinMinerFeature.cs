using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;

namespace ImproveGameLite
{
    /// <summary>
    /// 连锁挖矿: 挖掉一个方块后, 把连通的同类方块一并挖掉 (BFS, 单帧上限 100)
    /// 参考 ImproveGame VeinMiner 思路, 简化为配置开关 + 固定上限
    /// 安全限制: 仅本地玩家 (Main.LocalPlayer)、仅单人模式 (netMode==0)、
    /// 排除 frameImportant 方块 (家具/制作站)、逐块 WorldGen.CanKillTile 保护 (神庙/地牢等)
    /// 注意: 会无视镐力连锁 (同种方块可采等级通常一致); 掉落走原版 KillTile 正常掉落
    /// </summary>
    [HarmonyPatch(typeof(Player), nameof(Player.PickTile))]
    internal static class Patch_PickTile
    {
        // 记录挖掘前目标方块类型, -1 表示本次不参与连锁
        private static void Prefix(Player __instance, int x, int y, out int __state)
        {
            __state = -1;
            if (!Setting.data.VeinMine || Main.netMode != 0) return;
            if (__instance != Main.LocalPlayer) return;
            if (x < 0 || y < 0 || x >= Main.maxTilesX || y >= Main.maxTilesY) return;

            var tile = Main.tile[x, y];
            if (tile == null || !tile.nactive()) return;
            if (Main.tileFrameImportant[tile.type]) return; // 家具/制作站不连锁

            __state = tile.type;
        }

        private static void Postfix(int x, int y, int __state)
        {
            if (__state < 0) return;

            // 目标方块仍存在 = 未挖掉 (镐力不足/判定失败), 不触发连锁
            var cur = Main.tile[x, y];
            if (cur != null && cur.nactive() && cur.type == __state) return;

            VeinMiner.Run(x, y, (ushort)__state);
        }
    }

    internal static class VeinMiner
    {
        private static readonly Point[] dirs =
        {
            new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1),
        };

        public static void Run(int sx, int sy, ushort type)
        {
            // 单帧上限可配置 (默认 100, 范围 1~1000)
            int maxKills = Setting.data.VeinMineLimit;
            if (maxKills < 1) maxKills = 1;

            var visited = new HashSet<long> { Pack(sx, sy) };
            var queue = new Queue<Point>();
            queue.Enqueue(new Point(sx, sy));
            var kills = new List<Point>();

            while (queue.Count > 0 && kills.Count < maxKills)
            {
                var cur = queue.Dequeue();
                foreach (var dir in dirs)
                {
                    int nx = cur.X + dir.X, ny = cur.Y + dir.Y;
                    if (nx < 0 || ny < 0 || nx >= Main.maxTilesX || ny >= Main.maxTilesY) continue;
                    if (!visited.Add(Pack(nx, ny))) continue;

                    var t = Main.tile[nx, ny];
                    if (t == null || !t.nactive() || t.type != type) continue;
                    if (!WorldGen.CanKillTile(nx, ny)) continue; // 地牢/神庙等保护

                    kills.Add(new Point(nx, ny));
                    queue.Enqueue(new Point(nx, ny));
                }
            }

            if (kills.Count == 0) return;

            for (int i = 0; i < kills.Count; i++)
                WorldGen.KillTile(kills[i].X, kills[i].Y, fail: false, effectOnly: false, noItem: false);
        }

        private static long Pack(int x, int y) => ((long)x << 32) | (uint)y;
    }
}
