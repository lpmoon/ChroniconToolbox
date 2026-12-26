// Chronicon 工具箱 —— 迷雾开关页面
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

using ChroniconToolbox.Core;
using ChroniconToolbox.Data;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.UI.Pages
{
    internal sealed class FogPage : Panel
    {
        private const int VkF8 = 0x77;
        private const int ContentW = 864;
        private const int ContentH = 680;

        private ToggleSwitch fogToggle;
        private StatusCard statusCard;
        private Label messageLabel;

        private GameProc gameProcess;
        private MinimapFog fogReader;
        private bool isF8Down;
        private bool isInfoReady;
        private bool isMessageShown;
        private string snapshotFile;
        private ulong slotRva;
        private string locateNote;

        public FogPage()
        {
            snapshotFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fog_snapshot.bin");
            slotRva = ToolSettings.FogSlotRva;
            BackColor = UiTheme.BgColor;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            BuildUi();
        }

        private void BuildUi()
        {
            Label lblTitle = new Label();
            lblTitle.Text = Loc.T("迷雾开关", "Fog Toggle");
            lblTitle.Font = UiTheme.Ui(18f, FontStyle.Bold);
            lblTitle.ForeColor = UiTheme.ColTxt;
            lblTitle.BackColor = UiTheme.BgColor;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(40, 22);
            Controls.Add(lblTitle);

            Label lblBrand = new Label();
            lblBrand.Text = "Chronicon";
            lblBrand.Font = UiTheme.Ui(10f);
            lblBrand.ForeColor = UiTheme.ColSub;
            lblBrand.BackColor = UiTheme.BgColor;
            lblBrand.AutoSize = false;
            lblBrand.TextAlign = ContentAlignment.MiddleRight;
            lblBrand.Location = new Point(710, 28);
            lblBrand.Size = new Size(112, 24);
            Controls.Add(lblBrand);

            fogToggle = new ToggleSwitch();
            fogToggle.Location = new Point((ContentW - 300) / 2, 98);
            fogToggle.Size = new Size(300, 84);
            fogToggle.Toggled += delegate { ToggleFog(); };
            Controls.Add(fogToggle);

            statusCard = new StatusCard();
            statusCard.Location = new Point((ContentW - 376) / 2, 228);
            statusCard.Size = new Size(376, 128);
            Controls.Add(statusCard);

            messageLabel = new Label();
            messageLabel.Text = Loc.T("正在连接 Chronicon.exe ...", "Connecting to Chronicon.exe ...");
            messageLabel.Font = UiTheme.Ui(9f);
            messageLabel.ForeColor = UiTheme.ColSub;
            messageLabel.BackColor = UiTheme.BgColor;
            messageLabel.AutoSize = false;
            messageLabel.Location = new Point((ContentW - 440) / 2, 376);
            messageLabel.Size = new Size(440, 54);
            Controls.Add(messageLabel);

            Label lblTip = new Label();
            lblTip.Text = Loc.T("点击开关切换 · 快捷键 F8（游戏内也生效）· 切换后按 ESC 开/关一次菜单即可刷新地图",
                "Click the switch or press F8 (works in game) · press ESC twice to refresh the map after toggling");
            lblTip.Font = UiTheme.Ui(9f);
            lblTip.ForeColor = UiTheme.ColDim;
            lblTip.BackColor = UiTheme.BgColor;
            lblTip.AutoSize = false;
            lblTip.TextAlign = ContentAlignment.MiddleCenter;
            lblTip.Location = new Point(0, 632);
            lblTip.Size = new Size(ContentW, 22);
            Controls.Add(lblTip);
        }

        public void Poll()
        {
            // F8 全局热键
            try
            {
                bool down = (Native.GetAsyncKeyState(VkF8) & 0x8000) != 0;
                if (down && !isF8Down) ToggleFog();
                isF8Down = down;
            }
            catch { }

            try
            {
                if (gameProcess == null || !gameProcess.IsAlive())
                {
                    Detach();
                    if (!Attach())
                    {
                        fogToggle.SetState(false, false);
                        return;
                    }
                }
                bool changed = fogReader.RefreshInfo();
                byte[] raw;
                int cnt = fogReader.CountExplored(out raw);
                statusCard.SetStatus(Loc.T("已连接 · PID ", "Connected · PID ") + gameProcess.Pid,
                               fogReader.Width + " × " + fogReader.Height,
                               cnt + " / " + (fogReader.Width * fogReader.Height));

                if (fogReader.Revealed)
                {
                    if (!isMessageShown) SetMessage(Loc.T("迷雾已开启（全图显示中）。点击开关或按 F8 关闭。",
                        "Fog is revealed (full map shown). Click the switch or press F8 to turn off."), UiTheme.ColGreen);
                    isMessageShown = true;
                }
                else
                {
                    if (isMessageShown || changed) SetMessage(Loc.T("迷雾为正常状态。点击开关或按 F8 开启全图。",
                        "Fog is normal. Click the switch or press F8 to reveal the full map."), UiTheme.ColSub);
                    isMessageShown = false;
                }
                if (changed && !fogReader.Revealed && isInfoReady)
                    SetMessage(Loc.T("检测到切换了区域，已按新关卡重新读取。", "Area change detected; reloaded for the new level."), UiTheme.ColSub);
                isInfoReady = true;

                // 自动重定位提示优先显示一次
                if (locateNote != null)
                {
                    SetMessage(locateNote, UiTheme.ColGreen);
                    locateNote = null;
                }

                if (fogToggle.On != fogReader.Revealed)
                    fogToggle.SetState(fogReader.Revealed, false);
            }
            catch (Exception ex)
            {
                Detach();
                statusCard.SetStatus(Loc.T("未连接", "Disconnected"), "—", "—");
                SetMessage(Loc.T("连接中断：", "Connection lost: ") + ex.Message, UiTheme.ColAmber);
                fogToggle.SetState(false, false);
            }
        }

        public void Shutdown()
        {
            Detach();
        }

        private void SetMessage(string text, Color color)
        {
            messageLabel.Text = text;
            messageLabel.ForeColor = color;
        }

        private bool Attach()
        {
            if (gameProcess != null) return true;
            try
            {
                gameProcess = GameProc.Attach(GameProc.ProcessName);
            }
            catch (Exception ex)
            {
                statusCard.SetStatus(Loc.T("未连接", "Disconnected"), "—", "—");
                SetMessage(ex.Message, UiTheme.ColSub);
                return false;
            }

            try
            {
                // 先用缓存槽位验证；失败（通常是游戏升级导致地址搬迁）再全量扫描重定位
                GridLocator.Result res = GridLocator.Verify(gameProcess, slotRva);
                if (!res.Ok)
                {
                    SetMessage(Loc.T("迷雾地址已失效，正在自动重新定位…", "Fog address is stale; relocating automatically..."), UiTheme.ColAmber);
                    Application.DoEvents();
                    res = GridLocator.Locate(gameProcess);
                    if (res.Ok)
                    {
                        slotRva = res.SlotRva;
                        ToolSettings.FogSlotRva = slotRva;
                        ToolSettings.Save();
                        locateNote = Loc.T("已自动重定位迷雾地址：0x", "Fog address relocated: 0x") + slotRva.ToString("x")
                            + Loc.T("（", " (") + res.Width + "×" + res.Height + Loc.T("，耗时 ", ", took ") + res.ElapsedMs + "ms)";
                    }
                }
                if (!res.Ok) throw new Exception(Loc.T("迷雾地址定位失败：", "Failed to locate fog address: ") + res.Detail);

                fogReader = new MinimapFog(gameProcess, snapshotFile, slotRva);
                return true;
            }
            catch (Exception ex)
            {
                if (gameProcess != null)
                {
                    try { gameProcess.Dispose(); }
                    catch { }
                }
                gameProcess = null;
                fogReader = null;
                statusCard.SetStatus(Loc.T("未连接", "Disconnected"), "—", "—");
                SetMessage(ex.Message, UiTheme.ColSub);
                return false;
            }
        }

        // 自动让游戏重绘地图：先投递一次 ESC 打开暂停菜单，稍后再投递一次关掉。
        private void NudgeMapRefresh()
        {
            if (gameProcess == null) return;
            if (!gameProcess.SendEscape()) return;
            Timer closeTimer = new Timer();
            closeTimer.Interval = 320;
            closeTimer.Tick += delegate
            {
                closeTimer.Stop();
                closeTimer.Dispose();
                if (gameProcess != null) gameProcess.SendEscape();
            };
            closeTimer.Start();
        }

        private void Detach()
        {
            if (gameProcess != null)
            {
                try { gameProcess.Dispose(); }
                catch { }
            }
            gameProcess = null;
            fogReader = null;
            isInfoReady = false;
        }

        private void ToggleFog()
        {
            if (gameProcess == null && !Attach())
            {
                fogToggle.SetState(false, false);
                return;
            }
            try
            {
                if (!fogReader.Revealed)
                {
                    if (fogReader.Reveal())
                    {
                        SetMessage(Loc.T("已开启：全部格子标记为已探索，正在自动刷新地图...",
                            "Enabled: all cells marked as explored; refreshing the map..."), UiTheme.ColGreen);
                        NudgeMapRefresh();
                    }
                }
                else
                {
                    if (fogReader.Restore())
                    {
                        SetMessage(Loc.T("已关闭：探索状态已写回开启前的快照，正在自动刷新地图...",
                            "Disabled: exploration state restored from the snapshot; refreshing the map..."), UiTheme.ColTxt);
                        NudgeMapRefresh();
                    }
                    else
                        SetMessage(Loc.T("没有找到可还原的快照（请先开启一次）。", "No snapshot to restore (enable the fog once first)."), UiTheme.ColAmber);
                }
            }
            catch (Exception ex)
            {
                SetMessage(Loc.T("操作失败：", "Operation failed: ") + ex.Message, UiTheme.ColAmber);
            }
            fogToggle.SetState(fogReader != null && fogReader.Revealed, false);
        }
    }
}
