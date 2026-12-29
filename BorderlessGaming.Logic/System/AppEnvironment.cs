using System;
using System.IO;
using System.Reflection;

namespace BorderlessGaming.Logic.System
{
    public static class AppEnvironment
    {
        /// <summary>
        ///     Full path of the running .exe (Assembly.Location is the .dll, or empty in a single-file build)
        /// </summary>
        public static readonly string Path = Environment.ProcessPath;

        /// <summary>
        ///     Folder that holds the settings, for example %AppData%\Andrew Sampson\Borderless Gaming
        /// </summary>
        public static readonly string DataPath = GetDataPath(Assembly.GetEntryAssembly());

        public static readonly string LanguagePath = global::System.IO.Path.Combine(DataPath, "Languages");
        public static readonly string ConfigPath = global::System.IO.Path.Combine(DataPath, "config.bin");

        /// <summary>
        ///     The path must stay the same between versions, otherwise users lose their favorites.
        /// </summary>
        public static string GetDataPath(Assembly app)
        {
            return global::System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                app.GetCustomAttribute<AssemblyCompanyAttribute>().Company,
                app.GetCustomAttribute<AssemblyProductAttribute>().Product);
        }
    }
}
