using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;

namespace WarpartyKoreanLauncher
{
    internal enum PatchState { NotInstalled, Installed, Outdated, Broken }

    /// <summary>
    /// 패치 설치/제거. 게임 원본 파일은 수정하지 않는다.
    /// 설치 기록과 백업은 게임폴더\KoreanPatch\ 에 남긴다.
    ///   installed.txt  : 이 런처가 넣은 파일 목록 (게임폴더 기준 상대경로)
    ///   backup\        : 덮어쓰기 전 원래 있던 파일
    ///   legacy\        : 예전 XUnity AutoTranslator(ReiPatcher) 잔여 파일을 옮겨 둔 곳
    ///   moved.txt      : legacy 로 옮긴 파일 목록
    ///   version.txt    : 설치된 패치 버전
    ///   bepinex_preexisting.txt : 설치 전에 이미 BepInEx 가 있었으면 생성
    /// </summary>
    internal sealed class PatchInstaller
    {
        public const string PatchVersion = "1.0.1";
        public const string StateDirName = "KoreanPatch";
        public const string PluginRel = @"BepInEx\plugins\WarpartyKorean\WarpartyKoreanPatch.dll";
        public const string OverrideRel = @"BepInEx\plugins\WarpartyKorean\KO_override.xml";
        public const string PluginConfigRel = @"BepInEx\config\kr.warparty.koreanpatch.cfg";
        public const string LogRel = @"BepInEx\LogOutput.log";

        // 예전 XUnity.AutoTranslator ReiPatcher 설치가 Managed 폴더에 남긴 파일들.
        // BepInEx 의 0Harmony/MonoMod 와 버전이 충돌할 수 있어 설치 시 옮겨 둔다.
        private static readonly string[] LegacyManagedFiles =
        {
            "0Harmony.dll", "MonoMod.RuntimeDetour.dll", "MonoMod.Utils.dll", "Mono.Cecil.dll",
            "ExIni.dll", "ReiPatcher.exe",
            "XUnity.AutoTranslator.Plugin.Core.dll", "XUnity.AutoTranslator.Plugin.ExtProtocol.dll",
            "XUnity.Common.dll", "XUnity.ResourceRedirector.dll",
        };

        private readonly string _gameDir;
        private readonly Action<string> _log;

        public PatchInstaller(string gameDir, Action<string> log)
        {
            _gameDir = gameDir;
            _log = log ?? (_ => { });
        }

        private string StateDir => Path.Combine(_gameDir, StateDirName);
        private string P(string rel) => Path.Combine(_gameDir, rel);
        private string StateFile(string name) => Path.Combine(StateDir, name);

        public static bool IsGameRunning() =>
            Process.GetProcessesByName("warparty").Length > 0;

        public string InstalledVersion
        {
            get
            {
                try { return File.Exists(StateFile("version.txt")) ? File.ReadAllText(StateFile("version.txt")).Trim() : null; }
                catch { return null; }
            }
        }

        public PatchState GetState()
        {
            bool record = File.Exists(StateFile("installed.txt"));
            bool plugin = File.Exists(P(PluginRel));
            bool loader = File.Exists(P("winhttp.dll")) && File.Exists(P(@"BepInEx\core\BepInEx.Preloader.dll"));
            if (!record && !plugin) return PatchState.NotInstalled;
            if (!plugin || !loader) return PatchState.Broken;
            if (InstalledVersion != PatchVersion) return PatchState.Outdated;
            return PatchState.Installed;
        }

        public void Install(bool switchToKorean)
        {
            if (IsGameRunning()) throw new InvalidOperationException("게임이 실행 중입니다. 게임을 끈 뒤 다시 시도하세요.");
            Directory.CreateDirectory(StateDir);

            var installed = new HashSet<string>(ReadList("installed.txt"), StringComparer.OrdinalIgnoreCase);
            bool bepPreexisting = File.Exists(StateFile("bepinex_preexisting.txt")) ||
                                  (File.Exists(P(@"BepInEx\core\BepInEx.dll")) && !installed.Contains(@"BepInEx\core\BepInEx.dll"));
            if (bepPreexisting && !File.Exists(StateFile("bepinex_preexisting.txt")))
            {
                File.WriteAllText(StateFile("bepinex_preexisting.txt"), "BepInEx was installed before the Korean patch.");
                _log("이미 설치된 BepInEx 를 발견했습니다. BepInEx 는 그대로 두고 한국어 플러그인만 넣습니다.");
            }

            MoveLegacyAutoTranslator();

            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("patch.zip"))
            {
                if (s == null) throw new InvalidOperationException("런처 안에 패치 데이터(patch.zip)가 없습니다. 빌드가 잘못되었습니다.");
                using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue; // 폴더
                        string rel = entry.FullName.Replace('/', '\\');
                        bool isLoaderFile = !rel.StartsWith(@"BepInEx\plugins\", StringComparison.OrdinalIgnoreCase);
                        if (bepPreexisting && isLoaderFile) continue;

                        string dest = P(rel);
                        if (File.Exists(dest) && !installed.Contains(rel))
                        {
                            string backup = Path.Combine(StateDir, "backup", rel);
                            Directory.CreateDirectory(Path.GetDirectoryName(backup));
                            File.Copy(dest, backup, true);
                            _log("백업: " + rel);
                        }
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        entry.ExtractToFile(dest, true);
                        installed.Add(rel);
                    }
                }
            }

            if (switchToKorean && File.Exists(P(PluginConfigRel)))
                File.Delete(P(PluginConfigRel)); // 기본값(SwitchToKoreanOnNextLaunch=true)으로 다시 생성된다

