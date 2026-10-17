using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;

namespace ImproveGameLite
{
    /// <summary>
    /// 视野缩放限制突破: 原版把 Main.GameZoomTarget 钳制在 1~2 倍 (按键调整处 + 应用矩阵处双重 clamp)。
    /// 开启后可放大到 N 倍 / 缩小到 1/N 倍 (视野开阔), +/- 键按比例步进 (小值时步进自动变细)。
    /// 关闭时把 GameZoomTarget 立即钳回原版 1~2, 视野回到原来范围。
    /// </summary>
    internal static class ZoomFeature
    {
        /// <summary>开启时的缩放范围 [1/N, N]; 关闭时原版 clamp 生效</summary>
        internal static void GetRange(out float min, out float max)
        {
            float n = Setting.data != null ? Setting.data.ZoomRange : 4f;
            if (n < 2f) n = 2f;
            if (n > 20f) n = 20f;
            min = 1f / n;
            max = n;
        }
    }

    /// <summary>
    /// 替换原版按键调整逻辑: 原版 Utils.Clamp(zoom, 1f, 2f),
    /// 开启时按比例步进并钳到 [1/N, N]; 关闭时把超范围的 zoom 钳回 1~2 (即刻恢复原版视野)
    /// </summary>
    [HarmonyPatch(typeof(Main), "UpdateViewZoomKeys")]
    internal static class Patch_UpdateViewZoomKeys
    {
        private static bool Prefix()
        {
            var d = Setting.data;
            if (d == null || !d.ZoomUnlimit)
            {
                // 功能关闭: 归位 —— 任何超出原版范围的残留值立即回到 1~2
                if (Main.GameZoomTarget < 1f || Main.GameZoomTarget > 2f)
                    Main.GameZoomTarget = Utils.Clamp(Main.GameZoomTarget, 1f, 2f);
                return true; // 走原版逻辑
            }

            if (!Main.inFancyUI)
            {
                float min, max;
                ZoomFeature.GetRange(out min, out max);

                // 比例步进: 放大时值越大步进越大, 缩小时值越小步进越细, 两端都不至于按不动
                const float step = 1.06f;
                if (PlayerInput.Triggers.Current.ViewZoomIn)
                    Main.GameZoomTarget = Utils.Clamp(Main.GameZoomTarget * step, min, max);
                if (PlayerInput.Triggers.Current.ViewZoomOut)
                    Main.GameZoomTarget = Utils.Clamp(Main.GameZoomTarget / step, min, max);

                // 防御: 配置里残留的超范围值 (如上次保存时的 8 倍) 收进本次范围
                if (Main.GameZoomTarget < min || Main.GameZoomTarget > max)
                    Main.GameZoomTarget = Utils.Clamp(Main.GameZoomTarget, min, max);
            }
            ZoomLighting.EnsureSize(); // 视野放大后光照数组不够大时按新基准扩容 (内部按 zoom 变化缓存)
            return false; // 跳过原版 1~2 钳制
        }
    }

    /// <summary>
    /// 应用矩阵处原版强制 GameViewMatrix.Zoom = ForcedMinimumZoom * Clamp(GameZoomTarget, 1, 2)。
    /// prefix 里若该实例是主视图矩阵且功能开启, 直接改传入值为未钳制的 ForcedMinimumZoom * GameZoomTarget。
    /// </summary>
    [HarmonyPatch(typeof(Terraria.Graphics.SpriteViewMatrix), "set_Zoom")]
    internal static class Patch_SpriteViewMatrix_SetZoom
    {
        private static void Prefix(object __instance, ref Vector2 value)
        {
            var d = Setting.data;
            if (d == null || !d.ZoomUnlimit) return;
            if (!ReferenceEquals(__instance, Main.GameViewMatrix)) return;
            if (Main.GameZoomTarget >= 1f && Main.GameZoomTarget <= 2f) return;

            float min, max;
            ZoomFeature.GetRange(out min, out max);
            float zoom = Utils.Clamp(Main.GameZoomTarget, min, max);
            value = new Vector2(Main.ForcedMinimumZoom * zoom);
        }
    }

    /// <summary>
    /// 视野变大 (GameZoomTarget &lt; 1) 后可视世界区域超过原版 1920x1200 上限:
    /// Retro/White 光照下 Lighting.UpdateEveryFrame = false → 原版走 RenderTarget 路径绘制世界,
    /// 而 tileTarget/wallTarget 等 RT 尺寸按 MaxWorldViewSize 封顶 (Reach 模式整套仅 2048px),
    /// 超出 RT 的区域不绘制 —— 表现为"视野变大了, 但周边区域一片空白不加载"。
    /// 这里在功能开启且视野放大时强制直绘路径 (drawToScreen), 绕开 RT 尺寸上限;
    /// 正常视野 (GameZoomTarget &gt;= 1) 完全不动原行为。
    /// </summary>
    [HarmonyPatch(typeof(Lighting), "UpdateEveryFrame")]
    internal static class Patch_Lighting_UpdateEveryFrame
    {
        private static void Postfix(ref bool __result)
        {
            if (__result) return;
            if (Main.GameZoomTarget >= 1f) return;
            var d = Setting.data;
            if (d != null && d.ZoomUnlimit) __result = true;
        }
    }
}
