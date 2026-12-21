// Chronicon 工具箱 —— 通用控件：开关
// 视觉：细轨道 + 带阴影的圆钮，开启时绿色并带柔和外发光；状态文字在轨道右侧。
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ChroniconToolbox.UI
{
    internal sealed class ToggleSwitch : Control
    {
        private static readonly Color TrackOff = Color.FromArgb(0x26, 0x2a, 0x3e);
        private static readonly Color TrackOn = Color.FromArgb(0x33, 0xc9, 0x77);
        private static readonly Color KnobOff = Color.FromArgb(0xd6, 0xda, 0xe8);
        private static readonly Color KnobOn = Color.FromArgb(0xff, 0xff, 0xff);
        private static readonly Color TextOff = Color.FromArgb(0x9a, 0xa0, 0xb8);
        private static readonly Color TextOn = Color.FromArgb(0x3d, 0xdc, 0x84);

        private bool on;
        private double animT;
        private readonly Timer animTimer;
        private double animFrom;
        private double animTo;
        private int animStep;

        public event EventHandler Toggled;

        public bool On
        {
            get { return on; }
        }

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            animTimer = new Timer();
            animTimer.Interval = 14;
            animTimer.Tick += AnimTick;
        }

        public void SetState(bool value, bool animate)
        {
            if (on == value && !animate)
            {
                if (!animTimer.Enabled && Math.Abs(animT - (value ? 1.0 : 0.0)) > 0.001)
                {
                    animT = value ? 1.0 : 0.0;
                    Invalidate();
                }
                return;
            }
            on = value;
            double target = value ? 1.0 : 0.0;
            if (!animate)
            {
                animTimer.Stop();
                animT = target;
                Invalidate();
                return;
            }
            animFrom = animT;
            animTo = target;
            animStep = 0;
            animTimer.Start();
        }

        private void AnimTick(object sender, EventArgs e)
        {
            animStep++;
            double t = animStep / 8.0;
            if (t >= 1.0)
            {
                t = 1.0;
                animTimer.Stop();
            }
            // ease-out，减速收尾，观感更顺
            double eased = 1.0 - Math.Pow(1.0 - t, 2.0);
            animT = animFrom + (animTo - animFrom) * eased;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                on = !on;
                double target = on ? 1.0 : 0.0;
                animFrom = animT;
                animTo = target;
                animStep = 0;
                animTimer.Start();
                EventHandler h = Toggled;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        private static Color Blend(Color a, Color b, double t)
        {
            int r = (int)(a.R + (b.R - a.R) * t);
            int g = (int)(a.G + (b.G - a.G) * t);
            int bl = (int)(a.B + (b.B - a.B) * t);
            if (r < 0) r = 0; if (r > 255) r = 255;
            if (g < 0) g = 0; if (g > 255) g = 255;
            if (bl < 0) bl = 0; if (bl > 255) bl = 255;
            return Color.FromArgb(r, g, bl);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : UiTheme.BgColor);

            // 轨道尺寸按控件高度自适应，右侧留出文字宽度
            float textW = 88f;
            float trackH = Math.Min(56f, Height - 12f);
            if (trackH < 20f) trackH = Height - 4f;
            float trackW = trackH * 1.85f;
            float gap = 20f;
            float totalW = trackW + gap + textW;
            float trackX = (Width - totalW) / 2f;
            if (trackX < 0) trackX = 0;
            float trackY = (Height - trackH) / 2f;
            RectangleF track = new RectangleF(trackX, trackY, trackW, trackH);
            float radius = trackH / 2f;

            // 开启时轨道外柔和发光
            if (animT > 0.02)
            {
                RectangleF glow = track;
                glow.Inflate(5f, 5f);
                using (GraphicsPath gp = UiTheme.RoundRect(glow, radius + 5f))
                using (SolidBrush gb = new SolidBrush(Color.FromArgb((int)(38 * animT), 0x3d, 0xdc, 0x84)))
                {
                    g.FillPath(gb, gp);
                }
            }

            // 轨道
            using (GraphicsPath tp = UiTheme.RoundRect(track, radius))
            {
                using (SolidBrush tb = new SolidBrush(Blend(TrackOff, TrackOn, animT)))
                {
                    g.FillPath(tb, tp);
                }
                using (Pen pen = new Pen(Color.FromArgb(70, 255, 255, 255), 1f))
                {
                    g.DrawPath(pen, tp);
                }
            }

            // 圆钮 + 阴影
            float pad = 5f;
            float knobD = trackH - pad * 2f;
            float travel = trackW - knobD - pad * 2f;
            float kx = trackX + pad + travel * (float)animT;
            float ky = trackY + pad;
            using (SolidBrush sb = new SolidBrush(Color.FromArgb((int)(70 + 40 * animT), 0, 0, 0)))
            {
                g.FillEllipse(sb, kx, ky + 2f, knobD, knobD);
            }
            using (SolidBrush kb = new SolidBrush(Blend(KnobOff, KnobOn, animT)))
            {
                g.FillEllipse(kb, kx, ky, knobD, knobD);
            }

            // 状态文字
            string txt = on ? "已启用" : "已关闭";
            using (Font f = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(Blend(TextOff, TextOn, animT)))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(txt, f, b, new RectangleF(trackX + trackW + gap, trackY, textW, trackH), sf);
            }
        }
    }
}
