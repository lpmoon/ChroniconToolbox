// Chronicon 工具箱 —— UI 颜色与绘图辅助
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace ChroniconToolbox.UI
{
    internal static class UiTheme
    {
        public static readonly Color BgColor = Color.FromArgb(0x16, 0x17, 0x1f);
        public static readonly Color SideColor = Color.FromArgb(0x11, 0x12, 0x19);
        public static readonly Color CardColor = Color.FromArgb(0x1c, 0x1e, 0x2b);
        public static readonly Color CardHover = Color.FromArgb(0x23, 0x26, 0x3a);
        public static readonly Color BorderColor = Color.FromArgb(0x2b, 0x2f, 0x45);
        public static readonly Color Accent = Color.FromArgb(0x6c, 0x8c, 0xff);
        public static readonly Color ColTxt = Color.FromArgb(0xec, 0xee, 0xf8);
        public static readonly Color ColSub = Color.FromArgb(0x9a, 0xa0, 0xb8);
        public static readonly Color ColDim = Color.FromArgb(0x6f, 0x75, 0x90);
        public static readonly Color ColGreen = Color.FromArgb(0x3d, 0xdc, 0x84);
        public static readonly Color ColAmber = Color.FromArgb(0xff, 0xb4, 0x54);

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
