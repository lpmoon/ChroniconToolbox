// Chronicon 工具箱 —— 共享仓库页面（解锁 + 10 页 × 80 格展示 + 搜索/分类列表 + 多选暂存）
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
    internal sealed class StashPage : Panel
    {
        private Label sharedLabel;
        private Label pageInfoLabel;
        private Label selectedName;
        private Label selectedMeta;
        private Label selectedStats;
        private Label stateLabel;
        private FlatButton unlockSharedButton;
        private FlatButton refreshButton;
        private FlatButton moveButton;
        private FlatButton clearSelectionButton;
        private FlatButton listMoveButton;
        private FlatButton clearFilterButton;
        private StashGridView grid;
        private Panel searchPanel;
        private TextBox searchBox;
        private Label placeholderLabel;
        private FlatButton clearSearchButton;
        private EquipmentList itemList;
        private readonly List<FlatButton> pageButtons = new List<FlatButton>();
        private readonly List<FlatButton> filterChips = new List<FlatButton>();
        private readonly ItemRecord[] sharedRecords = new ItemRecord[InfiniteStash.TotalSlots];
        private readonly List<ItemRecord> allRecords = new List<ItemRecord>();
        private readonly HashSet<int> selectedSlots = new HashSet<int>();
        private string currentGroup = "全部";
        private string sharedError = "";
        private int currentPage;
        private int lastSelectedSlot = -1;
        private bool filterMode;

        public StashPage()
        {
            BackColor = UiTheme.BgColor;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            Label lblTitle = new Label();
            lblTitle.Text = Loc.T("共享仓库", "Shared Stash");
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

            sharedLabel = new Label();
            sharedLabel.AutoSize = false;
            sharedLabel.BackColor = UiTheme.BgColor;
            sharedLabel.ForeColor = UiTheme.ColSub;
            sharedLabel.Font = UiTheme.Ui(9f);
            sharedLabel.Location = new Point(30, 62);
            sharedLabel.Size = new Size(520, 22);
            Controls.Add(sharedLabel);

            unlockSharedButton = new FlatButton();
            unlockSharedButton.Text = Loc.T("解锁共享仓库", "Unlock Shared Stash");
            unlockSharedButton.Accent = true;
            unlockSharedButton.Location = new Point(560, 54);
            unlockSharedButton.Size = new Size(170, 34);
            unlockSharedButton.Click += delegate { Apply(StashUnlock.UnlockShared()); };
            Controls.Add(unlockSharedButton);

            refreshButton = new FlatButton();
            refreshButton.Text = Loc.T("刷新", "Refresh");
            refreshButton.Location = new Point(740, 54);
            refreshButton.Size = new Size(100, 34);
            refreshButton.Click += delegate { RefreshState(); };
            Controls.Add(refreshButton);

            searchPanel = new Panel();
            searchPanel.BackColor = UiTheme.BgColor;
            searchPanel.Location = new Point(28, 92);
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
            searchBox.TextChanged += delegate
            {
                placeholderLabel.Visible = searchBox.Text.Length == 0 && !searchBox.Focused;
                UpdateFilterMode();
            };
            searchBox.GotFocus += delegate { placeholderLabel.Visible = false; searchPanel.Invalidate(); };
            searchBox.LostFocus += delegate { placeholderLabel.Visible = searchBox.Text.Length == 0; searchPanel.Invalidate(); };
            searchBox.KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Escape) { searchBox.Text = ""; ke.SuppressKeyPress = true; }
            };
            searchPanel.Controls.Add(searchBox);

            placeholderLabel = new Label();
            placeholderLabel.Text = Loc.T("搜索共享仓库物品（名称 / 类型 / 品质 / 等级 / 描述 ...）", "Search shared stash items (name / type / rarity / level / description ...)");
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

            clearSearchButton = new FlatButton();
            clearSearchButton.Text = "×";
            clearSearchButton.Font = UiTheme.Ui(12f, FontStyle.Bold);
            clearSearchButton.Small = true;
            clearSearchButton.Location = new Point(530, 5);
            clearSearchButton.Size = new Size(30, 30);
            clearSearchButton.Click += delegate { searchBox.Text = ""; searchBox.Focus(); };
            searchPanel.Controls.Add(clearSearchButton);

            int cx = 28;
            for (int i = 0; i < ItemFilter.Groups.Length; i++)
            {
                FlatButton b = new FlatButton();
                b.Text = ItemFilter.GroupLabel(ItemFilter.Groups[i]);
                b.Small = true;
                b.Selected = (i == 0);
                int w = Loc.English ? 20 + b.Text.Length * 7 : 44 + b.Text.Length * 12;
                b.Location = new Point(cx, 140);
                b.Size = new Size(w, 30);
                string grp = ItemFilter.Groups[i];
                b.Click += delegate
                {
                    currentGroup = grp;
                    for (int k = 0; k < filterChips.Count; k++)
                    {
                        filterChips[k].Selected = (ItemFilter.Groups[k] == currentGroup);
                        filterChips[k].Invalidate();
                    }
                    UpdateFilterMode();
                };
                filterChips.Add(b);
                Controls.Add(b);
                cx += w + 8;
            }

            for (int i = 0; i < InfiniteStash.PageCount; i++)
            {
                FlatButton b = new FlatButton();
                b.Text = Loc.T("第" + (i + 1) + "页", "Page " + (i + 1));
                b.Small = true;
                b.Location = new Point(28 + i * 70, 176);
                b.Size = new Size(66, 28);
                int page = i;
                b.Click += delegate
                {
                    currentPage = page;
                    ShowPage();
                };
                pageButtons.Add(b);
                Controls.Add(b);
            }

            grid = new StashGridView();
            grid.Location = new Point(26, 208);
            grid.Size = new Size(StashGridView.Columns * 50, StashGridView.Rows * 50);
            grid.SelectionToggled += delegate(int local, bool isSelected) { OnGridSelection(local, isSelected); };
            Controls.Add(grid);

            pageInfoLabel = new Label();
            pageInfoLabel.AutoSize = false;
            pageInfoLabel.BackColor = UiTheme.BgColor;
            pageInfoLabel.ForeColor = UiTheme.ColSub;
            pageInfoLabel.Font = UiTheme.Ui(8.8f);
            pageInfoLabel.Location = new Point(540, 176);
            pageInfoLabel.Size = new Size(300, 22);
            Controls.Add(pageInfoLabel);

            selectedName = new Label();
            selectedName.AutoSize = false;
            selectedName.BackColor = UiTheme.BgColor;
            selectedName.ForeColor = UiTheme.ColTxt;
            selectedName.Font = UiTheme.Ui(11.5f, FontStyle.Bold);
            selectedName.Location = new Point(540, 204);
            selectedName.Size = new Size(300, 26);
            Controls.Add(selectedName);

            selectedMeta = new Label();
            selectedMeta.AutoSize = false;
            selectedMeta.BackColor = UiTheme.BgColor;
            selectedMeta.ForeColor = UiTheme.ColSub;
            selectedMeta.Font = UiTheme.Ui(8.8f);
            selectedMeta.Location = new Point(540, 234);
            selectedMeta.Size = new Size(300, 60);
            Controls.Add(selectedMeta);

            selectedStats = new Label();
            selectedStats.AutoSize = false;
            selectedStats.BackColor = UiTheme.BgColor;
            selectedStats.ForeColor = UiTheme.ColInput;
            selectedStats.Font = UiTheme.Ui(8.8f);
            selectedStats.Location = new Point(540, 298);
            selectedStats.Size = new Size(300, 70);
            Controls.Add(selectedStats);

            moveButton = new FlatButton();
            moveButton.Text = Loc.T("暂存选中（0 件）到无限仓库", "Store selected (0) to Infinite Stash");
            moveButton.Accent = true;
            moveButton.Location = new Point(540, 376);
            moveButton.Size = new Size(300, 38);
            moveButton.Click += delegate { MoveSelected(); };
            Controls.Add(moveButton);

            clearSelectionButton = new FlatButton();
            clearSelectionButton.Text = Loc.T("清空选择", "Clear selection");
            clearSelectionButton.Location = new Point(540, 422);
            clearSelectionButton.Size = new Size(120, 32);
            clearSelectionButton.Click += delegate { ClearSelection(); };
            Controls.Add(clearSelectionButton);

            Label lblHint = new Label();
            lblHint.AutoSize = false;
            lblHint.BackColor = UiTheme.BgColor;
            lblHint.ForeColor = UiTheme.ColDim;
            lblHint.Font = UiTheme.Ui(8.4f);
            lblHint.Location = new Point(540, 464);
            lblHint.Size = new Size(300, 120);
            lblHint.Text = Loc.T(
                "点击格子可多选（再点一次取消），支持跨页选择。\r\n"
                + "上方搜索框或分类按钮启用筛选时，物品会改为列表展示；清空搜索并选「全部」即可回到分页格子模式。\r\n"
                + "暂存到无限仓库会修改 player.stash，请先完全退出游戏；修改前会备份为 player.stash.infinitebak。",
                "Click cells to multi-select (click again to deselect); selection spans pages.\r\n"
                + "When search or a category filter is active, items are shown as a list; clear search and pick All to return to pages.\r\n"
                + "Storing to Infinite Stash modifies player.stash: exit the game first; a backup is saved as player.stash.infinitebak.");
            Controls.Add(lblHint);

            itemList = new EquipmentList();
            itemList.Location = new Point(22, 208);
            itemList.Size = new Size(822, 400);
            itemList.MultiSelect = true;
            itemList.Visible = false;
            itemList.ItemActivated += delegate(ItemRecord it)
            {
                using (ItemDetailForm dlg = new ItemDetailForm(it))
                {
                    dlg.ShowDialog(this);
                }
            };
            itemList.MultiSelectionChanged += delegate { UpdateSelectionPanel(); };
            Controls.Add(itemList);

            listMoveButton = new FlatButton();
            listMoveButton.Text = Loc.T("暂存选中（0 件）到无限仓库", "Store selected (0) to Infinite Stash");
            listMoveButton.Accent = true;
            listMoveButton.Location = new Point(30, 616);
            listMoveButton.Size = new Size(260, 36);
            listMoveButton.Visible = false;
            listMoveButton.Click += delegate { MoveSelected(); };
            Controls.Add(listMoveButton);

            clearFilterButton = new FlatButton();
            clearFilterButton.Text = Loc.T("退出筛选", "Exit filter");
            clearFilterButton.Location = new Point(300, 616);
            clearFilterButton.Size = new Size(120, 36);
            clearFilterButton.Visible = false;
            clearFilterButton.Click += delegate { ClearFilters(); };
            Controls.Add(clearFilterButton);

            stateLabel = new Label();
            stateLabel.AutoSize = false;
            stateLabel.BackColor = UiTheme.BgColor;
            stateLabel.ForeColor = UiTheme.ColSub;
            stateLabel.Font = UiTheme.Ui(8.4f);
            stateLabel.Location = new Point(30, 654);
            stateLabel.Size = new Size(800, 24);
            Controls.Add(stateLabel);

            RefreshState();
        }

        public void RefreshState()
        {
            UpdateUnlockLabels();
            ReloadSharedGrid();
            if (sharedError.Length > 0)
            {
                SetMessage(sharedError, UiTheme.ColAmber);
            }
            else if (InfiniteStash.IsGameRunning())
            {
                SetMessage(Loc.T("游戏运行中：可浏览/搜索/多选共享仓库；暂存到无限仓库需先完全退出游戏。",
                    "Game is running: you can browse/search/multi-select shared stash; exit the game to store items to Infinite Stash."), UiTheme.ColSub);
            }
            else
            {
                SetMessage(Loc.T("游戏未运行：点击格子或列表可多选，再点「暂存选中到无限仓库」。",
                    "Game is not running: click cells or the list to multi-select, then click Store selected to Infinite Stash."), UiTheme.ColSub);
            }
        }

        private void SetMessage(string text, Color color)
        {
            stateLabel.ForeColor = color;
            stateLabel.Text = text;
        }

        private void UpdateUnlockLabels()
        {
            int shared = StashUnlock.GetSharedUnlocked();
            sharedLabel.Text = Loc.T("共享仓库：", "Shared Stash: ") + (shared < 0 ? Loc.T("未找到 player.stash", "player.stash not found")
                : (shared + " / " + StashUnlock.SharedMaxSlots + Loc.T(" 格", " slots")))
                + (InfiniteStash.IsGameRunning() ? Loc.T("  ·  游戏运行中（暂存需退出游戏）", "  ·  game running (exit to store)") : Loc.T("  ·  游戏未运行", "  ·  game not running"));
        }

        private void ReloadSharedGrid()
        {
            for (int i = 0; i < sharedRecords.Length; i++) sharedRecords[i] = null;
            allRecords.Clear();
            string err;
            List<InfiniteStash.SharedItem> items = InfiniteStash.ReadSharedItems(out err);
            sharedError = err;
            for (int i = 0; i < items.Count; i++)
            {
                InfiniteStash.SharedItem si = items[i];
                if (si.SlotIndex < 0 || si.SlotIndex >= sharedRecords.Length) continue;
                ItemRecord rec = BuildRecord(si);
                sharedRecords[si.SlotIndex] = rec;
                allRecords.Add(rec);
            }
            List<int> drop = new List<int>();
            foreach (int slot in selectedSlots)
            {
                if (slot < 0 || slot >= sharedRecords.Length || sharedRecords[slot] == null) drop.Add(slot);
            }
            for (int i = 0; i < drop.Count; i++) selectedSlots.Remove(drop[i]);
            if (lastSelectedSlot >= 0 && !selectedSlots.Contains(lastSelectedSlot)) lastSelectedSlot = -1;
            if (filterMode) ApplyListFilter();
            else ShowPage();
        }

        private static ItemRecord BuildRecord(InfiniteStash.SharedItem si)
        {
            ItemRecord rec;
            try
            {
                rec = SaveReader.BuildRecordFromHex(si.ItemHex, Loc.T("共享仓库", "Shared Stash"), "");
                ItemText.FillDisplay(rec);
            }
            catch
            {
                rec = new ItemRecord();
                rec.Name = Loc.T("未知物品 #", "Unknown item #") + (si.SlotIndex + 1);
                rec.Source = Loc.T("共享仓库", "Shared Stash");
                rec.Type = -999;
                rec.IconType = -999;
                rec.IconFrame = -1;
                rec.TypeName = Loc.T("未知", "Unknown");
                rec.RarityName = Loc.T("未知", "Unknown");
                rec.MetaLine = Loc.T("无法解析物品数据", "Item data could not be parsed");
                rec.StatsLine = "";
                rec.ExtraLine = "";
            }
            rec.StashSlotIndex = si.SlotIndex;
            string slotInfo = string.Format(Loc.T("第 {0} 页 · 槽位 #{1}", "Page {0} · Slot #{1}"), si.SlotIndex / InfiniteStash.PageSize + 1,
                si.SlotIndex % InfiniteStash.PageSize + 1);
            rec.ExtraLine = slotInfo + (rec.ExtraLine.Length > 0 ? "  ·  " + rec.ExtraLine : "");
            return rec;
        }

        private void ShowPage()
        {
            if (currentPage < 0) currentPage = 0;
            if (currentPage >= InfiniteStash.PageCount) currentPage = InfiniteStash.PageCount - 1;
            int start = currentPage * InfiniteStash.PageSize;
            ItemRecord[] local = new ItemRecord[InfiniteStash.PageSize];
            bool[] flags = new bool[InfiniteStash.PageSize];
            int used = 0;
            for (int i = 0; i < InfiniteStash.PageSize; i++)
            {
                int slot = start + i;
                ItemRecord rec = sharedRecords[slot];
                local[i] = rec;
                if (rec != null)
                {
                    used++;
                    if (selectedSlots.Contains(slot)) flags[i] = true;
                }
            }
            grid.SetPageItems(local, flags);
            for (int i = 0; i < pageButtons.Count; i++)
            {
                pageButtons[i].Selected = (i == currentPage);
                pageButtons[i].Invalidate();
            }
            pageInfoLabel.Text = string.Format(Loc.T("第 {0} / {1} 页  ·  已用 {2} / {3} 格  ·  已选 {4} 件",
                "Page {0} / {1}  ·  Used {2} / {3}  ·  Selected {4}"),
                currentPage + 1, InfiniteStash.PageCount, used, InfiniteStash.PageSize, selectedSlots.Count);
            UpdateSelectionPanel();
        }

        private void OnGridSelection(int local, bool isSelected)
        {
            int slot = currentPage * InfiniteStash.PageSize + local;
            if (slot < 0 || slot >= sharedRecords.Length || sharedRecords[slot] == null) return;
            if (isSelected)
            {
                selectedSlots.Add(slot);
                lastSelectedSlot = slot;
            }
            else
            {
                selectedSlots.Remove(slot);
                if (lastSelectedSlot == slot) lastSelectedSlot = -1;
            }
            pageInfoLabel.Text = string.Format(Loc.T("第 {0} / {1} 页  ·  已用 {2} / {3} 格  ·  已选 {4} 件",
                "Page {0} / {1}  ·  Used {2} / {3}  ·  Selected {4}"),
                currentPage + 1, InfiniteStash.PageCount, CountOnPage(), InfiniteStash.PageSize, selectedSlots.Count);
            UpdateSelectionPanel();
        }

        private int CountOnPage()
        {
            int start = currentPage * InfiniteStash.PageSize;
            int used = 0;
            for (int i = 0; i < InfiniteStash.PageSize; i++)
            {
                int slot = start + i;
                if (slot < sharedRecords.Length && sharedRecords[slot] != null) used++;
            }
            return used;
        }

        private void UpdateSelectionPanel()
        {
            int count = filterMode ? itemList.SelectedItems.Count : selectedSlots.Count;
            string label = string.Format(Loc.T("暂存选中（{0} 件）到无限仓库", "Store selected ({0}) to Infinite Stash"), count);
            moveButton.Text = label;
            listMoveButton.Text = label;
            moveButton.Enabled = count > 0;
            listMoveButton.Enabled = count > 0;
            if (filterMode) return;

            int displaySlot = lastSelectedSlot;
            if (displaySlot < 0 || !selectedSlots.Contains(displaySlot))
            {
                displaySlot = -1;
                foreach (int s in selectedSlots)
                {
                    if (displaySlot < 0 || s < displaySlot) displaySlot = s;
                }
            }
            ItemRecord rec = (displaySlot >= 0 && displaySlot < sharedRecords.Length) ? sharedRecords[displaySlot] : null;
            if (rec == null)
            {
                selectedName.Text = Loc.T("未选择物品", "No item selected");
                selectedName.ForeColor = UiTheme.ColSub;
                selectedMeta.Text = Loc.T("点击左侧格子选中物品（可多选），再点「暂存选中到无限仓库」。", "Click cells on the left to select items (multi-select), then click Store selected to Infinite Stash.");
                selectedStats.Text = "";
                return;
            }
            selectedName.Text = count > 1 ? (rec.Name + Loc.T(" 等 " + count + " 件", " and " + (count - 1) + " more")) : rec.Name;
            selectedName.ForeColor = UiTheme.RarityColor(rec.Quality);
            selectedMeta.Text = rec.MetaLine + (rec.ExtraLine.Length > 0 ? "\r\n" + rec.ExtraLine : "");
            selectedStats.Text = rec.StatsLine;
        }

        private void ClearSelection()
        {
            selectedSlots.Clear();
            lastSelectedSlot = -1;
            itemList.ClearSelection();
            if (filterMode) UpdateSelectionPanel();
            else ShowPage();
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

        private void UpdateFilterMode()
        {
            bool active = searchBox.Text.Trim().Length > 0 || currentGroup != "全部";
            if (active != filterMode)
            {
                filterMode = active;
                grid.Visible = !active;
                pageInfoLabel.Visible = !active;
                selectedName.Visible = !active;
                selectedMeta.Visible = !active;
                selectedStats.Visible = !active;
                moveButton.Visible = !active;
                clearSelectionButton.Visible = !active;
                for (int i = 0; i < pageButtons.Count; i++) pageButtons[i].Visible = !active;
                itemList.Visible = active;
                listMoveButton.Visible = active;
                clearFilterButton.Visible = active;
                selectedSlots.Clear();
                lastSelectedSlot = -1;
                itemList.ClearSelection();
                if (!active)
                {
                    itemList.SetItems(new List<ItemRecord>());
                    ShowPage();
                    SetMessage(Loc.T("已退出筛选，回到分页格子模式。", "Filter exited; back to paged grid mode."), UiTheme.ColSub);
                    return;
                }
            }
            if (filterMode)
            {
                ApplyListFilter();
                SetMessage(Loc.T("筛选结果：", "Filtered: ") + itemListCountText() + Loc.T(" · 点击列表可多选，再点下方按钮暂存到无限仓库。",
                    " · click items to multi-select, then use the button below to store them to Infinite Stash."), UiTheme.ColSub);
            }
            else
            {
                ShowPage();
            }
        }

        private string itemListCountText()
        {
            int n = 0;
            string[] tokens = ItemFilter.SplitTokens(searchBox.Text);
            for (int i = 0; i < allRecords.Count; i++)
            {
                if (ItemFilter.Matches(allRecords[i], currentGroup, tokens)) n++;
            }
            return n + Loc.T(" 件", " items");
        }

        private void ApplyListFilter()
        {
            string[] tokens = ItemFilter.SplitTokens(searchBox.Text);
            List<ItemRecord> filtered = new List<ItemRecord>();
            for (int i = 0; i < allRecords.Count; i++)
            {
                if (ItemFilter.Matches(allRecords[i], currentGroup, tokens)) filtered.Add(allRecords[i]);
            }
            itemList.SetItems(filtered);
            UpdateSelectionPanel();
        }

        private void ClearFilters()
        {
            currentGroup = "全部";
            for (int i = 0; i < filterChips.Count; i++)
            {
                filterChips[i].Selected = (ItemFilter.Groups[i] == "全部");
                filterChips[i].Invalidate();
            }
            searchBox.Text = "";
            UpdateFilterMode();
        }

        private void MoveSelected()
        {
            List<int> slots = new List<int>();
            if (filterMode)
            {
                List<ItemRecord> selected = itemList.SelectedItems;
                for (int i = 0; i < selected.Count; i++)
                {
                    if (selected[i].StashSlotIndex >= 0) slots.Add(selected[i].StashSlotIndex);
                }
            }
            else
            {
                foreach (int s in selectedSlots) slots.Add(s);
            }
            if (slots.Count == 0)
            {
                SetMessage(Loc.T("请先点击物品选中（可多选）。", "Select items first (multi-select supported)."), UiTheme.ColAmber);
                return;
            }
            InfiniteStash.Result r = InfiniteStash.MoveSharedSlotsToInfinite(slots);
            if (r.Ok)
            {
                selectedSlots.Clear();
                lastSelectedSlot = -1;
                itemList.ClearSelection();
                ReloadSharedGrid();
                UpdateUnlockLabels();
                SetMessage(r.Message, UiTheme.ColGreen);
            }
            else
            {
                SetMessage(r.Message, UiTheme.ColAmber);
            }
        }

        private void Apply(StashUnlock.UnlockResult r)
        {
            UpdateUnlockLabels();
            ReloadSharedGrid();
            SetMessage(r.Message, r.Ok ? UiTheme.ColGreen : (r.NoChange ? UiTheme.ColSub : UiTheme.ColAmber));
        }
    }
}
