using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using tContentPatch;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.UI;

namespace ImproveGameLite
{
    /// <summary>
    /// 按键绑定行: 左侧标签, 右侧当前键名; 点击进入监听, 按下任意键绑定 (Esc 取消)。
    /// 交互在 DrawSelf 阶段 (mouseLeft 为本帧值, 与 LiteSlider 同构);
    /// 键盘捕获在 KeyBindListen.UpdatePrefix 每帧执行, 进入监听后先等全部键释放再武装,
    /// 防止点 UI 时手还按在 WASD 上立即误绑。
    /// </summary>
    internal class KeyBindRow : UIElement
    {
        /// <summary>当前监听中的行 (全局同一时刻只有一个)</summary>
        internal static KeyBindRow Listening;

        private readonly string _label;
        private readonly Func<Setting.Data, string> _get;
        private readonly Action<Setting.Data, string> _set;
        private bool _prevLeft;
        private bool _armed;

        internal KeyBindRow(string label, Func<Setting.Data, string> get, Action<Setting.Data, string> set)
        {
            _label = label;
            _get = get;
            _set = set;
            Width.Set(0, 1f);
            Height.Pixels = 30;
        }

        private string Current()
        {
            Setting.Data d = Setting.data;
            if (d == null || _get == null) return "";
            string v = _get(d);
            return string.IsNullOrEmpty(v) ? "F" : v;
        }

        private void Commit(string key)
        {
            Setting.Data d = Setting.data;
            if (d == null || _set == null) return;
            _set(d, key);
            Setting.MarkDirty();
        }

        internal void CancelListen()
        {
            if (Listening == this) Listening = null;
            _armed = false;
        }

        /// <summary>由 KeyBindListen.UpdatePrefix 每帧调用</summary>
        internal static void ListenStep()
        {
            KeyBindRow row = Listening;
            if (row == null) return;

            System.Collections.Generic.List<Keys> keys = PlayerInput.GetPressedKeys();
            if (keys == null || keys.Count == 0)
            {
                row._armed = true; // 手已离开全部按键, 才开始捕获
                return;
            }
            if (!row._armed) return;

            Keys k = keys[0];
            if (k == Keys.Escape)
            {
                row.CancelListen();
                return;
            }
            if (IsModifier(k)) return; // 单独的修饰键不算, 继续等组合中的主键

            row.Commit(k.ToString());
            row.CancelListen();
        }

        private static bool IsModifier(Keys k)
        {
            return k == Keys.LeftShift || k == Keys.RightShift
                || k == Keys.LeftControl || k == Keys.RightControl
                || k == Keys.LeftAlt || k == Keys.RightAlt
                || k == Keys.LeftWindows || k == Keys.RightWindows;
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            base.DrawSelf(spriteBatch);
            try
            {
                CalculatedStyle d = GetDimensions();
                const float scale = 0.8f;
                float midY = d.Y + d.Height / 2f;

                // 左: 标签
                Vector2 pos = new Vector2(d.X + 4f, midY - 15f * scale);
                Utils.DrawBorderString(spriteBatch, _label, pos, Color.White, scale);

                // 右: 键名 / 监听提示
                bool listening = Listening == this;
                string right = listening ? "按下新键... (Esc 取消)" : Current();
                Color col = listening ? Color.Gold : new Color(180, 220, 255);
                Vector2 measure = Utils.DrawBorderStringMeasured(spriteBatch, right, new Vector2(0f, -999f), col, scale);
                Vector2 rpos = new Vector2((d.X + d.Width) - 6f - measure.X, midY - 15f * scale);
                Utils.DrawBorderString(spriteBatch, right, rpos, col, scale);

                // 点击 (DrawSelf 阶段 mouseLeft = 本帧值, 本地 prev 判按下沿)
                bool left = Main.mouseLeft;
                if (left && !_prevLeft && d.ToRectangle().Contains(Main.mouseX, Main.mouseY))
                {
                    if (Listening == this) CancelListen();
                    else
                    {
                        Listening = this;
                        _armed = false;
                    }
                }
                _prevLeft = left;
            }
            catch (Exception ex)
            {
                PondMod.LogRuntimeError("KeyBindRow.Draw: " + ex);
            }
        }
    }

    /// <summary>按键捕获驱动: 每帧 update 前处理监听中的行</summary>
    internal class KeyBindListen : PatchMain
    {
        public override void UpdatePrefix(GameTime gameTime)
        {
            if (KeyBindRow.Listening != null) KeyBindRow.ListenStep();
        }
    }
}
