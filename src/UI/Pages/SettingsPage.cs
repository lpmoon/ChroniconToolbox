// Chronicon 工具箱 —— 设置页面
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;
using ChroniconToolbox.UI;
using ChroniconToolbox.UI.Dialogs;

namespace ChroniconToolbox.UI.Pages
{
    internal sealed class SettingsPage : Panel
    {
        private TextBox directoryBox;
        private ComboBox localeCombo;
        private Label stateLabel;
        private FlatButton initializeButton;
        private bool building;
        public event EventHandler DataChanged;
        public event EventHandler DataCleared;

        private void FireDataChanged()
        {
            EventHandler h = DataChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        private static int CountEnchants()
        {
            try
            {
                if (!File.Exists(GameData.EnchantTablePath)) return 0;
                int n = 0;
                foreach (string line in File.ReadAllLines(GameData.EnchantTablePath, Encoding.UTF8))
                {
                    if (line.Length > 0 && line[0] != '#') n++;
                }
                return n;
            }
            catch
            {
                return 0;
            }
        }

        public SettingsPage()
        {
            BackColor = UiTheme.BgColor;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            Label lblTitle = new Label();
            lblTitle.Text = "设置";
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

            Controls.Add(MakeLabel("游戏目录", 30, 74));

            directoryBox = new TextBox();
            directoryBox.ReadOnly = true;
            directoryBox.BorderStyle = BorderStyle.FixedSingle;
            directoryBox.BackColor = Color.FromArgb(0x1d, 0x1f, 0x2d);
            directoryBox.ForeColor = UiTheme.ColTxt;
            directoryBox.Font = new Font("Microsoft YaHei UI", 9.5f);
            directoryBox.Location = new Point(30, 98);
            directoryBox.Width = 552;
            Controls.Add(directoryBox);

            FlatButton btnBrowse = new FlatButton();
            btnBrowse.Text = "浏览...";
            btnBrowse.Location = new Point(592, 96);
            btnBrowse.Size = new Size(100, 30);
            btnBrowse.Click += delegate { OnBrowse(); };
            Controls.Add(btnBrowse);

            FlatButton btnDetect = new FlatButton();
            btnDetect.Text = "自动检测";
            btnDetect.Location = new Point(700, 96);
            btnDetect.Size = new Size(112, 30);
            btnDetect.Click += delegate
            {
                string d = ToolSettings.DetectGameDirectory();
                if (d.Length == 0)
                {
                    stateLabel.ForeColor = UiTheme.ColAmber;
                    stateLabel.Text = "未能在运行中的游戏进程或 Steam 库中找到 Chronicon 目录，请手动浏览选择。";
                    return;
                }
                ToolSettings.GameDirectory = d;
                ToolSettings.Save();
                RefreshState();
                stateLabel.ForeColor = UiTheme.ColGreen;
                stateLabel.Text = "已自动检测到游戏目录：" + d;
            };
            Controls.Add(btnDetect);

            Controls.Add(MakeLabel("本地化语言", 30, 146));

            localeCombo = new ComboBox();
            localeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            localeCombo.FlatStyle = FlatStyle.Flat;
            localeCombo.BackColor = Color.FromArgb(0x1d, 0x1f, 0x2d);
            localeCombo.ForeColor = UiTheme.ColTxt;
            localeCombo.Font = new Font("Microsoft YaHei UI", 9.5f);
            localeCombo.Location = new Point(120, 144);
            localeCombo.Width = 220;
            localeCombo.SelectedIndexChanged += delegate
            {
                if (building || localeCombo.SelectedIndex < 0) return;
                string s = localeCombo.Items[localeCombo.SelectedIndex].ToString();
                int sp = s.IndexOf(" —", StringComparison.Ordinal);
                ToolSettings.LocaleName = sp > 0 ? s.Substring(0, sp) : s;
                ToolSettings.Save();
            };
            Controls.Add(localeCombo);

            FlatButton btnSave = new FlatButton();
            btnSave.Text = "保存设置";
            btnSave.Location = new Point(30, 196);
            btnSave.Size = new Size(118, 38);
            btnSave.Click += delegate
            {
                ToolSettings.Save();
                RefreshState();
                stateLabel.ForeColor = UiTheme.ColGreen;
                stateLabel.Text = "设置已保存。";
            };
            Controls.Add(btnSave);

            initializeButton = new FlatButton();
            initializeButton.Text = "初始化数据";
            initializeButton.Accent = true;
            initializeButton.Location = new Point(156, 196);
            initializeButton.Size = new Size(128, 38);
            initializeButton.Click += delegate
            {
                initializeButton.Text = "初始化中...";
                initializeButton.Enabled = false;
                Application.DoEvents();
                try
                {
                    BuildResult r = InitFlow.RunInitialization(FindForm());
                    RefreshState();
                    stateLabel.ForeColor = r.Ok ? UiTheme.ColGreen : UiTheme.ColAmber;
                    stateLabel.Text = r.Message + "\r\n" + stateLabel.Text;
                    if (r.Ok) FireDataChanged();
                }
                finally
                {
                    initializeButton.Text = "初始化数据";
                    initializeButton.Enabled = true;
                }
            };
            Controls.Add(initializeButton);

            FlatButton btnReload = new FlatButton();
            btnReload.Text = "刷新数据";
            btnReload.Location = new Point(292, 196);
            btnReload.Size = new Size(118, 38);
            btnReload.Click += delegate
            {
                if (!GameData.HasInitializedData)
                {
                    BuildResult r = InitFlow.RunInitialization(FindForm());
                    RefreshState();
                    stateLabel.ForeColor = r.Ok ? UiTheme.ColGreen : UiTheme.ColAmber;
                    stateLabel.Text = r.Message + "\r\n" + stateLabel.Text;
                    if (r.Ok) FireDataChanged();
                    return;
                }
                ItemLibrary.InvalidateCache();
                ItemMeta.ResetEnchants();
                GameData.EnsureCachedIcons();
                FireDataChanged();
                RefreshState();
                int n = ItemLibrary.LoadAll().Count;
                stateLabel.ForeColor = UiTheme.ColGreen;
                stateLabel.Text = string.Format("数据已刷新：重新读取了存档与全部物品（物品 {0} 件、附魔 {1} 条、图标 {2}）。\r\n",
                    n, CountEnchants(), GameData.HasCachedIcons ? "已缓存" : "缺失") + stateLabel.Text;
            };
            Controls.Add(btnReload);

            FlatButton clearButton = new FlatButton();
            clearButton.Text = "清除缓存";
            clearButton.Location = new Point(418, 196);
            clearButton.Size = new Size(118, 38);
            clearButton.Click += delegate
            {
                GameData.ClearCache();
                EventHandler hc = DataCleared;
                if (hc != null) hc(this, EventArgs.Empty);
                RefreshState();
                stateLabel.ForeColor = UiTheme.ColAmber;
                stateLabel.Text = "已清除缓存。“装备提取”与“物品图鉴”的数据（含已读取的存档物品与物品图标）已全部清空，需要重新点击“初始化数据”。\r\n" + stateLabel.Text;
            };
            Controls.Add(clearButton);

            stateLabel = new Label();
            stateLabel.AutoSize = false;
            stateLabel.BackColor = UiTheme.BgColor;
            stateLabel.ForeColor = UiTheme.ColSub;
            stateLabel.Font = new Font("Microsoft YaHei UI", 9f);
            stateLabel.Location = new Point(30, 250);
            stateLabel.Size = new Size(800, 96);
            Controls.Add(stateLabel);

            Label lblHelp = new Label();
            lblHelp.AutoSize = false;
            lblHelp.BackColor = UiTheme.BgColor;
            lblHelp.ForeColor = UiTheme.ColDim;
            lblHelp.Font = new Font("Microsoft YaHei UI", 8.8f);
            lblHelp.Location = new Point(30, 356);
            lblHelp.Size = new Size(800, 180);
            lblHelp.Text = "说明：\r\n"
                + "· “装备提取”与“物品图鉴”使用的物品库数据需要先从游戏目录初始化，初始化与刷新按钮统一放在这里。\r\n"
                + "· “初始化数据”：读取游戏目录下 locale\\<语言>\\items 与 enchants，重建物品名称、类型、品质、等级、固定属性、套装、\r\n"
                + "   描述、背景故事与附魔词条，并缓存到本机数据目录；游戏更新后新增的物品也会一并导入。\r\n"
                + "· “刷新数据”：重新读取存档与全部物品数据（含角色切换列表与附魔词条）并刷新两个页面；若还没有初始化过，会直接执行一次初始化。\r\n"
                + "· “清除缓存”：删除初始化数据与物品图标，并把两个页面已读取的数据（含存档物品列表）一同清空，重新初始化后才可再次查看。\r\n"
                + "· 物品图标（取自游戏 spr_itemicons）在“初始化数据”时写入本机数据目录，初始化前不显示图标。";
            Controls.Add(lblHelp);
        }

        private static Label MakeLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = new Font("Microsoft YaHei UI", 9.5f);
            l.ForeColor = UiTheme.ColSub;
            l.BackColor = UiTheme.BgColor;
            l.AutoSize = true;
            l.Location = new Point(x, y);
            return l;
        }

