// Chronicon 工具箱 —— 物品/套装详情弹窗
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;
using ChroniconToolbox.UI.Dialogs;

namespace ChroniconToolbox.UI
{
    internal sealed class ItemDetailForm : Form
    {
        public ItemDetailForm(ItemRecord it)
        {
            bool isSet = it.IsSetSummary;
            Text = isSet ? "套装详情" : "物品详情";
            // 套装成员列表高度随成员数变化，窗口高度必须跟着算，否则底部文本框会得到负高度而崩溃
            int setListH = isSet ? it.SetMembers.Count * 46 + 10 : 0;
            int clientH = isSet ? Math.Min(820, 46 + setListH + 8 + 150 + 62) : 590;
            ClientSize = new Size(460, clientH);
            BackColor = UiTheme.BgColor;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = UiTheme.Ui(9f);

            Label title = new Label();
            title.Text = it.Name;
            title.Font = UiTheme.Ui(12f, FontStyle.Bold);
            title.ForeColor = UiTheme.RarityColor(it.Quality);
            title.BackColor = BackColor;
            title.AutoSize = false;
            title.Location = new Point(16, 12);
            title.Size = new Size(428, 28);
            Controls.Add(title);

            int textTop = 48;
            if (isSet)
            {
                int listH = setListH;
                Panel pnl = new Panel();
                pnl.Location = new Point(16, 46);
                pnl.Size = new Size(428, listH);
                pnl.BackColor = UiTheme.CardColor;
                List<ItemRecord> members = it.SetMembers;
                pnl.Paint += delegate(object s, PaintEventArgs pe)
                {
                    Graphics g = pe.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    using (Font fName = UiTheme.Ui(9.8f, FontStyle.Bold))
                    using (Font fMeta = UiTheme.Ui(8.2f))
                    using (StringFormat sfL = new StringFormat())
                    using (StringFormat sfM = new StringFormat())
                    {
                        sfL.Alignment = StringAlignment.Near;
                        sfL.LineAlignment = StringAlignment.Center;
                        sfL.Trimming = StringTrimming.EllipsisCharacter;
                        sfL.FormatFlags = StringFormatFlags.NoWrap;
                        sfM.Alignment = StringAlignment.Near;
                        sfM.LineAlignment = StringAlignment.Center;
                        sfM.Trimming = StringTrimming.EllipsisCharacter;
                        sfM.FormatFlags = StringFormatFlags.NoWrap;
                        for (int i = 0; i < members.Count; i++)
                        {
                            ItemRecord m = members[i];
                            int y = 5 + i * 46;
                            RectangleF ir = new RectangleF(8, y + 4, 34, 34);
                            if (m.IconFrame >= 0)
                                EquipmentList.DrawGameIcon(g, ir, m.IconFrame, UiTheme.RarityColor(m.Quality));
                            else
                                EquipmentList.DrawTypeIcon(g, ir, m.IconType != -999 ? m.IconType : m.Type, UiTheme.RarityColor(m.Quality));
                            using (SolidBrush nb = new SolidBrush(UiTheme.RarityColor(m.Quality)))
                            {
                                g.DrawString(m.Name, fName, nb, new RectangleF(50, y + 1, 370, 20), sfL);
                            }
                            string meta = m.TypeName + "  ·  " + m.RarityName + (m.Level > 0 ? "  ·  等级 " + m.Level : "") + "  ·  #" + m.Id;
                            if (m.AttrText.Length > 0) meta += "  ·  " + m.AttrText.Replace("；", "  ·  ");
                            using (SolidBrush mb = new SolidBrush(UiTheme.ColSub))
                            {
                                g.DrawString(meta, fMeta, mb, new RectangleF(50, y + 21, 372, 18), sfM);
                            }
                        }
                    }
                };
                Controls.Add(pnl);
                textTop = 46 + listH + 8;
            }

            TextBox tb = new TextBox();
            tb.Multiline = true;
            tb.ReadOnly = true;
            tb.ScrollBars = ScrollBars.Vertical;
            tb.BorderStyle = BorderStyle.None;
            tb.BackColor = UiTheme.CardColor;
            tb.ForeColor = UiTheme.ColInput;
            tb.Font = UiTheme.Ui(9f);
            string detailText;
            if (isSet)
            {
                StringBuilder bs = new StringBuilder();
                bs.AppendLine("【套装加成】");
                string[] lines = it.SetBonus.Split(new string[] { " || " }, StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length > 0)
                {
                    for (int i = 0; i < lines.Length; i++) bs.AppendLine("· " + lines[i]);
                }
                else
                {
                    bs.AppendLine("（无）");
                }
                detailText = bs.ToString();
            }
            else
            {
                detailText = it.DetailText;
            }
            tb.Text = detailText.Replace("\r\n", "\n").Replace("\n", "\r\n");
            tb.Location = new Point(16, textTop);
            tb.Size = new Size(428, Math.Max(60, clientH - textTop - 96));
            Controls.Add(tb);

            BuildAttrBar(it, clientH);
            BuildInjectBar(it, clientH);
        }

