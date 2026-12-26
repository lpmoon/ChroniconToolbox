// Chronicon 工具箱 —— UI 颜色与绘图辅助（支持深色 / 亮色两套主题）
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace ChroniconToolbox.UI
{
    internal static class UiTheme
    {
        private static bool light;

        public static bool IsLight { get { return light; } }

        // 在创建任何窗口/控件之前调用；运行期间切换主题后需要重启窗口生效
        public static void SetLight(bool value)
        {
            light = value;
        }

        private static Color Dark(int r, int g, int b) { return Color.FromArgb(r, g, b); }
        private static Color Light(int r, int g, int b) { return Color.FromArgb(r, g, b); }
        private static Color Pick(Color dark, Color lightColor) { return light ? lightColor : dark; }

        public static Color BgColor { get { return Pick(Dark(0x16, 0x17, 0x1f), Light(0xf4, 0xf5, 0xf9)); } }
        public static Color SideColor { get { return Pick(Dark(0x11, 0x12, 0x19), Light(0xe9, 0xeb, 0xf3)); } }
        public static Color CardColor { get { return Pick(Dark(0x1c, 0x1e, 0x2b), Light(0xff, 0xff, 0xff)); } }
        public static Color CardHover { get { return Pick(Dark(0x23, 0x26, 0x3a), Light(0xf0, 0xf3, 0xfb)); } }
        public static Color BorderColor { get { return Pick(Dark(0x2b, 0x2f, 0x45), Light(0xd5, 0xda, 0xe8)); } }
        public static Color Accent { get { return Pick(Dark(0x6c, 0x8c, 0xff), Light(0x4f, 0x6f, 0xe8)); } }
        public static Color ColTxt { get { return Pick(Dark(0xec, 0xee, 0xf8), Light(0x1d, 0x21, 0x30)); } }
        public static Color ColSub { get { return Pick(Dark(0x9a, 0xa0, 0xb8), Light(0x5a, 0x61, 0x78)); } }
        public static Color ColDim { get { return Pick(Dark(0x6f, 0x75, 0x90), Light(0x8a, 0x90, 0xa6)); } }
        public static Color ColGreen { get { return Pick(Dark(0x3d, 0xdc, 0x84), Light(0x1e, 0x9e, 0x5a)); } }
        public static Color ColAmber { get { return Pick(Dark(0xff, 0xb4, 0x54), Light(0xc7, 0x77, 0x00)); } }

        // 醒目警告横幅（深色/亮色主题各一套）
        public static Color WarnBg { get { return Pick(Dark(0x3d, 0x21, 0x14), Light(0xff, 0xf2, 0xdf)); } }
        public static Color WarnBorder { get { return Pick(Dark(0xff, 0x8c, 0x3a), Light(0xdd, 0x6b, 0x0a)); } }
        public static Color WarnTitle { get { return Pick(Dark(0xff, 0xc9, 0x7a), Light(0xa8, 0x45, 0x00)); } }
        public static Color WarnText { get { return Pick(Dark(0xff, 0xe2, 0xbf), Light(0x6e, 0x34, 0x00)); } }
        public static Color WarnIconText { get { return Pick(Dark(0x2a, 0x14, 0x08), Light(0xff, 0xff, 0xff)); } }

        // 输入框 / 下拉框的底色与文字色
        public static Color InputColor { get { return Pick(Dark(0x1d, 0x1f, 0x2d), Light(0xff, 0xff, 0xff)); } }
        public static Color ColInput { get { return Pick(Dark(0xdd, 0xe1, 0xf4), Light(0x1f, 0x24, 0x33)); } }
        public static Color InputBorder { get { return Pick(Dark(0x2e, 0x33, 0x50), Light(0xc9, 0xd0, 0xe0)); } }
        public static Color BorderHover { get { return Pick(Dark(0x3a, 0x41, 0x66), Light(0xae, 0xb8, 0xd0)); } }
        public static Color BorderFocus { get { return Pick(Dark(0x5b, 0x78, 0xff), Light(0x4f, 0x6f, 0xe8)); } }
        // 搜索框放大镜图标
        public static Color ColIcon { get { return Pick(Dark(0x7f, 0x86, 0xa3), Light(0x6b, 0x72, 0x85)); } }
        // 强调色背景上的文字
        public static Color ColOnAccent { get { return Pick(Dark(0x0c, 0x10, 0x22), Light(0xff, 0xff, 0xff)); } }

        // 按钮
        public static Color ButtonAccentHover { get { return Pick(Dark(0x78, 0x97, 0xff), Light(0x63, 0x7f, 0xf0)); } }
        public static Color ButtonAccentDown { get { return Pick(Dark(0x52, 0x6d, 0xd8), Light(0x3e, 0x5c, 0xcf)); } }
        public static Color ButtonSelectedFill { get { return Pick(Dark(0x2a, 0x33, 0x5c), Light(0xdc, 0xe4, 0xff)); } }
        public static Color ButtonSelectedBorder { get { return Pick(Dark(0x4d, 0x64, 0xc8), Light(0x7d, 0x95, 0xe8)); } }
        public static Color ButtonSelectedText { get { return Pick(Dark(0xdf, 0xe6, 0xff), Light(0x1e, 0x32, 0x7a)); } }
        public static Color ButtonDown { get { return Pick(Dark(0x2a, 0x2e, 0x46), Light(0xe2, 0xe7, 0xf2)); } }

        // 侧边栏
        public static Color SideDivider { get { return Pick(Dark(0x22, 0x24, 0x36), Light(0xd5, 0xda, 0xe8)); } }
        public static Color SideSelectedBg { get { return Pick(Dark(0x23, 0x29, 0x45), Light(0xdc, 0xe4, 0xff)); } }
        public static Color SideHoverBg { get { return Pick(Dark(0x1a, 0x1c, 0x29), Light(0xe1, 0xe6, 0xf3)); } }
        public static Color SideHoverText { get { return Pick(Dark(0xc8, 0xcd, 0xe4), Light(0x2a, 0x30, 0x45)); } }
        public static Color SideSelectedSub { get { return Pick(Dark(0x8f, 0xa3, 0xe8), Light(0x3e, 0x5c, 0xcf)); } }
        public static Color SideFooter { get { return Pick(Dark(0x4c, 0x51, 0x68), Light(0x8a, 0x90, 0xa6)); } }

        // 状态卡片 / 开关
        public static Color StatusCardBg { get { return Pick(Dark(0x23, 0x25, 0x36), Light(0xff, 0xff, 0xff)); } }
        public static Color StatusCardBorder { get { return Pick(Dark(0x34, 0x38, 0x50), Light(0xd5, 0xda, 0xe8)); } }
        public static Color ToggleTrackOff { get { return Pick(Dark(0x26, 0x2a, 0x3e), Light(0xc9, 0xd0, 0xe0)); } }
        public static Color ToggleTrackOn { get { return Pick(Dark(0x33, 0xc9, 0x77), Light(0x2f, 0xae, 0x68)); } }
        public static Color ToggleKnobOff { get { return Pick(Dark(0xd6, 0xda, 0xe8), Light(0xff, 0xff, 0xff)); } }
        public static Color ToggleKnobOn { get { return Color.FromArgb(0xff, 0xff, 0xff); } }
        public static Color ToggleTrackBorder { get { return light ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(70, 255, 255, 255); } }
        public static Color ToggleGlow { get { return light ? Color.FromArgb(0x3d, 0xdc, 0x84) : Color.FromArgb(0x3d, 0xdc, 0x84); } }

        // 列表 / 格子 / 图标
        public static Color SelectedBg { get { return Pick(Dark(0x2a, 0x30, 0x4a), Light(0xe3, 0xe9, 0xff)); } }
        public static Color IconBg { get { return Pick(Dark(0x22, 0x25, 0x38), Light(0xee, 0xf1, 0xf8)); } }
        public static Color IconBorder { get { return Pick(Dark(0x34, 0x39, 0x55), Light(0xcb, 0xd3, 0xe4)); } }
        public static Color BadgeBg { get { return Pick(Dark(0x26, 0x2a, 0x40), Light(0xe8, 0xec, 0xf5)); } }
        public static Color BadgeText { get { return Pick(Dark(0xa8, 0xb0, 0xd4), Light(0x5a, 0x61, 0x78)); } }
        public static Color ExtraText { get { return Pick(Dark(0x83, 0x8a, 0xa8), Light(0x6b, 0x72, 0x85)); } }
        public static Color ScrollThumbActive { get { return Pick(Dark(0x5b, 0x6a, 0xa8), Light(0x8f, 0xa0, 0xd0)); } }
        public static Color SlotEmptyBg { get { return Pick(Dark(0x1a, 0x1c, 0x28), Light(0xec, 0xef, 0xf6)); } }
        public static Color SlotBg { get { return Pick(Dark(0x22, 0x25, 0x38), Light(0xff, 0xff, 0xff)); } }
        public static Color SlotBorder { get { return Pick(Dark(0x2a, 0x2e, 0x44), Light(0xd5, 0xda, 0xe8)); } }

        // 物品品质对应的颜色（名称文字、左侧色条、图标描边）
        public static Color RarityColor(int q)
        {
            if (light)
            {
                switch (q)
                {
                    case 1: return Color.FromArgb(0x1f, 0x8a, 0x4c);
                    case 2: return Color.FromArgb(0x1f, 0x6f, 0xd0);
                    case 3: return Color.FromArgb(0x7a, 0x3f, 0xd0);
                    case 4: return Color.FromArgb(0xc2, 0x6a, 0x00);
                    case 5: return Color.FromArgb(0xd3, 0x2f, 0x3f);
                    default: return Color.FromArgb(0x6b, 0x72, 0x85);
                }
            }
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

        // ---- 高 DPI 支持 ----
        private static readonly float dpiScale = DetectDpiScale();

        private static float DetectDpiScale()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
            }
            catch
            {
                return 1f;
            }
        }

        public static float DpiScale { get { return dpiScale; } }

        public static int ToLogical(int v)
        {
            return (int)Math.Round(v / dpiScale);
        }

        public static int ScaleInt(int v)
        {
            return (int)Math.Round(v * dpiScale);
        }

        public static Point ToLogical(Point p)
        {
            return new Point(ToLogical(p.X), ToLogical(p.Y));
        }

        // 自绘控件在 ScaleTransform(DpiScale) 下使用的像素单位字体（与 point 字体在 96 DPI 下等价）
        public static Font UiPx(float pointSize)
        {
            return new Font(UiFontFamily, pointSize * 96f / 72f, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public static Font UiPx(float pointSize, FontStyle style)
        {
            return new Font(UiFontFamily, pointSize * 96f / 72f, style, GraphicsUnit.Pixel);
        }

        public static Font MonoPx(float pointSize, FontStyle style)
        {
            return new Font(MonoFontFamily, pointSize * 96f / 72f, style, GraphicsUnit.Pixel);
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
