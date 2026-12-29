using System;
using System.IO;
using System.Reflection;
using BorderlessGaming.Logic.Models;
using BorderlessGaming.Logic.System;
using ProtoBuf;
using Xunit;

namespace BorderlessGaming.Tests
{
    /// <summary>
    ///     Fixtures/config-9.6.0.bin was written with the model classes and protobuf-net version of the
    ///     .NET Framework release 9.6.0.
    /// </summary>
    public class SettingsCompatibilityTests
    {
        private static Config LoadOldConfig()
        {
            using (var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Fixtures", "config-9.6.0.bin")))
            {
                return Serializer.Deserialize<Config>(file);
            }
        }

        [Fact]
        public void Favorites_from_9_6_0_are_kept()
        {
            var favorites = LoadOldConfig().Favorites;

            Assert.Equal(3, favorites.Count);
            var sized = favorites[0];
            Assert.Equal("eldenring", sized.SearchText);
            Assert.Equal(FavoriteType.Process, sized.Type);
            Assert.Equal(FavoriteSize.SpecificSize, sized.Size);
            Assert.False(sized.ShouldMaximize);
            Assert.Equal((440, 0, 2560, 1440), (sized.PositionX, sized.PositionY, sized.PositionW, sized.PositionH));
            Assert.True(sized.HideWindowsTaskbar);
            Assert.True(sized.DelayBorderless);

            var regex = favorites[1];
            Assert.Equal("^Factorio.*", regex.SearchText);
            Assert.Equal(FavoriteType.Regex, regex.Type);
            Assert.True(regex.ShouldMaximize);
            Assert.Equal(new PRectangle { X = -1920, Y = 0, Width = 1920, Height = 1080 }, regex.FavScreen);
            Assert.Equal(-8, regex.OffsetL);
            Assert.True(regex.MuteInBackground);
        }

        [Fact]
        public void Settings_from_9_6_0_are_kept()
        {
            var config = LoadOldConfig();

            Assert.Equal("de-DE", config.AppSettings.DefaultCulture);
            Assert.True(config.AppSettings.CloseToTray);
            Assert.True(config.AppSettings.CheckForUpdates);
            Assert.Equal("spotify", Assert.Single(config.HiddenProcesses).Name);
        }

        [Fact]
        public void Settings_folder_is_the_same_as_in_9_6_0()
        {
            var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Andrew Sampson", "Borderless Gaming");

            Assert.Equal(expected, AppEnvironment.GetDataPath(Assembly.Load("BorderlessGaming")));
        }
    }
}
