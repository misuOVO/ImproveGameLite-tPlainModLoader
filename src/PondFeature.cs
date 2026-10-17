using HarmonyLib;
using tContentPatch;
using tContentPatch.ModLoad;
using tContentPatch.Patch;
using Terraria;

namespace ImproveGameLite
{
    /// <summary>
    /// 钓鱼池无大小惩罚: 原版按水域方块数给予渔力惩罚, 补丁直接把数量视为足够大
    /// 参考 ImproveGame Content/Functions/MinorPatches.cs On_Projectile.GetFishingPondState
    /// 开关即时生效 (postfix 内部读配置), 但补丁本身随模组加载/卸载挂载
    /// </summary>
    internal class PondMod : Mod
    {
        private const string patchId = "ImproveGameLite.pondPatch";
        private Harmony harmony = null;
        private static string modDir = null;
        private static readonly System.Collections.Generic.HashSet<string> loggedErrors = new System.Collections.Generic.HashSet<string>();

        /// <summary>运行期异常记录 (同一信息只记一次, 追加到 patch-errors.txt)</summary>
        internal static void LogRuntimeError(string message)
        {
            if (modDir == null || message == null) return;
            string key = message.Length > 200 ? message.Substring(0, 200) : message;
            if (!loggedErrors.Add(key)) return;
            try
            {
                System.IO.File.AppendAllText(
                    System.IO.Path.Combine(modDir, "patch-errors.txt"),
                    "\n[运行期] " + message + "\n");
            }
            catch { }
        }

        public override void Load(ModObject mo)
        {
            modDir = mo?.modPath;
        }

        public override void AddPatch(IAddPatch addPatch)
        {
            harmony = new Harmony(patchId);
            // 逐类应用补丁: 单个补丁类失败 (目标方法在当前游戏版本缺失等) 时降级跳过,
            // 保证其余功能可用; 失败明细写入模组文件夹 patch-errors.txt 便于定位
            System.Text.StringBuilder failures = new System.Text.StringBuilder();
            foreach (System.Type type in typeof(PondMod).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), true).Length == 0) continue;
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
                catch (System.Exception ex)
                {
                    System.Exception e = (ex is HarmonyException && ex.InnerException != null) ? ex.InnerException : ex;
                    failures.AppendLine(type.Name + ": " + e.Message);
                }
            }
            if (failures.Length > 0 && modDir != null)
            {
                try
                {
                    System.IO.File.WriteAllText(
                        System.IO.Path.Combine(modDir, "patch-errors.txt"),
                        "以下补丁类应用失败 (功能降级), 请反馈:\n" + failures);
                }
                catch { }
            }
        }

        public override void Unload()
        {
            // 退出游戏兜底: 把节流期间未落盘的改动 (大背包物品等) 强制写盘
            try { Setting.SaveNow(true); } catch { }
            harmony?.UnpatchAll(patchId);
            harmony = null;
        }
    }

    [HarmonyPatch(typeof(Projectile), "GetFishingPondState")]
    internal static class Patch_GetFishingPondState
    {
        private static void Postfix(ref int numWaters)
        {
            if (Setting.data.NoPondPenalty && numWaters > 0)
                numWaters = 114514;
        }
    }
}
