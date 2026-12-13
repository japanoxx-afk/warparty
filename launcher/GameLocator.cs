using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace WarpartyKoreanLauncher
{
    /// <summary>Steam 설치 경로와 라이브러리 폴더를 뒤져 Warparty 설치 폴더와 AppID 를 찾는다.</summary>
    internal static class GameLocator
    {
        public const string GameFolderName = "Warparty";
        public const string GameExe = "warparty.exe";

        public static bool IsGameDir(string dir) =>
            !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, GameExe)) &&
            Directory.Exists(Path.Combine(dir, "warparty_Data"));

        public static string FindGameDir()
        {
            foreach (string lib in GetSteamLibraries())
            {
                string dir = Path.Combine(lib, "steamapps", "common", GameFolderName);
                if (IsGameDir(dir)) return dir;
            }
            // 흔한 기본 경로들
            foreach (string guess in new[]
            {
                @"C:\Program Files (x86)\Steam\steamapps\common\Warparty",
                @"C:\Program Files\Steam\steamapps\common\Warparty",
                @"D:\SteamLibrary\steamapps\common\Warparty",
                @"E:\SteamLibrary\steamapps\common\Warparty",
            })
                if (IsGameDir(guess)) return guess;
            return null;
        }

        /// <summary>게임 폴더 위쪽의 steamapps 에서 appmanifest_*.acf 를 읽어 AppID 를 찾는다.</summary>
        public static string FindAppId(string gameDir)
        {
            try
            {
                DirectoryInfo common = Directory.GetParent(gameDir);
                DirectoryInfo steamapps = common?.Parent;
                if (steamapps == null || !steamapps.Exists) return null;
                string installDir = Path.GetFileName(gameDir.TrimEnd('\\', '/'));
                foreach (string acf in Directory.GetFiles(steamapps.FullName, "appmanifest_*.acf"))
                {
                    string text = File.ReadAllText(acf);
                    Match m = Regex.Match(text, "\"installdir\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
                    if (m.Success && string.Equals(m.Groups[1].Value, installDir, StringComparison.OrdinalIgnoreCase))
                    {
                        Match id = Regex.Match(text, "\"appid\"\\s+\"(\\d+)\"", RegexOptions.IgnoreCase);
                        if (id.Success) return id.Groups[1].Value;
                    }
                }
            }
            catch { }
            return null;
        }

        private static IEnumerable<string> GetSteamLibraries()
        {
            var roots = new List<string>();
            AddIfDir(roots, ReadReg(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath"));
            AddIfDir(roots, ReadReg(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"));
            AddIfDir(roots, ReadReg(Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath"));

            var libs = new List<string>(roots);
            foreach (string root in roots)
            {
                string vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
                if (!File.Exists(vdf)) continue;
                try
                {
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        AddIfDir(libs, m.Groups[1].Value.Replace(@"\\", @"\"));
                }
                catch { }
            }
            return libs.Distinct(StringComparer.OrdinalIgnoreCase);
        }

        private static string ReadReg(RegistryKey hive, string key, string value)
        {
            try
            {
                using (RegistryKey k = hive.OpenSubKey(key))
                    return k?.GetValue(value) as string;
            }
            catch { return null; }
        }

        private static void AddIfDir(List<string> list, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            path = path.Replace('/', '\\');
            if (Directory.Exists(path)) list.Add(path);
        }
    }
}
