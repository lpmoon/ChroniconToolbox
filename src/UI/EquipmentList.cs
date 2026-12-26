// Chronicon 工具箱 —— 装备列表自绘控件
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;

namespace ChroniconToolbox.UI
{
    internal sealed class EquipmentList : Control
    {
        private const int ItemH = 96;
        private const int PadX = 6;
        private const int ScrollW = 10;
        private const int SetIcon = -100;     // DrawTypeIcon 里套装汇总记录专用的图标

        private List<ItemRecord> items = new List<ItemRecord>();
        private int scroll;
        private int hover = -1;
        private bool thumbHover;
        private bool dragging;
        private int dragStartY;
        private int dragStartScroll;
        private DateTime lastClickTime = DateTime.MinValue;
        private int lastClickIndex = -1;
        private int selected = -1;
        private readonly List<ItemRecord> multiSelected = new List<ItemRecord>();
        public bool MultiSelect = false;
        public event Action<ItemRecord> ItemActivated;
        public event Action<ItemRecord> SelectionChanged;
        public event Action MultiSelectionChanged;

        public ItemRecord SelectedItem
        {
            get { return (selected >= 0 && selected < items.Count) ? items[selected] : null; }
        }

        public void ClearSelection()
        {
            selected = -1;
            multiSelected.Clear();
            Invalidate();
        }

        public List<ItemRecord> SelectedItems
        {
            get
            {
                if (MultiSelect) return new List<ItemRecord>(multiSelected);
                List<ItemRecord> one = new List<ItemRecord>();
                ItemRecord it = SelectedItem;
                if (it != null) one.Add(it);
                return one;
            }
        }

        public EquipmentList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.BgColor;
        }

        public void SetItems(List<ItemRecord> list)
        {
            items = list ?? new List<ItemRecord>();
            scroll = 0;
            hover = -1;
            selected = -1;
            multiSelected.Clear();
            lastClickIndex = -1;
            lastClickTime = DateTime.MinValue;
            Invalidate();
        }

        private int LW { get { return UiTheme.ToLogical(Width); } }
        private int LH { get { return UiTheme.ToLogical(Height); } }

        private int ContentHeight
        {
            get { return items.Count * ItemH + 12; }
        }

        private int MaxScroll
        {
            get { return Math.Max(0, ContentHeight - LH); }
        }

        private Rectangle ThumbRect()
        {
            int trackTop = 6, trackH = LH - 12;
            if (trackH <= 0) return Rectangle.Empty;
            int content = ContentHeight;
            if (content <= 0) return Rectangle.Empty;
            int thumbH = Math.Max(36, (int)((long)trackH * LH / content));
            int maxScroll = MaxScroll;
            int thumbY = trackTop;
            if (maxScroll > 0)
                thumbY = trackTop + (int)((long)(trackH - thumbH) * scroll / maxScroll);
            return new Rectangle(LW - ScrollW - 2, thumbY, 6, thumbH);
        }

        private void ClampScroll()
        {
            if (scroll < 0) scroll = 0;
            if (scroll > MaxScroll) scroll = MaxScroll;
        }

