// Chronicon 工具箱 —— 生成物品的自定义属性对话框
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.UI.Dialogs
{
    internal sealed class StatEditorForm : Form
    {
        // 附加属性候选（名称取自 enchants 表，与游戏内词条一一对应）
        private static readonly string[] AttrNames = new string[]
        {
            "（不添加）",
            "生命值", "魔法值", "伤害", "移动速度", "攻击速度", "生命回复", "魔法回复",
            "荆棘", "闪避", "吸取生命", "吸取魔法", "暴击概率", "暴击伤害", "击退", "效果持续时间",
            "物理伤害", "火焰伤害", "冰霜伤害", "毒素伤害", "闪电伤害", "神圣伤害", "暗影伤害",
            "全能", "物理抗性", "火焰抗性", "冰霜抗性", "毒素抗性", "闪电抗性",
            "神圣抗性", "暗影抗性", "全抗性",
            "冷却时间减少", "魔法值消耗减少", "药剂效果", "光照范围",
            "拾取范围", "拾取强度", "寻宝值", "经验值"
        };

        private static readonly string[] AttrNamesEn = new string[]
        {
            "(none)",
            "Health", "Mana", "Damage", "Move speed", "Attack speed", "Health regen", "Mana regen",
            "Thorns", "Dodge", "Life leech", "Mana leech", "Crit chance", "Crit damage", "Knockback", "Effect duration",
            "Physical damage", "Fire damage", "Frost damage", "Poison damage", "Lightning damage", "Holy damage", "Shadow damage",
            "Omni", "Physical resist", "Fire resist", "Frost resist", "Poison resist", "Lightning resist",
            "Holy resist", "Shadow resist", "All resist",
            "Cooldown reduction", "Mana cost reduction", "Potion effect", "Light radius",
            "Pickup range", "Pickup power", "Magic find", "Experience"
        };

        private TextBox hpBox;
        private TextBox mpBox;
        private TextBox dmgBox;
        private TextBox aspdBox;
        private TextBox critcBox;
        private ComboBox[] extraNames = new ComboBox[5];
        private TextBox[] extraVals = new TextBox[5];
        private Label hintLabel;

        public ItemRoll Roll;

        public StatEditorForm(ItemRecord it, ItemRoll current)
        {
            Text = Loc.T("自定义属性 · ", "Custom stats · ") + (it == null ? "" : it.Name);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(452, 470);
            BackColor = UiTheme.BgColor;
            ForeColor = UiTheme.ColTxt;
            Font = UiTheme.Ui(9f);
            BuildUi(it, current);
            if (UiTheme.DpiScale != 1f) Scale(new SizeF(UiTheme.DpiScale, UiTheme.DpiScale));
        }

        private void BuildUi(ItemRecord it, ItemRoll cur)
        {
            Label t1 = SectionLabel(Loc.T("基础属性（剑固定带攻击速度与暴击概率；留空则随机）",
                "Base stats (swords include attack speed & crit chance; blank = random)"), 18);
            Controls.Add(t1);

            hpBox = AddRow(Loc.T("生命", "Health"), 44);
            mpBox = AddRow(Loc.T("魔法", "Mana"), 74);
            dmgBox = AddRow(Loc.T("伤害", "Damage"), 104);
            aspdBox = AddRow(Loc.T("攻击速度 %", "Attack speed %"), 134);
            critcBox = AddRow(Loc.T("暴击概率 %", "Crit chance %"), 164);

            // 剑类默认带攻速与暴击概率
            bool isSword = it != null && it.Type == 21;
            if (isSword)
            {
                aspdBox.Text = "100";
                critcBox.Text = "5";
            }

            Label t2 = SectionLabel(Loc.T("附加属性（最多 5 条）", "Extra stats (up to 5)"), 204);
            Controls.Add(t2);

            for (int i = 0; i < 5; i++)
            {
                int y = 230 + i * 34;
                extraNames[i] = new ComboBox();
                extraNames[i].DropDownStyle = ComboBoxStyle.DropDownList;
                extraNames[i].Location = new Point(20, y);
                extraNames[i].Size = new Size(180, 24);
                extraNames[i].BackColor = UiTheme.CardColor;
                extraNames[i].ForeColor = UiTheme.ColInput;
                for (int k = 0; k < AttrNames.Length; k++)
                    extraNames[i].Items.Add(Loc.English && k < AttrNamesEn.Length ? AttrNamesEn[k] : AttrNames[k]);
                extraNames[i].SelectedIndex = 0;
                extraNames[i].DropDownHeight = 260;
                Controls.Add(extraNames[i]);

                extraVals[i] = new TextBox();
                extraVals[i].Location = new Point(212, y);
                extraVals[i].Size = new Size(120, 24);
                extraVals[i].BackColor = UiTheme.CardColor;
                extraVals[i].ForeColor = UiTheme.ColInput;
                extraVals[i].BorderStyle = BorderStyle.FixedSingle;
                Controls.Add(extraVals[i]);
            }

            hintLabel = new Label();
            hintLabel.Location = new Point(20, 400);
            hintLabel.Size = new Size(412, 20);
            hintLabel.ForeColor = UiTheme.ColDim;
            hintLabel.Text = Loc.T("数值单位与游戏内显示一致（百分比属性直接填数字）",
                "Units match the in-game display (enter plain numbers for percentage stats)");
            Controls.Add(hintLabel);

            FlatButton cancel = new FlatButton();
            cancel.Text = Loc.T("取消", "Cancel");
            cancel.Small = true;
            cancel.Location = new Point(212, 424);
            cancel.Size = new Size(100, 32);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(cancel);

            FlatButton ok = new FlatButton();
            ok.Text = Loc.T("确定", "OK");
            ok.Small = true;
            ok.Location = new Point(324, 424);
            ok.Size = new Size(108, 32);
            ok.Click += delegate { Collect(); };
            Controls.Add(ok);

            if (cur != null) Fill(cur);
        }

        private Label SectionLabel(string text, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = false;
            l.Location = new Point(20, y);
            l.Size = new Size(412, 20);
            l.ForeColor = UiTheme.ColSub;
            return l;
        }

        private TextBox AddRow(string caption, int y)
        {
            Label l = new Label();
            l.Text = caption;
            l.AutoSize = false;
            l.Location = new Point(20, y + 3);
            l.Size = new Size(120, 20);
            l.ForeColor = UiTheme.ColTxt;
            Controls.Add(l);

            TextBox t = new TextBox();
            t.Location = new Point(148, y);
            t.Size = new Size(120, 24);
            t.BackColor = UiTheme.CardColor;
            t.ForeColor = UiTheme.ColInput;
            t.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(t);
            return t;
        }

        private void Fill(ItemRoll r)
        {
            hpBox.Text = Fmt(r.Hp);
            mpBox.Text = Fmt(r.Mp);
            dmgBox.Text = Fmt(r.Dmg);
            aspdBox.Text = Fmt(r.Aspd);
            critcBox.Text = Fmt(r.Critc);
            for (int i = 0; i < r.Extras.Count && i < 5; i++)
            {
                string nm = ItemMeta.GetEnchantNameZh(r.Extras[i].Key);
                int idx = Array.IndexOf(AttrNames, nm);
                if (idx > 0) extraNames[i].SelectedIndex = idx;
                extraVals[i].Text = Fmt(r.Extras[i].Value);
            }
        }

        private void Collect()
        {
            ItemRoll r = new ItemRoll();
            r.Hp = ParseD(hpBox.Text);
            r.Mp = ParseD(mpBox.Text);
            r.Dmg = ParseD(dmgBox.Text);
            r.Aspd = ParseD(aspdBox.Text);
            r.Critc = ParseD(critcBox.Text);

            for (int i = 0; i < 5; i++)
            {
                if (extraNames[i].SelectedIndex <= 0) continue;
                double v = ParseD(extraVals[i].Text);
                if (v <= 0) continue;
                int si = extraNames[i].SelectedIndex;
                if (si <= 0 || si >= AttrNames.Length) continue;
                int id = ItemMeta.FindEnchantIdByName(AttrNames[si]);
                if (id <= 0) continue;
                r.Extras.Add(new KeyValuePair<int, double>(id, v));
            }

            Roll = r;
            DialogResult = DialogResult.OK;
        }

        private static double ParseD(string s)
        {
            double v;
            if (double.TryParse((s == null ? "" : s.Trim()), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v))
                return v;
            return 0;
        }

        private static string Fmt(double v)
        {
            return v <= 0 ? "" : v.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
