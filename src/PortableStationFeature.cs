using HarmonyLib;
using Terraria;

namespace ImproveGameLite
{
    /// <summary>
    /// 便携制作站: 把背包内所有可放置方块物品当作对应制作站
    /// 1.4.5 配方系统: Main.DrawInventory 打开背包时调用 Recipe.UpdateRecipeList,
    /// 内部经 Recipe.PlayerMeetsEnvironmentConditions 读取 Player.adjTile 判定制作站,
    /// 故 prefix 注入即可 (参考 ImproveGame On_Recipe.FindRecipes 的便携逻辑)
    /// adjTile 会在下次 Player.AdjTiles 重算时自然复位, 无残留副作用
    /// </summary>
    [HarmonyPatch(typeof(Recipe), "UpdateRecipeList")]
    internal static class Patch_UpdateRecipeList
    {
        private static void Prefix()
        {
            if (Main.gameMenu || Main.dedServ) return;

            var p = Main.LocalPlayer;
            if (p?.inventory == null || p.adjTile == null) return;

            if (Setting.data.PortableStation)
            {
                var inv = p.inventory;
                for (int i = 0; i < inv.Length; i++)
                {
                    var item = inv[i];
                    if (item == null || item.type <= 0 || item.stack <= 0) continue;

                    int ct = item.createTile;
                    if (ct >= 0 && ct < p.adjTile.Length)
                        p.adjTile[ct] = true;
                }
            }

            // 大背包内物品恒作为制作站 (工作台/铁砧/熔炉等, 不依赖便携制作站开关)
            BigBag.EnsureInit();
            for (int i = 0; i < BigBag.MaxSlots; i++)
            {
                var item = BigBag.Inv[i];
                if (item == null || item.type <= 0 || item.stack <= 0) continue;

                int ct = item.createTile;
                if (ct >= 0 && ct < p.adjTile.Length)
                    p.adjTile[ct] = true;
            }
        }
    }
}
