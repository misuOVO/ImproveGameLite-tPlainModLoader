using Microsoft.Xna.Framework;
using tContentPatch;
using Terraria;

namespace ImproveGameLite
{
    /// <summary>
    /// 渔夫任务无冷却: 交完任务立即复位完成标记
    /// 参考 ImproveGame Content/Functions/MinorPatches.cs PostUpdateEverything
    /// 模式A (AnglerSwapQuest=false): 重复交同一任务
    /// 模式B (AnglerSwapQuest=true): 每次交完换一个新任务
    /// 注意: 单人使用; 联机时任务状态由服务端权威, 本功能未做网络同步
    /// </summary>
    internal class AnglerFeature : PatchMain
    {
        public override void UpdatePostfix(GameTime gameTime)
        {
            var d = Setting.data;
            if (!d.NoAnglerQuestCD || Main.gameMenu || Main.dedServ) return;
            if (!Main.anglerQuestFinished && Main.anglerWhoFinishedToday.Count == 0) return;

            // 先复位, 避免 AnglerQuestSwap 后条件仍为真导致每帧重复换任务
            Main.anglerQuestFinished = false;
            Main.anglerWhoFinishedToday.Clear();

            if (d.AnglerSwapQuest)
                Main.AnglerQuestSwap();
        }
    }
}
