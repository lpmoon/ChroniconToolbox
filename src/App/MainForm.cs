// Chronicon 工具箱 —— 主窗体与程序入口
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;
using ChroniconToolbox.UI;
using ChroniconToolbox.UI.Pages;

namespace ChroniconToolbox
{
    // 主窗口里的一个页面登记项：侧边栏展示用 NavItem 的部分，外加页面工厂与进入/离开时的动作
    internal sealed class PageEntry : NavItem
    {
        public string TitleZh = "";
        public string TitleEn = "";
        public string SubtitleZh = "";
        public string SubtitleEn = "";
        public Func<Control> Create;
        public Action Enter;
        public Action Leave;
    }

    internal sealed class MainForm : Form
    {
        private const int SideW = 176;
        private const int ContentW = 864;
        private const int ContentH = 680;

        private readonly List<PageEntry> pages = new List<PageEntry>();
        private readonly List<Control> pageViews = new List<Control>();
        private Sidebar sidebar;
        private Timer pollingTimer;
        private int addItemIndex;

        public MainForm()
        {
            ToolSettings.Load();
            UiTheme.SetLight(ToolSettings.LightTheme);
            Loc.SetEnglish(string.Equals(ToolSettings.UiLanguage, "en", StringComparison.OrdinalIgnoreCase));
            if (!ToolSettings.IsValidGameDirectory(ToolSettings.GameDirectory))
            {
                string auto = ToolSettings.DetectGameDirectory();
                if (auto.Length > 0)
                {
                    ToolSettings.GameDirectory = auto;
                    ToolSettings.Save();
                }
            }
            // 图标缓存与物品数据一同属于初始化数据；旧版本只缓存过物品数据时补齐图标一次。
            if (GameData.HasInitializedData && !GameData.HasCachedIcons) GameData.EnsureCachedIcons();
            Text = Loc.T("Chronicon 工具箱", "Chronicon Toolbox");
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(UiTheme.ScaleInt(SideW + ContentW), UiTheme.ScaleInt(ContentH));
            BackColor = UiTheme.BgColor;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = false;
            DoubleBuffered = true;
            Font = UiTheme.Ui(9f);

            RegisterPage("迷雾开关", "Fog Toggle", "小地图全图显示", "Reveal the minimap", NavIcon.Fog,
                delegate { return new FogPage(); }, null, null);
            RegisterPage("角色存档", "Character Save", "角色装备、仓库与解锁", "Equipment, stash & unlock", NavIcon.Character,
                delegate { return new EquipmentPage(); },
                delegate
                {
                    EquipmentPage p = Page<EquipmentPage>();
                    p.Reload(false);
                    p.StartAutoReload();
                },
                delegate { Page<EquipmentPage>().StopAutoReload(); });
            RegisterPage("物品图鉴", "Item Library", "游戏全部物品库", "All game items", NavIcon.Book,
                delegate { return new LibraryPage(); },
                delegate { Page<LibraryPage>().EnsureLoaded(); }, null);
            RegisterPage("添加物品", "Add Item", "选择物品并放入个人仓库", "Pick an item and put it into stash", NavIcon.AddItem,
                delegate { return new AddItemPage(); },
                delegate { Page<AddItemPage>().EnsureLoaded(); }, null);
            addItemIndex = pages.Count - 1;
            RegisterPage("共享仓库", "Shared Stash", "解锁、搜索与多选暂存", "Unlock, search & multi-select", NavIcon.Stash,
                delegate { return new StashPage(); },
                delegate { Page<StashPage>().RefreshState(); }, null);
            RegisterPage("无限仓库", "Infinite Stash", "本地物品暂存", "Local item storage", NavIcon.Infinite,
                delegate { return new InfiniteStashPage(); },
                delegate { Page<InfiniteStashPage>().RefreshState(); }, null);
            RegisterPage("角色等级", "Character Level", "英雄 / 专精等级", "Hero / Mastery level", NavIcon.Level,
                delegate { return new LevelPage(); },
                delegate { Page<LevelPage>().RefreshState(); }, null);
            RegisterPage("自动喝药", "Auto Potion", "低血量自动喝药", "Auto-drink when HP is low", NavIcon.Potion,
                delegate { return new AutoPotionPage(); },
                delegate { Page<AutoPotionPage>().RefreshState(); }, null);
            RegisterPage("设置", "Settings", "游戏目录与数据", "Game directory & data", NavIcon.Settings,
                delegate { return new SettingsPage(); },
                delegate { Page<SettingsPage>().RefreshState(); }, null);

            pollingTimer = new Timer();
            pollingTimer.Interval = 450;
            pollingTimer.Tick += delegate { Page<FogPage>().Poll(); };

            BuildPageViews(0);
        }

