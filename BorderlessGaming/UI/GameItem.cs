using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using BorderlessGaming.Logic.Core;
using BorderlessGaming.Logic.Models;
using ProtoBuf;
using Rectangle = System.Drawing.Rectangle;
using Screen = System.Windows.Forms.Screen;

namespace BorderlessGaming.UI
{
    public abstract class Observable : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Notify([CallerMemberName] string name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed record MonitorChoice(string Name, Rectangle Bounds, Rectangle WorkingArea)
    {
        public override string ToString() => Name;

        public static IReadOnlyList<MonitorChoice> All()
        {
            return Screen.AllScreens.Select((screen, index) => new MonitorChoice(
                Strings.Get("monitorItem", index + 1, screen.Bounds.Width, screen.Bounds.Height),
                screen.Bounds, screen.WorkingArea)).ToList();
        }
    }

    public sealed record PresetChoice(string Name, string Size, Area Area, MonitorChoice Monitor, bool Selected);

    /// <summary>
    ///     One entry of the list: a running window, a saved game or both, with the settings being edited
    /// </summary>
    public sealed class GameItem : Observable
    {
        private MonitorChoice _monitor;
        private Area _area;
        private Anchor _horizontal;
        private Anchor _vertical;
        private bool _layoutChanged;
        private bool _auto = true, _hideTaskbar, _topMost, _hideCursor, _removeMenus, _mute, _delay;

        public GameItem(ProcessDetails window, Favorite favorite)
        {
            Window = window;
            Favorite = favorite;
            Load();
        }

        public ProcessDetails Window { get; private set; }

        /// <summary>
        ///     The saved settings, or null
        /// </summary>
        public Favorite Favorite { get; private set; }

        public bool Dirty { get; private set; }
        public bool Restored { get; private set; }
        public bool Active { get; private set; }
        public bool Running => Window != null;
        public bool Stopped => Window == null;
        public bool IsSaved => Favorite != null;
        public string Group => Strings.Get(Running ? "running" : "notRunning");
        public string Name { get; private set; }

        public string Info =>
            Active ? Strings.Get("infoBorderless", _area.Width, _area.Height)
            : Favorite == null || Restored ? Strings.Get("infoBordered")
            : Favorite.Size == FavoriteSize.NoChange ? Strings.Get("infoKeepSize")
            : Strings.Get("infoSaved", _area.Width, _area.Height);

        public string Status =>
            Dirty ? Strings.Get("statusDirty")
            : Active ? Strings.Get(Favorite != null ? "statusActiveAuto" : "statusActive")
            : Restored ? Strings.Get("statusRestored")
            : Favorite != null && Stopped ? Strings.Get("statusWaiting") : "";

        public string ApplyLabel => Strings.Get(Running ? "apply" : "save");

        public MonitorChoice Monitor
        {
            get => _monitor;
            set
            {
                // The list of monitors is refreshed now and then, which briefly clears the selection
                if (value == null || value == _monitor) return;
                var old = _monitor;
                _monitor = value;
                if (old != null && old.Bounds.Size != value.Bounds.Size)
                {
                    var scale = (double) value.Bounds.Height / old.Bounds.Height;
                    var full = _area.Width == old.Bounds.Width && _area.Height == old.Bounds.Height;
                    _area = full
                        ? new Area(0, 0, value.Bounds.Width, value.Bounds.Height)
                        : new Area((int) (_area.X * scale), (int) (_area.Y * scale), (int) Math.Round(_area.Width * scale),
                            (int) Math.Round(_area.Height * scale));
                }
                LayoutEdited(WindowLayout.Fit(_area, value.Bounds.Width, value.Bounds.Height, _horizontal, _vertical));
                Notify();
            }
        }

        public Area Area => _area;

        /// <summary>
        ///     Moves or resizes the window; the anchors follow from the new place
        /// </summary>
        public void SetArea(Area area)
        {
            area = WindowLayout.Fit(area, _monitor.Bounds.Width, _monitor.Bounds.Height);
            _horizontal = WindowLayout.AnchorOf(area.X, area.Width, _monitor.Bounds.Width);
            _vertical = WindowLayout.AnchorOf(area.Y, area.Height, _monitor.Bounds.Height);
            LayoutEdited(area);
        }

        // Setting the size keeps the window anchored; setting the distance releases or finds an anchor
        public int Width { get => _area.Width; set => Resize(_area with { Width = value }); }
        public int Height { get => _area.Height; set => Resize(_area with { Height = value }); }
        public int X { get => _area.X; set => SetArea(_area with { X = value }); }
        public int Y { get => _area.Y; set => SetArea(_area with { Y = value }); }

        public Anchor Horizontal
        {
            get => _horizontal;
            set
            {
                _horizontal = value;
                Resize(_area);
            }
        }

        public Anchor Vertical
        {
            get => _vertical;
            set
            {
                _vertical = value;
                Resize(_area);
            }
        }

        public bool Auto { get => _auto; set => Edit(ref _auto, value); }
        public bool HideTaskbar { get => _hideTaskbar; set => Edit(ref _hideTaskbar, value); }
        public bool TopMost { get => _topMost; set => Edit(ref _topMost, value); }
        public bool HideCursor { get => _hideCursor; set => Edit(ref _hideCursor, value); }
        public bool RemoveMenus { get => _removeMenus; set => Edit(ref _removeMenus, value); }
        public bool Mute { get => _mute; set => Edit(ref _mute, value); }
        public bool Delay { get => _delay; set => Edit(ref _delay, value); }

        public IReadOnlyList<PresetChoice> Presets =>
            WindowLayout.Presets(_monitor.Bounds.Width, _monitor.Bounds.Height).Select(p => new PresetChoice(
                Strings.Get(p.Key), p.Area.Width + " × " + p.Area.Height, p.Area, _monitor, p.Area == _area)).ToList();

        /// <summary>
        ///     Takes over what changed outside of the editor
        /// </summary>
        public void Update(ProcessDetails window, Favorite favorite)
        {
            var name = NameOf(window, favorite);
            var active = window?.MadeBorderless ?? false;
            var restored = Restored && window == Window;
            var changed = window != Window || favorite != Favorite || name != Name || active != Active || restored != Restored;
            if (!changed) return;
            var reload = favorite != Favorite && !Dirty;
            Window = window;
            Favorite = favorite;
            Active = active;
            Restored = restored && !active;
            Name = name;
            if (reload) Load();
            Notify(null);
        }

        public void MarkApplied(Favorite favorite)
        {
            Favorite = favorite;
            Dirty = false;
            _layoutChanged = false;
            Restored = false;
            Active = Window?.MadeBorderless ?? false;
            Notify(null);
        }

        public void MarkRestored()
        {
            Restored = true;
            Active = false;
            Notify(null);
        }

        /// <summary>
        ///     The edited settings in the form that is saved and applied
        /// </summary>
        public Favorite ToFavorite()
        {
            var favorite = Favorite == null
                ? new Favorite { SearchText = Window.BinaryName }
                : Serializer.DeepClone(Favorite);
            if (Favorite != null)
            {
                favorite.IsRunning = Favorite.IsRunning;
                favorite.RunningId = Favorite.RunningId;
            }
            favorite.HideWindowsTaskbar = _hideTaskbar;
            favorite.TopMost = _topMost;
            favorite.HideMouseCursor = _hideCursor;
            favorite.RemoveMenus = _removeMenus;
            favorite.MuteInBackground = _mute;
            favorite.DelayBorderless = _delay;
            if (Favorite == null || _layoutChanged)
            {
                var bounds = _monitor.Bounds;
                var full = _area.Width == bounds.Width && _area.Height == bounds.Height;
                favorite.Size = full ? FavoriteSize.FullScreen : FavoriteSize.SpecificSize;
                favorite.ShouldMaximize = false;
                favorite.FavScreen = PRectangle.ToPRectangle(bounds);
                favorite.OffsetL = favorite.OffsetT = favorite.OffsetR = favorite.OffsetB = 0;
                favorite.PositionX = full ? 0 : bounds.X + _area.X;
                favorite.PositionY = full ? 0 : bounds.Y + _area.Y;
                favorite.PositionW = full ? 0 : _area.Width;
                favorite.PositionH = full ? 0 : _area.Height;
            }
            return favorite;
        }

        private static string NameOf(ProcessDetails window, Favorite favorite)
        {
            if (window == null) return favorite.SearchText;
            return string.IsNullOrWhiteSpace(window.WindowTitle) ? window.BinaryName : window.WindowTitle;
        }

        private void Load()
        {
            Name = NameOf(Window, Favorite);
            Active = Window?.MadeBorderless ?? false;
            var monitors = MonitorChoice.All();

            MonitorChoice At(Rectangle rect)
            {
                return monitors.OrderByDescending(m =>
                {
                    var shared = Rectangle.Intersect(m.Bounds, rect);
                    return (long) shared.Width * shared.Height;
                }).First();
            }

            MonitorChoice Current()
            {
                return Window == null
                    ? At(Screen.PrimaryScreen.Bounds)
                    : At(Screen.FromHandle(Window.WindowHandle).Bounds);
            }

            var f = Favorite;
            if (f == null)
            {
                _monitor = Current();
                _area = WindowLayout.Default(_monitor.Bounds.Width, _monitor.Bounds.Height);
            }
            else
            {
                var sized = f.Size == FavoriteSize.SpecificSize && f.PositionW > 0 && f.PositionH > 0;
                var rect = sized
                    ? new Rectangle(f.PositionX, f.PositionY, f.PositionW, f.PositionH)
                    : f.FavScreen != null && f.FavScreen.Width > 0
                        ? PRectangle.ToRectangle(f.FavScreen)
                        : Current().Bounds;
                _monitor = At(rect);
                if (!sized)
                {
                    rect = new Rectangle(rect.X + f.OffsetL, rect.Y + f.OffsetT,
                        rect.Width - f.OffsetL + f.OffsetR, rect.Height - f.OffsetT + f.OffsetB);
                }
                _area = new Area(rect.X - _monitor.Bounds.X, rect.Y - _monitor.Bounds.Y, rect.Width, rect.Height);
                _hideTaskbar = f.HideWindowsTaskbar;
                _topMost = f.TopMost;
                _hideCursor = f.HideMouseCursor;
                _removeMenus = f.RemoveMenus;
                _mute = f.MuteInBackground;
                _delay = f.DelayBorderless;
            }
            _auto = true;
            _horizontal = WindowLayout.AnchorOf(_area.X, _area.Width, _monitor.Bounds.Width);
            _vertical = WindowLayout.AnchorOf(_area.Y, _area.Height, _monitor.Bounds.Height);
        }

        private void Resize(Area area)
        {
            LayoutEdited(WindowLayout.Fit(area, _monitor.Bounds.Width, _monitor.Bounds.Height, _horizontal, _vertical));
        }

        private void LayoutEdited(Area area)
        {
            _area = area;
            _layoutChanged = true;
            Dirty = true;
            foreach (var name in new[]
                     {
                         nameof(Area), nameof(Width), nameof(Height), nameof(X), nameof(Y), nameof(Horizontal),
                         nameof(Vertical), nameof(Presets), nameof(Dirty), nameof(Status), nameof(Info)
                     })
            {
                Notify(name);
            }
        }

        private void Edit(ref bool field, bool value, [CallerMemberName] string name = null)
        {
            if (field == value) return;
            field = value;
            Dirty = true;
            Notify(name);
            Notify(nameof(Dirty));
            Notify(nameof(Status));
        }
    }
}
