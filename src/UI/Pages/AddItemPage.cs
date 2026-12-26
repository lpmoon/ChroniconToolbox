// Chronicon 工具箱 —— 添加物品页面（从物品图鉴选择物品并放入角色个人仓库）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;
using ChroniconToolbox.UI.Dialogs;

namespace ChroniconToolbox.UI.Pages
{
    internal sealed class AddItemPage : Panel
    {
        private ComboBox itemCombo;
        private Label statusLabel;
        private Label nameLabel;
        private Label metaLabel;
        private TextBox detailBox;
        private Label attrLabel;
        private FlatButton attrButton;
        private ComboBox charCombo;
        private FlatButton addButton;
        private List<ItemRecord> allItems = new List<ItemRecord>();
        private List<SaveReader.CharFileInfo> chars = new List<SaveReader.CharFileInfo>();
        private ItemRoll roll;
        private bool loaded;
        private bool filling;

        public AddItemPage()
        {
            BackColor = UiTheme.BgColor;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            Label lblTitle = new Label();
            lblTitle.Text = Loc.T("添加物品", "Add Item");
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

            WarningBanner warn = new WarningBanner(
                Loc.T("警告 · 请谨慎使用", "WARNING · Use with caution"),
                Loc.T("使用后可能会让你觉得索然无味。", "Using this may make the game feel dull and boring."));
            warn.Location = new Point(28, 62);
            warn.Size = new Size(812, 52);
            Controls.Add(warn);

            Label lblPick = new Label();
            lblPick.Text = Loc.T("选择物品", "Select item");
            lblPick.Font = UiTheme.Ui(9.5f);
            lblPick.ForeColor = UiTheme.ColSub;
            lblPick.BackColor = UiTheme.BgColor;
            lblPick.AutoSize = true;
            lblPick.Location = new Point(30, 132);
            Controls.Add(lblPick);

            itemCombo = new ComboBox();
            itemCombo.DropDownStyle = ComboBoxStyle.DropDown;
            itemCombo.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            itemCombo.AutoCompleteSource = AutoCompleteSource.ListItems;
            itemCombo.BackColor = UiTheme.InputColor;
            itemCombo.ForeColor = UiTheme.ColTxt;
            itemCombo.Font = UiTheme.Ui(9.5f);
            itemCombo.Location = new Point(120, 128);
            itemCombo.Width = 520;
            itemCombo.SelectedIndexChanged += delegate { ShowSelected(); };
            Controls.Add(itemCombo);

            statusLabel = new Label();
            statusLabel.Font = UiTheme.Ui(8.5f);
            statusLabel.ForeColor = UiTheme.ColSub;
            statusLabel.BackColor = UiTheme.BgColor;
            statusLabel.AutoSize = false;
            statusLabel.Location = new Point(30, 162);
            statusLabel.Size = new Size(800, 20);
            statusLabel.Text = Loc.T("正在加载物品库 ...", "Loading item library ...");
            Controls.Add(statusLabel);

            Panel card = new Panel();
            card.BackColor = UiTheme.CardColor;
            card.Location = new Point(28, 188);
            card.Size = new Size(812, 196);
            Controls.Add(card);

            nameLabel = new Label();
            nameLabel.AutoSize = false;
            nameLabel.Location = new Point(14, 10);
            nameLabel.Size = new Size(780, 26);
            nameLabel.Font = UiTheme.Ui(12f, FontStyle.Bold);
            nameLabel.ForeColor = UiTheme.ColTxt;
            nameLabel.BackColor = UiTheme.CardColor;
            nameLabel.Text = Loc.T("请在上方下拉框中选择一件物品", "Choose an item from the dropdown above");
            card.Controls.Add(nameLabel);

            metaLabel = new Label();
            metaLabel.AutoSize = false;
            metaLabel.Location = new Point(14, 38);
            metaLabel.Size = new Size(780, 20);
            metaLabel.Font = UiTheme.Ui(8.8f);
            metaLabel.ForeColor = UiTheme.ColSub;
            metaLabel.BackColor = UiTheme.CardColor;
            card.Controls.Add(metaLabel);

            detailBox = new TextBox();
            detailBox.Multiline = true;
            detailBox.ReadOnly = true;
            detailBox.ScrollBars = ScrollBars.Vertical;
            detailBox.BorderStyle = BorderStyle.None;
            detailBox.BackColor = UiTheme.CardColor;
            detailBox.ForeColor = UiTheme.ColInput;
            detailBox.Font = UiTheme.Ui(9f);
            detailBox.Location = new Point(14, 64);
            detailBox.Size = new Size(780, 120);
            card.Controls.Add(detailBox);

            attrLabel = new Label();
            attrLabel.AutoSize = false;
            attrLabel.Location = new Point(30, 396);
            attrLabel.Size = new Size(560, 24);
            attrLabel.Font = UiTheme.Ui(9.5f);
            attrLabel.ForeColor = UiTheme.ColSub;
            attrLabel.BackColor = UiTheme.BgColor;
            attrLabel.Text = Loc.T("属性：按类型上限随机", "Stats: random at type cap");
            Controls.Add(attrLabel);

            attrButton = new FlatButton();
            attrButton.Text = Loc.T("自定义属性…", "Custom stats...");
            attrButton.Small = true;
            attrButton.Location = new Point(680, 390);
            attrButton.Size = new Size(160, 34);
            attrButton.Click += delegate { EditStats(); };
            Controls.Add(attrButton);

            Label lblChar = new Label();
            lblChar.Text = Loc.T("放入个人仓库：", "Put into personal stash:");
            lblChar.Font = UiTheme.Ui(9.5f);
            lblChar.ForeColor = UiTheme.ColSub;
            lblChar.BackColor = UiTheme.BgColor;
            lblChar.AutoSize = true;
            lblChar.Location = new Point(30, 450);
            Controls.Add(lblChar);

            charCombo = new ComboBox();
            charCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            charCombo.FlatStyle = FlatStyle.Flat;
            charCombo.BackColor = UiTheme.InputColor;
            charCombo.ForeColor = UiTheme.ColTxt;
            charCombo.Font = UiTheme.Ui(9.5f);
            charCombo.Location = new Point(30 + lblChar.PreferredWidth + 10, 446);
            charCombo.Width = 220;
            Controls.Add(charCombo);

            addButton = new FlatButton();
            addButton.Text = Loc.T("放入", "Put in");
            addButton.Accent = true;
            addButton.Location = new Point(680, 438);
            addButton.Size = new Size(160, 38);
            addButton.Click += delegate { DoInject(); };
            Controls.Add(addButton);

            Label lblHelp = new Label();
            lblHelp.AutoSize = false;
            lblHelp.Location = new Point(30, 494);
            lblHelp.Size = new Size(800, 126);
            lblHelp.Font = UiTheme.Ui(8.8f);
            lblHelp.ForeColor = UiTheme.ColDim;
            lblHelp.BackColor = UiTheme.BgColor;
            lblHelp.Text = Loc.T(
                "说明：\r\n"
                + "· 下拉框支持输入名称筛选；选择后即可预览物品并设置属性。\r\n"
                + "· 在“物品图鉴”中选中物品后点击“放入仓库…”，或在物品详情中点击“添加物品…”会跳转到本页并自动选中该物品。\r\n"
                + "· 放入前请先完全退出游戏，操作前会自动备份为同名 .itembak 文件。",
                "Notes:\r\n"
                + "· The dropdown supports type-to-filter; select an item to preview it and set stats.\r\n"
                + "· Select an item in Library and click \"Put in stash...\", or click \"Add Item...\" in Item Details, to jump here with it preselected.\r\n"
                + "· Exit the game first; a .itembak backup is created before writing.");
            Controls.Add(lblHelp);
        }

