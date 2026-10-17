using tContentPatch;
using Terraria;

namespace ImproveGameLite
{
    /// <summary>
    /// 无限增益: 增益剩余时长不足时自动续期, 负面效果可排除
    /// 参考 ImproveGame 的"自动续 buff"温和策略, 只在临期时写入, 不逐帧强刷
    /// </summary>
    internal class BuffFeature : PatchPlayer
    {
        /// <summary>续期目标时长 (约 4.6 小时, 临期前会再次续)</summary>
        private const int InfiniteTime = 999999;

        public override void UpdateBuffsPostfix(Player This, int i)
        {
            var d = Setting.data;
            if (!d.InfiniteBuff) return;
            if (i < 0 || This.buffType == null || i >= This.buffType.Length) return;

            int type = This.buffType[i];
            if (type <= 0) return;
            if (type < Main.debuff.Length && d.InfiniteBuffSkipDebuff && Main.debuff[type]) return;

            // 续期阈值可配置 (秒 → tick)
            int refreshThreshold = (int)(d.InBuffRenewSec * 60f);
            int time = This.buffTime[i];
            if (time > 0 && time < refreshThreshold)
                This.buffTime[i] = InfiniteTime;
        }
    }
}
