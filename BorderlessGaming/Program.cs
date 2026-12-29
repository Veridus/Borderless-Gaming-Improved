using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using BorderlessGaming.Forms;
using BorderlessGaming.Logic.Models;
using BorderlessGaming.Logic.System;
using BorderlessGaming.Logic.Windows;

namespace BorderlessGaming
{
    static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Contains("--classic"))
            {
                RunClassic();
                return;
            }

            // Windows then reports real pixels, also on monitors with different scaling
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Tools.Setup();
            ForegroundManager.Subscribe();
            UI.App.Start();
        }

        /// <summary>
        ///     The interface of version 9, until the new one covers every special case
        /// </summary>
        private static void RunClassic()
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // The forms were laid out for the .NET Framework default font; .NET uses a larger one
            Application.SetDefaultFont(new Font("Microsoft Sans Serif", 8.25f));
            Tools.Setup();
            ForegroundManager.Subscribe();
            Application.Run(new MainWindow());
        }
    }
}