        public void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            allItems = ItemLibrary.LoadAll();
            filling = true;
            itemCombo.Items.Clear();
            for (int i = 0; i < allItems.Count; i++)
            {
                ItemRecord it = allItems[i];
                itemCombo.Items.Add(it.Name + "  ·  " + it.TypeName + "  #" + it.Id);
            }
            filling = false;

            chars = SaveReader.ListCharacterFiles();
            charCombo.Items.Clear();
            for (int i = 0; i < chars.Count; i++) charCombo.Items.Add(chars[i].Name);
            if (charCombo.Items.Count > 0) charCombo.SelectedIndex = 0;

            if (allItems.Count == 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = Loc.T("物品库尚未初始化。请到左侧“设置”页面点击“初始化数据”。",
                    "Item library is not initialized. Go to Settings and click Initialize data.");
            }
            else
            {
                statusLabel.ForeColor = UiTheme.ColSub;
                statusLabel.Text = string.Format(Loc.T("物品库（{0}）  ·  共 {1} 件物品  ·  下拉选择或输入名称筛选",
                    "Library ({0})  ·  {1} items  ·  select from the dropdown or type to filter"),
                    ItemLibrary.DataSourceLabel, allItems.Count);
            }
            ShowSelected();
        }

        public void SelectItem(ItemRecord target)
        {
            EnsureLoaded();
            if (target == null) return;
            int idx = -1;
            for (int i = 0; i < allItems.Count; i++)
            {
                if (allItems[i].Id == target.Id && allItems[i].Name == target.Name)
                {
                    idx = i;
                    break;
                }
            }
            if (idx < 0)
            {
                for (int i = 0; i < allItems.Count; i++)
                {
                    if (allItems[i].Name == target.Name)
                    {
                        idx = i;
                        break;
                    }
                }
            }
            if (idx >= 0)
            {
                filling = true;
                itemCombo.SelectedIndex = idx;
                filling = false;
                ShowSelected();
            }
        }

