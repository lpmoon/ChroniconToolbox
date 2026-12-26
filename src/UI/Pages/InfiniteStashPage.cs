// Chronicon 工具箱 —— 无限仓库页面（本地物品暂存，展示方式类似物品图鉴）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.UI.Pages
{
    internal sealed class InfiniteStashPage : Panel
    {
        private readonly string[] groups = ItemFilter.Groups;

        private TextBox searchBox;
        private Label placeholderLabel;
        private Panel searchPanel;
        private FlatButton clearButton;
        private Label statusLabel;
        private Label countLabel;
        private Label actionLabel;
        private FlatButton returnButton;
        private EquipmentList itemList;
        private readonly List<FlatButton> filterChips = new List<FlatButton>();
        private string currentGroup = "全部";
        private List<ItemRecord> allItems = new List<ItemRecord>();
        private string loadError = "";

        public InfiniteStashPage()
        {
            BackColor = UiTheme.BgColor;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            Label lblTitle = new Label();
            lblTitle.Text = Loc.T("无限仓库", "Infinite Stash");
            lblTitle.Font = UiTheme.Ui(18f, FontStyle.Bold);
            lblTitle.ForeColor = UiTheme.ColTxt;
            lblTitle.BackColor = UiTheme.BgColor;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(28, 20);
            Controls.Add(lblTitle);

            Label lblTag = new Label();
            lblTag.Text = "Chronicon";
            lblTag.Font = UiTheme.Ui(10f);
            lblTag.ForeColor = UiTheme.ColSub;
            lblTag.BackColor = UiTheme.BgColor;
            lblTag.AutoSize = false;
            lblTag.TextAlign = ContentAlignment.MiddleRight;
            lblTag.Location = new Point(720, 28);
            lblTag.Size = new Size(118, 24);
            Controls.Add(lblTag);

            statusLabel = new Label();
            statusLabel.Text = "";
            statusLabel.Font = UiTheme.Ui(8.5f);
            statusLabel.ForeColor = UiTheme.ColSub;
            statusLabel.BackColor = UiTheme.BgColor;
            statusLabel.AutoSize = false;
            statusLabel.Location = new Point(30, 60);
            statusLabel.Size = new Size(800, 20);
            Controls.Add(statusLabel);

            searchPanel = new Panel();
            searchPanel.BackColor = UiTheme.BgColor;
            searchPanel.Location = new Point(28, 90);
            searchPanel.Size = new Size(566, 40);
            searchPanel.Paint += SearchPanelPaint;
            Controls.Add(searchPanel);

            searchBox = new TextBox();
            searchBox.BorderStyle = BorderStyle.None;
            searchBox.BackColor = UiTheme.InputColor;
            searchBox.ForeColor = UiTheme.ColTxt;
            searchBox.Font = UiTheme.Ui(10.5f);
            searchBox.Location = new Point(40, 10);
            searchBox.Width = 484;
            searchBox.TabStop = false;
            searchBox.TextChanged += delegate { placeholderLabel.Visible = searchBox.Text.Length == 0 && !searchBox.Focused; ApplyFilter(); };
            searchBox.GotFocus += delegate { placeholderLabel.Visible = false; searchPanel.Invalidate(); };
            searchBox.LostFocus += delegate { placeholderLabel.Visible = searchBox.Text.Length == 0; searchPanel.Invalidate(); };
            searchBox.KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Escape) { searchBox.Text = ""; ke.SuppressKeyPress = true; }
            };
            searchPanel.Controls.Add(searchBox);

            placeholderLabel = new Label();
            placeholderLabel.Text = Loc.T("搜索名称 / 类型 / 品质 / 等级 / 描述 ...", "Search name / type / rarity / level / description ...");
            placeholderLabel.Font = UiTheme.Ui(9.8f);
            placeholderLabel.ForeColor = UiTheme.ColDim;
            placeholderLabel.BackColor = UiTheme.InputColor;
            placeholderLabel.AutoSize = false;
            placeholderLabel.Location = new Point(40, 11);
            placeholderLabel.Size = new Size(470, 20);
            placeholderLabel.Cursor = Cursors.IBeam;
            placeholderLabel.Click += delegate { searchBox.Focus(); };
            searchPanel.Controls.Add(placeholderLabel);
            placeholderLabel.BringToFront();

            clearButton = new FlatButton();
            clearButton.Text = "×";
            clearButton.Font = UiTheme.Ui(12f, FontStyle.Bold);
            clearButton.Small = true;
            clearButton.Location = new Point(530, 5);
            clearButton.Size = new Size(30, 30);
            clearButton.Click += delegate { searchBox.Text = ""; searchBox.Focus(); };
            searchPanel.Controls.Add(clearButton);

            countLabel = new Label();
            countLabel.Text = "";
            countLabel.Font = UiTheme.Ui(8.8f);
            countLabel.ForeColor = UiTheme.ColDim;
            countLabel.BackColor = UiTheme.BgColor;
            countLabel.AutoSize = false;
            countLabel.TextAlign = ContentAlignment.MiddleRight;
            countLabel.Location = new Point(700, 140);
            countLabel.Size = new Size(138, 22);
            Controls.Add(countLabel);

            int cx = 28;
            for (int i = 0; i < groups.Length; i++)
            {
                FlatButton b = new FlatButton();
                b.Text = ItemFilter.GroupLabel(groups[i]);
                b.Small = true;
                b.Selected = (i == 0);
                int w = Loc.English ? 20 + b.Text.Length * 7 : 44 + b.Text.Length * 12;
                b.Location = new Point(cx, 162);
                b.Size = new Size(w, 30);
                string grp = groups[i];
                b.Click += delegate
                {
                    currentGroup = grp;
                    for (int k = 0; k < filterChips.Count; k++)
                    {
                        filterChips[k].Selected = (groups[k] == currentGroup);
                        filterChips[k].Invalidate();
                    }
                    ApplyFilter();
                };
                filterChips.Add(b);
                Controls.Add(b);
                cx += w + 8;
            }

            itemList = new EquipmentList();
            itemList.Location = new Point(22, 204);
            itemList.Size = new Size(822, 380);
            itemList.ItemActivated += delegate(ItemRecord it)
            {
                using (ItemDetailForm dlg = new ItemDetailForm(it))
                {
                    dlg.ShowDialog(this);
                }
            };
            itemList.SelectionChanged += delegate(ItemRecord it)
            {
                returnButton.Enabled = (it != null);
                if (it == null)
                {
                    actionLabel.ForeColor = UiTheme.ColDim;
                    actionLabel.Text = Loc.T("点击列表选中一件物品后，可点左侧按钮放回共享仓库。", "Select an item in the list, then click the button to return it to Shared Stash.");
                }
                else
                {
                    actionLabel.ForeColor = UiTheme.ColSub;
                    actionLabel.Text = Loc.T("已选中：", "Selected: ") + it.Name;
                }
            };
            Controls.Add(itemList);

            returnButton = new FlatButton();
            returnButton.Text = Loc.T("放回共享仓库（选中）", "Return to Shared Stash");
            returnButton.Accent = true;
            returnButton.Location = new Point(30, 596);
            returnButton.Size = new Size(220, 38);
            returnButton.Click += delegate { ReturnSelected(); };
            Controls.Add(returnButton);

            actionLabel = new Label();
            actionLabel.AutoSize = false;
            actionLabel.BackColor = UiTheme.BgColor;
            actionLabel.ForeColor = UiTheme.ColDim;
            actionLabel.Font = UiTheme.Ui(8.8f);
            actionLabel.Location = new Point(266, 600);
            actionLabel.Size = new Size(560, 44);
            actionLabel.Text = Loc.T("点击列表选中一件物品后，可点左侧按钮放回共享仓库。", "Select an item in the list, then click the button to return it to Shared Stash.");
            Controls.Add(actionLabel);

            RefreshState();
        }

        public void RefreshState()
        {
            string err;
            List<InfiniteStash.Entry> entries = InfiniteStash.ReadInfiniteEntries(out err);
            loadError = err;
            allItems = new List<ItemRecord>();
            for (int i = 0; i < entries.Count; i++)
            {
                InfiniteStash.Entry e = entries[i];
                ItemRecord rec;
                if (e.Record != null)
                {
                    rec = e.Record;
                    rec.Source = Loc.T("无限仓库", "Infinite Stash");
                    rec.EntryIndex = e.Index;
                    ItemText.FillDisplay(rec);
                }
                else
                {
                    rec = new ItemRecord();
                    rec.Name = Loc.T("(无法解析物品)", "(Unparseable item)");
                    rec.Source = Loc.T("无限仓库", "Infinite Stash");
                    rec.EntryIndex = e.Index;
                    rec.Type = -999;
                    rec.IconType = -999;
                    rec.IconFrame = -1;
                    rec.TypeName = Loc.T("未知", "Unknown");
                    rec.RarityName = Loc.T("未知", "Unknown");
                    rec.MetaLine = Loc.T("物品数据无法解析", "Item data could not be parsed");
                    rec.StatsLine = "";
                    rec.ExtraLine = "";
                    rec.SearchText = Loc.T("无法解析物品", "unparseable item");
                }
                allItems.Add(rec);
            }

            if (loadError.Length > 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = loadError;
            }
            else
            {
                statusLabel.ForeColor = UiTheme.ColSub;
                statusLabel.Text = string.Format(Loc.T("无限仓库：共 {0} 件物品  ·  本地文件 {1}  ·  游戏{2}",
                    "Infinite Stash: {0} items  ·  file {1}  ·  game {2}"),
                    allItems.Count, InfiniteStash.FilePath,
                    InfiniteStash.IsGameRunning() ? Loc.T("运行中（放回需先退出游戏）", "running (exit the game to return items)") : Loc.T("未运行", "not running"));
            }
            returnButton.Enabled = false;
            actionLabel.ForeColor = UiTheme.ColDim;
            actionLabel.Text = InfiniteStash.IsGameRunning()
                ? Loc.T("游戏运行中：可浏览物品；放回共享仓库需先完全退出游戏。", "Game is running: you can browse items, but exit the game to return items to Shared Stash.")
                : Loc.T("点击列表选中一件物品后，可点左侧按钮放回共享仓库（800 格中的第一个空位）。", "Select an item in the list, then click the button to return it to Shared Stash (first free slot of 800).");
            ApplyFilter();
        }

        private void SearchPanelPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(UiTheme.DpiScale, UiTheme.DpiScale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.BgColor);
            float lw = searchPanel.Width / UiTheme.DpiScale, lh = searchPanel.Height / UiTheme.DpiScale;
            RectangleF r = new RectangleF(0.5f, 0.5f, lw - 1.5f, lh - 1.5f);
            bool focused = searchBox.Focused;
            using (GraphicsPath p = UiTheme.RoundRect(r, 8f))
            using (SolidBrush b = new SolidBrush(UiTheme.InputColor))
            using (Pen pen = new Pen(focused ? UiTheme.BorderFocus : UiTheme.InputBorder, focused ? 1.4f : 1f))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            using (Pen pen = new Pen(UiTheme.ColIcon, 1.6f))
            {
                g.DrawEllipse(pen, 14, 11, 12, 12);
                g.DrawLine(pen, 24, 21, 29, 26);
            }
        }

        private void ApplyFilter()
        {
            string[] tokens = ItemFilter.SplitTokens(searchBox.Text);
            List<ItemRecord> filtered = new List<ItemRecord>();
            for (int i = 0; i < allItems.Count; i++)
            {
                ItemRecord it = allItems[i];
                if (ItemFilter.Matches(it, currentGroup, tokens)) filtered.Add(it);
            }
            itemList.SetItems(filtered);
            if (returnButton != null) returnButton.Enabled = false;
            countLabel.Text = string.Format(Loc.T("匹配 {0} / 共 {1} 件", "Matched {0} / {1}"), filtered.Count, allItems.Count);
        }

        private void ReturnSelected()
        {
            ItemRecord sel = itemList.SelectedItem;
            if (sel == null || sel.EntryIndex < 0)
            {
                actionLabel.ForeColor = UiTheme.ColAmber;
                actionLabel.Text = Loc.T("请先在列表中点击选中一件物品。", "Select an item in the list first.");
                return;
            }
            InfiniteStash.Result r = InfiniteStash.ReturnInfiniteEntryToShared(sel.EntryIndex);
            if (r.Ok)
            {
                RefreshState();
                actionLabel.ForeColor = UiTheme.ColGreen;
                actionLabel.Text = r.Message;
            }
            else
            {
                actionLabel.ForeColor = UiTheme.ColAmber;
                actionLabel.Text = r.Message;
            }
        }
    }
}