        private ItemRoll roll;

        // 属性自定义入口：未设置时按类型上限随机
        private void BuildAttrBar(ItemRecord it, int clientH)
        {
            Panel bar = new Panel();
            bar.Location = new Point(16, clientH - 86);
            bar.Size = new Size(428, 32);
            bar.BackColor = BackColor;
            Controls.Add(bar);

            Label l = new Label();
            l.AutoSize = false;
            l.Location = new Point(0, 7);
            l.Size = new Size(292, 20);
            l.ForeColor = UiTheme.ColSub;
            l.BackColor = BackColor;
            l.Text = "属性：按类型上限随机";
            bar.Controls.Add(l);

            FlatButton b = new FlatButton();
            b.Text = "自定义属性…";
            b.Small = true;
            b.Location = new Point(292, 0);
            b.Size = new Size(136, 32);
            b.Click += delegate
            {
                using (StatEditorForm f = new StatEditorForm(it, roll))
                {
                    if (f.ShowDialog(this) == DialogResult.OK)
                    {
                        roll = f.Roll;
                        l.Text = "属性：已自定义";
                    }
                }
            };
            bar.Controls.Add(b);
        }

        // 底部「放入个人仓库」操作条
        private void BuildInjectBar(ItemRecord it, int clientH)
        {
            Panel bar = new Panel();
            bar.Location = new Point(16, clientH - 50);
            bar.Size = new Size(428, 38);
            bar.BackColor = BackColor;
            Controls.Add(bar);

            Label lbl = new Label();
            lbl.Text = "放入个人仓库：";
            lbl.AutoSize = false;
            lbl.Location = new Point(0, 9);
            lbl.Size = new Size(104, 20);
            lbl.ForeColor = UiTheme.ColSub;
            lbl.BackColor = BackColor;
            bar.Controls.Add(lbl);

            ComboBox cmb = new ComboBox();
            cmb.DropDownStyle = ComboBoxStyle.DropDownList;
            cmb.Location = new Point(106, 5);
            cmb.Size = new Size(178, 24);
            cmb.BackColor = UiTheme.CardColor;
            cmb.ForeColor = UiTheme.ColInput;
            List<SaveReader.CharFileInfo> chars = SaveReader.ListCharacterFiles();
            for (int i = 0; i < chars.Count; i++) cmb.Items.Add(chars[i].Name);
            if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
            bar.Controls.Add(cmb);

            FlatButton btn = new FlatButton();
            btn.Text = "放入";
            btn.Small = true;
            btn.Location = new Point(292, 3);
            btn.Size = new Size(136, 32);
            btn.Click += delegate
            {
                if (chars.Count == 0)
                {
                    MessageBox.Show(this, "未找到角色存档（*.char）。", "无法放入",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (ItemWriter.IsGameRunning())
                {
                    MessageBox.Show(this, "游戏正在运行。\r\n请先完全退出游戏，否则改动会在退出时被覆盖。",
                        "请先退出游戏", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                SaveReader.CharFileInfo ci = chars[cmb.SelectedIndex < 0 ? 0 : cmb.SelectedIndex];
                DialogResult ans = MessageBox.Show(this,
                    "将「" + it.Name + "」放入角色 " + ci.Name + " 的个人仓库？\r\n\r\n" +
                    "操作前会自动备份为同名 .itembak 文件。",
                    "确认写入", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (ans != DialogResult.Yes) return;

                ItemWriter.InjectResult res = ItemWriter.AddToCharacterStash(it, ci.Path, roll);
                if (res.Ok)
                {
                    MessageBox.Show(this, res.Message + "\r\n\r\n备份：" + res.BackupPath +
                        "\r\n\r\n重新进入游戏即可在仓库中看到。",
                        "写入成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    Close();
                }
                else
                {
                    MessageBox.Show(this, res.Message, "写入失败",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            bar.Controls.Add(btn);
        }
    }
}
