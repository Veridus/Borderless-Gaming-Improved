using System.IO;
using BorderlessGaming.Logic.Models;
using BorderlessGaming.Logic.System;
using ProtoBuf;

namespace BorderlessGaming.Logic.Windows
{
    public static class Security
    {
        /// <summary>
        ///     Writes the config file
        /// </summary>
        /// <param name="instance"></param>
        public static void SaveConfig(Config instance)
        {
            using (var memoryStream = new MemoryStream())
            {
                Serializer.Serialize(memoryStream, instance);
                File.WriteAllBytes(AppEnvironment.ConfigPath, memoryStream.ToArray());
            }
        }


        public static Config LoadConfigFile()
        {
            try
            {
                using (var memoryStream = new MemoryStream(File.ReadAllBytes(AppEnvironment.ConfigPath)))
                {
                    return Serializer.Deserialize<Config>(memoryStream);
                }
            }
            catch (global::System.Exception)
            {
                // Keep the unreadable file so that favorites can still be recovered
                File.Move(AppEnvironment.ConfigPath, AppEnvironment.ConfigPath + ".bak", true);
                SaveConfig(new Config());
                return LoadConfigFile();
            }
        }
    }
}