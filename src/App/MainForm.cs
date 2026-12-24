// Chronicon 工具箱 —— 主窗体与程序入口
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.UI;
using ChroniconToolbox.UI.Pages;

namespace ChroniconToolbox
{
    // 主窗口里的一个页面登记项：侧边栏展示用 NavItem 的部分，外加页面工厂与进入/离开时的动作
    internal sealed class PageEntry : NavItem
    {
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

        public MainForm()
        {
            ToolSettings.Load();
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
            Text = "Chronicon 工具箱";
            ClientSize = new Size(SideW + ContentW, ContentH);
            BackColor = UiTheme.BgColor;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            DoubleBuffered = true;
            Font = UiTheme.Ui(9f);

            RegisterPage("迷雾开关", "小地图全图显示", NavIcon.Fog,
                delegate { return new FogPage(); }, null, null);
            RegisterPage("装备提取", "装备列表与搜索", NavIcon.Equipment,
                delegate { return new EquipmentPage(); },
                delegate
                {
                    EquipmentPage p = Page<EquipmentPage>();
                    p.Reload(false);
                    p.StartAutoReload();
                },
                delegate { Page<EquipmentPage>().StopAutoReload(); });
            RegisterPage("物品图鉴", "游戏全部物品库", NavIcon.List,
                delegate { return new LibraryPage(); },
                delegate { Page<LibraryPage>().EnsureLoaded(); }, null);
            RegisterPage("仓库解锁", "个人 / 共享仓库", NavIcon.List,
                delegate { return new StashPage(); },
                delegate { Page<StashPage>().RefreshState(); }, null);
            RegisterPage("角色等级", "英雄 / 专精等级", NavIcon.List,
                delegate { return new LevelPage(); },
                delegate { Page<LevelPage>().RefreshState(); }, null);
            RegisterPage("自动喝药", "低血量自动喝药", NavIcon.List,
                delegate { return new AutoPotionPage(); },
                delegate { Page<AutoPotionPage>().RefreshState(); }, null);
            RegisterPage("设置", "游戏目录与数据", NavIcon.List,
                delegate { return new SettingsPage(); },
                delegate { Page<SettingsPage>().RefreshState(); }, null);

            // 页面按登记顺序创建，全部叠放在内容区，由 ShowSection 决定显示哪一个
            for (int i = 0; i < pages.Count; i++)
            {
                Control view = pages[i].Create();
                view.Location = new Point(SideW, 0);
                view.Size = new Size(ContentW, ContentH);
                view.Visible = false;
                pageViews.Add(view);
                Controls.Add(view);
            }

            sidebar = new Sidebar(pages.ConvertAll(delegate(PageEntry p) { return (NavItem)p; }));
            sidebar.Location = new Point(0, 0);
            sidebar.Size = new Size(SideW, ContentH);
            sidebar.NavigationChanged += delegate { ShowSection(sidebar.SelectedIndex); };
            Controls.Add(sidebar);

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

            ShowSection(0);

            pollingTimer = new Timer();
            pollingTimer.Interval = 450;
            pollingTimer.Tick += delegate { Page<FogPage>().Poll(); };
        }

        private void RegisterPage(string title, string subtitle, NavIcon icon,
                                  Func<Control> create, Action enter, Action leave)
        {
            PageEntry e = new PageEntry();
            e.Title = title;
            e.Subtitle = subtitle;
            e.Icon = icon;
            e.Create = create;
            e.Enter = enter;
            e.Leave = leave;
            pages.Add(e);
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
