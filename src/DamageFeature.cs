using System;
using HarmonyLib;
using Terraria;

namespace ImproveGameLite
{
    /// <summary>
    /// 伤害无波动: 原版 Main.DamageVar 在伤害>1 时施加约±15% 随机波动 (受幸运影响),
    /// 补丁直接把结果固定为伤害值四舍五入 (参考 ImproveGame DisableDamageVar 思路)
    /// 小额伤害 (<=1, 如中毒/灼烧) 保留原版结果, 避免改变持续伤害语义
    /// </summary>
    [HarmonyPatch(typeof(Main), nameof(Main.DamageVar))]
    internal static class Patch_DamageVar
    {
        private static void Postfix(float dmg, ref int __result)
        {
            if (!Setting.data.DamageNoVar) return;
            if (dmg <= 1f) return;

            __result = Math.Max(1, (int)Math.Round(dmg));
        }
    }
}
