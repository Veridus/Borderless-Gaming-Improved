using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using BorderlessGaming.Logic.Core;
using BorderlessGaming.Logic.Models;
using BorderlessGaming.Logic.System;
using BorderlessGaming.Logic.Windows;
using Manipulation = BorderlessGaming.Logic.Windows.Manipulation;

namespace BorderlessGaming.UI
{
    /// <summary>
    ///     Lets a radio button stand for one value of an enum
    /// </summary>
    public sealed class EqualsConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value?.ToString() == (string) parameter;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return true.Equals(value) ? Enum.Parse(targetType, (string) parameter) : Binding.DoNothing;
        }
    }

    public partial class MainWindow : Window
    {
        private readonly App _app;
        private readonly ObservableCollection<GameItem> _items = new ObservableCollection<GameItem>();
        private readonly DispatcherTimer _timer;
        private GameItem _suggested;
        private bool _loadingSettings;

        public MainWindow(App app)
        {
            _app = app;
            InitializeComponent();
            var view = CollectionViewSource.GetDefaultView(_items);
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(GameItem.Group)));
            view.SortDescriptions.Add(new SortDescription(nameof(GameItem.Stopped), ListSortDirection.Ascending));
            var live = (ICollectionViewLiveShaping) view;
            live.LiveGroupingProperties.Add(nameof(GameItem.Group));
            live.LiveSortingProperties.Add(nameof(GameItem.Stopped));
            live.IsLiveGrouping = true;
            live.IsLiveSorting = true;
            Games.ItemsSource = view;

            ShowSettings(false);
            LoadSettings();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.5) };
            _timer.Tick += (s, e) =>
            {
                if (IsVisible && WindowState != WindowState.Minimized) Sync();
            };
            _timer.Start();
            Closed += (s, e) => _timer.Stop();
            SourceInitialized += (s, e) => MatchTitleBar();
            foreach (var box in FindBoxes(Fields))
            {
                box.KeyDown += CommitOnEnter;
                // Selects the number, so that typing replaces it
                box.GotKeyboardFocus += (s, e) => box.SelectAll();
                box.PreviewMouseLeftButtonDown += (s, e) =>
                {
                    if (box.IsKeyboardFocusWithin) return;
                    box.Focus();
                    e.Handled = true;
                };
            }
            Sync();
        }

        private GameItem Selected => Games.SelectedItem as GameItem;

        /// <summary>
        ///     Lets the title bar follow the dark theme
        /// </summary>
        public void MatchTitleBar()
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero) return;
            var dark = _app.IsDark ? 1 : 0;
            DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        #region List of games

        /// <summary>
        ///     Brings the list in line with the open windows and the saved games
        /// </summary>
        private void Sync()
        {
            var favorites = Config.Instance.Favorites;
            var windows = _app.Watcher.Snapshot()
                .Where(w => !w.ProcessHasExited && !Config.Instance.IsHidden(w.BinaryName)).ToList();

            Favorite Match(ProcessDetails window)
            {
                return favorites.FirstOrDefault(f =>
                {
                    try
                    {
                        return f.Matches(window);
                    }
                    catch (ArgumentException)
                    {
                        return false; // an invalid regular expression
                    }
                });
            }

            foreach (var window in windows)
            {
                var favorite = Match(window);
                var item = _items.FirstOrDefault(i => i.Window == window)
                           ?? _items.FirstOrDefault(i => i.Stopped && i.Favorite == favorite);
                if (item == null) _items.Add(new GameItem(window, favorite));
                else item.Update(window, favorite);
            }

            foreach (var item in _items.ToList())
            {
                if (item.Running && windows.Contains(item.Window)) continue;
                var saved = item.Favorite != null && favorites.Contains(item.Favorite) &&
                            !_items.Any(i => i != item && i.Favorite == item.Favorite);
                if (saved) item.Update(null, item.Favorite);
                else _items.Remove(item);
            }

            foreach (var favorite in favorites.Where(f => _items.All(i => i.Favorite != f)).ToList())
            {
                _items.Add(new GameItem(null, favorite));
            }

            // Until the user picks an entry, a running game is the best guess
            if (Selected == null || Selected == _suggested && Selected.Stopped && !Selected.Dirty)
            {
                _suggested = Games.Items.Cast<GameItem>().FirstOrDefault();
                Games.SelectedItem = _suggested;
            }
            if (Monitors.ItemsSource == null || !IsKeyboardFocusWithin) RefreshMonitors();
        }

        private void RefreshMonitors()
        {
            var all = MonitorChoice.All();
            if (Monitors.ItemsSource is System.Collections.Generic.IReadOnlyList<MonitorChoice> known && known.SequenceEqual(all)) return;
            Monitors.ItemsSource = all;
            Monitors.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedItemProperty)?.UpdateTarget();
        }

        private void GameSelected(object sender, SelectionChangedEventArgs e)
        {
            GameView.DataContext = Selected;
            if (Selected != _suggested) _suggested = null;
            if (Selected != null && e.AddedItems.Count > 0) ShowSettings(false);
            else ShowSettings(SettingsView.IsVisible);
        }

        private async void ApplyGame(object sender, RoutedEventArgs e)
        {
            CommitFocusedBox();
            var item = Selected;
            if (item == null) return;
            var favorite = item.ToFavorite();
            var keep = item.Auto || item.Stopped;
            _app.ReplaceFavorite(item.Favorite, keep ? favorite : null);
            if (item.Running)
            {
                if (!favorite.HideWindowsTaskbar) Manipulation.ToggleWindowsTaskbarVisibility(Boolstate.True);
                if (!favorite.HideMouseCursor) Manipulation.ToggleMouseCursorVisibility(null, Boolstate.True);
                if (!favorite.TopMost) Native.SetWindowPos(item.Window.WindowHandle, Native.HWND_NOTTOPMOST, 0, 0, 0, 0,
                    SetWindowPosFlags.NoActivate | SetWindowPosFlags.NoMove | SetWindowPosFlags.NoSize);
                await _app.Watcher.Apply(item.Window, favorite);
                StayInFront();
            }
            item.MarkApplied(keep ? favorite : null);
        }

        private void RestoreGame(object sender, RoutedEventArgs e)
        {
            var item = Selected;
            if (item?.Window == null) return;
            _app.Watcher.Restore(item.Window);
            StayInFront();
            item.MarkRestored();
        }

        /// <summary>
        ///     A changed game moves to the front; the user may want to keep adjusting
        /// </summary>
        private void StayInFront()
        {
            Native.SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, 0, 0, 0, 0,
                SetWindowPosFlags.NoMove | SetWindowPosFlags.NoSize);
        }

        private void RemoveGame(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.DataContext is GameItem item)) return;
            _app.ReplaceFavorite(item.Favorite, null);
            Sync();
        }

        private void HideGame(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.DataContext is GameItem item) || item.Window == null) return;
            Config.Instance.ExcludeProcess(item.Window.BinaryName);
            Sync();
        }

        #endregion

        #region Editing the layout

        private void PreviewEdited(Area area)
        {
            Selected?.SetArea(area);
        }

        private void PickPreset(object sender, RoutedEventArgs e)
        {
            Selected?.SetArea(((PresetChoice) ((FrameworkElement) sender).DataContext).Area);
        }

        private static System.Collections.Generic.IEnumerable<TextBox> FindBoxes(Panel panel)
        {
            return panel.Children.OfType<TextBox>().Concat(panel.Children.OfType<Panel>().SelectMany(FindBoxes));
        }

        private static void Commit(TextBox box)
        {
            var binding = box.GetBindingExpression(TextBox.TextProperty);
            binding?.UpdateSource();
            // Shows the value after it was limited to the monitor, or replaces text that is not a number
            binding?.UpdateTarget();
        }

        private void CommitOnEnter(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            Commit((TextBox) sender);
            ((TextBox) sender).SelectAll();
        }

        private void CommitFocusedBox()
        {
            if (Keyboard.FocusedElement is TextBox box) Commit(box);
        }

        #endregion

        #region Settings

        private void ShowSettings(bool show)
        {
            SettingsButton.Content = Strings.Get(show ? "done" : "settings");
            SettingsView.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            GameView.Visibility = !show && Selected != null ? Visibility.Visible : Visibility.Collapsed;
            EmptyView.Visibility = !show && Selected == null ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ToggleSettings(object sender, RoutedEventArgs e)
        {
            ShowSettings(!SettingsView.IsVisible);
        }

        private void LoadSettings()
        {
            _loadingSettings = true;
            var s = Config.Instance.AppSettings;
            ThemeBox.SelectedIndex = (int) s.Theme;
            LanguageBox.SelectedIndex = Strings.German ? 0 : 1;
            RunOnStartup.IsChecked = s.RunOnStartup;
            StartMinimized.IsChecked = s.StartMinimized;
            CloseToTray.IsChecked = s.CloseToTray;
            HideTips.IsChecked = s.HideBalloonTips;
            HotkeyBorderless.IsChecked = s.UseGlobalHotkey;
            HotkeyMouseLock.IsChecked = s.UseMouseLockHotkey;
            HotkeyMouseHide.IsChecked = s.UseMouseHideHotkey;
            SlowDetection.IsChecked = s.SlowWindowDetection;
            AboutText.Text = Strings.Get("about", typeof(App).Assembly.GetName().Version.ToString(3));
            _loadingSettings = false;
        }

        private void SettingClicked(object sender, RoutedEventArgs e)
        {
            var s = Config.Instance.AppSettings;
            s.StartMinimized = StartMinimized.IsChecked == true;
            s.CloseToTray = CloseToTray.IsChecked == true;
            s.HideBalloonTips = HideTips.IsChecked == true;
            s.UseGlobalHotkey = HotkeyBorderless.IsChecked == true;
            s.UseMouseLockHotkey = HotkeyMouseLock.IsChecked == true;
            s.UseMouseHideHotkey = HotkeyMouseHide.IsChecked == true;
            s.SlowWindowDetection = SlowDetection.IsChecked == true;
            if (sender == RunOnStartup)
            {
                var wanted = RunOnStartup.IsChecked == true;
                var changed = AutoStart.Setup(wanted, "--silent --minimize");
                if (changed) s.RunOnStartup = wanted;
                else RunOnStartup.IsChecked = s.RunOnStartup;
                StartupFailed.Visibility = changed ? Visibility.Collapsed : Visibility.Visible;
            }
            Config.Save();
            _app.RegisterHotkeys();
        }

        private void ThemeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingSettings) return;
            Config.Instance.AppSettings.Theme = (AppTheme) ThemeBox.SelectedIndex;
            Config.Save();
            _app.ApplyTheme();
        }

        private void LanguageChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingSettings) return;
            Config.Instance.AppSettings.DefaultCulture = LanguageBox.SelectedIndex == 0 ? "de-DE" : "en-US";
            Config.Save();
            Dispatcher.BeginInvoke(new Action(_app.ReopenWindow));
        }

        public void OpenSettings()
        {
            ShowSettings(true);
        }

        private void ResetHidden(object sender, RoutedEventArgs e)
        {
            Config.Instance.ResetHiddenProcesses();
            Sync();
        }

        private void OpenData(object sender, RoutedEventArgs e)
        {
            Tools.GotoSite(AppEnvironment.DataPath);
        }

        private void OpenClassic(object sender, RoutedEventArgs e)
        {
            _app.SwitchToClassic();
        }

        #endregion
    }
}
