using System.Linq;
using BorderlessGaming.Logic.Core;
using Xunit;

namespace BorderlessGaming.Tests
{
    public class WindowLayoutTests
    {
        [Theory]
        [InlineData(3440, 1440, 2560, 1440, 440, 0)]
        [InlineData(3440, 1440, 2000, 1100, 720, 170)]
        [InlineData(2560, 1080, 1200, 600, 680, 240)]
        [InlineData(5120, 1440, 3440, 1440, 840, 0)]
        public void CustomSizeCanBeCentered(int screenWidth, int screenHeight, int width, int height, int x, int y)
        {
            var area = WindowLayout.Fit(new Area(5, 5, width, height), screenWidth, screenHeight, Anchor.Center, Anchor.Center);
            Assert.Equal(new Area(x, y, width, height), area);
            Assert.Equal(Anchor.Center, WindowLayout.AnchorOf(area.X, area.Width, screenWidth));
            Assert.Equal(Anchor.Center, WindowLayout.AnchorOf(area.Y, area.Height, screenHeight));
        }

        [Theory]
        [InlineData(Anchor.Start, Anchor.End, 0, 340)]
        [InlineData(Anchor.End, Anchor.Start, 1440, 0)]
        [InlineData(Anchor.Free, Anchor.Free, 100, 50)]
        public void CustomSizeSticksToTheChosenEdges(Anchor horizontal, Anchor vertical, int x, int y)
        {
            var area = WindowLayout.Fit(new Area(100, 50, 2000, 1100), 3440, 1440, horizontal, vertical);
            Assert.Equal(new Area(x, y, 2000, 1100), area);
        }

        [Fact]
        public void WindowStaysOnTheMonitor()
        {
            Assert.Equal(new Area(0, 0, 3440, 1440), WindowLayout.Fit(new Area(900, 900, 9999, 9999), 3440, 1440));
            Assert.Equal(new Area(3120, 1200, 320, 240), WindowLayout.Fit(new Area(9999, 9999, 1, 1), 3440, 1440));
        }

        [Theory]
        [InlineData(3440, 1440, 440, 2560)]
        [InlineData(2560, 1080, 320, 1920)]
        [InlineData(5120, 1440, 1280, 2560)]
        public void UltrawideSuggestsACentered16By9Window(int screenWidth, int screenHeight, int x, int width)
        {
            var preset = WindowLayout.Presets(screenWidth, screenHeight).Single(p => p.Key == "16:9 center");
            Assert.Equal(new Area(x, 0, width, screenHeight), preset.Area);
        }

        [Theory]
        [InlineData(3440, 1440)]
        [InlineData(2560, 1080)]
        [InlineData(5120, 1440)]
        [InlineData(1920, 1080)]
        [InlineData(1080, 1920)]
        public void PresetsFitTheMonitorAndDiffer(int screenWidth, int screenHeight)
        {
            var areas = WindowLayout.Presets(screenWidth, screenHeight).Select(p => p.Area).ToList();
            Assert.All(areas, a => Assert.Equal(a, WindowLayout.Fit(a, screenWidth, screenHeight)));
            Assert.Equal(areas.Count, areas.Distinct().Count());
        }
    }
}
