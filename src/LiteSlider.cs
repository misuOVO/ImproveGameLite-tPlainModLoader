using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.UI;

namespace ImproveGameLite
{
    /// <summary>
    /// 紧凑参数滑条: 参考原版 UIColoredSlider.DrawValueBar 自绘, 所有内容严格限制在元素矩形内。
    /// 替代框架 UIItemValueSlider (其内部按原版固定贴图尺寸往外画, 会溢出行外盖住相邻功能项文字)。
    /// 交互在 DrawSelf 阶段 (与原版滑条一致, 按住即拖, 无需按下沿信号)。
    /// </summary>
    internal class LiteSlider : UIElement
    {
        public string Label = "";
        public float Min;
        public float Max;
        public bool IsInt;
        public Func<float> Get;
        public Action<float> Set;

        private bool _locked;

        private string Format(float v) => IsInt ? ((int)v).ToString() : v.ToString("0.##");

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            // 面板中途关闭时松开锁, 防止下次打开时按住鼠标误改值
            if (!Main.mouseLeft) _locked = false;
        }

        private float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            base.DrawSelf(spriteBatch);
            if (Get == null || Set == null) return;

            CalculatedStyle d = GetDimensions();
            float val = Get();
            string text = Label + ": " + Format(val);

            // 标题画在左侧 (0.8 缩放, 带阴影); DrawBorderStringMeasured 返回缩放后文字尺寸
            const float scale = 0.8f;
            Vector2 pos = new Vector2(d.X + 4f, d.Y + (d.Height - 30f * scale) / 2f);
            Vector2 textSize = Utils.DrawBorderStringMeasured(spriteBatch, text, pos, Color.White, scale);

            // 滑轨画在右侧, 保证在行内 (宽度不足时最小 40)
            float barW = d.Width - textSize.X - 16f;
            if (barW < 40f) barW = 40f;
            if (barW > d.Width - 8f) barW = d.Width - 8f;
            float barH = Math.Min(20f, d.Height - 4f);
            float barX = d.X + d.Width - barW - 4f;
            float barY = d.Y + (d.Height - barH) / 2f;

            spriteBatch.Draw(TextureAssets.ColorBar.Value,
                new Rectangle((int)barX, (int)barY, (int)barW, (int)barH), Color.White);

            // 轨道内渐变色点 (同原版 blip 画法, 步进 1px)
            Rectangle inner = new Rectangle((int)barX + 5, (int)barY + 4, (int)barW - 10, (int)barH - 8);
            if (inner.Width > 0 && inner.Height > 0)
            {
                Texture2D blip = TextureAssets.ColorBlip.Value;
                for (int x = 0; x < inner.Width; x++)
                {
                    float arg = (float)x / inner.Width;
                    spriteBatch.Draw(blip, new Vector2(inner.X + x, inner.Y), null,
                        Color.Lerp(Color.Black, Color.White, arg), 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
                }
            }

            // 悬停高亮
            Rectangle barRect = new Rectangle((int)barX, (int)barY, (int)barW, (int)barH);
            bool hover = barRect.Contains(new Point(Main.mouseX, Main.mouseY));
            if (hover)
                spriteBatch.Draw(TextureAssets.ColorHighlight.Value, barRect, Main.OurFavoriteColor);

            // 拖块: 位置由当前值决定 (超范围值停靠端点, 显示文字仍为真实值)
            float t = Clamp01(Max > Min ? (val - Min) / (Max - Min) : 0f);
            Texture2D knob = TextureAssets.ColorSlider.Value;
            float knobScale = Math.Min(1f, barH / Math.Max(1f, knob.Height));
            Vector2 knobPos = new Vector2(inner.X + inner.Width * t, barY + barH / 2f);
            spriteBatch.Draw(knob, knobPos, null, Color.White, 0f,
                new Vector2(knob.Width / 2f, knob.Height / 2f), knobScale, SpriteEffects.None, 0f);

            // 交互: 按下(或按住锁定)即改值 —— DrawSelf 阶段 mouseLeft 是本帧值, 与原版滑条同构
            if (!Main.mouseLeft) _locked = false;
            if ((hover || _locked) && Main.mouseLeft)
            {
                _locked = true;
                float nt = Clamp01(inner.Width > 0
                    ? (Main.mouseX - inner.X) / (float)inner.Width
                    : 0f);
                float nv = Min + nt * (Max - Min);
                if (IsInt) nv = (float)Math.Floor(nv + 0.5f);
                if (Math.Abs(Get() - nv) > 0.0001f)
                {
                    Set(nv);
                    SoundEngine.PlaySound(Terraria.ID.SoundID.MenuTick);
                }
            }
        }
    }
}
