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
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill;
            Color border;
            Color fg;
            if (Accent)
            {
                fill = down ? Color.FromArgb(0x52, 0x6d, 0xd8) : (hover ? Color.FromArgb(0x78, 0x97, 0xff) : UiTheme.Accent);
                border = fill;
                fg = Color.FromArgb(0x0c, 0x10, 0x22);
            }
            else if (Selected)
            {
                fill = Color.FromArgb(0x2a, 0x33, 0x5c);
                border = Color.FromArgb(0x4d, 0x64, 0xc8);
                fg = Color.FromArgb(0xdf, 0xe6, 0xff);
            }
            else
            {
                fill = down ? Color.FromArgb(0x2a, 0x2e, 0x46) : (hover ? Color.FromArgb(0x23, 0x26, 0x3a) : Color.FromArgb(0x1c, 0x1e, 0x2b));
                border = hover ? Color.FromArgb(0x3a, 0x41, 0x66) : UiTheme.BorderColor;
                fg = hover ? UiTheme.ColTxt : UiTheme.ColSub;
            }
            using (GraphicsPath p = UiTheme.RoundRect(r, Small ? 7f : 6f))
            using (SolidBrush b = new SolidBrush(fill))
            using (Pen pen = new Pen(border))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            using (Font f = new Font("Microsoft YaHei UI", Small ? 9f : 9.5f, Selected ? FontStyle.Bold : FontStyle.Regular))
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