        private ItemRecord SelectedItem()
        {
            int i = itemCombo.SelectedIndex;
            if (i < 0 || i >= allItems.Count) return null;
            return allItems[i];
        }

        private void ShowSelected()
        {
            if (filling) return;
            ItemRecord it = SelectedItem();
            roll = null;
            attrLabel.Text = Loc.T("属性：按类型上限随机", "Stats: random at type cap");
            if (it == null)
            {
                nameLabel.Text = Loc.T("请在上方下拉框中选择一件物品", "Choose an item from the dropdown above");
                nameLabel.ForeColor = UiTheme.ColTxt;
                metaLabel.Text = "";
                detailBox.Text = "";
                return;
            }
            nameLabel.Text = it.Name;
            nameLabel.ForeColor = UiTheme.RarityColor(it.Quality);
            metaLabel.Text = it.RarityName + "  ·  " + it.TypeName + "  ·  " + Loc.T("等级 ", "Level ") + it.Level + "  ·  #" + it.Id;
            detailBox.Text = (it.DetailText ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        private void EditStats()
        {
            ItemRecord it = SelectedItem();
            if (it == null)
            {
                MessageBox.Show(this, Loc.T("请先选择一件物品。", "Select an item first."),
                    Loc.T("提示", "Notice"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (StatEditorForm f = new StatEditorForm(it, roll))
            {
                if (f.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    roll = f.Roll;
                    attrLabel.Text = Loc.T("属性：已自定义", "Stats: customized");
                }
            }
        }

        private void DoInject()
        {
            ItemRecord it = SelectedItem();
            if (it == null)
            {
                MessageBox.Show(this, Loc.T("请先选择一件物品。", "Select an item first."),
                    Loc.T("无法放入", "Cannot add"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            chars = SaveReader.ListCharacterFiles();
            if (chars.Count == 0)
            {
                MessageBox.Show(this, Loc.T("未找到角色存档（*.char）。", "No character save (*.char) found."),
                    Loc.T("无法放入", "Cannot add"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (ItemWriter.IsGameRunning())
            {
                MessageBox.Show(this, Loc.T("游戏正在运行。\r\n请先完全退出游戏，否则改动会在退出时被覆盖。",
                    "The game is running.\r\nExit the game completely first, or changes will be overwritten on exit."),
                    Loc.T("请先退出游戏", "Exit game first"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            int ci = charCombo.SelectedIndex;
            if (ci < 0 || ci >= chars.Count) ci = 0;
            SaveReader.CharFileInfo c = chars[ci];
            DialogResult ans = MessageBox.Show(this,
                string.Format(Loc.T("将「{0}」放入角色 {1} 的个人仓库？\r\n\r\n操作前会自动备份为同名 .itembak 文件。",
                    "Put \"{0}\" into personal stash of character {1}?\r\n\r\nA .itembak backup will be created first."),
                    it.Name, c.Name),
                Loc.T("确认写入", "Confirm write"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ans != DialogResult.Yes) return;
            ItemWriter.InjectResult res = ItemWriter.AddToCharacterStash(it, c.Path, roll);
            if (res.Ok)
            {
                MessageBox.Show(this, res.Message + "\r\n\r\n" + Loc.T("备份：", "Backup: ") + res.BackupPath +
                    "\r\n\r\n" + Loc.T("重新进入游戏即可在仓库中看到。", "Re-enter the game to see it in the stash."),
                    Loc.T("写入成功", "Write succeeded"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(this, res.Message, Loc.T("写入失败", "Write failed"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