        // 创建全部页面与侧边栏（主题切换时会在销毁旧页面后重新调用）
        private void BuildPageViews(int index)
        {
            for (int i = 0; i < pages.Count; i++)
            {
                Control view = pages[i].Create();
                view.Location = new Point(SideW, 0);
                view.Size = new Size(ContentW, ContentH);
                if (UiTheme.DpiScale != 1f) view.Scale(new SizeF(UiTheme.DpiScale, UiTheme.DpiScale));
                view.Visible = false;
                pageViews.Add(view);
                Controls.Add(view);
            }

            sidebar = new Sidebar(pages.ConvertAll(delegate(PageEntry p) { return (NavItem)p; }));
            sidebar.Location = new Point(0, 0);
            sidebar.Size = new Size(SideW, ContentH);
            if (UiTheme.DpiScale != 1f) sidebar.Scale(new SizeF(UiTheme.DpiScale, UiTheme.DpiScale));
            sidebar.NavigationChanged += delegate { ShowSection(sidebar.SelectedIndex); };
            Controls.Add(sidebar);
            if (index < 0 || index >= pages.Count) index = 0;
            sidebar.SelectedIndex = index;

            // 设置页改动数据后，依赖数据的页面跟着刷新
            EquipmentPage equipPage = Page<EquipmentPage>();
            LibraryPage libraryPage = Page<LibraryPage>();
            SettingsPage settingsPage = Page<SettingsPage>();
            settingsPage.DataChanged += delegate
            {
                equipPage.ResumeData();
                equipPage.Reload(true);
                libraryPage.ReloadData();
            };
            settingsPage.DataCleared += delegate
            {
                equipPage.ClearData();
                libraryPage.ReloadData();
            };
            settingsPage.ThemeChanged += delegate
            {
                if (IsHandleCreated) BeginInvoke((MethodInvoker)delegate { RebuildForTheme(); });
                else RebuildForTheme();
            };
            libraryPage.ItemAddRequested += delegate(ItemRecord it)
            {
                AddItemPage ap = Page<AddItemPage>();
                ap.SelectItem(it);
                ShowSection(addItemIndex);
            };

            ShowSection(index);
        }

        // 主题切换：按新主题重新创建全部页面与侧边栏，立即生效且不需要重启进程
        private void RebuildForTheme()
        {
            if (IsDisposed || Disposing) return;
            int index = sidebar != null ? sidebar.SelectedIndex : 0;
            if (pollingTimer != null) pollingTimer.Stop();
            EquipmentPage ep = Page<EquipmentPage>();
            if (ep != null) ep.StopAutoReload();
            FogPage fp = Page<FogPage>();
            if (fp != null) fp.Shutdown();
            AutoPotionPage ap = Page<AutoPotionPage>();
            if (ap != null) ap.Shutdown();
            if (sidebar != null)
            {
                Controls.Remove(sidebar);
                sidebar.Dispose();
                sidebar = null;
            }
            for (int i = 0; i < pageViews.Count; i++)
            {
                Control v = pageViews[i];
                Controls.Remove(v);
                v.Dispose();
            }
            pageViews.Clear();
            UiTheme.SetLight(ToolSettings.LightTheme);
            Loc.SetEnglish(string.Equals(ToolSettings.UiLanguage, "en", StringComparison.OrdinalIgnoreCase));
            // 界面语言变化后，物品库/附魔表需要按新语言重新加载
            GameData.InvalidateDataCache();
            Text = Loc.T("Chronicon 工具箱", "Chronicon Toolbox");
            RefreshPageTitles();
            BackColor = UiTheme.BgColor;
            Font = UiTheme.Ui(9f);
            BuildPageViews(index);
            if (pollingTimer != null) pollingTimer.Start();
        }

        private void RegisterPage(string titleZh, string titleEn, string subZh, string subEn, NavIcon icon,
                                  Func<Control> create, Action enter, Action leave)
        {
            PageEntry e = new PageEntry();
            e.TitleZh = titleZh;
            e.TitleEn = titleEn;
            e.SubtitleZh = subZh;
            e.SubtitleEn = subEn;
            e.Title = Loc.T(titleZh, titleEn);
            e.Subtitle = Loc.T(subZh, subEn);
            e.Icon = icon;
            e.Create = create;
            e.Enter = enter;
            e.Leave = leave;
            pages.Add(e);
        }

        private void RefreshPageTitles()
        {
            for (int i = 0; i < pages.Count; i++)
            {
                pages[i].Title = Loc.T(pages[i].TitleZh, pages[i].TitleEn);
                pages[i].Subtitle = Loc.T(pages[i].SubtitleZh, pages[i].SubtitleEn);
            }
        }

        private T Page<T>() where T : Control
        {
            for (int i = 0; i < pageViews.Count; i++)
            {
                T t = pageViews[i] as T;
                if (t != null) return t;
            }
            return null;
        }

        private void ShowSection(int index)
        {
            // 程序化跳转页面时同步侧边栏选中项，保证左侧 tab 定位到新页面
            if (sidebar != null && index >= 0 && index < pages.Count) sidebar.SelectedIndex = index;
            for (int i = 0; i < pageViews.Count; i++) pageViews[i].Visible = (i == index);
            for (int i = 0; i < pages.Count; i++)
            {
                if (i == index) continue;
                if (pages[i].Leave != null) pages[i].Leave();
            }
            if (index >= 0 && index < pages.Count && pages[index].Enter != null) pages[index].Enter();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            pollingTimer.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            pollingTimer.Stop();
            Page<EquipmentPage>().StopAutoReload();
            Page<FogPage>().Shutdown();
            Page<AutoPotionPage>().Shutdown();
            base.OnFormClosing(e);
        }

        private static void LogError(object ex)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + ex + "\r\n\r\n");
            }
            catch { }
        }

        [STAThread]
        private static void Main()
        {
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs ue)
            {
                LogError(ue.ExceptionObject);
            };
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs te)
            {
                LogError(te.Exception);
            };
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
