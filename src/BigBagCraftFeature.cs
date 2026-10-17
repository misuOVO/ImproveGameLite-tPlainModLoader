using HarmonyLib;
using Terraria;
using Terraria.GameContent;
using Terraria.UI;

namespace ImproveGameLite
{
    /// <summary>
    /// 大背包参与制作 (1.4.5 新配方系统 Recipe + CraftingRequests):
    /// 1) Recipe.CollectItemsToCraftWithFrom postfix: 原版把玩家背包收进材料缓存 _ownedItems 后,
    ///    再把大背包计入, 并重算配方组假计数 (AddFakeCountsForItemGroups 全量 set, 幂等),
    ///    材料检查 CollectedEnoughItemsToCraft / 可制作次数 HowManyTimesCanRecipeBeCrafted 自动生效;
    /// 2) CraftingRequests.CanCraftLocally postfix: 原版只认"背包+可达箱子", 补判"背包+大背包够"
    ///    也放行本地制作 (否则会走网络请求路径, 单人下无法扣到大背包材料);
    /// 3) CraftingRequests.Consume prefix: 大背包先扣 (含配方组成员), 扣完不足的部分改写需求
    ///    交给原版从背包/箱子扣 —— 保证原版 Invariant.Assert 的消耗语义完整, 不会重复扣
    /// </summary>
    internal static class BigBagCraftFeature
    {
        /// <summary>把大背包计入 _ownedItems 材料缓存</summary>
        [HarmonyPatch(typeof(Recipe), "CollectItemsToCraftWithFrom")]
        internal static class Patch_Collect
        {
            private static void Postfix()
            {
                if (Main.gameMenu || Main.dedServ) return;
                BigBag.CollectTick();
            }
        }

        /// <summary>"背包+大背包"材料足够也判定为本地可制作</summary>
        [HarmonyPatch(typeof(CraftingRequests), "CanCraftLocally")]
        internal static class Patch_CanCraftLocally
        {
            private static void Postfix(Recipe.RequiredItemEntry __0, ref bool __result)
            {
                if (__result) return;
                if (Main.gameMenu || Main.LocalPlayer?.inventory == null) return;

                int id = __0.itemIdOrRecipeGroup;
                int total;
                RecipeGroup g = BigBag.FindGroup(id);
                if (g != null)
                    total = BigBag.CountInventoryGroup(g) + BigBag.CountGroup(g);
                else
                    total = BigBag.CountInventory(id) + BigBag.Count(id);

                if (total >= __0.stack)
                    __result = true;
            }
        }

        /// <summary>大背包先扣, 剩余需求交原版 (背包/箱子)</summary>
        [HarmonyPatch(typeof(CraftingRequests), "Consume")]
        internal static class Patch_Consume
        {
            private static bool Prefix(ref Recipe.RequiredItemEntry __0)
            {
                int need = __0.stack;
                if (need <= 0) return true;
                if (Main.gameMenu || Main.LocalPlayer == null) return true;

                int id = __0.itemIdOrRecipeGroup;
                RecipeGroup g = BigBag.FindGroup(id);
                int available = g != null ? BigBag.CountGroup(g) : BigBag.Count(id);
                if (available <= 0) return true;

                int take = available < need ? available : need;
                if (g != null)
                    BigBag.RemoveGroup(g, take);
                else
                    BigBag.Remove(id, take);
                BigBag.SaveToData();

                __0.stack = need - take;
                if (__0.stack <= 0) return false; // 大背包已全额支付, 跳过原版消耗
                return true; // 剩余从背包/箱子扣 (材料缓存已保证够)
            }
        }
    }
}
