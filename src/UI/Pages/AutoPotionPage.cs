// Chronicon 工具箱 —— 自动喝药页面
// 血量地址不固定（堆内存、无稳定指针链），采用“填总血量 → 精确搜索”定位；
// 定位成功后记录总血量，下次游戏重启可自动按该值重新定位。
// 喝药快捷键由用户填写，未填写或不满足前置条件时无法启用。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

using ChroniconToolbox.Core;
using ChroniconToolbox.Data;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.UI.Pages
{
    internal sealed class AutoPotionPage : Panel
    {
        private GameProc gameProcess;
        private ToggleSwitch enableToggle;
        private TextBox thresholdBox;
        private TextBox maxHpBox;
        private TextBox keyBox;
        private FlatButton locateButton;
        private ListBox candidateList;
        private Label statusLabel;
        private List<HpLocator.Candidate> candidates = new List<HpLocator.Candidate>();
        private bool locating;
        private int autoTriedPid;
        private int locatePid;   // 最近一次定位扫描的进程号
        private readonly Timer pollTimer;
        // 喝药对象跨轮询复用：它记录上次喝药时间，每次轮询新建会让冷却失效
        private AutoPotion autoPotion;
        private ulong autoPotionHp;
        private ulong autoPotionMaxHp;
        private int autoPotionVk;

        public AutoPotionPage()
        {
            BackColor = UiTheme.BgColor;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            Label lblTitle = new Label();
            lblTitle.Text = Loc.T("自动喝药", "Auto Potion");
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

            Controls.Add(MakeLabel(Loc.T("启用自动喝药", "Enable auto potion"), 30, 70));

            enableToggle = new ToggleSwitch();
            enableToggle.Location = new Point(30, 94);
            enableToggle.Size = new Size(300, 84);
            enableToggle.Toggled += delegate { OnToggleEnable(); };
            Controls.Add(enableToggle);

            Controls.Add(MakeLabel(Loc.T("触发阈值（血量百分比 0~100）", "Trigger threshold (HP % 0~100)"), 30, 196));

            thresholdBox = MakeInput(30, 220, 80);
            thresholdBox.TextAlign = HorizontalAlignment.Center;
            Controls.Add(thresholdBox);

            FlatButton btnSaveThreshold = new FlatButton();
            btnSaveThreshold.Text = Loc.T("保存阈值", "Save threshold");
            btnSaveThreshold.Location = new Point(122, 216);
            btnSaveThreshold.Size = new Size(100, 34);
            btnSaveThreshold.Click += delegate { SaveThreshold(); };
            Controls.Add(btnSaveThreshold);

            Controls.Add(MakeLabel(Loc.T("喝药快捷键", "Potion hotkey"), 340, 196));

            keyBox = MakeInput(340, 220, 56);
            keyBox.TextAlign = HorizontalAlignment.Center;
            keyBox.MaxLength = 1;
            keyBox.CharacterCasing = CharacterCasing.Upper;
            keyBox.KeyPress += delegate(object s, KeyPressEventArgs e)
            {
                if (!char.IsLetterOrDigit(e.KeyChar) && e.KeyChar != (char)8) e.Handled = true;
            };
            keyBox.TextChanged += delegate { SaveKey(); };
            Controls.Add(keyBox);

            Label lblKeyTip = new Label();
            lblKeyTip.Text = Loc.T("（单个字母或数字，必填）", "(single letter or digit, required)");
            lblKeyTip.Font = UiTheme.Ui(8.5f);
            lblKeyTip.ForeColor = UiTheme.ColDim;
            lblKeyTip.BackColor = UiTheme.BgColor;
            lblKeyTip.AutoSize = true;
            lblKeyTip.Location = new Point(404, 226);
            Controls.Add(lblKeyTip);

            Controls.Add(MakeLabel(Loc.T("生命上限（游戏界面斜杠后的数字，填了才能精确定位）", "Max HP (number after the slash in game UI; needed for precise locate)"), 30, 264));

            maxHpBox = MakeInput(30, 288, 110);
            maxHpBox.TextAlign = HorizontalAlignment.Center;
            Controls.Add(maxHpBox);

            locateButton = new FlatButton();
            locateButton.Text = Loc.T("定位血量地址", "Locate HP address");
            locateButton.Accent = true;
            locateButton.Location = new Point(152, 284);
            locateButton.Size = new Size(132, 34);
            locateButton.Click += delegate { StartLocate(false); };
            Controls.Add(locateButton);

            FlatButton btnList = new FlatButton();
            btnList.Text = Loc.T("全部候选", "All candidates");
            btnList.Location = new Point(296, 284);
            btnList.Size = new Size(112, 34);
            btnList.Click += delegate { StartLocate(true); };
            Controls.Add(btnList);

            Controls.Add(MakeLabel(Loc.T("定位结果（双击选中要使用的一条）", "Results (double-click one to use)"), 30, 328));

            candidateList = new ListBox();
            candidateList.BorderStyle = BorderStyle.None;
            candidateList.BackColor = UiTheme.InputColor;
            candidateList.ForeColor = UiTheme.ColTxt;
            candidateList.Font = UiTheme.Ui(9f);
            candidateList.Location = new Point(30, 352);
            candidateList.Size = new Size(800, 118);
            candidateList.DoubleClick += delegate { ApplySelectedCandidate(); };
            Controls.Add(candidateList);

            statusLabel = new Label();
            statusLabel.AutoSize = false;
            statusLabel.BackColor = UiTheme.BgColor;
            statusLabel.ForeColor = UiTheme.ColSub;
            statusLabel.Font = UiTheme.Ui(9f);
            statusLabel.Location = new Point(30, 478);
            statusLabel.Size = new Size(800, 44);
            Controls.Add(statusLabel);

            Label lblHelp = new Label();
            lblHelp.AutoSize = false;
            lblHelp.BackColor = UiTheme.BgColor;
            lblHelp.ForeColor = UiTheme.ColDim;
            lblHelp.Font = UiTheme.Ui(8.8f);
            lblHelp.Location = new Point(30, 528);
            lblHelp.Size = new Size(800, 132);
            lblHelp.Text = Loc.T(
                "使用步骤：\r\n"
                + "1. 填写“喝药快捷键”：填游戏里喝药绑定的那个键（单个字母或数字，如 X）。不填无法启用。\r\n"
                + "2. 看游戏界面血量（如 28199 / 29069），把斜杠后的 29069 填入“生命上限”。\r\n"
                + "3. 让角色处于非满血状态，点“定位血量地址”，等约 1 秒验证完成后在结果里双击选中一条。\r\n"
                + "4. 打开“启用自动喝药”：工具每 1 秒检测一次血量，低于阈值时自动发送快捷键（不抢焦点）。\r\n"
                + "提示：地址仅在本次游戏进程内有效；重启游戏后会用记住的生命上限自动重新定位一次。",
                "Steps:\r\n"
                + "1. Set Potion hotkey: the key bound to potions in game (single letter or digit, e.g. X). Required to enable.\r\n"
                + "2. Check the HP in game (e.g. 28199 / 29069) and enter the number after the slash into Max HP.\r\n"
                + "3. Be below full HP, click Locate HP address, wait ~1s for verification, then double-click one result.\r\n"
                + "4. Turn on Enable auto potion: checks HP every second and sends the hotkey below the threshold (no focus steal).\r\n"
                + "Note: addresses are valid only in the current game process; after a restart it relocates using the saved Max HP.");
            Controls.Add(lblHelp);

            thresholdBox.Text = ToolSettings.AutoPotionThreshold.ToString("0");
            if (ToolSettings.AutoPotionMaxHpValue > 0)
                maxHpBox.Text = ToolSettings.AutoPotionMaxHpValue.ToString("0.#");
            keyBox.Text = ToolSettings.AutoPotionKey;

            pollTimer = new Timer();
            pollTimer.Interval = 1000;   // 血量检测周期：1 秒
            pollTimer.Tick += delegate { Poll(); };

            // 启动时若上次处于启用状态，校验通过才继续
            if (ToolSettings.AutoPotionEnabled)
            {
                if (ValidateBeforeEnable() == null)
                {
                    pollTimer.Start();
                }
                else
                {
                    ToolSettings.AutoPotionEnabled = false;
                    ToolSettings.Save();
                }
            }
            RefreshState();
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

        private static TextBox MakeInput(int x, int y, int w)
        {
            TextBox t = new TextBox();
            t.BorderStyle = BorderStyle.FixedSingle;
            t.BackColor = UiTheme.InputColor;
            t.ForeColor = UiTheme.ColTxt;
            t.Font = UiTheme.Mono(10f);
            t.Location = new Point(x, y);
            t.Size = new Size(w, 26);
            return t;
        }

        // ------------------------------------------------------------ 参数保存
        private void SaveThreshold()
        {
            double th;
            if (!double.TryParse(thresholdBox.Text.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out th) || th < 0 || th > 100)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = Loc.T("阈值需为 0~100 之间的数字。", "Threshold must be a number between 0 and 100.");
                return;
            }
            ToolSettings.AutoPotionThreshold = th;
            ToolSettings.Save();
            RefreshState();
            statusLabel.ForeColor = UiTheme.ColGreen;
            statusLabel.Text = string.Format(Loc.T("阈值已保存为 {0:0.#}%。", "Threshold saved as {0:0.#}%."), th);
        }

        private void SaveKey()
        {
            string v = keyBox.Text.Trim();
            if (v.Length == 0)
            {
                ToolSettings.AutoPotionKey = "";
                ToolSettings.Save();
                return;
            }
            if (AutoPotion.ParseKey(v) <= 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = Loc.T("喝药快捷键只能是单个字母或数字。", "Potion hotkey must be a single letter or digit.");
                return;
            }
            ToolSettings.AutoPotionKey = v.ToUpperInvariant();
            ToolSettings.Save();
        }

        // ------------------------------------------------------------ 开关校验
        // 返回空字符串表示可以启用，否则返回不能启用的原因
        private string ValidateBeforeEnable()
        {
            if (AutoPotion.ParseKey(ToolSettings.AutoPotionKey) <= 0)
            {
                return Loc.T("请先填写“喝药快捷键”（单个字母或数字），否则无法启用。",
                    "Please set the Potion hotkey (a single letter or digit) first; it is required to enable.");
            }
            if (ToolSettings.ParseAddress(ToolSettings.AutoPotionHpAddr) == 0
                || ToolSettings.ParseAddress(ToolSettings.AutoPotionMaxHpAddr) == 0)
            {
                return Loc.T("尚未定位血量地址，无法启用。请填写生命上限后点“定位血量地址”。",
                    "HP address is not located yet. Enter Max HP and click Locate HP address.");
            }
            return "";
        }

        private void OnToggleEnable()
        {
            if (enableToggle.On)
            {
                string err = ValidateBeforeEnable();
                if (err.Length > 0)
                {
                    enableToggle.SetState(false, false);
                    ToolSettings.AutoPotionEnabled = false;
                    ToolSettings.Save();
                    statusLabel.ForeColor = UiTheme.ColAmber;
                    statusLabel.Text = err;
                    return;
                }
            }
            ToolSettings.AutoPotionEnabled = enableToggle.On;
            ToolSettings.Save();
            if (ToolSettings.AutoPotionEnabled) pollTimer.Start();
            else pollTimer.Stop();
            RefreshState();
        }

        // ------------------------------------------------------------ 定位
        private void StartLocate(bool forceScanAll)
        {
            if (locating) return;
            int pid = GameProc.FindPid(GameProc.ProcessName);
            if (pid == 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = Loc.T("未找到 Chronicon.exe，请先启动游戏并进入关卡。", "Chronicon.exe not found; start the game and enter a level first.");
                return;
            }
            double maxVal = 0;
            double.TryParse(maxHpBox.Text.Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out maxVal);
            RunLocate(maxVal, forceScanAll);
        }

        // 一次定位的结果：由后台线程算好后交回 UI 线程
        private sealed class LocateOutcome
        {
            public List<HpLocator.Candidate> Candidates = new List<HpLocator.Candidate>();
            public int Pid;
            public long ScannedBytes;
            public string Error = "";
            public string Failure = "";   // 扫描过程抛出的异常消息
        }

        // 扫描要读整个进程内存，中间还有两次 1.2 秒的等待，放到后台线程执行，界面保持响应。
        private void RunLocate(double maxVal, bool forceScanAll)
        {
            locating = true;
            locateButton.Enabled = false;
            locateButton.Text = Loc.T("定位中...", "Locating...");
            statusLabel.ForeColor = UiTheme.ColSub;
            statusLabel.Text = maxVal > 0 && !forceScanAll
                ? string.Format(Loc.T("正在按生命上限 {0:0} 搜索内存...", "Searching memory for Max HP {0:0}..."), maxVal)
                : Loc.T("正在扫描内存（全量模式，稍慢）...", "Scanning memory (full scan, slower)...");
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                FinishLocate(ScanGame(maxVal, forceScanAll));
            });
        }

        // 在后台线程执行：使用独立的进程句柄，不碰页面上的 gameProcess（轮询还在用它）
        private static LocateOutcome ScanGame(double maxVal, bool forceScanAll)
        {
            LocateOutcome o = new LocateOutcome();
            try
            {
                using (GameProc p = GameProc.Attach(GameProc.ProcessName))
                {
                    o.Pid = p.Pid;
                    HpLocator.LocateResult r = (maxVal > 0 && !forceScanAll)
                        ? HpLocator.LocateByValue(p, maxVal)
                        : HpLocator.Locate(p);
                    o.Candidates = r.Confirmed;
                    o.ScannedBytes = r.ScannedBytes;
                    o.Error = r.Error;
                }
                // 按血量比例从高到低排，最可能是当前血量的排在最前
                o.Candidates.Sort(delegate(HpLocator.Candidate a, HpLocator.Candidate b)
                {
                    double ra = a.MaxValue > 0 ? a.HpValue / a.MaxValue : 0;
                    double rb = b.MaxValue > 0 ? b.HpValue / b.MaxValue : 0;
                    return rb.CompareTo(ra);
                });
            }
            catch (Exception ex)
            {
                o.Failure = ex.Message;
            }
            return o;
        }

        // 回到 UI 线程展示结果；窗口已关闭时不再回调
        private void FinishLocate(LocateOutcome o)
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate { ApplyLocateOutcome(o); });
            }
            catch (InvalidOperationException)
            {
                // 句柄正在销毁，放弃这次结果
            }
        }

        private void ApplyLocateOutcome(LocateOutcome o)
        {
            locateButton.Enabled = true;
            locateButton.Text = Loc.T("定位血量地址", "Locate HP address");
            locating = false;
            if (o.Failure.Length > 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = Loc.T("定位失败：", "Locate failed: ") + o.Failure;
                return;
            }
            candidates = o.Candidates;
            locatePid = o.Pid;
            candidateList.Items.Clear();
            for (int i = 0; i < candidates.Count; i++) candidateList.Items.Add(candidates[i].Describe());

            if (candidates.Count == 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = o.Error.Length > 0 ? o.Error : Loc.T("未找到候选。", "No candidates found.");
            }
            else if (candidates.Count == 1)
            {
                candidateList.SelectedIndex = 0;
                ApplySelectedCandidate();
                statusLabel.Text = Loc.T("已自动选中唯一候选：", "Automatically selected the only candidate: ") + candidates[0].Describe();
            }
            else
            {
                candidateList.SelectedIndex = 0;
                statusLabel.ForeColor = o.Error.Length > 0 ? UiTheme.ColAmber : UiTheme.ColGreen;
                statusLabel.Text = o.Error.Length > 0
                    ? o.Error
                    : string.Format(Loc.T("找到 {0} 个候选（扫描 {1:0.0} MB），请双击最符合实际血量的一条。",
                        "Found {0} candidates (scanned {1:0.0} MB); double-click the one matching your current HP."),
                        candidates.Count, o.ScannedBytes / 1048576.0);
            }
        }

        private void AttachGame()
        {
            if (gameProcess != null)
            {
                try { gameProcess.Dispose(); } catch { }
                gameProcess = null;
            }
            gameProcess = GameProc.Attach(GameProc.ProcessName);
            autoPotion = null;   // 进程对象已更换，旧实例还持有已释放的句柄
        }

        private void ApplySelectedCandidate()
        {
            int idx = candidateList.SelectedIndex;
            if (idx < 0 || idx >= candidates.Count) return;
            HpLocator.Candidate c = candidates[idx];
            ToolSettings.AutoPotionHpAddr = "0x" + c.HpAddr.ToString("X");
            ToolSettings.AutoPotionMaxHpAddr = "0x" + c.MaxAddr.ToString("X");
            ToolSettings.AutoPotionPid = locatePid;
            ToolSettings.AutoPotionMaxHpValue = c.MaxValue;   // 记住生命上限，下次自动定位
            ToolSettings.Save();
            maxHpBox.Text = c.MaxValue.ToString("0.#");
            RefreshState();
            statusLabel.ForeColor = UiTheme.ColGreen;
            statusLabel.Text = Loc.T("已选中：", "Selected: ") + c.Describe() + "\r\n" + Loc.T("现在可以打开“启用自动喝药”开关。", "You can now turn on Enable auto potion.");
        }

        // ------------------------------------------------------------ 轮询（1 秒）
        private void Poll()
        {
            if (!ToolSettings.AutoPotionEnabled) return;
            if (locating) return;   // 定位期间不轮询，避免覆盖"正在搜索"的提示

            int vk = AutoPotion.ParseKey(ToolSettings.AutoPotionKey);
            if (vk <= 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = Loc.T("未填写喝药快捷键，功能不可用。", "Potion hotkey is not set; feature unavailable.");
                return;
            }

            ulong hp = ToolSettings.ParseAddress(ToolSettings.AutoPotionHpAddr);
            ulong maxHp = ToolSettings.ParseAddress(ToolSettings.AutoPotionMaxHpAddr);
            if (hp == 0 || maxHp == 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = Loc.T("尚未定位血量地址，功能不可用。", "HP address is not located yet; feature unavailable.");
                return;
            }

            int pid = GameProc.FindPid(GameProc.ProcessName);
            if (pid == 0)
            {
                statusLabel.ForeColor = UiTheme.ColSub;
                statusLabel.Text = Loc.T("未连接到 Chronicon.exe（请先启动游戏）。", "Not connected to Chronicon.exe (start the game first).");
                return;
            }

            // 游戏重启后地址失效：用记住的生命上限自动重新定位一次
            if (ToolSettings.AutoPotionPid != 0 && pid != ToolSettings.AutoPotionPid)
            {
                if (autoTriedPid != pid)
                {
                    autoTriedPid = pid;
                    if (ToolSettings.AutoPotionMaxHpValue > 0)
                    {
                        RunLocate(ToolSettings.AutoPotionMaxHpValue, false);
                    }
                    else
                    {
                        statusLabel.ForeColor = UiTheme.ColAmber;
                        statusLabel.Text = Loc.T("游戏进程已变化，请重新填写生命上限并定位。", "Game process changed; enter Max HP and locate again.");
                    }
                }
                return;
            }

            if (gameProcess == null || !gameProcess.IsAlive() || gameProcess.Pid != pid)
            {
                try { AttachGame(); }
                catch { gameProcess = null; }
            }
            if (gameProcess == null) return;

            if (autoPotion == null || autoPotionHp != hp || autoPotionMaxHp != maxHp || autoPotionVk != vk)
            {
                autoPotion = new AutoPotion(gameProcess, hp, maxHp, vk);
                autoPotionHp = hp;
                autoPotionMaxHp = maxHp;
                autoPotionVk = vk;
            }
            AutoPotion ap = autoPotion;
            double pct = ap.GetHpPercent();
            if (pct < 0)
            {
                statusLabel.ForeColor = UiTheme.ColAmber;
                statusLabel.Text = Loc.T("读取血量失败（地址可能已失效），请重新定位。", "Failed to read HP (address may be stale); locate again.");
                return;
            }

            // 生命上限发生变化（换装/洗点）时自动回填，便于下次定位
            double mx;
            try { mx = ap.ReadMaxHp(); }
            catch { mx = 0; }
            if (mx > 0 && Math.Abs(mx - ToolSettings.AutoPotionMaxHpValue) > 0.001)
            {
                ToolSettings.AutoPotionMaxHpValue = mx;
                ToolSettings.Save();
                if (maxHpBox != null) maxHpBox.Text = mx.ToString("0.#");
            }

            bool fired = ap.Tick(ToolSettings.AutoPotionThreshold);
            string keyText = ((char)vk).ToString();
            string txt = string.Format(Loc.T("当前血量 {0:0.#}%　·　阈值 {1:0.#}%　·　按键 {2}　·　{3}",
                "HP {0:0.#}%  ·  threshold {1:0.#}%  ·  key {2}  ·  {3}"),
                pct, ToolSettings.AutoPotionThreshold, keyText,
                fired ? Loc.T("已喝药", "potion used") : (pct < ToolSettings.AutoPotionThreshold ? Loc.T("即将喝药", "potion due") : Loc.T("监控中", "watching")));
            statusLabel.ForeColor = fired ? UiTheme.ColGreen : UiTheme.ColSub;
            statusLabel.Text = txt;
        }

        public void Shutdown()
        {
            pollTimer.Stop();
            if (gameProcess != null)
            {
                try { gameProcess.Dispose(); } catch { }
            }
            gameProcess = null;
        }

        public void RefreshState()
        {
            enableToggle.SetState(ToolSettings.AutoPotionEnabled, false);
            if (candidateList.Items.Count == 0 && statusLabel.Text.Length == 0)
            {
                ulong hp = ToolSettings.ParseAddress(ToolSettings.AutoPotionHpAddr);
                if (hp != 0)
                {
                    statusLabel.ForeColor = UiTheme.ColSub;
                    statusLabel.Text = string.Format(Loc.T("已保存地址（PID {0}，生命上限 {1:0}），重启游戏后会自动重新定位。",
                        "Saved address (PID {0}, max HP {1:0}); it will relocate automatically after a game restart."),
                        ToolSettings.AutoPotionPid, ToolSettings.AutoPotionMaxHpValue);
                }
                else
                {
                    statusLabel.ForeColor = UiTheme.ColSub;
                    statusLabel.Text = Loc.T("填写快捷键与生命上限，定位血量地址后即可启用。", "Enter a hotkey and max HP, locate the HP address, then enable.");
                }
            }
        }
    }
}
