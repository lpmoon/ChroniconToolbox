// Chronicon 工具箱 —— 角色存档页面（角色装备/背包/个人仓库 + 个人仓库解锁）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.UI.Pages
{
    internal sealed class EquipmentPage : Panel
    {
        private readonly string[] sources = new string[] { "全部", "已装备", "背包", "预设背包", "无底包", "个人仓库" };

        private TextBox searchBox;
        private Label placeholderLabel;
        private Panel searchPanel;
        private FlatButton clearButton;
        private Label statusLabel;
        private Label personalLabel;
        private FlatButton unlockPersonalButton;
        private Label countLabel;
        private EquipmentList itemList;
        private List<FlatButton> filterChips = new List<FlatButton>();
        private string currentSource = "全部";
        private List<ItemRecord> allItems = new List<ItemRecord>();
        private Timer autoReloadTimer;
        private DateTime lastSaveTime = DateTime.MinValue;
        private bool hasLoadedOnce;
        private ComboBox characterCombo;
        private List<SaveReader.CharFileInfo> characterFiles = new List<SaveReader.CharFileInfo>();
        private string selectedCharacterPath;
        private bool characterSelectionInitialized;
        private bool rebuildingCharacterList;
        private int lastCharacterCount = -1;
        private bool hasClearedData;

        public EquipmentPage()
        {
            BackColor = UiTheme.BgColor;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            Label lblTitle = new Label();
            lblTitle.Text = Loc.T("角色存档", "Character Save");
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
            statusLabel.Text = Loc.T("正在读取存档 ...", "Reading saves ...");
            statusLabel.Font = UiTheme.Ui(8.5f);
            statusLabel.ForeColor = UiTheme.ColSub;
            statusLabel.BackColor = UiTheme.BgColor;
            statusLabel.AutoSize = false;
            statusLabel.Location = new Point(30, 60);
            statusLabel.Size = new Size(590, 20);
            Controls.Add(statusLabel);

            unlockPersonalButton = new FlatButton();
            unlockPersonalButton.Text = Loc.T("解锁个人仓库", "Unlock Personal Stash");
            unlockPersonalButton.Accent = true;
            unlockPersonalButton.Location = new Point(630, 54);
            unlockPersonalButton.Size = new Size(210, 30);
            unlockPersonalButton.Click += delegate { UnlockSelectedPersonal(); };
            Controls.Add(unlockPersonalButton);

            // 搜索框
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
            placeholderLabel.Text = Loc.T("搜索名称 / 类型 / 品质 / 属性 / 来源 ...", "Search name / type / rarity / stats / source ...");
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

            characterCombo = new ComboBox();
            characterCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            characterCombo.FlatStyle = FlatStyle.Flat;
            characterCombo.BackColor = UiTheme.InputColor;
            characterCombo.ForeColor = UiTheme.ColTxt;
            characterCombo.Font = UiTheme.Ui(9.5f);
            characterCombo.Location = new Point(606, 98);
            characterCombo.Width = 244;
            characterCombo.SelectedIndexChanged += delegate
            {
                if (rebuildingCharacterList) return;
                int i = characterCombo.SelectedIndex;
                if (i <= 0) selectedCharacterPath = null;
                else
                {
                    int k = i - 1;
                    if (k < characterFiles.Count) selectedCharacterPath = characterFiles[k].Path;
                }
                UpdatePersonalLabel();
                Reload(false);
            };
            Controls.Add(characterCombo);

            personalLabel = new Label();
            personalLabel.Text = "";
            personalLabel.Font = UiTheme.Ui(8.4f);
            personalLabel.ForeColor = UiTheme.ColSub;
            personalLabel.BackColor = UiTheme.BgColor;
            personalLabel.AutoSize = false;
            personalLabel.TextAlign = ContentAlignment.MiddleRight;
            personalLabel.Location = new Point(606, 126);
            personalLabel.Size = new Size(244, 18);
            Controls.Add(personalLabel);

            countLabel = new Label();
            countLabel.Text = "";
            countLabel.Font = UiTheme.Ui(8.8f);
            countLabel.ForeColor = UiTheme.ColDim;
            countLabel.BackColor = UiTheme.BgColor;
            countLabel.AutoSize = false;
            countLabel.TextAlign = ContentAlignment.MiddleRight;
            countLabel.Location = new Point(700, 144);
            countLabel.Size = new Size(138, 18);
            Controls.Add(countLabel);

            // 来源筛选
            int cx = 28;
            for (int i = 0; i < sources.Length; i++)
            {
                FlatButton b = new FlatButton();
                b.Text = ItemFilter.SourceLabel(sources[i]);
                b.Small = true;
                b.Selected = (i == 0);
                int w = Loc.English ? 20 + b.Text.Length * 7 : 40 + b.Text.Length * 12;
                b.Location = new Point(cx, 162);
                b.Size = new Size(w, 30);
                string src = sources[i];
                b.Click += delegate
                {
                    currentSource = src;
                    for (int k = 0; k < filterChips.Count; k++)
                    {
                        filterChips[k].Selected = (sources[k] == currentSource);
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
            itemList.Size = new Size(822, 458);
            itemList.ItemActivated += delegate(ItemRecord it)
            {
                using (ItemDetailForm dlg = new ItemDetailForm(it))
                {
                    dlg.ShowDialog(this);
                }
            };
            Controls.Add(itemList);

            autoReloadTimer = new Timer();
            autoReloadTimer.Interval = 2000;
            autoReloadTimer.Tick += delegate { CheckSaveChanged(); };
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
            // 放大镜图标
            using (Pen pen = new Pen(UiTheme.ColIcon, 1.6f))
            {
                g.DrawEllipse(pen, 14, 11, 12, 12);
                g.DrawLine(pen, 24, 21, 29, 26);
            }
        }

        public void StartAutoReload()
        {
            if (hasClearedData || !GameData.HasInitializedData) return;
            autoReloadTimer.Start();
        }

        public void StopAutoReload()
        {
            autoReloadTimer.Stop();
        }

        public void ResumeData()
        {
            hasClearedData = false;
        }

        private void ShowNoData(string msg)
        {
            StopAutoReload();
            allItems = new List<ItemRecord>();
            characterFiles = new List<SaveReader.CharFileInfo>();
            selectedCharacterPath = null;
            characterSelectionInitialized = false;
            hasLoadedOnce = true;
            lastSaveTime = DateTime.MinValue;
            lastCharacterCount = -1;
            personalLabel.Text = "";
            unlockPersonalButton.Enabled = false;
            rebuildingCharacterList = true;
            characterCombo.Items.Clear();
            rebuildingCharacterList = false;
            itemList.SetItems(new List<ItemRecord>());
            countLabel.Text = "";
            statusLabel.ForeColor = UiTheme.ColAmber;
            statusLabel.Text = msg;
        }

        public void ClearData()
        {
            hasClearedData = true;
            ShowNoData(Loc.T("数据已清除。请在“设置”页面点击“初始化数据”后重新读取。",
                "Data cleared. Go to Settings and click Initialize data, then reload."));
        }

        private void RefreshCharList()
        {
            List<SaveReader.CharFileInfo> files = SaveReader.ListCharacterFiles();
            bool same = files.Count == characterFiles.Count;
            if (same)
            {
                for (int i = 0; i < files.Count; i++)
                {
                    if (files[i].Path != characterFiles[i].Path || files[i].WriteTime != characterFiles[i].WriteTime)
                    {
                        same = false;
                        break;
                    }
                }
            }
            characterFiles = files;
            if (!characterSelectionInitialized && files.Count > 0)
            {
                selectedCharacterPath = files[0].Path;
                characterSelectionInitialized = true;
            }
            if (selectedCharacterPath != null && !File.Exists(selectedCharacterPath))
                selectedCharacterPath = files.Count > 0 ? files[0].Path : null;
            if (same) return;
            rebuildingCharacterList = true;
            characterCombo.Items.Clear();
            characterCombo.Items.Add(Loc.T("全部角色（" + files.Count + " 个）", "All characters (" + files.Count + ")"));
            int sel = 0;
            for (int i = 0; i < files.Count; i++)
            {
                characterCombo.Items.Add(files[i].Name + (i == 0 ? Loc.T("（最近）", " (latest)") : ""));
                if (selectedCharacterPath == files[i].Path) sel = i + 1;
            }
            if (characterCombo.Items.Count > 0) characterCombo.SelectedIndex = sel;
            rebuildingCharacterList = false;
        }

        private void CheckSaveChanged()
        {
            try
            {
                List<SaveReader.CharFileInfo> files = SaveReader.ListCharacterFiles();
                DateTime wt = files.Count > 0 ? files[0].WriteTime : DateTime.MinValue;
                if (!hasLoadedOnce || wt != lastSaveTime || files.Count != lastCharacterCount)
                {
                    RefreshCharList();
                    Reload(false);
                }
            }
            catch
            {
            }
        }

        private void UpdatePersonalLabel()
        {
            if (string.IsNullOrEmpty(selectedCharacterPath) || !File.Exists(selectedCharacterPath))
            {
                personalLabel.Text = Loc.T("个人仓库：请选择单个角色", "Personal stash: select one character");
                unlockPersonalButton.Enabled = false;
                return;
            }
            int v = StashUnlock.GetPersonalUnlocked(selectedCharacterPath);
            personalLabel.Text = Loc.T("个人仓库：", "Personal stash: ") + (v < 0 ? Loc.T("未知", "Unknown") : (v + " / " + StashUnlock.PersonalMaxSlots + Loc.T(" 格", " slots")));
            unlockPersonalButton.Enabled = true;
        }

        private void UnlockSelectedPersonal()
        {
            if (string.IsNullOrEmpty(selectedCharacterPath) || !File.Exists(selectedCharacterPath))
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = Loc.T("请先在下拉框选择要解锁的单个角色。", "Select a single character in the dropdown to unlock.");
                return;
            }
            StashUnlock.UnlockResult res = StashUnlock.UnlockPersonal(selectedCharacterPath);
            Reload(false);
            UpdatePersonalLabel();
            statusLabel.ForeColor = res.Ok ? UiTheme.ColGreen : (res.NoChange ? UiTheme.ColSub : UiTheme.ColAmber);
            statusLabel.Text = res.Message;
        }

        public void Reload(bool manual)
        {
            if (hasClearedData || !GameData.HasInitializedData)
            {
                ShowNoData(Loc.T("尚未初始化数据。请到“设置”页面点击“初始化数据”。",
                    "Data is not initialized. Go to Settings and click Initialize data."));
                return;
            }
            RefreshCharList();
            SaveLoadResult r = selectedCharacterPath == null ? SaveReader.LoadAllCharacters() : SaveReader.LoadCharacter(selectedCharacterPath);
            hasLoadedOnce = true;
            try
            {
                List<SaveReader.CharFileInfo> files = SaveReader.ListCharacterFiles();
                lastSaveTime = files.Count > 0 ? files[0].WriteTime : DateTime.MinValue;
                lastCharacterCount = files.Count;
            }
            catch
            {
            }
            UpdatePersonalLabel();
            if (r.Error.Length > 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = Loc.T("读取存档失败：", "Failed to read saves: ") + r.Error;
                if (allItems.Count == 0)
                {
                    itemList.SetItems(new List<ItemRecord>());
                    countLabel.Text = "";
                }
                return;
            }
            allItems = r.Items;
            ItemText.FillDisplay(allItems);
            bool libReady = ItemLibrary.LoadAll().Count > 0;
            statusLabel.ForeColor = libReady ? UiTheme.ColSub : UiTheme.ColAmber;
            string who = (r.CharName.StartsWith("全部角色") || r.CharName.StartsWith("All characters"))
                ? Loc.T("全部角色", "All characters") : Loc.T("角色 ", "Character ") + r.CharName;
            statusLabel.Text = string.Format(Loc.T("{0}  ·  存档更新于 {1:MM-dd HH:mm:ss}  ·  已读取 {2} 件物品{3}{4}",
                "{0}  ·  save updated {1:MM-dd HH:mm:ss}  ·  {2} items loaded{3}{4}"),
                who, r.SaveTime, allItems.Count, r.Skipped > 0 ? Loc.T("（跳过 " + r.Skipped + " 件异常）", " (" + r.Skipped + " skipped)") : "",
                libReady ? Loc.T("  ·  双击查看详情", "  ·  double-click for details") : Loc.T("  ·  物品库未初始化，套装/词条信息不可用（请到设置初始化）", "  ·  item data not initialized; set/enchant info unavailable (initialize in Settings)"));
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string raw = searchBox.Text.Trim().ToLowerInvariant();
            string[] tokens = raw.Length == 0 ? new string[0] : raw.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<ItemRecord> filtered = new List<ItemRecord>();
            for (int i = 0; i < allItems.Count; i++)
            {
                ItemRecord it = allItems[i];
                if (currentSource != "全部" && it.Source != currentSource) continue;
                bool ok = true;
                for (int t = 0; t < tokens.Length; t++)
                {
                    if (it.SearchText.IndexOf(tokens[t], StringComparison.Ordinal) < 0)
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok) filtered.Add(it);
            }
            itemList.SetItems(filtered);
            countLabel.Text = string.Format(Loc.T("匹配 {0} / 共 {1} 件", "Matched {0} / {1}"), filtered.Count, allItems.Count);
        }
    }
}
