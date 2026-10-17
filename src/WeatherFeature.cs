using Microsoft.Xna.Framework;
using tContentPatch;
using Terraria;
using Terraria.GameContent.Events;

namespace ImproveGameLite
{
    /// <summary>
    /// 天气/事件锁定 (参考 ImproveGame WeatherController, 简化为持久配置):
    /// - 锁定晴天: 停雨/停泥史莱姆雨/停沙尘暴 (优先于锁雨)
    /// - 锁定雨天: 持续小雨 (rainTime 续期, maxRaining 不拉满避免暴雨)
    /// - 禁止沙尘暴 / 血月 / 日食: 每帧强制复位
    /// 仅单人语义; 联机时世界事件由服务端权威, 客户端配置不会生效于服务端
    /// </summary>
    internal class WeatherFeature : PatchMain
    {
        public override void UpdatePostfix(GameTime gameTime)
        {
            var d = Setting.data;
            if (Main.gameMenu || Main.dedServ) return;

            // 时钟面板的雨控制优先 (点过 [下雨]/[停雨] 后压过锁定晴天/锁雨; 0=原版)
            if (d.ClockRain == 1)
            {
                Main.raining = true;
                if (Main.rainTime < 600) Main.rainTime = 600;
                Main.maxRaining = d.RainStrength; // 雨量滑条实时生效
            }
            else if (d.ClockRain == 2)
            {
                Main.raining = false;
                Main.rainTime = 0;
                Main.maxRaining = 0f;
            }
            else if (d.NoRain)
            {
                Main.raining = false;
                Main.maxRaining = 0f;
                Main.rainTime = 0;
                Main.slimeRainTime = 0;
            }
            else if (d.LockRain)
            {
                Main.raining = true;
                if (Main.maxRaining < 0.3f) Main.maxRaining = 0.4f;
                if (Main.rainTime < 600) Main.rainTime = 600;
            }

            if (d.NoSandstorm && Sandstorm.Happening)
            {
                Sandstorm.Happening = false;
                Sandstorm.TimeLeft = 0;
            }

            if (d.NoBloodMoon && Main.bloodMoon)
                Main.bloodMoon = false;

            if (d.NoEclipse && Main.eclipse)
                Main.eclipse = false;
        }
    }
}