        private int IndexAt(int y)
        {
            int idx = (y + scroll - 6) / ItemH;
            if (idx < 0 || idx >= items.Count) return -1;
            return idx;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            scroll -= Math.Sign(e.Delta) * ItemH * 2;
            ClampScroll();
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point lp = UiTheme.ToLogical(e.Location);
            if (dragging)
            {
                int trackH = LH - 12;
                Rectangle th = ThumbRect();
                int range = trackH - th.Height;
                if (range > 0 && MaxScroll > 0)
                {
                    int dy = lp.Y - dragStartY;
                    scroll = dragStartScroll + (int)((long)dy * MaxScroll / range);
                    ClampScroll();
                    Invalidate();
                }
                return;
            }
            bool overThumb = ThumbRect().Contains(lp) && MaxScroll > 0;
            int h = (lp.X < LW - ScrollW - 2) ? IndexAt(lp.Y) : -1;
            if (overThumb != thumbHover || h != hover)
            {
                thumbHover = overThumb;
                hover = h;
                Cursor = overThumb ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != -1 || thumbHover)
            {
                hover = -1;
                thumbHover = false;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Point lp = UiTheme.ToLogical(e.Location);
            Rectangle th = ThumbRect();
            if (MaxScroll > 0 && th.Contains(lp))
            {
                dragging = true;
                dragStartY = lp.Y;
                dragStartScroll = scroll;
                Capture = true;
                return;
            }
            if (MaxScroll > 0 && lp.X >= LW - ScrollW - 2)
            {
                // 点击轨道翻页
                scroll += (lp.Y < th.Y ? -1 : 1) * (LH - ItemH);
                ClampScroll();
                Invalidate();
                return;
            }
            int idx = IndexAt(lp.Y);
            if (idx >= 0 && idx < items.Count)
            {
                if (MultiSelect)
                {
                    ItemRecord it = items[idx];
                    if (multiSelected.Contains(it)) multiSelected.Remove(it);
                    else multiSelected.Add(it);
                    Action mh = MultiSelectionChanged;
                    if (mh != null) mh();
                    Invalidate();
                }
                else
                {
                    selected = idx;
                    Action<ItemRecord> sel = SelectionChanged;
                    if (sel != null) sel(items[idx]);
                    Invalidate();
                }
                DateTime now = DateTime.Now;
                if (idx == lastClickIndex && (now - lastClickTime).TotalMilliseconds <= SystemInformation.DoubleClickTime)
                {
                    lastClickIndex = -1;
                    lastClickTime = DateTime.MinValue;
                    Action<ItemRecord> h = ItemActivated;
                    if (h != null) h(items[idx]);
                }
                else
                {
                    lastClickIndex = idx;
                    lastClickTime = now;
                }
            }
            else if (!MultiSelect && selected != -1)
            {
                selected = -1;
                Action<ItemRecord> sel = SelectionChanged;
                if (sel != null) sel(null);
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragging)
            {
                dragging = false;
                Capture = false;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ClampScroll();
        }

        internal static void DrawGameIcon(Graphics g, RectangleF r, int frame, Color qc)
        {
            Bitmap atlas = ItemLibrary.GetIcons();
            using (GraphicsPath bgp = UiTheme.RoundRect(r, 8f))
            using (SolidBrush bg = new SolidBrush(UiTheme.IconBg))
            {
                g.FillPath(bg, bgp);
            }
            if (atlas != null && frame >= 0)
            {
                int col = frame % 32, row = frame / 32;
                Rectangle src = new Rectangle(col * 32, row * 32, 32, 32);
                float pad = 3f;
                RectangleF dst = new RectangleF(r.X + pad, r.Y + pad, r.Width - pad * 2, r.Height - pad * 2);
                System.Drawing.Drawing2D.InterpolationMode oldInterp = g.InterpolationMode;
                System.Drawing.Drawing2D.PixelOffsetMode oldPix = g.PixelOffsetMode;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(atlas, dst, src, GraphicsUnit.Pixel);
                g.InterpolationMode = oldInterp;
                g.PixelOffsetMode = oldPix;
            }
            using (GraphicsPath bp = UiTheme.RoundRect(r, 8f))
            using (Pen pen = new Pen(Color.FromArgb(120, qc.R, qc.G, qc.B), 1.4f))
            {
                g.DrawPath(pen, bp);
            }
        }

        internal static void DrawTypeIcon(Graphics g, RectangleF r, int type, Color qc)
        {
            using (GraphicsPath bgp = UiTheme.RoundRect(r, 8f))
            using (SolidBrush bg = new SolidBrush(UiTheme.IconBg))
            using (Pen bp = new Pen(UiTheme.IconBorder, 1f))
            {
                g.FillPath(bg, bgp);
                g.DrawPath(bp, bgp);
            }
            Color gc = UiTheme.IsLight ? qc : Color.FromArgb(255, Math.Min(255, qc.R + 25), Math.Min(255, qc.G + 25), Math.Min(255, qc.B + 25));
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            using (Pen p = new Pen(gc, 2f))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                switch (type)
                {
                    case SetIcon:
                        g.DrawRectangle(p, cx - 10, cy - 8, 9, 9);
                        g.DrawRectangle(p, cx + 1, cy - 8, 9, 9);
                        g.DrawRectangle(p, cx - 5, cy + 2, 9, 9);
                        break;
                    case 2:
                        g.DrawLines(p, new PointF[] { new PointF(cx - 9, cy - 7), new PointF(cx - 4, cy - 10), new PointF(cx - 2, cy - 5), new PointF(cx + 2, cy - 5), new PointF(cx + 4, cy - 10), new PointF(cx + 9, cy - 7), new PointF(cx + 7, cy + 9), new PointF(cx - 7, cy + 9), new PointF(cx - 9, cy - 7) });
                        break;
                    case 3:
                        g.DrawArc(p, cx - 9, cy - 10, 18, 18, 180, 180);
                        g.DrawLine(p, cx - 9, cy - 1, cx + 9, cy - 1);
                        g.DrawLine(p, cx - 9, cy - 1, cx - 9, cy + 5);
                        g.DrawLine(p, cx + 9, cy - 1, cx + 9, cy + 5);
                        break;
                    case 14:
                        g.DrawLines(p, new PointF[] { new PointF(cx - 5, cy - 10), new PointF(cx + 2, cy - 10), new PointF(cx + 2, cy + 2), new PointF(cx + 10, cy + 4), new PointF(cx + 10, cy + 9), new PointF(cx - 5, cy + 9), new PointF(cx - 5, cy - 10) });
                        break;
                    case 4:
                        g.DrawPolygon(p, new PointF[] { new PointF(cx, cy - 10), new PointF(cx + 9, cy), new PointF(cx, cy + 10), new PointF(cx - 9, cy) });
                        g.DrawLine(p, cx - 4, cy, cx + 4, cy);
                        break;
                    case 12:
                        g.DrawArc(p, cx - 8, cy - 11, 16, 16, 20, 140);
                        g.DrawEllipse(p, cx - 3, cy + 3, 6, 6);
                        break;
                    case 13:
                        g.DrawEllipse(p, cx - 8, cy - 3, 16, 14);
                        g.DrawPolygon(p, new PointF[] { new PointF(cx, cy - 11), new PointF(cx + 5, cy - 6), new PointF(cx, cy - 2), new PointF(cx - 5, cy - 6) });
                        break;
                    case 16:
                    case 17:
                        g.DrawRectangle(p, cx - 9, cy - 8, 18, 16);
                        g.DrawLine(p, cx, cy - 8, cx, cy + 8);
                        g.DrawLine(p, cx - 6, cy - 3, cx - 2, cy - 3);
                        g.DrawLine(p, cx + 2, cy - 3, cx + 6, cy - 3);
                        g.DrawLine(p, cx - 6, cy + 1, cx - 2, cy + 1);
                        break;
                    case 18:
                        g.DrawArc(p, cx - 10, cy - 8, 16, 16, -60, 120);
                        g.DrawArc(p, cx - 4, cy - 10, 16, 16, -60, 120);
                        break;
                    case 19:
                        g.DrawLines(p, new PointF[] { new PointF(cx, cy - 10), new PointF(cx + 8, cy - 6), new PointF(cx + 7, cy + 4), new PointF(cx, cy + 11), new PointF(cx - 7, cy + 4), new PointF(cx - 8, cy - 6), new PointF(cx, cy - 10) });
                        g.DrawLine(p, cx, cy - 6, cx, cy + 6);
                        break;
                    case 20:
                        g.DrawLine(p, cx - 9, cy + 9, cx + 8, cy - 8);
                        g.DrawLines(p, new PointF[] { new PointF(cx + 2, cy - 8), new PointF(cx + 8, cy - 8), new PointF(cx + 8, cy - 2) });
                        g.DrawLine(p, cx - 9, cy + 2, cx - 3, cy + 9);
                        break;
                    case 21:
                        g.DrawLine(p, cx - 8, cy + 8, cx + 8, cy - 8);
                        g.DrawLine(p, cx - 4, cy + 1, cx + 1, cy + 6);
                        g.DrawLine(p, cx - 8, cy + 8, cx - 10, cy + 10);
                        break;
                    case 22:
                        g.DrawArc(p, cx - 10, cy - 10, 18, 20, -70, 140);
                        g.DrawLine(p, cx + 1, cy - 9, cx + 1, cy + 9);
                        g.DrawLine(p, cx - 8, cy, cx + 7, cy);
                        break;
                    case 23:
                        g.DrawLine(p, cx - 8, cy + 9, cx + 4, cy - 4);
                        g.DrawEllipse(p, cx + 1, cy - 11, 8, 8);
                        break;
                    case 24:
                        g.DrawRectangle(p, cx - 8, cy - 6, 16, 13);
                        g.DrawLine(p, cx - 4, cy - 10, cx - 4, cy - 6);
                        g.DrawLine(p, cx, cy - 11, cx, cy - 6);
                        g.DrawLine(p, cx + 4, cy - 10, cx + 4, cy - 6);
                        break;
                    case 36:
                        g.DrawLine(p, cx - 8, cy + 9, cx + 6, cy - 7);
                        g.DrawPolygon(p, new PointF[] { new PointF(cx + 2, cy - 9), new PointF(cx + 10, cy - 3), new PointF(cx + 5, cy + 1), new PointF(cx, cy - 3) });
                        break;
                    case 37:
                        g.DrawLine(p, cx - 10, cy - 2, cx + 9, cy - 5);
                        g.DrawLine(p, cx - 4, cy - 2, cx - 1, cy + 6);
                        g.DrawLine(p, cx - 6, cy + 2, cx + 1, cy + 2);
                        break;
                    case 29:
                        g.DrawPolygon(p, new PointF[] { new PointF(cx + 1, cy - 11), new PointF(cx - 6, cy + 1), new PointF(cx, cy + 1), new PointF(cx - 3, cy + 11), new PointF(cx + 7, cy - 3), new PointF(cx + 1, cy - 3) });
                        break;
                    case 30:
                    case 31:
                        g.DrawLine(p, cx - 4, cy - 10, cx + 4, cy - 10);
                        g.DrawLines(p, new PointF[] { new PointF(cx - 2, cy - 10), new PointF(cx - 2, cy - 4), new PointF(cx - 8, cy + 6), new PointF(cx - 6, cy + 10), new PointF(cx + 6, cy + 10), new PointF(cx + 8, cy + 6), new PointF(cx + 2, cy - 4), new PointF(cx + 2, cy - 10) });
                        g.DrawLine(p, cx - 5, cy + 5, cx + 5, cy + 5);
                        break;
                    case 32:
                        g.DrawRectangle(p, cx - 8, cy - 9, 16, 18);
                        g.DrawLine(p, cx - 5, cy - 4, cx + 5, cy - 4);
                        g.DrawLine(p, cx - 5, cy, cx + 5, cy);
                        g.DrawLine(p, cx - 5, cy + 4, cx + 3, cy + 4);
                        break;
                    case 10:
                        g.DrawRectangle(p, cx - 9, cy - 4, 18, 12);
                        g.DrawLine(p, cx - 10, cy - 4, cx + 10, cy - 4);
                        g.DrawLine(p, cx - 5, cy - 4, cx - 5, cy - 9);
                        g.DrawLine(p, cx + 5, cy - 4, cx + 5, cy - 9);
                        break;
                    case 25:
                        g.DrawPolygon(p, new PointF[] { new PointF(cx, cy - 11), new PointF(cx + 9, cy - 2), new PointF(cx + 5, cy + 10), new PointF(cx - 5, cy + 10), new PointF(cx - 9, cy - 2) });
                        break;
                    case 26:
                    case 27:
                    case 28:
                    case -4:
                        g.DrawPolygon(p, new PointF[] { new PointF(cx, cy - 10), new PointF(cx + 9, cy - 3), new PointF(cx, cy + 11), new PointF(cx - 9, cy - 3) });
                        g.DrawLine(p, cx - 9, cy - 3, cx + 9, cy - 3);
                        break;
                    case 5:
                        g.DrawEllipse(p, cx - 9, cy - 9, 18, 18);
                        g.DrawLine(p, cx, cy - 6, cx, cy + 6);
                        g.DrawLine(p, cx - 5, cy, cx + 5, cy);
                        break;
                    case 11:
                        g.DrawArc(p, cx - 5, cy - 11, 10, 10, 180, 180);
                        g.DrawRectangle(p, cx - 9, cy - 4, 18, 14);
                        break;
                    case 33:
                        g.DrawEllipse(p, cx - 10, cy - 4, 9, 9);
                        g.DrawLine(p, cx - 1, cy + 1, cx + 10, cy + 1);
                        g.DrawLine(p, cx + 6, cy + 1, cx + 6, cy + 6);
                        break;
                    case 34:
                        g.DrawPolygon(p, new PointF[] { new PointF(cx, cy - 10), new PointF(cx + 8, cy + 2), new PointF(cx, cy + 10), new PointF(cx - 8, cy + 2) });
                        break;
                    case 38:
                        g.DrawLines(p, new PointF[] { new PointF(cx - 10, cy + 3), new PointF(cx + 10, cy + 3), new PointF(cx + 6, cy + 9), new PointF(cx - 6, cy + 9), new PointF(cx - 10, cy + 3) });
                        g.DrawLine(p, cx, cy - 10, cx, cy + 3);
                        g.DrawPolygon(p, new PointF[] { new PointF(cx + 1, cy - 9), new PointF(cx + 8, cy - 1), new PointF(cx + 1, cy - 1) });
                        break;
                    default:
                        g.DrawEllipse(p, cx - 8, cy - 8, 16, 16);
                        g.DrawLine(p, cx - 4, cy, cx + 4, cy);
                        break;
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(UiTheme.DpiScale, UiTheme.DpiScale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.BgColor);
            int lw = LW, lh = LH;

            if (items.Count == 0)
            {
                using (Font f = UiTheme.UiPx(10f))
                using (SolidBrush b = new SolidBrush(UiTheme.ColDim))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(Loc.T("没有匹配的装备", "No matching items"), f, b, new RectangleF(0, 0, lw, lh), sf);
                }
                return;
            }

            int first = Math.Max(0, scroll / ItemH);
            int last = Math.Min(items.Count - 1, (scroll + lh) / ItemH + 1);

            using (Font fName = UiTheme.UiPx(11.5f, FontStyle.Bold))
            using (Font fMeta = UiTheme.UiPx(8.8f))
            using (Font fStats = UiTheme.UiPx(9.3f))
            using (Font fExtra = UiTheme.UiPx(8.3f))
            using (Font fBadge = UiTheme.UiPx(8f))
            using (StringFormat sfL = new StringFormat())
            using (StringFormat sfC = new StringFormat())
            using (StringFormat sfR = new StringFormat())
            {
                sfL.Alignment = StringAlignment.Near;
                sfL.LineAlignment = StringAlignment.Center;
                sfL.Trimming = StringTrimming.EllipsisCharacter;
                sfL.FormatFlags = StringFormatFlags.NoWrap;
                sfC.Alignment = StringAlignment.Center;
                sfC.LineAlignment = StringAlignment.Center;
                sfR.Alignment = StringAlignment.Far;
                sfR.LineAlignment = StringAlignment.Center;

                for (int i = first; i <= last; i++)
                {
                    ItemRecord it = items[i];
                    int y = 6 + i * ItemH - scroll;
                    Rectangle card = new Rectangle(PadX, y + 4, lw - ScrollW - PadX * 2 - 2, ItemH - 8);
                    if (card.Bottom < 0 || card.Y > lh) continue;
                    bool hov = (i == hover);
                    bool sel = MultiSelect ? multiSelected.Contains(it) : (i == selected);

                    using (GraphicsPath p = UiTheme.RoundRect(new RectangleF(card.X + 0.5f, card.Y + 0.5f, card.Width - 1f, card.Height - 1f), 8f))
                    using (SolidBrush fill = new SolidBrush(sel ? UiTheme.SelectedBg : (hov ? UiTheme.CardHover : UiTheme.CardColor)))
                    using (Pen pen = new Pen(sel ? UiTheme.BorderFocus : (hov ? UiTheme.BorderHover : UiTheme.BorderColor), sel ? 1.4f : 1f))
                    {
                        g.FillPath(fill, p);
                        g.DrawPath(pen, p);
                    }

                    // 左侧品质色条
                    using (GraphicsPath sp = UiTheme.RoundRect(new RectangleF(card.X + 2, card.Y + 12, 4, card.Height - 24), 2f))
                    using (SolidBrush sb = new SolidBrush(UiTheme.RarityColor(it.Quality)))
                    {
                        g.FillPath(sb, sp);
                    }

                    // 右上角来源标签
                    string src = ItemFilter.SourceLabel(it.Source);
                    SizeF srcSz = g.MeasureString(src, fBadge);
                    int pillW = (int)srcSz.Width + 18;
                    Rectangle pill = new Rectangle(card.Right - pillW - 12, card.Y + 10, pillW, 22);
                    using (GraphicsPath pp = UiTheme.RoundRect(new RectangleF(pill.X, pill.Y, pill.Width, pill.Height), 6f))
                    using (SolidBrush pb = new SolidBrush(UiTheme.BadgeBg))
                    {
                        g.FillPath(pb, pp);
                    }
                    using (SolidBrush pt = new SolidBrush(UiTheme.BadgeText))
                    {
                        g.DrawString(src, fBadge, pt, pill, sfC);
                    }

                    bool hasGameIcon = it.IconFrame >= 0;
                    bool hasIcon = hasGameIcon || it.IconType != -999 || it.IsSetSummary;
                    if (hasIcon)
                    {
                        RectangleF ir = new RectangleF(card.X + 14, card.Y + 18, 42, 42);
                        if (hasGameIcon) DrawGameIcon(g, ir, it.IconFrame, UiTheme.RarityColor(it.Quality));
                        else DrawTypeIcon(g, ir, it.IsSetSummary ? SetIcon : it.IconType, UiTheme.RarityColor(it.Quality));
                    }
                    int textX = card.X + (hasIcon ? 68 : 18);
                    int textW = card.Right - textX - pillW - 24;

                    // 名称
                    using (SolidBrush nb = new SolidBrush(UiTheme.RarityColor(it.Quality)))
                    {
                        g.DrawString(it.Name, fName, nb, new RectangleF(textX, card.Y + 8, textW, 26), sfL);
                    }

                    // 第二行：品质 · 类型 · 等级 · 评分
                    using (SolidBrush mb = new SolidBrush(UiTheme.ColSub))
                    {
                        g.DrawString(it.MetaLine, fMeta, mb, new RectangleF(textX, card.Y + 34, textW + pillW, 18), sfL);
                    }

                    // 第三行：主要属性
                    string stats = it.StatsLine.Length > 0 ? it.StatsLine : "—";
                    using (SolidBrush sb2 = new SolidBrush(UiTheme.ColInput))
                    {
                        g.DrawString(stats, fStats, sb2, new RectangleF(textX, card.Y + 52, textW + pillW + 12, 18), sfL);
                    }

                    // 第四行：附魔 / 镶嵌 / 重铸
                    if (it.ExtraLine.Length > 0)
                    {
                        using (SolidBrush eb = new SolidBrush(UiTheme.ExtraText))
                        {
                            g.DrawString(it.ExtraLine, fExtra, eb, new RectangleF(textX, card.Y + 69, textW + pillW + 12, 16), sfL);
                        }
                    }
                }
            }

            // 滚动条
            if (MaxScroll > 0)
            {
                Rectangle track = new Rectangle(lw - ScrollW, 4, ScrollW, lh - 8);
                using (GraphicsPath tp = UiTheme.RoundRect(new RectangleF(track.X + 3, track.Y, 4, track.Height), 2f))
                using (SolidBrush tb = new SolidBrush(UiTheme.CardColor))
                {
                    g.FillPath(tb, tp);
                }
                Rectangle th = ThumbRect();
                using (GraphicsPath hp = UiTheme.RoundRect(new RectangleF(th.X, th.Y, th.Width, th.Height), 3f))
                using (SolidBrush hb = new SolidBrush(dragging || thumbHover ? UiTheme.ScrollThumbActive : UiTheme.BorderHover))
                {
                    g.FillPath(hb, hp);
                }
            }
        }
    }
}
