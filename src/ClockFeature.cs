using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using tContentPatch;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;

namespace ImproveGameLite
{
    /// <summary>
    /// 游戏时钟: 右上角小面板显示当前游戏时刻 (24 小时制), 四个预设按钮一键改时间;
    /// 冻结/下雨/停雨 + 雨量滑条; 血月/日食/月相 + 一天进度滑条。
    /// 原版时间模型 (1.4.5 dump 验证): 恒定 3600 单位/小时 (=60 单位/帧, 一天真 15 分钟):
    ///   dayTime=true  Main.time 0~54000 对应 04:30~19:30 (白天 15h, time&gt;54000 转夜);
    ///   dayTime=false Main.time 0~32400 对应 19:30~04:30 (夜晚 9h, time&gt;32400 转昼)。
    /// </summary>
    internal static class ClockFeature
    {
        /// <summary>当前游戏时刻 (0~24, 小数小时)</summary>
        public static float GameHour()
        {
            float h = 4.5f + (float)Main.time / 3600f; // 昼夜同为 3600 单位/小时
            if (!Main.dayTime) h = 19.5f + (float)Main.time / 3600f;
            if (h >= 24f) h -= 24f;
            return h;
        }

        /// <summary>显示用 "HH:mm"</summary>
        public static string TimeString()
        {
            float h = GameHour();
            int hh = (int)h;
            int mm = (int)((h - hh) * 60f);
            if (mm > 59) mm = 59;
            return hh.ToString("00") + ":" + mm.ToString("00");
        }

        /// <summary>把游戏时间设到指定时刻 (float 小时; 04:30 = 白天起点, 19:30 = 夜晚起点)</summary>
        public static void SetTimeF(float h)
        {
            if (h < 0f) h += 24f;
            if (h >= 24f) h -= 24f;
            if (h >= 4.5f && h < 19.5f)
            {
                Main.dayTime = true;
                Main.time = (h - 4.5f) * 3600.0;
            }
            else
            {
                Main.dayTime = false;
                float hn = h - 19.5f;
                if (hn < 0f) hn += 24f;
                Main.time = hn * 3600.0;
            }
        }

        /// <summary>把游戏时间设到指定时刻 (时:分)</summary>
        public static void SetTime(int hour, int minute)
        {
            SetTimeF(hour + minute / 60f);
        }

        /// <summary>预设: 0=午夜 00:00, 1=黎明 04:30, 2=中午 12:00, 3=黄昏 19:30</summary>
        public static void SetPreset(int preset)
        {
            switch (preset)
            {
                case 0: SetTime(0, 0); break;
                case 1: SetTime(4, 30); break;
                case 2: SetTime(12, 0); break;
                case 3: SetTime(19, 30); break;
            }
        }

        /// <summary>一天进度 (0~1, 0%=04:30 黎明, 60%=19:30 黄昏, 100%=次日 04:30)</summary>
        public static float DayProgress()
        {
            return GameHour() / 24f;
        }

        /// <summary>按一天进度设置时间 (进度滑条用)</summary>
        public static void SetDayProgress(float p)
        {
            if (p < 0f) p = 0f;
            if (p > 1f) p = 1f;
            SetTimeF(p * 24f);
        }

        /// <summary>入侵开关: 再点进行中的同类入侵 = 停止 (直接清字段, 不走原版击退结算避免误记成就)</summary>
        public static void ToggleInvasion(int type)
        {
            if (Main.invasionType == type)
            {
                Main.invasionType = 0;
                Main.invasionSize = 0;
                Main.invasionProgress = -1; // -1 = 隐藏进度条 (与原版无入侵时一致)
                Main.invasionWarn = 0;
                Main.invasionDelay = 0;
            }
            else if (Main.invasionType != 0)
            {
                Main.NewText("已有其他入侵进行中", Color.Gray);
            }
            else
            {
                Main.invasionDelay = 0;      // 忽略随机事件冷却
                Main.StartInvasion(type);    // 原版正规入口 (1=哥布林 2=雪人 3=海盗 4=火星人)
                if (Main.invasionType != type)
                    Main.NewText("入侵需要生命上限 200 以上", Color.Orange);
            }
        }

