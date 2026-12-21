// Chronicon 工具箱 —— 装备提取页面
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
        private readonly string[] sources = new string[] { "全部", "已装备", "背包", "预设背包", "无底包", "个人仓库", "共享仓库" };

        private TextBox searchBox;
        private Label placeholderLabel;
        private Panel searchPanel;
        private FlatButton clearButton;
        private Label statusLabel;
        private Label countLabel;
        private EquipmentList itemList;
        private List<FlatButton> filterChips = new List<FlatButton>();
        private string currentSource = "全部";
        private List<ItemRecord> allItems = new List<ItemRecord>();
        private Timer autoReloadTimer;
        private DateTime lastSaveTime = DateTime.MinValue;        private DateTime lastStashWriteTime = DateTime.MinValue;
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
            lblTitle.Text = "装备提取";
            lblTitle.Font = new Font("Microsoft YaHei UI", 18f, FontStyle.Bold);
            lblTitle.ForeColor = UiTheme.ColTxt;
            lblTitle.BackColor = UiTheme.BgColor;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(28, 20);
            Controls.Add(lblTitle);

            Label lblTag = new Label();
            lblTag.Text = "Chronicon";
            lblTag.Font = new Font("Microsoft YaHei UI", 10f);
            lblTag.ForeColor = UiTheme.ColSub;
            lblTag.BackColor = UiTheme.BgColor;
            lblTag.AutoSize = false;
            lblTag.TextAlign = ContentAlignment.MiddleRight;
            lblTag.Location = new Point(720, 28);
            lblTag.Size = new Size(118, 24);
            Controls.Add(lblTag);

            statusLabel = new Label();
            statusLabel.Text = "正在读取存档 ...";
            statusLabel.Font = new Font("Microsoft YaHei UI", 8.5f);
            statusLabel.ForeColor = UiTheme.ColSub;
            statusLabel.BackColor = UiTheme.BgColor;
            statusLabel.AutoSize = false;
            statusLabel.Location = new Point(30, 60);
            statusLabel.Size = new Size(806, 20);
            Controls.Add(statusLabel);

            // 搜索框
            searchPanel = new Panel();
            searchPanel.BackColor = UiTheme.BgColor;
            searchPanel.Location = new Point(28, 90);
            searchPanel.Size = new Size(566, 40);
            searchPanel.Paint += SearchPanelPaint;
            Controls.Add(searchPanel);

            searchBox = new TextBox();
            searchBox.BorderStyle = BorderStyle.None;
            searchBox.BackColor = Color.FromArgb(0x1d, 0x1f, 0x2d);
            searchBox.ForeColor = UiTheme.ColTxt;
            searchBox.Font = new Font("Microsoft YaHei UI", 10.5f);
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
            placeholderLabel.Text = "搜索名称 / 类型 / 品质 / 属性 / 来源 ...";
            placeholderLabel.Font = new Font("Microsoft YaHei UI", 9.8f);
            placeholderLabel.ForeColor = UiTheme.ColDim;
            placeholderLabel.BackColor = Color.FromArgb(0x1d, 0x1f, 0x2d);
            placeholderLabel.AutoSize = false;
            placeholderLabel.Location = new Point(40, 11);
            placeholderLabel.Size = new Size(470, 20);
            placeholderLabel.Cursor = Cursors.IBeam;
            placeholderLabel.Click += delegate { searchBox.Focus(); };
            searchPanel.Controls.Add(placeholderLabel);
            placeholderLabel.BringToFront();

            clearButton = new FlatButton();
            clearButton.Text = "×";
            clearButton.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
            clearButton.Small = true;
            clearButton.Location = new Point(530, 5);
            clearButton.Size = new Size(30, 30);
            clearButton.Click += delegate { searchBox.Text = ""; searchBox.Focus(); };
            searchPanel.Controls.Add(clearButton);

            characterCombo = new ComboBox();
            characterCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            characterCombo.FlatStyle = FlatStyle.Flat;
            characterCombo.BackColor = Color.FromArgb(0x1d, 0x1f, 0x2d);
            characterCombo.ForeColor = UiTheme.ColTxt;
            characterCombo.Font = new Font("Microsoft YaHei UI", 9.5f);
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
                Reload(false);
            };
            Controls.Add(characterCombo);

            countLabel = new Label();
            countLabel.Text = "";
            countLabel.Font = new Font("Microsoft YaHei UI", 8.8f);
            countLabel.ForeColor = UiTheme.ColDim;
            countLabel.BackColor = UiTheme.BgColor;
            countLabel.AutoSize = false;
            countLabel.TextAlign = ContentAlignment.MiddleRight;
            countLabel.Location = new Point(700, 140);
            countLabel.Size = new Size(138, 22);
            Controls.Add(countLabel);

            // 来源筛选
            int cx = 28;
            for (int i = 0; i < sources.Length; i++)
            {
                FlatButton b = new FlatButton();
                b.Text = sources[i];
                b.Small = true;
                b.Selected = (i == 0);
                int w = 52 + sources[i].Length * 13;
                b.Location = new Point(cx, 162);
                b.Size = new Size(w, 30);
                string src = sources[i];
                b.Click += delegate
                {
                    currentSource = src;
                    for (int k = 0; k < filterChips.Count; k++)
                    {
                        filterChips[k].Selected = (filterChips[k].Text == currentSource);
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
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.BgColor);
            RectangleF r = new RectangleF(0.5f, 0.5f, searchPanel.Width - 1.5f, searchPanel.Height - 1.5f);
            bool focused = searchBox.Focused;
            using (GraphicsPath p = UiTheme.RoundRect(r, 8f))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(0x1d, 0x1f, 0x2d)))
            using (Pen pen = new Pen(focused ? Color.FromArgb(0x5b, 0x78, 0xff) : Color.FromArgb(0x2e, 0x33, 0x50), focused ? 1.4f : 1f))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            // 放大镜图标
            using (Pen pen = new Pen(Color.FromArgb(0x7f, 0x86, 0xa3), 1.6f))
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
            lastStashWriteTime = DateTime.MinValue;
            lastCharacterCount = -1;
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
            ShowNoData("数据已清除。请在“设置”页面点击“初始化数据”后重新读取。");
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
            characterCombo.Items.Add("全部角色（" + files.Count + " 个）");
            int sel = 0;
            for (int i = 0; i < files.Count; i++)
            {
                characterCombo.Items.Add(files[i].Name + (i == 0 ? "（最近）" : ""));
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
                string stashFile = Path.Combine(SaveReader.GetSaveDirectory(), "player.stash");
                DateTime st = File.Exists(stashFile) ? File.GetLastWriteTime(stashFile) : DateTime.MinValue;
                if (!hasLoadedOnce || wt != lastSaveTime || st != lastStashWriteTime || files.Count != lastCharacterCount)
                {
                    RefreshCharList();
                    Reload(false);
                }
            }
            catch
            {
            }
        }

        public void Reload(bool manual)
        {
            if (hasClearedData || !GameData.HasInitializedData)
            {
                ShowNoData("尚未初始化数据。请到“设置”页面点击“初始化数据”。");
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
                string stashFile = Path.Combine(SaveReader.GetSaveDirectory(), "player.stash");
                lastStashWriteTime = File.Exists(stashFile) ? File.GetLastWriteTime(stashFile) : DateTime.MinValue;
            }
            catch
            {
            }
            if (r.Error.Length > 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = "读取存档失败：" + r.Error;
                if (allItems.Count == 0)
                {
                    itemList.SetItems(new List<ItemRecord>());
                    countLabel.Text = "";
                }
                return;
            }
            allItems = r.Items;
            bool libReady = ItemLibrary.LoadAll().Count > 0;
            statusLabel.ForeColor = libReady ? UiTheme.ColSub : UiTheme.ColAmber;
            string who = r.CharName.StartsWith("全部角色") ? r.CharName : "角色 " + r.CharName;
            statusLabel.Text = string.Format("{0}  ·  存档更新于 {1:MM-dd HH:mm:ss}  ·  已读取 {2} 件物品{3}{4}",
                who, r.SaveTime, allItems.Count, r.Skipped > 0 ? "（跳过 " + r.Skipped + " 件异常）" : "",
                libReady ? "  ·  双击查看详情" : "  ·  物品库未初始化，套装/词条信息不可用（请到设置初始化）");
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
            countLabel.Text = string.Format("匹配 {0} / 共 {1} 件", filtered.Count, allItems.Count);
        }
    }
}
