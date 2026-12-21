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
        private readonly string[] groups = new string[] { "全部", "装备", "套装", "武器", "防具", "饰品", "副手", "消耗品", "材料宝石", "其他" };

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
            lblTitle.Text = "物品图鉴";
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
            statusLabel.Text = "正在加载游戏物品库 ...";
            statusLabel.Font = new Font("Microsoft YaHei UI", 8.5f);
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
            placeholderLabel.Text = "搜索名称 / 类型 / 品质 / 等级 / 描述 ...";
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

            int cx = 28;
            for (int i = 0; i < groups.Length; i++)
            {
                FlatButton b = new FlatButton();
                b.Text = groups[i];
                b.Small = true;
                b.Selected = (i == 0);
                int w = 44 + groups[i].Length * 12;
                b.Location = new Point(cx, 162);
                b.Size = new Size(w, 30);
                string grp = groups[i];
                b.Click += delegate
                {
                    currentGroup = grp;
                    for (int k = 0; k < filterChips.Count; k++)
                    {
                        filterChips[k].Selected = (filterChips[k].Text == currentGroup);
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
        }

        public void ReloadData()
        {
            ItemLibrary.InvalidateCache();
            ItemMeta.ResetEnchants();
            loaded = false;
            allItems = ItemLibrary.LoadAll();
            if (allItems.Count == 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = "物品库尚未初始化。请到左侧“设置”页面点击“初始化数据”。";
                setRecords = new List<ItemRecord>();
                itemList.SetItems(new List<ItemRecord>());
                countLabel.Text = "";
                return;
            }
            loaded = true;
            statusLabel.ForeColor = UiTheme.ColSub;
            statusLabel.Text = string.Format("物品库（{0}）  ·  共 {1} 件物品  ·  双击查看详情", ItemLibrary.DataSource, allItems.Count);
            BuildSetRecords();
            ApplyFilter();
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
            using (Pen pen = new Pen(Color.FromArgb(0x7f, 0x86, 0xa3), 1.6f))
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
                sr.Type = -100;
                sr.TypeName = "套装";
                sr.Source = "套装";
                sr.IconType = -100;
                sr.Level = maxLv;
                sr.MetaLine = "套装  ·  共 " + mem.Count + " 件" + (maxLv > 0 ? "  ·  等级 " + maxLv : "") + "  ·  " + sr.RarityName;

                List<string> memberNames = new List<string>();
                for (int k = 0; k < mem.Count; k++) memberNames.Add(mem[k].Name);
                string memberJoined = string.Join("  /  ", memberNames.ToArray());
                sr.StatsLine = "成员：" + memberJoined;
                string[] bonusLines = sr.SetBonus.Split(new string[] { " || " }, StringSplitOptions.RemoveEmptyEntries);
                sr.ExtraLine = bonusLines.Length > 0 ? bonusLines[0] : "";

                StringBuilder sb = new StringBuilder();
                sb.Append(name).Append(' ').Append(memberJoined).Append(' ').Append(sr.SetBonus.Replace(" || ", " "));
                sr.SearchText = sb.ToString().ToLowerInvariant();

                StringBuilder dt = new StringBuilder();
                dt.AppendLine("【套装】" + name);
                dt.AppendLine();
                dt.AppendLine("【成员（" + mem.Count + " 件）】");
                for (int k = 0; k < mem.Count; k++)
                {
                    ItemRecord m = mem[k];
                    dt.AppendLine(string.Format("· {0}（{1} · {2}{3} · #{4}）", m.Name, m.TypeName, m.RarityName,
                        m.Level > 0 ? " · 等级 " + m.Level : "", m.Id));
                    if (m.AttrText.Length > 0) dt.AppendLine("    " + m.AttrText);
                }
                dt.AppendLine();
                dt.AppendLine("【套装加成】");
                if (bonusLines.Length > 0)
                {
                    for (int k = 0; k < bonusLines.Length; k++) dt.AppendLine("· " + bonusLines[k]);
                }
                else
                {
                    dt.AppendLine("（无）");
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
                countLabel.Text = string.Format("匹配 {0} / 共 {1} 套套装", filtered.Count, setRecords.Count);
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
            countLabel.Text = string.Format("匹配 {0} / 共 {1} 件", filtered.Count, allItems.Count);
        }
    }
}
