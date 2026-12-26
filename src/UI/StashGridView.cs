// Chronicon 工具箱 —— 共享仓库格子视图（每页 8 行 × 10 列 = 80 格）
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;

namespace ChroniconToolbox.UI
{
    internal sealed class StashGridView : Control
    {
        public const int Columns = InfiniteStash.Columns;
        public const int Rows = InfiniteStash.Rows;
        public const int PageSize = InfiniteStash.PageSize;
        private const int Cell = 50;

        private ItemRecord[] pageItems = new ItemRecord[PageSize];
        private readonly bool[] selected = new bool[PageSize];
        private int hover = -1;
        public event Action<int, bool> SelectionToggled;

        public StashGridView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.BgColor;
            Size = new Size(Columns * Cell, Rows * Cell);
        }

        public void SetPageItems(ItemRecord[] items, bool[] selectedFlags)
        {
            pageItems = new ItemRecord[PageSize];
            if (items != null)
            {
                int n = Math.Min(PageSize, items.Length);
                for (int i = 0; i < n; i++) pageItems[i] = items[i];
            }
            for (int i = 0; i < PageSize; i++)
                selected[i] = selectedFlags != null && i < selectedFlags.Length && selectedFlags[i];
            hover = -1;
            Invalidate();
        }

        private int HitTest(Point p)
        {
            p = UiTheme.ToLogical(p);
            if (p.X < 0 || p.Y < 0) return -1;
            int col = p.X / Cell;
            int row = p.Y / Cell;
            if (col < 0 || col >= Columns || row < 0 || row >= Rows) return -1;
            return row * Columns + col;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h >= 0 && pageItems[h] == null) h = -1;
            if (h != hover)
            {
                hover = h;
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != -1)
            {
                hover = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int idx = HitTest(e.Location);
            if (idx < 0 || pageItems[idx] == null) return;
            selected[idx] = !selected[idx];
            Invalidate();
            Action<int, bool> h = SelectionToggled;
            if (h != null) h(idx, selected[idx]);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(UiTheme.DpiScale, UiTheme.DpiScale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.BgColor);

            for (int i = 0; i < PageSize; i++)
            {
                int col = i % Columns;
                int row = i / Columns;
                RectangleF r = new RectangleF(col * Cell + 1f, row * Cell + 1f, Cell - 2f, Cell - 2f);
                ItemRecord it = pageItems[i];
                bool isSel = selected[i];
                bool isHover = (i == hover);
                Color fill = it == null ? UiTheme.SlotEmptyBg
                    : (isSel ? UiTheme.SelectedBg : (isHover ? UiTheme.CardHover : UiTheme.SlotBg));
                Color border = isSel ? UiTheme.BorderFocus : (isHover ? UiTheme.BorderHover : UiTheme.SlotBorder);
                using (GraphicsPath p = UiTheme.RoundRect(r, 6f))
                using (SolidBrush b = new SolidBrush(fill))
                using (Pen pen = new Pen(border, isSel ? 1.6f : 1f))
                {
                    g.FillPath(b, p);
                    g.DrawPath(pen, p);
                }
                if (it == null) continue;

                Color qc = UiTheme.RarityColor(it.Quality);
                RectangleF ir = new RectangleF(col * Cell + 9f, row * Cell + 9f, 32f, 32f);
                if (it.IconFrame >= 0) EquipmentList.DrawGameIcon(g, ir, it.IconFrame, qc);
                else EquipmentList.DrawTypeIcon(g, ir, it.IconType != -999 ? it.IconType : it.Type, qc);
            }
        }
    }
}
