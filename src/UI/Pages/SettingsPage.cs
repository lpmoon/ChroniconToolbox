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
        private ComboBox themeCombo;
        private ComboBox langCombo;
        private Label stateLabel;
        private FlatButton initializeButton;
        private bool building;
        public event EventHandler DataChanged;
        public event EventHandler DataCleared;
        public event EventHandler ThemeChanged;

        private void FireDataChanged()
        {
            EventHandler h = DataChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        private static int CountEnchants()
        {
            try
            {
                string path = Loc.English ? GameData.EnchantTablePathEn : GameData.EnchantTablePath;
                if (!File.Exists(path)) path = GameData.EnchantTablePath;
                if (!File.Exists(path)) return 0;
                int n = 0;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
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
            lblTitle.Text = Loc.T("设置", "Settings");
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

            Controls.Add(MakeLabel(Loc.T("游戏目录", "Game directory"), 30, 74));

            directoryBox = new TextBox();
            directoryBox.ReadOnly = true;
            directoryBox.BorderStyle = BorderStyle.FixedSingle;
            directoryBox.BackColor = UiTheme.InputColor;
            directoryBox.ForeColor = UiTheme.ColTxt;
            directoryBox.Font = UiTheme.Ui(9.5f);
            directoryBox.Location = new Point(30, 98);
            directoryBox.Width = 552;
            Controls.Add(directoryBox);

            FlatButton btnBrowse = new FlatButton();
            btnBrowse.Text = Loc.T("浏览...", "Browse...");
            btnBrowse.Location = new Point(592, 96);
            btnBrowse.Size = new Size(100, 30);
            btnBrowse.Click += delegate { OnBrowse(); };
            Controls.Add(btnBrowse);

            FlatButton btnDetect = new FlatButton();
            btnDetect.Text = Loc.T("自动检测", "Auto detect");
            btnDetect.Location = new Point(700, 96);
            btnDetect.Size = new Size(112, 30);
            btnDetect.Click += delegate
            {
                string d = ToolSettings.DetectGameDirectory();
                if (d.Length == 0)
                {
                    stateLabel.ForeColor = UiTheme.ColAmber;
                    stateLabel.Text = Loc.T("未能在运行中的游戏进程或 Steam 库中找到 Chronicon 目录，请手动浏览选择。",
                        "Could not find the Chronicon folder from a running game process or the Steam library. Please browse manually.");
                    return;
                }
                ToolSettings.GameDirectory = d;
                ToolSettings.Save();
                RefreshState();
                stateLabel.ForeColor = UiTheme.ColGreen;
                stateLabel.Text = Loc.T("已自动检测到游戏目录：", "Detected game directory: ") + d;
            };
            Controls.Add(btnDetect);

            Controls.Add(MakeLabel(Loc.T("本地化语言", "Game locale"), 30, 146));

            localeCombo = new ComboBox();
            localeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            localeCombo.FlatStyle = FlatStyle.Flat;
            localeCombo.BackColor = UiTheme.InputColor;
            localeCombo.ForeColor = UiTheme.ColTxt;
            localeCombo.Font = UiTheme.Ui(9.5f);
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
            btnSave.Text = Loc.T("保存设置", "Save settings");
            btnSave.Location = new Point(30, 196);
            btnSave.Size = new Size(118, 38);
            btnSave.Click += delegate
            {
                ToolSettings.Save();
                RefreshState();
                stateLabel.ForeColor = UiTheme.ColGreen;
                stateLabel.Text = Loc.T("设置已保存。", "Settings saved.");
            };
            Controls.Add(btnSave);

            initializeButton = new FlatButton();
            initializeButton.Text = Loc.T("初始化数据", "Initialize data");
            initializeButton.Accent = true;
            initializeButton.Location = new Point(156, 196);
            initializeButton.Size = new Size(128, 38);
            initializeButton.Click += delegate
            {
                initializeButton.Text = Loc.T("初始化中...", "Initializing...");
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
                    initializeButton.Text = Loc.T("初始化数据", "Initialize data");
                    initializeButton.Enabled = true;
                }
            };
            Controls.Add(initializeButton);

            FlatButton btnReload = new FlatButton();
            btnReload.Text = Loc.T("刷新数据", "Reload data");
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
                GameData.InvalidateDataCache();
                GameData.EnsureCachedIcons();
                FireDataChanged();
                RefreshState();
                int n = ItemLibrary.LoadAll().Count;
                stateLabel.ForeColor = UiTheme.ColGreen;
                stateLabel.Text = string.Format(Loc.T(
                    "数据已刷新：重新读取了存档与全部物品（物品 {0} 件、附魔 {1} 条、图标 {2}）。\r\n",
                    "Data reloaded: re-read saves and all items (items {0}, enchants {1}, icons {2}).\r\n"),
                    n, CountEnchants(), Loc.T(GameData.HasCachedIcons ? "已缓存" : "缺失",
                        GameData.HasCachedIcons ? "cached" : "missing")) + stateLabel.Text;
            };
            Controls.Add(btnReload);

            FlatButton clearButton = new FlatButton();
            clearButton.Text = Loc.T("清除缓存", "Clear cache");
            clearButton.Location = new Point(418, 196);
            clearButton.Size = new Size(118, 38);
            clearButton.Click += delegate
            {
                GameData.ClearCache();
                EventHandler hc = DataCleared;
                if (hc != null) hc(this, EventArgs.Empty);
                RefreshState();
                stateLabel.ForeColor = UiTheme.ColAmber;
                stateLabel.Text = Loc.T(
                    "已清除缓存。“角色存档”与“物品图鉴”的数据（含已读取的存档物品与物品图标）已全部清空，需要重新点击“初始化数据”。\r\n",
                    "Cache cleared. Data for Character Save and Item Library (including loaded stash items and icons) has been cleared; click Initialize data again.\r\n") + stateLabel.Text;
            };
            Controls.Add(clearButton);

            stateLabel = new Label();
            stateLabel.AutoSize = false;
            stateLabel.BackColor = UiTheme.BgColor;
            stateLabel.ForeColor = UiTheme.ColSub;
            stateLabel.Font = UiTheme.Ui(9f);
            stateLabel.Location = new Point(30, 250);
            stateLabel.Size = new Size(800, 96);
            Controls.Add(stateLabel);

            Label lblHelp = new Label();
            lblHelp.AutoSize = false;
            lblHelp.BackColor = UiTheme.BgColor;
            lblHelp.ForeColor = UiTheme.ColDim;
            lblHelp.Font = UiTheme.Ui(8.8f);
            lblHelp.Location = new Point(30, 356);
            lblHelp.Size = new Size(800, 180);
            lblHelp.Text = Loc.T(
                "说明：\r\n"
                + "· “角色存档”与“物品图鉴”使用的物品库数据需要先从游戏目录初始化，初始化与刷新按钮统一放在这里。\r\n"
                + "· “初始化数据”：读取游戏目录下 locale\\<语言>\\items 与 enchants，重建物品名称、类型、品质、等级、固定属性、套装、\r\n"
                + "   描述、背景故事与附魔词条，并缓存到本机数据目录；游戏更新后新增的物品也会一并导入。\r\n"
                + "· “刷新数据”：重新读取存档与全部物品数据（含角色切换列表与附魔词条）并刷新页面；若还没有初始化过，会直接执行一次初始化。\r\n"
                + "· “清除缓存”：删除初始化数据与物品图标，并把各页面已读取的数据（含存档物品列表）一同清空，重新初始化后才可再次查看。\r\n"
                + "· 物品图标（取自游戏 spr_itemicons）在“初始化数据”时写入本机数据目录，初始化前不显示图标。\r\n"
                + "· 界面主题与界面语言：下拉选择后立即生效并保存该设置。切换英文时物品名称、描述、套装与附魔词条同步切换为英文\r\n"
                + "   （中文读取 CN、英文读取 EN 本地化文件；未初始化时使用内置双语数据）。",
                "Notes:\r\n"
                + "· Item data used by Character Save and Item Library must be initialized from the game folder; buttons are here.\r\n"
                + "· Initialize data: reads locale\\<lang>\\items and enchants, rebuilds names, types, rarity, levels, stats, sets,\r\n"
                + "   descriptions, lore and enchant lines, and caches them locally; new items after game updates are imported too.\r\n"
                + "· Reload data: re-reads saves and all item data (including character list and enchants) and refreshes pages;\r\n"
                + "   runs initialization first if not initialized yet.\r\n"
                + "· Clear cache: removes initialized data and icons, and clears loaded data on pages; initialize again to view.\r\n"
                + "· Item icons (from spr_itemicons) are written locally during Initialize data; no icons before that.\r\n"
                + "· Theme and UI language: changes take effect immediately and are saved. Switching to English also switches\r\n"
                + "   item names, descriptions, sets and enchants to English (CN/EN locale files; built-in bilingual data if not initialized).");
            Controls.Add(lblHelp);

            Controls.Add(MakeLabel(Loc.T("界面主题", "Theme"), 30, 558));

            themeCombo = new ComboBox();
            themeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            themeCombo.FlatStyle = FlatStyle.Flat;
            themeCombo.BackColor = UiTheme.InputColor;
            themeCombo.ForeColor = UiTheme.ColTxt;
            themeCombo.Font = UiTheme.Ui(9.5f);
            themeCombo.Location = new Point(120, 554);
            themeCombo.Width = 160;
            themeCombo.Items.Add(Loc.T("深色模式", "Dark"));
            themeCombo.Items.Add(Loc.T("亮色模式", "Light"));
            themeCombo.SelectedIndexChanged += delegate
            {
                if (building || themeCombo.SelectedIndex < 0) return;
                bool wantLight = themeCombo.SelectedIndex == 1;
                if (wantLight == ToolSettings.LightTheme) return;
                ToolSettings.LightTheme = wantLight;
                ToolSettings.Save();
                EventHandler h = ThemeChanged;
                if (h != null) h(this, EventArgs.Empty);
            };
            Controls.Add(themeCombo);

            Controls.Add(MakeLabel(Loc.T("界面语言", "Language"), 300, 558));

            langCombo = new ComboBox();
            langCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            langCombo.FlatStyle = FlatStyle.Flat;
            langCombo.BackColor = UiTheme.InputColor;
            langCombo.ForeColor = UiTheme.ColTxt;
            langCombo.Font = UiTheme.Ui(9.5f);
            langCombo.Location = new Point(390, 554);
            langCombo.Width = 160;
            langCombo.Items.Add("简体中文");
            langCombo.Items.Add("English");
            langCombo.SelectedIndexChanged += delegate
            {
                if (building || langCombo.SelectedIndex < 0) return;
                string want = langCombo.SelectedIndex == 1 ? "en" : "zh";
                if (string.Equals(want, ToolSettings.UiLanguage, StringComparison.OrdinalIgnoreCase)) return;
                ToolSettings.UiLanguage = want;
                ToolSettings.Save();
                EventHandler h = ThemeChanged;
                if (h != null) h(this, EventArgs.Empty);
            };
            Controls.Add(langCombo);
        }

        private static Label MakeLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = UiTheme.Ui(9.5f);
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
                fb.Description = Loc.T("请选择 Chronicon 游戏安装目录（含 Chronicon.exe 与 data.win）",
                    "Select the Chronicon game folder (containing Chronicon.exe and data.win)");
                if (ToolSettings.IsValidGameDirectory(ToolSettings.GameDirectory)) fb.SelectedPath = ToolSettings.GameDirectory;
                if (fb.ShowDialog(FindForm()) != DialogResult.OK) return;
                ToolSettings.GameDirectory = fb.SelectedPath;
                ToolSettings.Save();
                RefreshState();
                if (!ToolSettings.IsValidGameDirectory(fb.SelectedPath))
                {
                    stateLabel.ForeColor = UiTheme.ColAmber;
                    stateLabel.Text = Loc.T("所选目录中未找到 data.win 或 Chronicon.exe，请确认路径是否正确。",
                        "data.win or Chronicon.exe was not found in the selected folder. Please verify the path.");
                }
            }
        }

        public void RefreshState()
        {
            string dir = ToolSettings.GameDirectory;
            directoryBox.Text = dir.Length > 0 ? dir : Loc.T("（未设置）", "(not set)");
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
            themeCombo.SelectedIndex = ToolSettings.LightTheme ? 1 : 0;
            langCombo.SelectedIndex = string.Equals(ToolSettings.UiLanguage, "en", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            building = false;

            StringBuilder sb = new StringBuilder();
            if (!ok)
            {
                sb.AppendLine(Loc.T("游戏目录：未设置或无效", "Game directory: not set or invalid"));
            }
            else
            {
                sb.AppendLine(Loc.T("游戏目录：已找到 ", "Game directory: found ") + (File.Exists(Path.Combine(dir, "data.win")) ? "data.win" : "Chronicon.exe"));
                sb.Append(Loc.T("可用语言：", "Available locales: "));
                sb.AppendLine(string.Join(Loc.T("、", ", "), locs.ToArray()));
            }
            sb.AppendLine(Loc.T("物品库数据：", "Item data: ") + Loc.T(GameData.HasInitializedData ? "已初始化（可正常使用）" : "未初始化（图鉴使用内置数据）",
                GameData.HasInitializedData ? "initialized" : "not initialized (library uses built-in data)"));
            sb.AppendLine(Loc.T("物品图标：", "Item icons: ") + Loc.T(GameData.HasCachedIcons ? "已缓存" : "未缓存（界面不显示图标）",
                GameData.HasCachedIcons ? "cached" : "not cached (icons hidden)"));
            sb.Append(Loc.T("数据目录：", "Data folder: ") + ToolSettings.DataDir);
            stateLabel.Text = sb.ToString();
            stateLabel.ForeColor = UiTheme.ColSub;
        }
    }
}
