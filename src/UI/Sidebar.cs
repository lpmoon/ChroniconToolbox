// Chronicon 工具箱 —— 左侧导航栏
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ChroniconToolbox.UI
{
    internal enum NavIcon
    {
        Fog,         // 圆形罗盘
        Equipment,   // 六边形护盾
        List,        // 列表
        Character,   // 人物
        Book,        // 书本
        AddItem,     // 加号
        Stash,       // 箱子
        Infinite,    // 无限符号
        Level,       // 星形
        Potion,      // 药瓶
        Settings     // 齿轮
    }

    // 侧边栏的一个导航项：标题、副标题与图标种类
    internal class NavItem
    {
        public string Title = "";
        public string Subtitle = "";
        public NavIcon Icon;
    }

    internal sealed class Sidebar : Control
    {
        private readonly IList<NavItem> items;
        private int selected;
        private int hover = -1;
        public event EventHandler NavigationChanged;
        // 版本号取自程序集，避免与 AssemblyInfo 不一致
        private static readonly string VersionText = "v" + typeof(Sidebar).Assembly.GetName().Version.ToString(3);

        public int SelectedIndex
        {
            get { return selected; }
            set { selected = value; Invalidate(); }
        }

        public Sidebar(IList<NavItem> navItems)
        {
            items = navItems;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.SideColor;
        }

        private int LW { get { return UiTheme.ToLogical(Width); } }
        private int LH { get { return UiTheme.ToLogical(Height); } }

        private Rectangle ItemRect(int i)
        {
            return new Rectangle(12, 104 + i * 58, LW - 24, 52);
        }

        // 每个功能使用不同的线性图标，避免多个导航项看起来一样
        private static void DrawNavIcon(Graphics g, NavIcon icon, float ix, float iy, Color fg, Color bg)
        {
            using (Pen pen = new Pen(fg, 1.7f))
            using (SolidBrush fill = new SolidBrush(fg))
            {
                switch (icon)
                {
                    case NavIcon.Fog:
                        g.DrawEllipse(pen, ix, iy - 8, 16, 16);
                        g.DrawLine(pen, ix + 3, iy, ix + 13, iy);
                        g.DrawLine(pen, ix + 5, iy + 4, ix + 11, iy + 4);
                        break;
                    case NavIcon.Equipment:
                        PointF[] poly = new PointF[]
                        {
                            new PointF(ix + 8, iy - 9), new PointF(ix + 17, iy - 5),
                            new PointF(ix + 15, iy + 6), new PointF(ix + 8, iy + 10),
                            new PointF(ix + 1, iy + 6), new PointF(ix - 1, iy - 5)
                        };
                        g.FillPolygon(fill, poly);
                        using (Pen cut = new Pen(bg, 1.4f))
                        {
                            g.DrawLine(cut, ix + 8, iy - 5, ix + 8, iy + 6);
                        }
                        break;
                    case NavIcon.Character:
                        g.DrawEllipse(pen, ix + 4, iy - 9, 8, 8);
                        g.DrawArc(pen, ix - 1, iy + 1, 18, 16, 200, 140);
                        break;
                    case NavIcon.Book:
                        g.DrawRectangle(pen, ix, iy - 8, 16, 16);
                        g.DrawLine(pen, ix + 8, iy - 8, ix + 8, iy + 8);
                        g.DrawLine(pen, ix + 3, iy - 3, ix + 6, iy - 3);
                        g.DrawLine(pen, ix + 10, iy - 3, ix + 13, iy - 3);
                        break;
                    case NavIcon.AddItem:
                        g.DrawRectangle(pen, ix, iy - 8, 16, 16);
                        g.DrawLine(pen, ix + 8, iy - 4, ix + 8, iy + 4);
                        g.DrawLine(pen, ix + 4, iy, ix + 12, iy);
                        break;
                    case NavIcon.Stash:
                        g.DrawRectangle(pen, ix, iy - 3, 16, 11);
                        g.DrawLine(pen, ix, iy - 3, ix + 2, iy - 8);
                        g.DrawLine(pen, ix + 16, iy - 3, ix + 14, iy - 8);
                        g.DrawLine(pen, ix + 2, iy - 8, ix + 14, iy - 8);
                        g.DrawLine(pen, ix + 8, iy - 3, ix + 8, iy + 3);
                        break;
                    case NavIcon.Infinite:
                        g.DrawEllipse(pen, ix - 1, iy - 5, 10, 10);
                        g.DrawEllipse(pen, ix + 7, iy - 5, 10, 10);
                        break;
                    case NavIcon.Level:
                        PointF[] star = new PointF[10];
                        for (int k = 0; k < 10; k++)
                        {
                            double ang = -Math.PI / 2.0 + k * Math.PI / 5.0;
                            float rad = (k % 2 == 0) ? 9.5f : 4.2f;
                            star[k] = new PointF(ix + 8 + (float)(Math.Cos(ang) * rad), iy + (float)(Math.Sin(ang) * rad));
                        }
                        g.FillPolygon(fill, star);
                        break;
                    case NavIcon.Potion:
                        g.DrawLine(pen, ix + 5, iy - 9, ix + 11, iy - 9);
                        g.DrawLine(pen, ix + 6, iy - 9, ix + 6, iy - 3);
                        g.DrawLine(pen, ix + 10, iy - 9, ix + 10, iy - 3);
                        g.DrawEllipse(pen, ix + 1, iy - 2, 14, 12);
                        g.DrawLine(pen, ix + 4, iy + 4, ix + 12, iy + 4);
                        break;
                    case NavIcon.Settings:
                        g.DrawEllipse(pen, ix + 3, iy - 5, 10, 10);
                        g.DrawEllipse(pen, ix + 6, iy - 2, 4, 4);
                        for (int k = 0; k < 8; k++)
                        {
                            double ang = k * Math.PI / 4.0;
                            float cx = ix + 8, cy = iy;
                            g.DrawLine(pen,
                                cx + (float)(Math.Cos(ang) * 6), cy + (float)(Math.Sin(ang) * 6),
                                cx + (float)(Math.Cos(ang) * 9), cy + (float)(Math.Sin(ang) * 9));
                        }
                        break;
                    default:
                        g.DrawRectangle(pen, ix, iy - 8, 16, 16);
                        g.DrawLine(pen, ix + 4, iy - 3, ix + 12, iy - 3);
                        g.DrawLine(pen, ix + 4, iy + 1, ix + 12, iy + 1);
                        g.DrawLine(pen, ix + 4, iy + 5, ix + 10, iy + 5);
                        break;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = -1;
            Point lp = UiTheme.ToLogical(e.Location);
            for (int i = 0; i < items.Count; i++)
            {
                if (ItemRect(i).Contains(lp)) h = i;
            }
            if (h != hover)
            {
                hover = h;
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            Point lp = UiTheme.ToLogical(e.Location);
            for (int i = 0; i < items.Count; i++)
            {
                if (ItemRect(i).Contains(lp) && i != selected)
                {
                    selected = i;
                    Invalidate();
                    EventHandler h = NavigationChanged;
                    if (h != null) h(this, EventArgs.Empty);
                    return;
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(UiTheme.DpiScale, UiTheme.DpiScale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.SideColor);
            int lw = LW, lh = LH;

            // 右侧分隔线
            using (Pen pen = new Pen(UiTheme.SideDivider))
            {
                g.DrawLine(pen, lw - 1, 0, lw - 1, lh);
            }

            // 品牌区
            using (GraphicsPath logo = UiTheme.RoundRect(new RectangleF(16, 24, 30, 30), 8f))
            using (SolidBrush lb = new SolidBrush(UiTheme.Accent))
            {
                g.FillPath(lb, logo);
            }
            using (Font lf = UiTheme.UiPx(13f, FontStyle.Bold))
            using (SolidBrush lb2 = new SolidBrush(UiTheme.ColOnAccent))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString("C", lf, lb2, new RectangleF(16, 24, 30, 30), sf);
            }
            using (Font tf = UiTheme.UiPx(11.5f, FontStyle.Bold))
            using (SolidBrush tb = new SolidBrush(UiTheme.ColTxt))
            {
                g.DrawString("Chronicon", tf, tb, 54, 20);
            }
            using (Font sf2 = UiTheme.UiPx(8.5f))
            using (SolidBrush sb = new SolidBrush(UiTheme.ColDim))
            {
                g.DrawString(Loc.T("工具箱", "Toolbox"), sf2, sb, 55, 41);
            }

            // 导航项
            using (Font nf = UiTheme.UiPx(10.5f, FontStyle.Bold))
            using (Font nf2 = UiTheme.UiPx(8f))
            {
                for (int i = 0; i < items.Count; i++)
                {
                    Rectangle r = ItemRect(i);
                    bool sel = (i == selected);
                    bool hov = (i == hover);
                    if (sel || hov)
                    {
                        using (GraphicsPath p = UiTheme.RoundRect(new RectangleF(r.X, r.Y, r.Width, r.Height), 8f))
                        using (SolidBrush b = new SolidBrush(sel ? UiTheme.SideSelectedBg : UiTheme.SideHoverBg))
                        {
                            g.FillPath(b, p);
                        }
                    }
                    if (sel)
                    {
                        using (GraphicsPath p = UiTheme.RoundRect(new RectangleF(r.X, r.Y + 10, 3, r.Height - 20), 1.5f))
                        using (SolidBrush b = new SolidBrush(UiTheme.Accent))
                        {
                            g.FillPath(b, p);
                        }
                    }
                    Color fg = sel ? UiTheme.ColTxt : (hov ? UiTheme.SideHoverText : UiTheme.ColSub);
                    Color sub = sel ? UiTheme.SideSelectedSub : UiTheme.ColDim;

                    // 图标
                    float ix = r.X + 16, iy = r.Y + r.Height / 2f;
                    DrawNavIcon(g, items[i].Icon, ix, iy, sel ? UiTheme.Accent : fg, sel ? UiTheme.SideSelectedBg : UiTheme.SideColor);

                    using (SolidBrush tb = new SolidBrush(fg))
                    using (SolidBrush sb2 = new SolidBrush(sub))
                    {
                        g.DrawString(items[i].Title, nf, tb, r.X + 42, r.Y + 8);
                        g.DrawString(items[i].Subtitle, nf2, sb2, r.X + 43, r.Y + 30);
                    }
                }
            }

            using (Font ff = UiTheme.UiPx(8f))
            using (SolidBrush fb = new SolidBrush(UiTheme.SideFooter))
            {
                g.DrawString(VersionText + Loc.T("  ·  本地工具", "  ·  Local tool"), ff, fb, 16, lh - 34);
            }
        }
    }
}
