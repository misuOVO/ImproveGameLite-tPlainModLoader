using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics;
using Terraria.Graphics.Light;

namespace ImproveGameLite
{
    /// <summary>
    /// 视野放大后的光照覆盖修复 (彩色/白色光照, 即 LegacyLighting 路径):
    /// 原版光照请求区域 GetAreaToLight 跟随视野 (Camera.ScaledSize), 但 LegacyLighting 内部的
    /// 光照状态数组 (Rebuild)、遍历范围 (PreRenderPhase)、移位基准 (ProcessArea)、
    /// 临时光源范围 (AddLight) 全按 Camera.UnscaledSize —— 固定屏幕物理像素, 不随视野缩放。
    /// 视野放大 (GameZoomTarget &lt; 1) 后可见世界是 unscaled/zoom 像素宽,
    /// 外围格子从未进入光照计算 → 全黑, 表现为"放大视野后周边区域不加载"。
    ///
    /// 修复: transpiler 把 LegacyLighting 内部的尺寸基准替换为 CameraSize()
    /// (按 1/zoom 放大, 且永远不小于原值); zoom 变小时反射调用 Rebuild() 按新基准扩容。
    /// 正常视野 (GameZoomTarget &gt;= 1) CameraSize 原样返回, 行为与原版完全一致。
    /// </summary>
    internal static class ZoomLighting
    {
        /// <summary>替换后的尺寸基准: 视野放大时返回 unscaled / zoom (放大视野对应的可见像素)</summary>
        public static Vector2 CameraSize()
        {
            Vector2 v = Main.Camera.UnscaledSize;
            Setting.Data d = Setting.data;
            if (d == null || !d.ZoomUnlimit) return v;
            float z = Main.GameZoomTarget;
            if (z >= 1f) return v;
            if (z < 0.05f) z = 0.05f;
            return new Vector2(v.X / z, v.Y / z);
        }

        /// <summary>缓存的光照引擎实例与上次检查的 zoom (只在 zoom 变化时做昂贵检查)</summary>
        private static LegacyLighting _legacy;
        private static FieldInfo _statesField;
        private static float _checkedZoom = float.NaN;

        /// <summary>使下次 EnsureSize 必做检查 (进入世界后光照会被 Initialize 重建为小数组, 需重查)</summary>
        internal static void ResetSizeCheck()
        {
            _checkedZoom = float.NaN;
        }

        /// <summary>zoom 变小后光照数组不够大 → Rebuild 扩容 (每次 Rebuild 都按 CameraSize 重新算)</summary>
        internal static void EnsureSize()
        {            Setting.Data d = Setting.data;
            if (d == null || !d.ZoomUnlimit || Main.GameZoomTarget >= 1f)
            {
                _checkedZoom = float.NaN;
                return;
            }
            if (_checkedZoom == Main.GameZoomTarget) return;
            _checkedZoom = Main.GameZoomTarget;

            try
            {
                if (_legacy == null)
                {
                    FieldInfo fi = typeof(Lighting).GetField("LegacyEngine",
                        BindingFlags.NonPublic | BindingFlags.Static);
                    if (fi == null) return;
                    _legacy = fi.GetValue(null) as LegacyLighting;
                    if (_legacy == null) return;
                    _statesField = typeof(LegacyLighting).GetField("_states",
                        BindingFlags.NonPublic | BindingFlags.Instance);
                }

                Vector2 need = CameraSize();
                int nx = (int)need.X / 16 + 90 + 10;
                int ny = (int)need.Y / 16 + 90 + 10;

                Array states = _statesField.GetValue(_legacy) as Array;
                if (states != null && states.Length >= nx)
                {
                    Array inner = states.GetValue(0) as Array;
                    if (inner != null && inner.Length >= ny) return; // 已够大
                }

                _legacy.Rebuild(); // 按 CameraSize 新基准重建数组/光照图
            }
            catch (Exception ex)
            {
                PondMod.LogRuntimeError("ZoomLighting.EnsureSize: " + ex);
            }
        }

        /// <summary>把方法体内的 Camera.get_UnscaledSize 调用替换为 CameraSize()</summary>
        internal static IEnumerable<CodeInstruction> ReplaceCameraSize(IEnumerable<CodeInstruction> instrs)
        {
            MethodInfo src = AccessTools.PropertyGetter(typeof(Camera), "UnscaledSize");
            MethodInfo dst = AccessTools.Method(typeof(ZoomLighting), nameof(CameraSize));
            foreach (CodeInstruction ins in instrs)
            {
                if ((ins.opcode == System.Reflection.Emit.OpCodes.Call
                    || ins.opcode == System.Reflection.Emit.OpCodes.Callvirt)
                    && Equals(ins.operand, src))
                {
                    ins.operand = dst;
                }
                yield return ins;
            }
        }
    }

    [HarmonyPatch(typeof(LegacyLighting), "Rebuild")]
    internal static class Patch_LegacyLighting_Rebuild
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            => ZoomLighting.ReplaceCameraSize(instructions);
    }

    [HarmonyPatch(typeof(LegacyLighting), "PreRenderPhase")]
    internal static class Patch_LegacyLighting_PreRenderPhase
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            => ZoomLighting.ReplaceCameraSize(instructions);
    }

    [HarmonyPatch(typeof(LegacyLighting), "ProcessArea")]
    internal static class Patch_LegacyLighting_ProcessArea
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            => ZoomLighting.ReplaceCameraSize(instructions);
    }

    [HarmonyPatch(typeof(LegacyLighting), "AddLight")]
    internal static class Patch_LegacyLighting_AddLight
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            => ZoomLighting.ReplaceCameraSize(instructions);
    }

    /// <summary>进入世界后光照被 Initialize 重建为小数组 → 重查并扩容</summary>
    internal class ZoomLightingMain : tContentPatch.PatchMain
    {
        public override void OnEnterWorld()
        {
            ZoomLighting.ResetSizeCheck();
            ZoomLighting.EnsureSize();
        }
    }
}
