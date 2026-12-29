using System;
using System.Collections.Generic;

namespace BorderlessGaming.Logic.Core
{
    /// <summary>
    ///     Where a window sticks to the monitor on one axis
    /// </summary>
    public enum Anchor
    {
        Start,
        Center,
        End,
        Free
    }

    /// <summary>
    ///     A window's place on a monitor, in pixels from the monitor's top left corner
    /// </summary>
    public readonly record struct Area(int X, int Y, int Width, int Height);

    public sealed record LayoutPreset(string Key, Area Area);

    /// <summary>
    ///     The arithmetic behind the window presets, custom sizes and anchors
    /// </summary>
    public static class WindowLayout
    {
        public const int MinWidth = 320;
        public const int MinHeight = 240;

        public static Anchor AnchorOf(int position, int size, int total)
        {
            // A window that fills the monitor shrinks towards the middle
            if (position == Place(position, size, total, Anchor.Center)) return Anchor.Center;
            if (position == 0) return Anchor.Start;
            return position == total - size ? Anchor.End : Anchor.Free;
        }

        public static int Place(int position, int size, int total, Anchor anchor)
        {
            switch (anchor)
            {
                case Anchor.Start: return 0;
                case Anchor.Center: return (total - size) / 2;
                case Anchor.End: return total - size;
                default: return Math.Clamp(position, 0, Math.Max(0, total - size));
            }
        }

        /// <summary>
        ///     Limits the size to the monitor and puts the window where the anchors say
        /// </summary>
        public static Area Fit(Area area, int screenWidth, int screenHeight, Anchor horizontal = Anchor.Free,
            Anchor vertical = Anchor.Free)
        {
            var width = Math.Clamp(area.Width, Math.Min(MinWidth, screenWidth), screenWidth);
            var height = Math.Clamp(area.Height, Math.Min(MinHeight, screenHeight), screenHeight);
            return new Area(
                Place(area.X, width, screenWidth, horizontal),
                Place(area.Y, height, screenHeight, vertical),
                width, height);
        }

        public static IReadOnlyList<LayoutPreset> Presets(int screenWidth, int screenHeight)
        {
            var presets = new List<LayoutPreset>
            {
                new LayoutPreset("full", new Area(0, 0, screenWidth, screenHeight))
            };

            void Add(string key, double width, double height, Anchor horizontal)
            {
                if (width > screenWidth || height > screenHeight) return;
                var size = new Area(0, 0, (int) Math.Round(width), (int) Math.Round(height));
                var preset = new LayoutPreset(key, Fit(size, screenWidth, screenHeight, horizontal, Anchor.Center));
                if (!presets.Exists(p => p.Area == preset.Area)) presets.Add(preset);
            }

            var ratio = (double) screenWidth / screenHeight;
            // "21:9" monitors are really 43:18, for example 3440x1440
            if (ratio > 3) Add("21:9 center", screenHeight * 43 / 18.0, screenHeight, Anchor.Center);

            var wide = screenHeight * 16 / 9.0;
            Add("16:9 center", wide, screenHeight, Anchor.Center);
            Add("16:9 left", wide, screenHeight, Anchor.Start);
            Add("16:9 right", wide, screenHeight, Anchor.End);
            Add("16:9 small", Math.Min(wide, screenWidth) * 0.75, Math.Min(wide, screenWidth) * 0.75 * 9 / 16, Anchor.Center);
            Add("4:3 center", screenHeight * 4 / 3.0, screenHeight, Anchor.Center);
            return presets;
        }

        /// <summary>
        ///     The layout suggested for a window that has none yet
        /// </summary>
        public static Area Default(int screenWidth, int screenHeight)
        {
            var presets = Presets(screenWidth, screenHeight);
            return presets[presets.Count > 1 && presets[1].Key == "16:9 center" ? 1 : 0].Area;
        }
    }
}
