// Chronicon 工具箱 —— 通用控件：扁平按钮
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ChroniconToolbox.UI
{
    internal sealed class FlatButton : Control
    {
        private bool hover;
        private bool down;
        public bool Selected;
        public bool Accent;
        public bool Small;

        public FlatButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            BackColor = UiTheme.BgColor;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(UiTheme.DpiScale, UiTheme.DpiScale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float lw = Width / UiTheme.DpiScale, lh = Height / UiTheme.DpiScale;
            RectangleF r = new RectangleF(0.5f, 0.5f, lw - 1.5f, lh - 1.5f);
            Color fill;
            Color border;
            Color fg;
            if (Accent)
            {
                fill = down ? UiTheme.ButtonAccentDown : (hover ? UiTheme.ButtonAccentHover : UiTheme.Accent);
                border = fill;
                fg = UiTheme.ColOnAccent;
            }
            else if (Selected)
            {
                fill = UiTheme.ButtonSelectedFill;
                border = UiTheme.ButtonSelectedBorder;
                fg = UiTheme.ButtonSelectedText;
            }
            else
            {
                fill = down ? UiTheme.ButtonDown : (hover ? UiTheme.CardHover : UiTheme.CardColor);
                border = hover ? UiTheme.BorderHover : UiTheme.BorderColor;
                fg = hover ? UiTheme.ColTxt : UiTheme.ColSub;
            }
            using (GraphicsPath p = UiTheme.RoundRect(r, Small ? 7f : 6f))
            using (SolidBrush b = new SolidBrush(fill))
            using (Pen pen = new Pen(border))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            using (Font f = UiTheme.UiPx(Small ? 9f : 9.5f, Selected ? FontStyle.Bold : FontStyle.Regular))
            using (SolidBrush tb = new SolidBrush(fg))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(Text, f, tb, r, sf);
            }
        }
    }
}
