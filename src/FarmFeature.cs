using System.Collections.Generic;
using HarmonyLib;
using Terraria;
using Terraria.Enums;

namespace ImproveGameLite
{
    /// <summary>
    /// 农业/世界补丁 (参考 ImproveGame: NoBiomeSpread / NPCLiveInEvil / 草药两件套 / BannerRequirement)
    /// - 阻止腐化猩红蔓延 (NoBiomeSpread): UpdateWorld 中两处 stsfld AllowedToSpreadInfections 后
    ///   按配置动态强制 false (transpiler, 改配置即时生效)
    /// - 城镇NPC可住腐化/猩红 (NPCLiveInEvil): GetTileTypeCountByCategory 对 TotalGoodEvil 组恒 0,
    ///   ScoreRoom 的邪恶方块扣分项恒被清零 (与 ImproveGame LiveInCorrupt 等效)
    /// - 草药随时可收 (HerbAlwaysReady): 两个可收判定恒 true
    /// - 草药生长加速 (HerbGrowFast): GrowAlch 中 genRand.Next(50)==0 生长门改为 Next(1) (6 处)
    /// - 旗帜一杀即得 (BannerOneKill): AddNPCKillBy 期间 KillsToBanner 临时置 1
    /// </summary>

    /// <summary>阻止腐化/猩红蔓延: 在原版赋值点之前按配置把值乘 0 (无分支注入)</summary>
    [HarmonyPatch(typeof(WorldGen), nameof(WorldGen.UpdateWorld))]
    internal static class Patch_NoBiomeSpread
    {
        private static readonly System.Reflection.FieldInfo dataField =
            AccessTools.Field(typeof(Setting), "data");
        private static readonly System.Reflection.FieldInfo cfgField =
            AccessTools.Field(typeof(Setting.Data), "NoBiomeSpread");

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i < codes.Count; i++)
            {
                var ci = codes[i];
                if (ci.opcode == System.Reflection.Emit.OpCodes.Stsfld &&
                    ci.operand?.ToString()?.Contains("AllowedToSpreadInfections") == true)
                {
                    // 栈顶是原值 v (bool→int32); 注入 v = v * (1 - cfg):
                    //   cfg 开 (1) → v*0 = false; cfg 关 (0) → v*1 = 原值
                    // 纯算术无跳转, 不依赖 CodeInstruction 作跳转目标
                    codes.InsertRange(i, new[]
                    {
                        new CodeInstruction(System.Reflection.Emit.OpCodes.Ldsfld, dataField),
                        new CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld, cfgField),
                        new CodeInstruction(System.Reflection.Emit.OpCodes.Ldc_I4_1),
                        new CodeInstruction(System.Reflection.Emit.OpCodes.Sub),
                        new CodeInstruction(System.Reflection.Emit.OpCodes.Mul),
                    });
                    i += 5; // 跳过注入的指令, 继续检查下一处 stsfld
                }
            }
            return codes;
        }
    }

    /// <summary>城镇NPC可住腐化/猩红: 邪恶方块计数组恒 0 (仅 ScoreRoom 使用该组)</summary>
    [HarmonyPatch(typeof(WorldGen), "GetTileTypeCountByCategory")]
    internal static class Patch_LiveInEvil
    {
        private static void Postfix(TileScanGroup group, ref int __result)
        {
            if (Setting.data.NPCLiveInEvil && group == TileScanGroup.TotalGoodEvil)
                __result = 0;
        }
    }

    /// <summary>草药随时可收: 跳过开花/成熟判定</summary>
    [HarmonyPatch(typeof(WorldGen), nameof(WorldGen.IsHarvestableHerbWithSeed))]
    internal static class Patch_HerbReady1
    {
        private static bool Prefix(ref bool __result)
        {
            if (!Setting.data.HerbAlwaysReady) return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(WorldGen), nameof(WorldGen.IsAlchemyPlantHarvestable))]
    internal static class Patch_HerbReady2
    {
        private static bool Prefix(ref bool __result)
        {
            if (!Setting.data.HerbAlwaysReady) return true;
            __result = true;
            return false;
        }
    }

    /// <summary>草药生长加速: genRand.Next(50) == 0 的生长概率门 → 配置开时 Next(1) 必发生</summary>
    [HarmonyPatch(typeof(WorldGen), nameof(WorldGen.GrowAlch))]
    internal static class Patch_HerbGrowFast
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            var dataField = AccessTools.Field(typeof(Setting), "data");
            var cfgField = AccessTools.Field(typeof(Setting.Data), "HerbGrowFast");
            var nField = AccessTools.Field(typeof(Setting.Data), "HerbGrowN");
            for (int i = 0; i < codes.Count - 2; i++)
            {
                // 模式: call WorldGen.genRand ; ldc.i4.s 50 ; callvirt UnifiedRandom.Next
                // (Harmony 运行时 operand 类型不固定, 用名称字符串匹配)
                bool match =
                    codes[i].opcode == System.Reflection.Emit.OpCodes.Call &&
                    codes[i].operand?.ToString()?.Contains("get_genRand") == true &&
                    codes[i + 1].opcode == System.Reflection.Emit.OpCodes.Ldc_I4_S &&
                    codes[i + 2].opcode == System.Reflection.Emit.OpCodes.Callvirt;
                if (!match) continue;

                // 在原 ldc.i4.s 50 之后弹掉 50, 按配置重算 (c*N + (1-c)*50):
                //   cfg 开 (1) → N (可配置, 1=必生长); cfg 关 (0) → 50 (原版概率)
                // 栈保持 [genRand, arg] 平衡; 纯算术无跳转, 不依赖 CodeInstruction 作跳转目标
                codes.InsertRange(i + 2, new[]
                {
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Pop),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Ldsfld, dataField),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld, cfgField),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Conv_I4),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Ldsfld, dataField),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld, nField),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Mul),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Ldsfld, dataField),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld, cfgField),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Conv_I4),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Ldc_I4_1),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Sub),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Ldc_I4_S, (sbyte)50),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Mul),
                    new CodeInstruction(System.Reflection.Emit.OpCodes.Add),
                });
                i += 15 + 2; // 跳过注入段 + ldc + callvirt, 继续找下一个生长门
            }
            return codes;
        }
    }

    /// <summary>旗帜一杀即得: 计数判定期间把所需击杀数临时置 1</summary>
    [HarmonyPatch(typeof(Terraria.GameContent.BannerSystem), nameof(Terraria.GameContent.BannerSystem.AddNPCKillBy))]
    internal static class Patch_BannerOneKill
    {
        private static int savedItem = -1;
        private static int savedValue;

        private static void Prefix(int npcType)
        {
            if (!Setting.data.BannerOneKill) { savedItem = -1; return; }
            int banner = Terraria.GameContent.BannerSystem.NPCtoBanner(npcType);
            if (banner <= 0) { savedItem = -1; return; }
            int item = Terraria.GameContent.BannerSystem.BannerToItem(banner);
            if (item <= 0 || item >= ItemID_SetsKillsToBanner().Length) { savedItem = -1; return; }

            var arr = ItemID_SetsKillsToBanner();
            savedItem = item;
            savedValue = arr[item];
            arr[item] = 1;
        }

        private static void Postfix()
        {
            if (savedItem > 0)
            {
                ItemID_SetsKillsToBanner()[savedItem] = savedValue;
                savedItem = -1;
            }
        }

        private static int[] ItemID_SetsKillsToBanner() =>
            Terraria.ID.ItemID.Sets.KillsToBanner;
    }
}
