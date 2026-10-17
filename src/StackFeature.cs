using System;
using tContentPatch;
using Terraria;
using Terraria.GameContent.Items;
using Terraria.ID;

namespace ImproveGameLite
{
    /// <summary>
    /// 物品调整集合 (SetDefaults 后处理):
    /// 1. 最大堆叠上限: 参考 ImproveGame Content/GlobalItems/ImproveItem.cs
    ///    原版 maxStack=1 的物品 (近战武器/工具等) 保持不变; 钱币走原版 9999 逻辑不动
    ///    注意: 1.4.5 移除了 DamageClass, 故采用首条件天然排除近战的等价策略
    ///    需游戏双方使用相同配置, 否则堆叠可能被对端纠正
    /// 2. 水晶/生命果快速使用: autoReuse + 15 tick 使用速度 (参考 ImproveGame)
    /// 3. 任务鱼可堆叠: uniqueStack=false, 交任务不清空背包 (参考 ImproveGame)
    /// </summary>
    internal class StackFeature : PatchItem
    {
        public override void SetDefaultsPostfix(Item This, int Type, ItemVariant variant)
        {
            var d = Setting.data;

            // 水晶/水果快速使用
            if (d.FastCrystal &&
                (Type == ItemID.LifeCrystal || Type == ItemID.ManaCrystal || Type == ItemID.LifeFruit))
            {
                This.autoReuse = true;
                This.useTime = 15;
                This.useAnimation = 15;
                return;
            }

            // 任务鱼可堆叠 (vanilla 无 Item.netID, 用 type 匹配任务鱼列表)
            if (d.QuestFishStack && Type > 0 &&
                Array.IndexOf(Main.anglerQuestItemNetIDs, Type) >= 0)
            {
                This.uniqueStack = false;
                if (This.maxStack < 9999) This.maxStack = 9999;
                return;
            }

            // 瞬发传送: 魔镜/冰镜/贝壳手机/海螺 读条压到配置值 (默认 15 tick, 原版约 40)
            if (d.InstantMirror && Type > 0 &&
                (Type == ItemID.MagicMirror || Type == ItemID.IceMirror || Type == ItemID.CellPhone ||
                 Type == ItemID.Shellphone || Type == ItemID.ShellphoneOcean || Type == ItemID.ShellphoneHell ||
                 Type == ItemID.ShellphoneSpawn || Type == ItemID.MagicConch || Type == ItemID.DemonConch))
            {
                int t = d.MirrorTime < 1 ? 1 : d.MirrorTime;
                if (This.useTime > t) This.useTime = t;
                if (This.useAnimation > t) This.useAnimation = t;
            }

            // 工具使用加速: 镐/锤/斧 使用时间按倍率缩短 (可配置)
            if (d.FastTools && (This.pick > 0 || This.axe > 0 || This.hammer > 0))
            {
                float rate = d.FastToolsRate;
                if (rate < 0.1f) rate = 0.1f;
                if (rate > 1f) rate = 1f;
                This.useTime = Math.Max(1, (int)(This.useTime * rate));
                This.useAnimation = Math.Max(1, (int)(This.useAnimation * rate));
            }

            // 最大堆叠
            int max = d.MaxStack;
            if (max <= 1) return;
            if (This.maxStack <= 1 || This.maxStack >= max) return;
            if (This.IsACoin) return;

            This.maxStack = max;
        }
    }
}