            WriteList("installed.txt", installed);
            File.WriteAllText(StateFile("version.txt"), PatchVersion);
            _log("설치 완료 (패치 버전 " + PatchVersion + ", 파일 " + installed.Count + "개)");
        }

        public void Uninstall()
        {
            if (IsGameRunning()) throw new InvalidOperationException("게임이 실행 중입니다. 게임을 끈 뒤 다시 시도하세요.");
            bool bepPreexisting = File.Exists(StateFile("bepinex_preexisting.txt"));

            foreach (string rel in ReadList("installed.txt"))
            {
                string path = P(rel);
                if (File.Exists(path)) File.Delete(path);
            }

            // 덮어썼던 원래 파일 복원
            string backupDir = Path.Combine(StateDir, "backup");
            if (Directory.Exists(backupDir))
            {
                foreach (string file in Directory.GetFiles(backupDir, "*", SearchOption.AllDirectories))
                {
                    string rel = file.Substring(backupDir.Length).TrimStart('\\');
                    Directory.CreateDirectory(Path.GetDirectoryName(P(rel)));
                    File.Copy(file, P(rel), true);
                    _log("복원: " + rel);
                }
            }

            RestoreLegacyAutoTranslator();

            // 우리가 설치한 BepInEx 라면 BepInEx 가 만든 로그/설정/캐시까지 정리
            DeleteDirIfExists(P(@"BepInEx\plugins\WarpartyKorean"));
            if (File.Exists(P(PluginConfigRel))) File.Delete(P(PluginConfigRel));
            if (!bepPreexisting)
            {
                string plugins = P(@"BepInEx\plugins");
                bool otherPlugins = Directory.Exists(plugins) && Directory.EnumerateFileSystemEntries(plugins).Any();
                if (!otherPlugins) DeleteDirIfExists(P("BepInEx"));
                else _log("BepInEx\\plugins 에 다른 모드가 있어 BepInEx 폴더는 남겨 둡니다.");
            }

            DeleteDirIfExists(StateDir);
            _log("제거 완료: 게임이 패치 전 상태로 돌아갔습니다.");
        }

        private void MoveLegacyAutoTranslator()
        {
            string managed = P(@"warparty_Data\Managed");
            if (!File.Exists(Path.Combine(managed, "XUnity.AutoTranslator.Plugin.Core.dll"))) return;

            // ReiPatcher 로 UnityEngine.CoreModule.dll 이 패치되어 있으면 XUnity 파일을 치우면 게임이 깨진다.
            string core = Path.Combine(managed, "UnityEngine.CoreModule.dll");
            if (File.Exists(core) && FileContains(core, "XUnity.AutoTranslator"))
            {
                _log("주의: 예전 자동번역기(ReiPatcher)가 게임 DLL 을 패치한 상태입니다. 해당 파일은 건드리지 않습니다. " +
                     "Steam 에서 '게임 파일 무결성 검사'를 한 뒤 다시 설치하면 더 깔끔합니다.");
                return;
            }

            var moved = new List<string>(ReadList("moved.txt"));
            foreach (string name in LegacyManagedFiles)
                MoveToLegacy(Path.Combine(@"warparty_Data\Managed", name), moved);
            string translators = Path.Combine(managed, "Translators");
            if (Directory.Exists(translators))
            {
                foreach (string f in Directory.GetFiles(translators, "*", SearchOption.AllDirectories))
                    MoveToLegacy(f.Substring(_gameDir.Length).TrimStart('\\'), moved);
                DeleteEmptyDirs(translators);
            }
            WriteList("moved.txt", moved);
            if (moved.Count > 0)
                _log("예전 자동번역기(XUnity) 잔여 파일 " + moved.Count + "개를 KoreanPatch\\legacy 로 옮겼습니다. 제거 시 되돌립니다.");
        }

        private void MoveToLegacy(string rel, List<string> moved)
        {
            string src = P(rel);
            if (!File.Exists(src)) return;
            string dst = Path.Combine(StateDir, "legacy", rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (File.Exists(dst)) File.Delete(dst);
            File.Move(src, dst);
            if (!moved.Contains(rel, StringComparer.OrdinalIgnoreCase)) moved.Add(rel);
        }

        private void RestoreLegacyAutoTranslator()
        {
            foreach (string rel in ReadList("moved.txt"))
            {
                string src = Path.Combine(StateDir, "legacy", rel);
                if (!File.Exists(src)) continue;
                string dst = P(rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                if (File.Exists(dst)) File.Delete(dst);
                File.Move(src, dst);
            }
        }

        private static bool FileContains(string path, string ascii)
        {
            byte[] data = File.ReadAllBytes(path);
            byte[] needle = Encoding.ASCII.GetBytes(ascii);
            for (int i = 0; i <= data.Length - needle.Length; i++)
            {
                int j = 0;
                while (j < needle.Length && data[i + j] == needle[j]) j++;
                if (j == needle.Length) return true;
            }
            return false;
        }

        private IEnumerable<string> ReadList(string name)
        {
            string f = StateFile(name);
            if (!File.Exists(f)) return new string[0];
            return File.ReadAllLines(f).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
        }

        private void WriteList(string name, IEnumerable<string> items) =>
            File.WriteAllLines(StateFile(name), items.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray());

        private static void DeleteDirIfExists(string dir)
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        private static void DeleteEmptyDirs(string dir)
        {
            if (!Directory.Exists(dir)) return;
            foreach (string sub in Directory.GetDirectories(dir)) DeleteEmptyDirs(sub);
            if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
        }
    }
}
