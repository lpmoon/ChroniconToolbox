// Chronicon 工具箱 —— 醒目警告横幅（添加物品 / 角色等级等页面共用）
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ChroniconToolbox.UI
{
    internal sealed class WarningBanner : Control
    {
        private string title;
        private string message;

        public WarningBanner(string title, string message)
        {
            this.title = title ?? "";
            this.message = message ?? "";
            BackColor = UiTheme.BgColor;
            TabStop = false;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(UiTheme.DpiScale, UiTheme.DpiScale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            float lw = Width / UiTheme.DpiScale, lh = Height / UiTheme.DpiScale;
            RectangleF r = new RectangleF(0.5f, 0.5f, lw - 1.5f, lh - 1.5f);
            using (GraphicsPath path = UiTheme.RoundRect(r, 8f))
            using (SolidBrush bg = new SolidBrush(UiTheme.WarnBg))
            using (Pen border = new Pen(UiTheme.WarnBorder, 1.6f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            // 左侧警告三角图标
            float cy = lh / 2f;
            PointF[] tri = new PointF[]
            {
                new PointF(26f, cy - 13f),
                new PointF(11f, cy + 12f),
                new PointF(41f, cy + 12f)
            };
            using (SolidBrush ib = new SolidBrush(UiTheme.WarnBorder))
                g.FillPolygon(ib, tri);
            using (Font f = UiTheme.UiPx(11f, FontStyle.Bold))
            using (SolidBrush tb = new SolidBrush(UiTheme.WarnIconText))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString("!", f, tb, new RectangleF(15f, cy - 8f, 22f, 20f), sf);
            }

            using (Font ft = UiTheme.UiPx(10.5f, FontStyle.Bold))
            using (SolidBrush bt = new SolidBrush(UiTheme.WarnTitle))
            {
                g.DrawString(title, ft, bt, new PointF(52f, 7f));
            }
            using (Font fm = UiTheme.UiPx(9.5f))
            using (SolidBrush bm = new SolidBrush(UiTheme.WarnText))
            using (StringFormat sf = new StringFormat())
            {
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(message, fm, bm, new RectangleF(52f, 27f, lw - 66f, 22f), sf);
            }
        }
    }
}