        private void OnBrowse()
        {
            using (FolderBrowserDialog fb = new FolderBrowserDialog())
            {
                fb.Description = "请选择 Chronicon 游戏安装目录（含 Chronicon.exe 与 data.win）";
                if (ToolSettings.IsValidGameDirectory(ToolSettings.GameDirectory)) fb.SelectedPath = ToolSettings.GameDirectory;
                if (fb.ShowDialog(FindForm()) != DialogResult.OK) return;
                ToolSettings.GameDirectory = fb.SelectedPath;
                ToolSettings.Save();
                RefreshState();
                if (!ToolSettings.IsValidGameDirectory(fb.SelectedPath))
                {
                    stateLabel.ForeColor = UiTheme.ColAmber;
                    stateLabel.Text = "所选目录中未找到 data.win 或 Chronicon.exe，请确认路径是否正确。";
                }
            }
        }

        public void RefreshState()
        {
            string dir = ToolSettings.GameDirectory;
            directoryBox.Text = dir.Length > 0 ? dir : "（未设置）";
            bool ok = ToolSettings.IsValidGameDirectory(dir);

            List<string> locs = ok ? ToolSettings.GetAvailableLocales(dir) : new List<string>();
            if (locs.Count == 0) locs.Add("CN");
            building = true;
            localeCombo.Items.Clear();
            int sel = 0;
            for (int i = 0; i < locs.Count; i++)
            {
                localeCombo.Items.Add(locs[i] + " — " + ToolSettings.GetLocaleDisplayName(locs[i]));
                if (string.Equals(locs[i], ToolSettings.LocaleName, StringComparison.OrdinalIgnoreCase)) sel = i;
            }
            localeCombo.SelectedIndex = sel;
            building = false;

            StringBuilder sb = new StringBuilder();
            if (!ok)
            {
                sb.AppendLine("游戏目录：未设置或无效");
            }
            else
            {
                sb.AppendLine("游戏目录：已找到 " + (File.Exists(Path.Combine(dir, "data.win")) ? "data.win" : "Chronicon.exe"));
                sb.Append("可用语言：");
                sb.AppendLine(string.Join("、", locs.ToArray()));
            }
            sb.AppendLine("物品库数据：" + (GameData.HasInitializedData ? "已初始化（可正常使用）" : "未初始化（图鉴使用内置数据）"));
            sb.AppendLine("物品图标：" + (GameData.HasCachedIcons ? "已缓存" : "未缓存（界面不显示图标）"));
            sb.Append("数据目录：" + ToolSettings.DataDir);
            stateLabel.Text = sb.ToString();
            stateLabel.ForeColor = UiTheme.ColSub;
        }
    }
}
