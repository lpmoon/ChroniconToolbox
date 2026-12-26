// Chronicon 工具箱 —— 物品图鉴页面
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.UI.Pages
{
    internal sealed class LibraryPage : Panel
    {
        private readonly string[] groups = ItemFilter.Groups;
        public event Action<ItemRecord> ItemAddRequested;

        private TextBox searchBox;
        private Label placeholderLabel;
        private Panel searchPanel;
        private FlatButton clearButton;
        private Label statusLabel;
        private Label countLabel;
        private EquipmentList itemList;
        private List<FlatButton> filterChips = new List<FlatButton>();
        private string currentGroup = "全部";
        private List<ItemRecord> allItems = new List<ItemRecord>();
        private bool loaded;
        private List<ItemRecord> setRecords = new List<ItemRecord>();

        public LibraryPage()
        {
            BackColor = UiTheme.BgColor;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            Label lblTitle = new Label();
            lblTitle.Text = Loc.T("物品图鉴", "Item Library");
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
            statusLabel.Text = Loc.T("正在加载游戏物品库 ...", "Loading game item library ...");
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
            placeholderLabel.Text = Loc.T("搜索名称 / 类型 / 品质 / 等级 / 描述 ...", "Search name / type / quality / level / description ...");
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

            FlatButton btnDetail = new FlatButton();
            btnDetail.Text = Loc.T("查看详情", "Details");
            btnDetail.Small = true;
            btnDetail.Location = new Point(600, 95);
            btnDetail.Size = new Size(112, 30);
            btnDetail.Click += delegate { ShowDetail(); };
            Controls.Add(btnDetail);

            FlatButton btnAdd = new FlatButton();
            btnAdd.Text = Loc.T("放入仓库…", "Put in stash...");
            btnAdd.Small = true;
            btnAdd.Location = new Point(720, 95);
            btnAdd.Size = new Size(118, 30);
            btnAdd.Click += delegate { RequestAddSelected(); };
            Controls.Add(btnAdd);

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
                int idx = i;
                b.Click += delegate
                {
                    currentGroup = grp;
                    for (int k = 0; k < filterChips.Count; k++)
                    {
                        filterChips[k].Selected = (k == idx);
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
            itemList.ItemActivated += delegate(ItemRecord it) { ShowDetail(it); };
            Controls.Add(itemList);
        }

        private void ShowDetail()
        {
            ItemRecord it = itemList.SelectedItem;
            if (it == null)
            {
                MessageBox.Show(this, Loc.T("请先选中一件物品。", "Select an item first."),
                    Loc.T("提示", "Notice"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ShowDetail(it);
        }

        private void ShowDetail(ItemRecord it)
        {
            if (it == null) return;
            using (ItemDetailForm dlg = new ItemDetailForm(it, true))
            {
                dlg.ShowDialog(this);
                if (dlg.AddRequested) RequestAdd(it);
            }
        }

        private void RequestAddSelected()
        {
            ItemRecord it = itemList.SelectedItem;
            if (it == null)
            {
                MessageBox.Show(this, Loc.T("请先选中一件物品。", "Select an item first."),
                    Loc.T("提示", "Notice"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            RequestAdd(it);
        }

        private void RequestAdd(ItemRecord it)
        {
            if (it == null) return;
            if (it.IsSetSummary)
            {
                MessageBox.Show(this, Loc.T("套装汇总不能直接放入，请选择具体的套装部件。",
                    "Set summaries cannot be added directly; select an individual set piece."),
                    Loc.T("提示", "Notice"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Action<ItemRecord> h = ItemAddRequested;
            if (h != null) h(it);
        }

        public void ReloadData()
        {
            GameData.InvalidateDataCache();
            loaded = false;
            allItems = ItemLibrary.LoadAll();
            if (allItems.Count == 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = Loc.T("物品库尚未初始化。请到左侧“设置”页面点击“初始化数据”。",
                    "Item library is not initialized. Go to Settings and click Initialize data.");
                setRecords = new List<ItemRecord>();
                itemList.SetItems(new List<ItemRecord>());
                countLabel.Text = "";
                return;
            }
            loaded = true;
            statusLabel.ForeColor = UiTheme.ColSub;
            statusLabel.Text = string.Format(Loc.T("物品库（{0}）  ·  共 {1} 件物品  ·  双击放入仓库，或点“放入仓库…”",
                "Library ({0})  ·  {1} items  ·  double-click to add, or click \"Put in stash...\""), ItemLibrary.DataSourceLabel, allItems.Count);
            BuildSetRecords();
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

        public void EnsureLoaded()
        {
            if (loaded) return;
            ReloadData();
        }

        private void BuildSetRecords()
        {
            setRecords = new List<ItemRecord>();
            Dictionary<string, List<ItemRecord>> map = new Dictionary<string, List<ItemRecord>>();
            List<string> order = new List<string>();
            for (int i = 0; i < allItems.Count; i++)
            {
                ItemRecord it = allItems[i];
                if (it.SetName.Length == 0) continue;
                List<ItemRecord> mem;
                if (!map.TryGetValue(it.SetName, out mem))
                {
                    mem = new List<ItemRecord>();
                    map[it.SetName] = mem;
                    order.Add(it.SetName);
                }
                mem.Add(it);
            }
            for (int i = 0; i < order.Count; i++)
            {
                string name = order[i];
                List<ItemRecord> mem = map[name];
                int maxQ = 0, maxLv = 0;
                for (int k = 0; k < mem.Count; k++)
                {
                    if (mem[k].Quality > maxQ) maxQ = mem[k].Quality;
                    if (mem[k].Level > maxLv) maxLv = mem[k].Level;
                }
                ItemRecord sr = new ItemRecord();
                sr.Id = -1;
                sr.Name = name;
                sr.SetName = name;
                sr.SetBonus = mem[0].SetBonus;
                sr.Quality = maxQ;
                sr.RarityName = ItemMeta.GetRarityName(maxQ);
                sr.TypeName = Loc.T("套装", "Set");
                sr.Source = Loc.T("套装", "Set");
                sr.IsSetSummary = true;
                sr.Level = maxLv;
                sr.MetaLine = Loc.T("套装", "Set") + "  ·  " + string.Format(Loc.T("共 {0} 件", "{0} pieces"), mem.Count)
                    + (maxLv > 0 ? "  ·  " + Loc.T("等级 ", "Level ") + maxLv : "") + "  ·  " + sr.RarityName;

                List<string> memberNames = new List<string>();
                for (int k = 0; k < mem.Count; k++) memberNames.Add(mem[k].Name);
                string memberJoined = string.Join("  /  ", memberNames.ToArray());
                sr.StatsLine = Loc.T("成员：", "Members: ") + memberJoined;
                string[] bonusLines = sr.SetBonus.Split(new string[] { " || " }, StringSplitOptions.RemoveEmptyEntries);
                sr.ExtraLine = bonusLines.Length > 0 ? bonusLines[0] : "";

                StringBuilder sb = new StringBuilder();
                sb.Append(name).Append(' ').Append(memberJoined).Append(' ').Append(sr.SetBonus.Replace(" || ", " "));
                sr.SearchText = sb.ToString().ToLowerInvariant();

                StringBuilder dt = new StringBuilder();
                dt.AppendLine(Loc.T("【套装】", "[Set] ") + name);
                dt.AppendLine();
                dt.AppendLine(Loc.T("【成员（" + mem.Count + " 件）】", "[Members (" + mem.Count + ")]"));
                for (int k = 0; k < mem.Count; k++)
                {
                    ItemRecord m = mem[k];
                    dt.AppendLine(string.Format(Loc.T("· {0}（{1} · {2}{3} · #{4}）", "· {0} ({1} · {2}{3} · #{4})"), m.Name, m.TypeName, m.RarityName,
                        m.Level > 0 ? Loc.T(" · 等级 ", " · Lv ") + m.Level : "", m.Id));
                    if (m.AttrText.Length > 0) dt.AppendLine("    " + m.AttrText);
                }
                dt.AppendLine();
                dt.AppendLine(Loc.T("【套装加成】", "[Set Bonuses]"));
                if (bonusLines.Length > 0)
                {
                    for (int k = 0; k < bonusLines.Length; k++) dt.AppendLine("· " + bonusLines[k]);
                }
                else
                {
                    dt.AppendLine(Loc.T("（无）", "(none)"));
                }
                sr.DetailText = dt.ToString().TrimEnd();
                sr.SetMembers = mem;
                setRecords.Add(sr);
            }
        }

        private static bool IsWeapon(int t)
        {
            return t == 21 || t == 22 || t == 23 || t == 24 || t == 36;
        }

        private static bool IsArmor(int t)
        {
            return t == 2 || t == 3 || t == 14;
        }

        private static bool IsAccessory(int t)
        {
            return t == 4 || t == 12 || t == 13;
        }

        private static bool IsOffhand(int t)
        {
            return t == 16 || t == 17 || t == 18 || t == 19 || t == 20 || t == 37;
        }

        private static bool IsConsumable(int t)
        {
            return t == 10 || t == 29 || t == 30 || t == 31 || t == 32 || t == 34;
        }

        private static bool IsMaterialGem(int t)
        {
            return t == 25 || t == 26 || t == 27 || t == 28 || t == -4 || t == 5;
        }

        private static bool IsEquipment(int t)
        {
            return IsWeapon(t) || IsArmor(t) || IsAccessory(t) || IsOffhand(t);
        }

        private static bool InGroup(ItemRecord it, string grp)
        {
            int t = it.Type;
            switch (grp)
            {
                case "装备": return IsEquipment(t);
                case "套装": return it.SetName.Length > 0;
                case "武器": return IsWeapon(t);
                case "防具": return IsArmor(t);
                case "饰品": return IsAccessory(t);
                case "副手": return IsOffhand(t);
                case "消耗品": return IsConsumable(t);
                case "材料宝石": return IsMaterialGem(t);
                case "其他": return !IsEquipment(t) && !IsConsumable(t) && !IsMaterialGem(t);
                default: return true;
            }
        }

        private void ApplyFilter()
        {
            string raw = searchBox.Text.Trim().ToLowerInvariant();
            string[] tokens = raw.Length == 0 ? new string[0] : raw.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<ItemRecord> filtered = new List<ItemRecord>();
            if (currentGroup == "套装")
            {
                for (int i = 0; i < setRecords.Count; i++)
                {
                    ItemRecord it = setRecords[i];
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
                countLabel.Text = string.Format(Loc.T("匹配 {0} / 共 {1} 套套装", "{0} / {1} sets"), filtered.Count, setRecords.Count);
                return;
            }
            for (int i = 0; i < allItems.Count; i++)
            {
                ItemRecord it = allItems[i];
                if (currentGroup != "全部" && !InGroup(it, currentGroup)) continue;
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
            countLabel.Text = string.Format(Loc.T("匹配 {0} / 共 {1} 件", "{0} / {1} items"), filtered.Count, allItems.Count);
        }
    }
}
