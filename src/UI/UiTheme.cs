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

        // 输入框 / 下拉框的底色与文字色
        public static readonly Color InputColor = Color.FromArgb(0x1d, 0x1f, 0x2d);
        public static readonly Color ColInput = Color.FromArgb(0xdd, 0xe1, 0xf4);
        public static readonly Color InputBorder = Color.FromArgb(0x2e, 0x33, 0x50);
        public static readonly Color BorderHover = Color.FromArgb(0x3a, 0x41, 0x66);
        public static readonly Color BorderFocus = Color.FromArgb(0x5b, 0x78, 0xff);
        // 搜索框放大镜图标
        public static readonly Color ColIcon = Color.FromArgb(0x7f, 0x86, 0xa3);
        // 强调色（深色）背景上的文字
        public static readonly Color ColOnAccent = Color.FromArgb(0x0c, 0x10, 0x22);

        // 物品品质对应的颜色（名称文字、左侧色条、图标描边）
        public static Color RarityColor(int q)
        {
            switch (q)
            {
                case 1: return Color.FromArgb(0x4f, 0xd0, 0x7a);
                case 2: return Color.FromArgb(0x4a, 0xa3, 0xff);
                case 3: return Color.FromArgb(0xb4, 0x7c, 0xff);
                case 4: return Color.FromArgb(0xff, 0x9f, 0x43);
                case 5: return Color.FromArgb(0xff, 0x5d, 0x6c);
                default: return Color.FromArgb(0xb0, 0xb6, 0xcc);
            }
        }

        public const string UiFontFamily = "Microsoft YaHei UI";
        public const string MonoFontFamily = "Consolas";

        public static Font Ui(float size)
        {
            return new Font(UiFontFamily, size);
        }

        public static Font Ui(float size, FontStyle style)
        {
            return new Font(UiFontFamily, size, style);
        }

        public static Font Mono(float size)
        {
            return new Font(MonoFontFamily, size);
        }

        public static Font Mono(float size, FontStyle style)
        {
            return new Font(MonoFontFamily, size, style);
        }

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
