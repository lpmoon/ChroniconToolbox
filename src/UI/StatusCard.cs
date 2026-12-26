// Chronicon 工具箱 —— 通用控件：状态卡片
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ChroniconToolbox.UI
{
    internal sealed class StatusCard : Control
    {
        public string ProcText = Loc.T("未连接", "Disconnected");
        public string GridText = "—";
        public string ExplText = "—";

        public StatusCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.BgColor;
        }

        public void SetStatus(string proc, string grid, string expl)
        {
            ProcText = proc;
            GridText = grid;
            ExplText = expl;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(UiTheme.DpiScale, UiTheme.DpiScale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.BgColor);
            float lw = Width / UiTheme.DpiScale, lh = Height / UiTheme.DpiScale;

            RectangleF card = new RectangleF(0.5f, 0.5f, lw - 1.5f, lh - 1.5f);
            using (GraphicsPath path = UiTheme.RoundRect(card, 6f))
            using (SolidBrush fill = new SolidBrush(UiTheme.StatusCardBg))
            using (Pen pen = new Pen(UiTheme.StatusCardBorder))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            string[] names = Loc.English
                ? new string[] { "Game process", "Map grid", "Explored" }
                : new string[] { "游戏进程", "地图网格", "已探索格" };
            string[] vals = new string[] { ProcText, GridText, ExplText };
            using (Font fl = UiTheme.UiPx(10f))
            using (Font fv = UiTheme.MonoPx(10f, FontStyle.Bold))
            using (SolidBrush bl = new SolidBrush(UiTheme.ColSub))
            using (SolidBrush bv = new SolidBrush(UiTheme.ColTxt))
            using (StringFormat sfR = new StringFormat())
            {
                sfR.Alignment = StringAlignment.Far;
                sfR.LineAlignment = StringAlignment.Center;
                StringFormat sfL = new StringFormat();
                sfL.LineAlignment = StringAlignment.Center;
                for (int i = 0; i < 3; i++)
                {
                    float y = 10 + i * 38;
                    RectangleF rl = new RectangleF(16, y, lw - 32, 34);
                    RectangleF rr = new RectangleF(16, y, lw - 32, 34);
                    g.DrawString(names[i], fl, bl, rl, sfL);
                    g.DrawString(vals[i], fv, bv, rr, sfR);
                }
            }
        }
    }
}