        private static readonly string[] MoonNames =
            { "满月", "亏凸", "下弦", "残月", "新月", "蛾眉", "上弦", "盈凸" };

        /// <summary>当前月相两字名 (moonPhase 0~7, 0=满月, 与原版日历文本一致)</summary>
        public static string MoonName()
        {
            int ph = Main.moonPhase & 7;
            return MoonNames[ph];
        }
    }

    /// <summary>
    /// 冻结时间: 世界时间推进的统一入口是 Main.UpdateWorld_Time() → static Main.UpdateTime()
    /// (推进 time/日夜切换/月相/血月日食判定/灯笼夜沙尘暴等事件计时全在其内)。
    /// prefix 返回 false 跳过整个 UpdateTime = 日夜停止流动; 时钟面板的改时间按钮直写
    /// Main.time 不经 UpdateTime, 冻结中依然生效。
    /// </summary>
    [HarmonyPatch(typeof(Main), "UpdateTime")]
    internal static class FreezeTimePatch
    {
        internal static bool Prefix()
        {
            var d = Setting.data;
            return d == null || !d.FreezeTime; // true = 正常执行
        }
    }

    /// <summary>游戏时钟面板 (可拖动; 时间行 + 预设 + 冻结/雨 + 事件/月相 + 两个滑条)</summary>
    internal class ClockPanel : UIPanel
    {
        private bool _dragging;
        private bool _prevLeft;
        private Vector2 _grabOffset;

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            base.DrawSelf(spriteBatch);
            try
            {
                var d = Setting.data;
                ClockUI.GetPresetRects(this,
                    out Rectangle b0, out Rectangle b1, out Rectangle b2, out Rectangle b3, out Rectangle bX);
                DrawButton(spriteBatch, b0, "午夜 00:00");
                DrawButton(spriteBatch, b1, "黎明 04:30");
                DrawButton(spriteBatch, b2, "中午 12:00");
                DrawButton(spriteBatch, b3, "黄昏 19:30");
                DrawButton(spriteBatch, bX, "X", Color.OrangeRed);

                ClockUI.GetWeatherRects(this, out Rectangle bFr, out Rectangle bRain, out Rectangle bStop,
                    out Rectangle rainTrack, out Rectangle rainThumb);
                if (d != null)
                {
                    bool freeze = d.FreezeTime;
                    DrawButton(spriteBatch, bFr, freeze ? "解冻" : "冻结", null, freeze);
                    DrawButton(spriteBatch, bRain, "下雨", null, d.ClockRain == 1);
                    DrawButton(spriteBatch, bStop, "停雨", null, d.ClockRain == 2);
                    DrawSlider(spriteBatch, rainTrack, rainThumb, d.RainStrength, "雨量");
                }

                ClockUI.GetEventRects(this, out Rectangle bBlood, out Rectangle bEcl, out Rectangle bMoon,
                    out Rectangle progTrack, out Rectangle progThumb);
                DrawButton(spriteBatch, bBlood, "血月", null, Main.bloodMoon);
                DrawButton(spriteBatch, bEcl, "日食", null, Main.eclipse);
                DrawButton(spriteBatch, bMoon, ClockFeature.MoonName());

                ClockUI.GetInvasionRects(this, out Rectangle bGob, out Rectangle bPir, out Rectangle bMar);
                DrawButton(spriteBatch, bGob, "哥布林", null, Main.invasionType == 1);
                DrawButton(spriteBatch, bPir, "海盗", null, Main.invasionType == 3);
                DrawButton(spriteBatch, bMar, "火星人", null, Main.invasionType == 4);

                ClockUI.GetMoonEventRects(this, out Rectangle bPump, out Rectangle bFrost, out Rectangle bSlime);
                DrawButton(spriteBatch, bPump, "南瓜月", null, Main.pumpkinMoon);
                DrawButton(spriteBatch, bFrost, "霜月", null, Main.snowMoon);
                DrawButton(spriteBatch, bSlime, "史莱姆雨", null, Main.slimeRain, 0.62f);

                DrawSlider(spriteBatch, progTrack, progThumb, ClockFeature.DayProgress(), "进度");
            }
            catch (Exception ex)
            {
                PondMod.LogRuntimeError("ClockPanel.Draw: " + ex);
            }
        }

