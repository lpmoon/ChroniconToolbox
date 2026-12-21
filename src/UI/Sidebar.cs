// Chronicon 工具箱 —— 左侧导航栏
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ChroniconToolbox.UI
{
    internal sealed class Sidebar : Control
    {
        private readonly string[] titles = new string[] { "迷雾开关", "装备提取", "物品图鉴", "仓库解锁", "自动喝药", "设置" };
        private readonly string[] subs = new string[] { "小地图全图显示", "装备列表与搜索", "游戏全部物品库", "个人 / 共享仓库", "低血量自动喝药", "游戏目录与数据" };
        private int selected;
        private int hover = -1;
        public event EventHandler NavigationChanged;

        public int SelectedIndex
        {
            get { return selected; }
            set { selected = value; Invalidate(); }
        }

        public Sidebar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.SideColor;
        }

        private Rectangle ItemRect(int i)
        {
            return new Rectangle(12, 108 + i * 64, Width - 24, 54);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = -1;
            for (int i = 0; i < titles.Length; i++)
            {
                if (ItemRect(i).Contains(e.Location)) h = i;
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
            for (int i = 0; i < titles.Length; i++)
            {
                if (ItemRect(i).Contains(e.Location) && i != selected)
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
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.SideColor);

            // 右侧分隔线
            using (Pen pen = new Pen(Color.FromArgb(0x22, 0x24, 0x36)))
            {
                g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
            }

            // 品牌区
            using (GraphicsPath logo = UiTheme.RoundRect(new RectangleF(16, 24, 30, 30), 8f))
            using (SolidBrush lb = new SolidBrush(UiTheme.Accent))
            {
                g.FillPath(lb, logo);
            }
            using (Font lf = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold))
            using (SolidBrush lb2 = new SolidBrush(Color.FromArgb(0x0c, 0x10, 0x22)))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString("C", lf, lb2, new RectangleF(16, 24, 30, 30), sf);
            }
            using (Font tf = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold))
            using (SolidBrush tb = new SolidBrush(UiTheme.ColTxt))
            {
                g.DrawString("Chronicon", tf, tb, 54, 20);
            }
            using (Font sf2 = new Font("Microsoft YaHei UI", 8.5f))
            using (SolidBrush sb = new SolidBrush(UiTheme.ColDim))
            {
                g.DrawString("工具箱", sf2, sb, 55, 41);
            }

            // 导航项
            using (Font nf = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold))
            using (Font nf2 = new Font("Microsoft YaHei UI", 8f))
            {
                for (int i = 0; i < titles.Length; i++)
                {
                    Rectangle r = ItemRect(i);
                    bool sel = (i == selected);
                    bool hov = (i == hover);
                    if (sel || hov)
                    {
                        using (GraphicsPath p = UiTheme.RoundRect(new RectangleF(r.X, r.Y, r.Width, r.Height), 8f))
                        using (SolidBrush b = new SolidBrush(sel ? Color.FromArgb(0x23, 0x29, 0x45) : Color.FromArgb(0x1a, 0x1c, 0x29)))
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
                    Color fg = sel ? UiTheme.ColTxt : (hov ? Color.FromArgb(0xc8, 0xcd, 0xe4) : UiTheme.ColSub);
                    Color sub = sel ? Color.FromArgb(0x8f, 0xa3, 0xe8) : UiTheme.ColDim;

                    // 图标
                    float ix = r.X + 16, iy = r.Y + r.Height / 2f;
                    if (i == 0)
                    {
                        using (Pen pen = new Pen(sel ? UiTheme.Accent : fg, 1.7f))
                        {
                            g.DrawEllipse(pen, ix, iy - 8, 16, 16);
                            g.DrawLine(pen, ix + 3, iy, ix + 13, iy);
                            g.DrawLine(pen, ix + 5, iy + 4, ix + 11, iy + 4);
                        }
                    }
                    else if (i == 1)
                    {
                        PointF[] poly = new PointF[]
                        {
                            new PointF(ix + 8, iy - 9), new PointF(ix + 17, iy - 5),
                            new PointF(ix + 15, iy + 6), new PointF(ix + 8, iy + 10),
                            new PointF(ix + 1, iy + 6), new PointF(ix - 1, iy - 5)
                        };
                        using (SolidBrush b = new SolidBrush(sel ? UiTheme.Accent : fg))
                        {
                            g.FillPolygon(b, poly);
                        }
                        using (Pen pen = new Pen(sel ? Color.FromArgb(0x23, 0x29, 0x45) : UiTheme.SideColor, 1.4f))
                        {
                            g.DrawLine(pen, ix + 8, iy - 5, ix + 8, iy + 6);
                        }
                    }
                    else
                    {
                        using (Pen pen = new Pen(sel ? UiTheme.Accent : fg, 1.7f))
                        {
                            g.DrawRectangle(pen, ix, iy - 8, 16, 16);
                            g.DrawLine(pen, ix + 4, iy - 3, ix + 12, iy - 3);
                            g.DrawLine(pen, ix + 4, iy + 1, ix + 12, iy + 1);
                            g.DrawLine(pen, ix + 4, iy + 5, ix + 10, iy + 5);
                        }
                    }

                    using (SolidBrush tb = new SolidBrush(fg))
                    using (SolidBrush sb2 = new SolidBrush(sub))
                    {
                        g.DrawString(titles[i], nf, tb, r.X + 42, r.Y + 8);
                        g.DrawString(subs[i], nf2, sb2, r.X + 43, r.Y + 30);
                    }
                }
            }

            using (Font ff = new Font("Microsoft YaHei UI", 8f))
            using (SolidBrush fb = new SolidBrush(Color.FromArgb(0x4c, 0x51, 0x68)))
            {
                g.DrawString("v1.2  ·  本地只读工具", ff, fb, 16, Height - 34);
            }
        }
    }
}
