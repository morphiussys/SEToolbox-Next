using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

namespace SEToolbox.Studio
{
    public partial class App : Application
    {
        static App()
        {
            RegisterAssemblyResolver();
            FrameworkCompatibilityPreferences.KeepTextBoxDisplaySynchronizedWithTextProperty = false;
        }

        private static void RegisterAssemblyResolver()
        {
            var bin64 = ResolveSpaceEngineersBin64();
            if (!string.IsNullOrEmpty(bin64) && Directory.Exists(bin64))
            {
                var currentPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                if (currentPath.IndexOf(bin64, StringComparison.OrdinalIgnoreCase) < 0)
                    Environment.SetEnvironmentVariable("PATH", bin64 + ";" + currentPath);
            }

            AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
            {
                var simpleName = new AssemblyName(args.Name).Name;
                if (string.IsNullOrWhiteSpace(simpleName))
                    return null;

                var searchDir = ResolveSpaceEngineersBin64();
                if (string.IsNullOrEmpty(searchDir) || !Directory.Exists(searchDir))
                    return null;

                var candidate = Path.Combine(searchDir, simpleName + ".dll");
                if (File.Exists(candidate))
                    return Assembly.LoadFrom(candidate);

                return null;
            };
        }

        private static string ResolveSpaceEngineersBin64()
        {
            try
            {
                var cfg = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "SEToolbox",
                    "studio-settings.cfg");
                if (File.Exists(cfg))
                {
                    var lines = File.ReadAllLines(cfg);
                    if (lines.Length > 0 && !string.IsNullOrWhiteSpace(lines[0]) && Directory.Exists(lines[0]))
                        return lines[0];
                }
            }
            catch { }

            var candidates = new List<string>();
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    var steamPath = key?.GetValue("SteamPath") as string;
                    if (!string.IsNullOrWhiteSpace(steamPath))
                    {
                        steamPath = steamPath.Replace('/', '\\');
                        candidates.Add(Path.Combine(steamPath, @"steamapps\common\SpaceEngineers\Bin64"));
                        var vdf = Path.Combine(steamPath, @"steamapps\libraryfolders.vdf");
                        if (File.Exists(vdf))
                        {
                            var text = File.ReadAllText(vdf);
                            foreach (Match m in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\""))
                            {
                                var lib = m.Groups[1].Value.Replace("\\\\", "\\");
                                candidates.Add(Path.Combine(lib, @"steamapps\common\SpaceEngineers\Bin64"));
                            }
                        }
                    }
                }
            }
            catch { }

            candidates.AddRange(new[]
            {
                @"C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64",
                @"C:\Program Files\Steam\steamapps\common\SpaceEngineers\Bin64",
                @"D:\SteamLibrary\steamapps\common\SpaceEngineers\Bin64",
                @"E:\SteamLibrary\steamapps\common\SpaceEngineers\Bin64",
                @"F:\SteamLibrary\steamapps\common\SpaceEngineers\Bin64"
            });

            foreach (var dir in candidates)
            {
                if (!string.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir, "VRage.Game.dll")))
                    return dir;
            }

            return null;
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var splash = new SplashWindow();
            splash.Show();

            var mainWindow = new MainWindow();
            MainWindow = mainWindow;

            await Task.Delay(1200);
            mainWindow.Show();
            splash.Close();
        }
    }
}
