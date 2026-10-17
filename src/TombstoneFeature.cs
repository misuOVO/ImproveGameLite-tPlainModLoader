using tContentPatch;
using Terraria;
using Terraria.Localization;

namespace ImproveGameLite
{
    /// <summary>
    /// 死亡不掉落墓碑: 框架预设钩子与原版 Player.DropTombstone 直接对应
    /// </summary>
    internal class TombstoneFeature : PatchPlayer
    {
        public override bool CanDropTombstone(Player This, long coinsOwned, NetworkText deathText, int hitDirection)
        {
            return !Setting.data.NoTombstone;
        }
    }
}
