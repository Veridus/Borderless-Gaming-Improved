using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using BorderlessGaming.Logic.Core;
using BorderlessGaming.Logic.Models;
using BorderlessGaming.Logic.System;
using BorderlessGaming.Logic.Windows;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace BorderlessGaming.UI
{
    /// <summary>
    ///     Everything that keeps running while the window is closed: watching for games, tray icon and shortcuts
    /// </summary>
    public sealed class App : Application
    {
        private const string InstanceName = "BorderlessGaming.Instance";
        private const int WinKey = 8, HotkeyBorderless = 1, HotkeyMouseLock = 2, HotkeyMouseHide = 3;

        private MainWindow _window;
        private WinForms.NotifyIcon _tray;
        private HwndSource _hotkeys;
        private bool _exiting, _tipShown;

        public ProcessWatcher Watcher { get; } = new ProcessWatcher(null);
        public bool IsDark { get; private set; }

        /// <summary>
        ///     Runs the app, or shows the window of the copy that is already running
        /// </summary>
        public static void Start()
        {
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName, out var first))
            {
                if (!first)
                {
                    show.Set();
                    return;
                }

                var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var wait = ThreadPool.RegisterWaitForSingleObject(show, (s, t) => app.Dispatcher.BeginInvoke(new Action(app.ShowWindow)),
                    null, Timeout.Infinite, false);
                app.Run();
                wait.Unregister(null);
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            Resources.MergedDictionaries.Add((ResourceDictionary) LoadComponent(new Uri("/BorderlessGaming;component/UI/Theme.xaml", UriKind.Relative)));
            ApplyTheme();
            SystemEvents.UserPreferenceChanged += (s, a) => Dispatcher.BeginInvoke(new Action(ApplyTheme));

            // A window that only receives the shortcuts, so that they work while the main window is closed
            _hotkeys = new HwndSource(new HwndSourceParameters("Borderless Gaming shortcuts") { WindowStyle = 0, ParentWindow = new IntPtr(-3) });
            _hotkeys.AddHook(OnMessage);
            RegisterHotkeys();
            CreateTray();
            Manipulation.TaskbarHidden += () => Dispatcher.BeginInvoke(new Action(() =>
            {
                // Without a taskbar the window must be reachable with Alt+Tab
                if (!_window.IsVisible)
                {
                    _window.ShowActivated = false;
                    _window.Show();
                }
            }));

            _window = CreateWindow();
            Watcher.Start((window, removed) => { });
            var options = Config.Instance.StartupOptions;
            if (!Config.Instance.AppSettings.StartMinimized && !options.Minimize) _window.Show();
        }

        private MainWindow CreateWindow()
        {
            var window = new MainWindow(this);
            window.Closing += OnWindowClosing;
            return window;
        }

        private void OnWindowClosing(object sender, CancelEventArgs e)
        {
            if (_exiting || sender != _window) return;
            e.Cancel = true;
            if (Config.Instance.AppSettings.CloseToTray)
            {
                _window.Hide();
                if (!_tipShown && !Config.Instance.AppSettings.HideBalloonTips)
                {
                    _tipShown = true;
                    _tray.ShowBalloonTip(2000, "Borderless Gaming", Strings.Get("trayRunning"), WinForms.ToolTipIcon.None);
                }
                return;
            }
            Dispatcher.BeginInvoke(new Action(Quit));
        }

        public void ShowWindow()
        {
            _window.ShowActivated = true;
            _window.Show();
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Activate();
        }

        /// <summary>
        ///     Builds the window again, for example in another language
        /// </summary>
        public void ReopenWindow()
        {
            var old = _window;
            _window = CreateWindow();
            _window.WindowStartupLocation = WindowStartupLocation.Manual;
            (_window.Left, _window.Top, _window.Width, _window.Height) = (old.Left, old.Top, old.Width, old.Height);
            _window.WindowState = old.WindowState;
            _window.OpenSettings();
            _window.Show();
            old.Close();
            CreateTray();
        }

        public void SwitchToClassic()
        {
            Process.Start(new ProcessStartInfo(AppEnvironment.Path, "--classic") { UseShellExecute = true });
            Quit();
        }

        private void Quit()
        {
            _exiting = true;
            // Never leave the taskbar or the mouse cursor hidden
            Manipulation.ToggleWindowsTaskbarVisibility(Boolstate.True);
            Manipulation.ToggleMouseCursorVisibility(null, Boolstate.True);
            _tray.Visible = false;
            _tray.Dispose();
            _hotkeys.Dispose();
            Shutdown();
        }

        /// <summary>
        ///     Swaps or removes a saved game. The watcher reads the list on another thread, so it gets a new one.
        /// </summary>
        public void ReplaceFavorite(Favorite old, Favorite changed)
        {
            var favorites = new List<Favorite>(Config.Instance.Favorites);
            var index = old == null ? -1 : favorites.IndexOf(old);
            if (index >= 0) favorites.RemoveAt(index);
            if (changed != null) favorites.Insert(index >= 0 ? index : favorites.Count, changed);
            Config.Instance.Favorites = favorites;
            Config.Save();
        }

        #region Tray icon

        private void CreateTray()
        {
            _tray?.Dispose();
            var menu = new WinForms.ContextMenuStrip();
            menu.Items.Add(Strings.Get("trayOpen"), null, (s, e) => ShowWindow());
            menu.Items.Add(Strings.Get("trayExit"), null, (s, e) => Quit());
            _tray = new WinForms.NotifyIcon
            {
                Text = "Borderless Gaming",
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(AppEnvironment.Path),
                ContextMenuStrip = menu,
                Visible = true
            };
            _tray.MouseClick += (s, e) =>
            {
                if (e.Button == WinForms.MouseButtons.Left) ShowWindow();
            };
        }

        #endregion

        #region Shortcuts

        public void RegisterHotkeys()
        {
            var settings = Config.Instance.AppSettings;
            foreach (var id in new[] { HotkeyBorderless, HotkeyMouseLock, HotkeyMouseHide }) Native.UnregisterHotKey(_hotkeys.Handle, id);
            if (settings.UseGlobalHotkey) Native.RegisterHotKey(_hotkeys.Handle, HotkeyBorderless, WinKey, (int) WinForms.Keys.F6);
            if (settings.UseMouseLockHotkey) Native.RegisterHotKey(_hotkeys.Handle, HotkeyMouseLock, 0, (int) WinForms.Keys.Scroll);
            if (settings.UseMouseHideHotkey) Native.RegisterHotKey(_hotkeys.Handle, HotkeyMouseHide, WinKey, (int) WinForms.Keys.Scroll);
        }

        private IntPtr OnMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message != Native.WM_HOTKEY) return IntPtr.Zero;
            handled = true;
            switch (wParam.ToInt32())
            {
                case HotkeyBorderless:
                    ToggleActiveWindow();
                    break;
                case HotkeyMouseLock:
                    ToggleMouseLock();
                    break;
                case HotkeyMouseHide:
                    Manipulation.ToggleMouseCursorVisibility(null);
                    break;
            }
            return IntPtr.Zero;
        }

        private async void ToggleActiveWindow()
        {
            var window = Watcher.FromHandle(Native.GetForegroundWindow());
            if (window == null) return;
            if (window.MadeBorderless)
            {
                Watcher.Restore(window);
                return;
            }
            var saved = Config.Instance.Favorites.FirstOrDefault(f => f.Matches(window));
            await Watcher.Apply(window, saved ?? new Favorite { SearchText = window.BinaryName });
        }

        private static void ToggleMouseLock()
        {
            var window = Native.GetForegroundWindow();
            var size = new Native.Rect();
            Native.GetClientRect(window, ref size);
            var corner = new Native.POINTAPI();
            Native.ClientToScreen(window, ref corner);
            var area = new System.Drawing.Rectangle(corner.X, corner.Y, size.Width, size.Height);
            WinForms.Cursor.Clip = WinForms.Cursor.Clip.Equals(area) ? System.Drawing.Rectangle.Empty : area;
        }

        #endregion

        #region Colors

        public void ApplyTheme()
        {
            var theme = Config.Instance.AppSettings.Theme;
            IsDark = theme == AppTheme.Dark || theme == AppTheme.System && SystemUsesDark();
            var colors = IsDark
                ? new[] { "#141A19", "#1C2423", "#EEF4F2", "#A3B3AF", "#465553", "#6FE0CF", "#06231F", "#1F3F3A" }
                : new[] { "#FFFFFF", "#EEF1F0", "#14201E", "#52615E", "#CCD5D3", "#0B6B62", "#FFFFFF", "#D6ECE8" };
            var names = new[] { "Bg", "Side", "Ink", "Mute", "Line", "Accent", "OnAccent", "Soft" };
            for (var i = 0; i < names.Length; i++)
            {
                Resources[names[i]] = new SolidColorBrush((Color) ColorConverter.ConvertFromString(colors[i]));
            }
            _window?.MatchTitleBar();
        }

        private static bool SystemUsesDark()
        {
            return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is int light && light == 0;
        }

        #endregion
    }
}