        private static void DrawButton(SpriteBatch sb, Rectangle r, string label,
            Color? hoverCol = null, bool active = false, float scale = 0.75f)
        {
            if (r.IsEmpty) return;
            bool hover = r.Contains(Main.mouseX, Main.mouseY);
            Color hc = hoverCol ?? Main.OurFavoriteColor;
            Color fill = active ? hc * 0.45f : (hover ? hc * 0.5f : Color.Black * 0.55f);
            sb.Draw(TextureAssets.MagicPixel.Value, r, fill);
            Color bc = active || hover ? hc : Color.White * 0.55f;
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.X, r.Y, r.Width, 1), bc);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), bc);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.X, r.Y, 1, r.Height), bc);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.Right - 1, r.Y, 1, r.Height), bc);
            Vector2 sz = Utils.DrawBorderStringMeasured(sb, label, new Vector2(0f, -999f), Color.White, scale);
            Utils.DrawBorderString(sb, label,
                new Vector2(r.X + (r.Width - sz.X) / 2f, r.Y + (r.Height - sz.Y) / 2f), Color.White, scale);
        }

        /// <summary>自绘滑条: 轨道 + 已填充段 + 滑块 + "名称 xx%" 文字</summary>
        private static void DrawSlider(SpriteBatch sb, Rectangle track, Rectangle thumb, float value, string name)
        {
            if (track.IsEmpty) return;
            float v = Utils.Clamp(value, 0f, 1f);
            sb.Draw(TextureAssets.MagicPixel.Value, track, Color.Black * 0.55f);
            int fillW = (int)(track.Width * v);
            if (fillW > 0)
                sb.Draw(TextureAssets.MagicPixel.Value,
                    new Rectangle(track.X, track.Y, fillW, track.Height), Main.OurFavoriteColor * 0.5f);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(track.X, track.Y, track.Width, 1), Color.White * 0.5f);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(track.X, track.Bottom - 1, track.Width, 1), Color.White * 0.5f);
            sb.Draw(TextureAssets.MagicPixel.Value, thumb, Color.White * 0.9f);

            string label = name + " " + (int)(v * 100f) + "%";
            Vector2 sz = Utils.DrawBorderStringMeasured(sb, label, new Vector2(0f, -999f), Color.White, 0.65f);
            Utils.DrawBorderString(sb, label,
                new Vector2(track.Right - sz.X - 6f, track.Y + (track.Height - sz.Y) / 2f), Color.White, 0.65f);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            try
            {
                bool left = Main.mouseLeft;
                Rectangle dims = GetDimensions().ToRectangle();
                bool overTitle = dims.Contains(Main.mouseX, Main.mouseY) && Main.mouseY < dims.Top + 40;
                if (overTitle)
                {
                    ClockUI.GetPresetRects(this,
                        out Rectangle b0, out Rectangle b1, out Rectangle b2, out Rectangle b3, out Rectangle bX);
                    if (b0.Contains(Main.mouseX, Main.mouseY) || b1.Contains(Main.mouseX, Main.mouseY)
                        || b2.Contains(Main.mouseX, Main.mouseY) || b3.Contains(Main.mouseX, Main.mouseY)
                        || bX.Contains(Main.mouseX, Main.mouseY))
                        overTitle = false;
                }

                if (left && !_prevLeft && overTitle)
                {
                    _dragging = true;
                    _grabOffset = new Vector2(Main.mouseX - dims.X, Main.mouseY - dims.Y);
                }
                if (_dragging)
                {
                    if (!left) _dragging = false;
                    else
                    {
                        // 拖动转绝对定位 (与大背包面板同款)
                        HAlign = 0f;
                        VAlign = 0f;
                        Left.Set(Main.mouseX - _grabOffset.X, 0f);
                        Top.Set(Main.mouseY - _grabOffset.Y, 0f);
                    }
                }
                _prevLeft = left;
            }
            catch (Exception ex)
            {
                PondMod.LogRuntimeError("ClockPanel.Update: " + ex);
            }
        }
    }

    /// <summary>游戏时钟 UI: 配置开关/快捷键控制显隐, 全部交互在 update 阶段</summary>
    internal class ClockUI : PatchMain
    {
        private UserInterface _ui;
        private UIState _state;
        private ClockPanel _panel;
        private UIText _timeText;
        private bool _built;
        private string _lastTime = "";
        private bool _prevLeft;
        private bool _prevKey;
        private int _dragSlider; // 0=无 1=雨量 2=进度

        public override void Initialize()
        {
            _ui = new UserInterface();
        }

        public override void OnEnterWorld()
        {
            _built = false; // 每个世界重建 (位置回到右上角)
            if (_ui != null) _ui.SetState(null);
        }

        private void Build()
        {
            _state = new UIState();

            _panel = new ClockPanel();
            _panel.Width.Set(190f, 0f);
            _panel.Height.Set(284f, 0f);
            _panel.HAlign = 1f; // 右上角
            _panel.VAlign = 0f;
            _panel.Left.Set(-14f, 0f);
            _panel.Top.Set(14f, 0f);
            _state.Append(_panel);

            _timeText = new UIText("00:00", 1f);
            _timeText.HAlign = 0.5f;
            _timeText.Top.Set(8f, 0f);
            _panel.Append(_timeText);

            _built = true;
        }

        /// <summary>四个预设按钮 + 右上角 [X] 关闭按钮在面板内的矩形 (绘制与交互共用)</summary>
        internal static void GetPresetRects(UIPanel panel,
            out Rectangle b0, out Rectangle b1, out Rectangle b2, out Rectangle b3, out Rectangle bClose)
        {
            b0 = Rectangle.Empty;
            b1 = Rectangle.Empty;
            b2 = Rectangle.Empty;
            b3 = Rectangle.Empty;
            bClose = Rectangle.Empty;
            if (panel == null) return;
            Rectangle p = panel.GetDimensions().ToRectangle();
            const int w = 80, h = 26;
            b0 = new Rectangle(p.X + 12, p.Y + 42, w, h);
            b1 = new Rectangle(p.X + 98, p.Y + 42, w, h);
            b2 = new Rectangle(p.X + 12, p.Y + 74, w, h);
            b3 = new Rectangle(p.X + 98, p.Y + 74, w, h);
            bClose = new Rectangle(p.Right - 28, p.Y + 8, 20, 20);
        }

        /// <summary>冻结/下雨/停雨按钮 + 雨量滑条 (thumb 位置随当前值)</summary>
        internal static void GetWeatherRects(UIPanel panel,
            out Rectangle bFreeze, out Rectangle bRain, out Rectangle bStop,
            out Rectangle track, out Rectangle thumb)
        {
            bFreeze = Rectangle.Empty;
            bRain = Rectangle.Empty;
            bStop = Rectangle.Empty;
            track = Rectangle.Empty;
            thumb = Rectangle.Empty;
            if (panel == null) return;
            Rectangle p = panel.GetDimensions().ToRectangle();
            bFreeze = new Rectangle(p.X + 12, p.Y + 106, 54, 24);
            bRain = new Rectangle(p.X + 72, p.Y + 106, 54, 24);
            bStop = new Rectangle(p.X + 132, p.Y + 106, 54, 24);
            track = new Rectangle(p.X + 12, p.Y + 226, 166, 18);
            var d = Setting.data;
            float v = d != null ? Utils.Clamp(d.RainStrength, 0f, 1f) : 0.5f;
            thumb = MakeThumb(track, v);
        }

        /// <summary>血月/日食/月相按钮 + 一天进度滑条</summary>
        internal static void GetEventRects(UIPanel panel,
            out Rectangle bBlood, out Rectangle bEclipse, out Rectangle bMoon,
            out Rectangle track, out Rectangle thumb)
        {
            bBlood = Rectangle.Empty;
            bEclipse = Rectangle.Empty;
            bMoon = Rectangle.Empty;
            track = Rectangle.Empty;
            thumb = Rectangle.Empty;
            if (panel == null) return;
            Rectangle p = panel.GetDimensions().ToRectangle();
            bBlood = new Rectangle(p.X + 12, p.Y + 136, 54, 24);
            bEclipse = new Rectangle(p.X + 72, p.Y + 136, 54, 24);
            bMoon = new Rectangle(p.X + 132, p.Y + 136, 54, 24);
            track = new Rectangle(p.X + 12, p.Y + 256, 166, 18);
            thumb = MakeThumb(track, ClockFeature.DayProgress());
        }

        /// <summary>入侵按钮: 哥布林 / 海盗 / 火星人 (点进行中的同类 = 停止)</summary>
        internal static void GetInvasionRects(UIPanel panel,
            out Rectangle bGoblin, out Rectangle bPirate, out Rectangle bMartian)
        {
            bGoblin = Rectangle.Empty;
            bPirate = Rectangle.Empty;
            bMartian = Rectangle.Empty;
            if (panel == null) return;
            Rectangle p = panel.GetDimensions().ToRectangle();
            bGoblin = new Rectangle(p.X + 12, p.Y + 166, 54, 24);
            bPirate = new Rectangle(p.X + 72, p.Y + 166, 54, 24);
            bMartian = new Rectangle(p.X + 132, p.Y + 166, 54, 24);
        }

        /// <summary>月夜事件按钮: 南瓜月 / 霜月 / 史莱姆雨 (点进行中的 = 停止)</summary>
        internal static void GetMoonEventRects(UIPanel panel,
            out Rectangle bPumpkin, out Rectangle bFrost, out Rectangle bSlime)
        {
            bPumpkin = Rectangle.Empty;
            bFrost = Rectangle.Empty;
            bSlime = Rectangle.Empty;
            if (panel == null) return;
            Rectangle p = panel.GetDimensions().ToRectangle();
            bPumpkin = new Rectangle(p.X + 12, p.Y + 196, 54, 24);
            bFrost = new Rectangle(p.X + 72, p.Y + 196, 54, 24);
            bSlime = new Rectangle(p.X + 132, p.Y + 196, 54, 24);
        }

        private static Rectangle MakeThumb(Rectangle track, float v)
        {
            const int tw = 14;
            return new Rectangle(track.X + (int)((track.Width - tw) * v), track.Y - 2, tw, track.Height + 4);
        }

        public override void UpdateUIStatesPostfix(GameTime gameTime)
        {
            try
            {
                var d = Setting.data;
                if (d == null || Main.gameMenu || Main.LocalPlayer == null)
                {
                    if (_ui != null && _ui.CurrentState != null) _ui.SetState(null);
                    _dragSlider = 0;
                    return;
                }

                // 快捷键开关 (在显隐判断之前, 关着也能按; 解析失败回退 P)
                Keys hotkey;
                if (string.IsNullOrEmpty(d.ClockKey) || !Enum.TryParse(d.ClockKey, true, out hotkey))
                    hotkey = Keys.P;
                bool keyDown = Main.keyState.IsKeyDown(hotkey);
                if (keyDown && !_prevKey && !Main.drawingPlayerChat && !Main.editChest && !Main.editSign)
                {
                    d.ClockDisplay = !d.ClockDisplay;
                    Setting.MarkDirty();
                }
                _prevKey = keyDown;

                if (!d.ClockDisplay)
                {
                    if (_ui != null && _ui.CurrentState != null) _ui.SetState(null);
                    _dragSlider = 0;
                    return;
                }

                if (!_built) Build();

                // 时间文本跟随更新 (仅变化时写; 冻结时变橙提示)
                string t = ClockFeature.TimeString();
                if (t != _lastTime)
                {
                    _lastTime = t;
                    _timeText.SetText(t);
                }
                _timeText.TextColor = d.FreezeTime ? Color.Orange : Color.White;

                // 全部点击/拖动在 update 阶段 (坐标系与大背包按钮同一套, 已实测可靠)
                ClockUI.GetPresetRects(_panel, out Rectangle b0, out Rectangle b1, out Rectangle b2, out Rectangle b3, out Rectangle bX);
                ClockUI.GetWeatherRects(_panel, out Rectangle bFr, out Rectangle bRain, out Rectangle bStop,
                    out Rectangle rainTrack, out Rectangle rainThumb);
                ClockUI.GetEventRects(_panel, out Rectangle bBlood, out Rectangle bEcl, out Rectangle bMoon,
                    out Rectangle progTrack, out Rectangle progThumb);
                ClockUI.GetInvasionRects(_panel, out Rectangle bGob, out Rectangle bPir, out Rectangle bMar);
                ClockUI.GetMoonEventRects(_panel, out Rectangle bPump, out Rectangle bFrost, out Rectangle bSlime);
                bool left = Main.mouseLeft;
                bool edge = left && !_prevLeft;
                _prevLeft = left;
                bool overRain = rainTrack.Contains(Main.mouseX, Main.mouseY) || rainThumb.Contains(Main.mouseX, Main.mouseY);
                bool overProg = progTrack.Contains(Main.mouseX, Main.mouseY) || progThumb.Contains(Main.mouseX, Main.mouseY);

                // 滑条拖动 (按下沿选中, 之后跟手直到松开)
                if (edge && overRain) _dragSlider = 1;
                else if (edge && overProg) _dragSlider = 2;
                if (_dragSlider != 0)
                {
                    if (!left) _dragSlider = 0;
                    else
                    {
                        Rectangle tr = _dragSlider == 1 ? rainTrack : progTrack;
                        float v = Utils.Clamp((Main.mouseX - tr.X) / (float)tr.Width, 0f, 1f);
                        if (_dragSlider == 1)
                        {
                            if (Math.Abs(v - d.RainStrength) > 0.0005f)
                            {
                                d.RainStrength = v;
                                Setting.MarkDirty(); // 500ms 节流, 拖动期间持续保存
                            }
                        }
                        else
                        {
                            ClockFeature.SetDayProgress(v); // 世界时间状态, 不需持久化
                        }
                    }
                }

                if (edge && _dragSlider == 0)
                {
                    if (bX.Contains(Main.mouseX, Main.mouseY))
                    {
                        // 关闭 = 关掉开关并持久化 (设置界面的开关也会同步)
                        d.ClockDisplay = false;
                        Setting.MarkDirty();
                    }
                    else if (b0.Contains(Main.mouseX, Main.mouseY)) ClockFeature.SetPreset(0);
                    else if (b1.Contains(Main.mouseX, Main.mouseY)) ClockFeature.SetPreset(1);
                    else if (b2.Contains(Main.mouseX, Main.mouseY)) ClockFeature.SetPreset(2);
                    else if (b3.Contains(Main.mouseX, Main.mouseY)) ClockFeature.SetPreset(3);
                    else if (bFr.Contains(Main.mouseX, Main.mouseY))
                    {
                        d.FreezeTime = !d.FreezeTime; // 冻结/解冻 (设置界面开关同步)
                        Setting.MarkDirty();
                    }
                    else if (bRain.Contains(Main.mouseX, Main.mouseY))
                    {
                        // 已在下雨 → 再点恢复原版天气
                        d.ClockRain = d.ClockRain == 1 ? 0 : 1;
                        Setting.MarkDirty();
                    }
                    else if (bStop.Contains(Main.mouseX, Main.mouseY))
                    {
                        d.ClockRain = d.ClockRain == 2 ? 0 : 2;
                        Setting.MarkDirty();
                    }
                    else if (bBlood.Contains(Main.mouseX, Main.mouseY))
                    {
                        // 开血月若在白天先跳到黄昏 (血月仅夜晚有意义; 天亮原版会清血月);
                        // 血月/日食/月相是世界状态, 存档自带, 不需持久化配置
                        Main.bloodMoon = !Main.bloodMoon;
                        if (Main.bloodMoon && Main.dayTime) ClockFeature.SetTime(19, 30);
                    }
                    else if (bEcl.Contains(Main.mouseX, Main.mouseY))
                    {
                        Main.eclipse = !Main.eclipse;
                        if (Main.eclipse && !Main.dayTime) ClockFeature.SetTime(12, 0);
                    }
                    else if (bMoon.Contains(Main.mouseX, Main.mouseY))
                    {
                        Main.moonPhase = (Main.moonPhase + 1) & 7; // 循环 8 相
                    }
                    else if (bGob.Contains(Main.mouseX, Main.mouseY)) ClockFeature.ToggleInvasion(1);
                    else if (bPir.Contains(Main.mouseX, Main.mouseY)) ClockFeature.ToggleInvasion(3);
                    else if (bMar.Contains(Main.mouseX, Main.mouseY)) ClockFeature.ToggleInvasion(4);
                    else if (bPump.Contains(Main.mouseX, Main.mouseY))
                    {
                        if (Main.pumpkinMoon) Main.stopMoonEvent();
                        else
                        {
                            Main.startPumpkinMoon(); // 原版入口 (波次/进度条初始化齐全)
                            if (Main.dayTime) ClockFeature.SetTime(19, 30); // 月夜事件只在夜晚有意义
                        }
                    }
                    else if (bFrost.Contains(Main.mouseX, Main.mouseY))
                    {
                        if (Main.snowMoon) Main.stopMoonEvent();
                        else
                        {
                            Main.startSnowMoon();
                            if (Main.dayTime) ClockFeature.SetTime(19, 30);
                        }
                    }
                    else if (bSlime.Contains(Main.mouseX, Main.mouseY))
                    {
                        if (Main.slimeRain) Main.StopSlimeRain(true);
                        else Main.StartSlimeRain(true); // 白天也可下雨 (原版如此)
                    }
                }

                Rectangle dims = _panel.GetDimensions().ToRectangle();
                if (dims.Contains(Main.mouseX, Main.mouseY)) Main.LocalPlayer.mouseInterface = true;

                _ui.SetState(_state);
                _ui.Update(gameTime);
            }
            catch (Exception ex)
            {
                PondMod.LogRuntimeError("ClockUI.Update: " + ex);
            }
        }

        public override void SetupDrawInterfaceLayersPostfix(List<GameInterfaceLayer> gameInterfaceLayers)
        {
            int index = gameInterfaceLayers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
            if (index == -1)
            {
                int inv = gameInterfaceLayers.FindIndex(l => l.Name == "Vanilla: Inventory");
                index = inv >= 0 ? inv + 1 : -1;
            }
            if (index == -1) return;

            gameInterfaceLayers.Insert(index, new LegacyGameInterfaceLayer(
                "ImproveGameLite: Clock",
                () =>
                {
                    // 保险丝: 绘制异常不能中断后续层 (否则 vanilla 光标层不执行, 指针消失)
                    try
                    {
                        var d = Setting.data;
                        if (d != null && d.ClockDisplay && !Main.gameMenu
                            && _ui != null && _ui.CurrentState != null)
                            _ui.Draw(Main.spriteBatch, Main.gameTimeCache);
                    }
                    catch (Exception ex)
                    {
                        PondMod.LogRuntimeError("ClockUI.Draw: " + ex);
                    }
                    return true;
                },
                InterfaceScaleType.UI));
        }
    }
}
