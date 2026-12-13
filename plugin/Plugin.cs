using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace WarpartyKorean
{
    /// <summary>
    /// Warparty 한국어 활성화 플러그인.
    ///
    /// 게임에는 공식 한국어 데이터(KO_Sheet1/KO_Sheet2)와 한국어 폰트(NotoSansCJKkr)가 이미 들어 있지만,
    /// Language.HasLanguageFile(LanguageCode) 가 KO 에 대해 무조건 false 를 반환해서 언어 목록에서 빠져 있다.
    /// 이 플러그인은
    ///   1) KO 를 사용 가능한 언어로 되돌리고
    ///   2) KO_override.xml 의 보정 번역을 공식 데이터 위에 덮어쓰고
    ///   3) 설치 후 첫 실행 때 게임 설정 언어를 한국어로 바꾼다.
    /// 게임 파일은 전혀 수정하지 않는다.
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "kr.warparty.koreanpatch";
        public const string Name = "Warparty Korean Patch";
        public const string Version = "1.0.1";

        private const string OverrideFileName = "KO_override.xml";

        internal static ManualLogSource Log;
        internal static object KoreanCode;
        internal static readonly Dictionary<string, Dictionary<string, string>> Overrides =
            new Dictionary<string, Dictionary<string, string>>();
        internal static ConfigEntry<bool> SwitchToKorean;

        private void Awake()
        {
            Log = Logger;
            SwitchToKorean = Config.Bind("General", "SwitchToKoreanOnNextLaunch", true,
                "true 이면 다음 실행 때 게임 언어를 한국어로 바꾸고 false 로 되돌립니다. " +
                "이후에는 게임 설정의 언어 메뉴에서 자유롭게 바꿀 수 있습니다.");

            try
            {
                Type languageType = AccessTools.TypeByName("Language");
                Type languageCodeType = AccessTools.TypeByName("LanguageCode");
                Type settingsSaveType = AccessTools.TypeByName("SettingsSave");
                if (languageType == null || languageCodeType == null)
                {
                    Log.LogError("Language / LanguageCode 타입을 찾지 못했습니다. 게임 버전이 바뀌었을 수 있습니다.");
                    return;
                }
                KoreanCode = Enum.Parse(languageCodeType, "KO");

                LoadOverrides();

                var harmony = new Harmony(Guid);

                MethodInfo hasLanguageFile = AccessTools.Method(languageType, "HasLanguageFile", new[] { languageCodeType });
                if (hasLanguageFile != null)
                    harmony.Patch(hasLanguageFile, prefix: new HarmonyMethod(typeof(Plugin), nameof(HasLanguageFilePrefix)));
                else
                    Log.LogError("Language.HasLanguageFile(LanguageCode) 를 찾지 못했습니다.");

                MethodInfo getLanguageSheets = AccessTools.Method(languageType, "GetLanguageSheets");
                if (getLanguageSheets != null)
                    harmony.Patch(getLanguageSheets, postfix: new HarmonyMethod(typeof(Plugin), nameof(GetLanguageSheetsPostfix)));
                else
                    Log.LogWarning("Language.GetLanguageSheets 를 찾지 못해 보정 번역을 적용하지 않습니다.");

                MethodInfo settingsLoad = settingsSaveType == null ? null : AccessTools.Method(settingsSaveType, "Load");
                if (settingsLoad != null)
                    harmony.Patch(settingsLoad, postfix: new HarmonyMethod(typeof(Plugin), nameof(SettingsLoadPostfix)));

                // Harmony 가 패치를 거는 순간 Language 의 정적 생성자가 먼저 실행되어
                // (KO 가 빠진) 사용 가능 언어 목록이 이미 만들어져 있을 수 있다. 패치 후 목록을 다시 만든다.
                MethodInfo loadAvailable = AccessTools.Method(languageType, "LoadAvailableLanguages");
                if (loadAvailable != null) loadAvailable.Invoke(null, null);
                MethodInfo getLanguages = AccessTools.Method(languageType, "GetLanguages");
                string langs = "?";
                if (getLanguages != null)
                {
                    object[] arr = ToObjects((Array)getLanguages.Invoke(null, null));
                    langs = string.Join(", ", Array.ConvertAll(arr, o => o.ToString()));
                }
                Log.LogInfo("사용 가능 언어: " + langs);
                Log.LogInfo("한국어 패치 적용 완료 (보정 항목 " + CountOverrides() + "개)");
            }
            catch (Exception e)
            {
                Log.LogError("한국어 패치 적용 실패: " + e);
            }
        }

        // Language.HasLanguageFile(LanguageCode item): KO 는 원래 하드코딩으로 false.
        private static bool HasLanguageFilePrefix(object item, ref bool __result)
        {
            if (item != null && item.Equals(KoreanCode))
            {
                __result = true;
                return false;
            }
            return true;
        }

        // Language.GetLanguageSheets(ref Dictionary<string, Dictionary<string,string>> sheets, LanguageCode language)
        private static void GetLanguageSheetsPostfix(ref Dictionary<string, Dictionary<string, string>> sheets, object language)
        {
            if (sheets == null || language == null || !language.Equals(KoreanCode)) return;
            int applied = 0;
            foreach (KeyValuePair<string, Dictionary<string, string>> sheet in Overrides)
            {
                Dictionary<string, string> target;
                if (!sheets.TryGetValue(sheet.Key, out target) || target == null) continue;
                foreach (KeyValuePair<string, string> entry in sheet.Value)
                {
                    target[entry.Key] = entry.Value;
                    applied++;
                }
            }
            Log.LogInfo("한국어 보정 번역 " + applied + "개 적용");
        }

        // SettingsSave.Load() 직후 selectedLanguage 를 KO 로 (설치 후 첫 실행 1회)
        private static void SettingsLoadPostfix()
        {
            if (!SwitchToKorean.Value) return;
            try
            {
                Type settingsSaveType = AccessTools.TypeByName("SettingsSave");
                object instance = AccessTools.Property(settingsSaveType, "Instance").GetValue(null, null);
                AccessTools.Field(settingsSaveType, "selectedLanguage").SetValue(instance, "KO");
                SwitchToKorean.Value = false;
                Log.LogInfo("게임 언어를 한국어로 설정했습니다.");
            }
            catch (Exception e)
            {
                Log.LogWarning("언어 자동 전환 실패 (설정 메뉴에서 직접 한국어를 고르세요): " + e.Message);
            }
        }

        private void LoadOverrides()
        {
            string path = Path.Combine(Path.GetDirectoryName(Info.Location), OverrideFileName);
            if (!File.Exists(path))
            {
                Log.LogInfo(OverrideFileName + " 없음, 공식 한국어만 사용합니다.");
                return;
            }
            try
            {
                var settings = new XmlReaderSettings { IgnoreComments = true, IgnoreWhitespace = true };
                using (XmlReader reader = XmlReader.Create(path, settings))
                {
                    reader.MoveToContent();
                    while (!reader.EOF)
                    {
                        // ReadElementContentAsString 이 다음 노드로 이동하므로 ReadToFollowing 을 쓰면 항목을 하나씩 건너뛴다.
                        if (reader.NodeType != XmlNodeType.Element || reader.Name != "entry")
                        {
                            reader.Read();
                            continue;
                        }
                        string key = reader.GetAttribute("name");
                        string sheet = reader.GetAttribute("sheet");
                        if (string.IsNullOrEmpty(sheet)) sheet = "Sheet1";
                        string value = reader.ReadElementContentAsString().Trim().Replace("\\n", "\n");
                        if (string.IsNullOrEmpty(key)) continue;
                        Dictionary<string, string> dict;
                        if (!Overrides.TryGetValue(sheet, out dict))
                        {
                            dict = new Dictionary<string, string>();
                            Overrides[sheet] = dict;
                        }
                        dict[key] = value;
                    }
                }
            }
            catch (Exception e)
            {
                Log.LogError(OverrideFileName + " 읽기 실패: " + e.Message);
            }
        }

        private static object[] ToObjects(Array a)
        {
            var r = new object[a.Length];
            for (int i = 0; i < a.Length; i++) r[i] = a.GetValue(i);
            return r;
        }

        private static int CountOverrides()
        {
            int n = 0;
            foreach (Dictionary<string, string> d in Overrides.Values) n += d.Count;
            return n;
        }
    }
}
