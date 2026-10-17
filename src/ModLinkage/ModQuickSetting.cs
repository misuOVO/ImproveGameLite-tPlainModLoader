using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using tContentPatch;
using tContentPatch.ModLoad;
using Terraria;
using Terraria.UI;

namespace ImproveGameLite.ModLinkage
{
    /// <summary>
    /// QuickSetting 联动 (官方 Mods/QuickSetting):
    /// 通过反射调用 QuickSetting.QuickSetting.AddItem(Texture2D, string, UIElement),
    /// 把本模组 39 个开关按分组注册为快速设置面板的页签 (同名页签自动归组)。
    /// 未安装 QuickSetting 时静默跳过; Load 两阶段 (全部 Load → 全部 Loaded) 保证其 UI 已创建。
    /// 与 SundryTool/ModLinkage/ModQuickSetting.cs 同一套路。
    /// </summary>
    public class ModQuickSetting : Mod
    {
        /// <summary>关闭则不向 QuickSetting 注册 (仅影响联动, 不影响模组设置界面)</summary>
        public static bool IsLinkage = true;

        /// <summary>分组图标 (原版物品贴图, 全部为低 ID 必存在的资源)</summary>
        private static readonly Dictionary<string, string> GroupIcons = new Dictionary<string, string>
        {
            ["物品与钓鱼"] = "Images/Item_3",    // 铁剑
            ["世界与天气"] = "Images/Item_7",    // 云瓶
            ["晶塔"] = "Images/Item_50",         // 魔镜 (传送语义)
            ["生存与移动"] = "Images/Item_29",   // 生命水晶
            ["农业"] = "Images/Item_23",         // 凝胶
            ["快捷键"] = "Images/Item_84",        // 暂无键盘物品, 取早期稳定 ID 图标 (存在性优先)
        };

        public override void Loaded()
        {
            if (Main.dedServ || !IsLinkage) return;

            List<ModObject> mos = ContentPatch.GetModObjects();
            if (mos == null) return;

            ModObject mo = mos.FirstOrDefault(i => i.config.key == "StaticTile.QuickSetting");
            if (mo == null) return; // 未安装 QuickSetting

            Type type = mo.assembly.GetType("QuickSetting.QuickSetting.QuickSetting");
            if (type == null) return;

            System.Reflection.MethodInfo mi = type.GetMethod("AddItem",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
            if (mi == null) return;

            foreach (var group in Setting.Switches.GroupBy(d => d.Group))
            {
                if (!GroupIcons.TryGetValue(group.Key, out string icoPath)) continue;
                AddGroup(mi, icoPath, group.Key, group.ToList());
            }
        }

        private static void AddGroup(System.Reflection.MethodInfo mi, string icoPath, string group, List<Setting.SwitchDef> defs)
        {
            Texture2D texture = Main.Assets.Request<Texture2D>(icoPath, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
            foreach (Setting.SwitchDef def in defs)
            {
                // 每个条目可能产生多个 UI (开关 + 参数滑条), 逐个注册 (QuickSetting 对同名页签自动归组)
                foreach (UIElement ui in Setting.CreateItemUIs(def, false))
                    mi.Invoke(null, new object[] { texture, group, ui });
            }
        }
    }
}
