# Warparty 한글패치 런처

Steam 판 **Warparty** 를 한국어로 플레이하게 해 주는 비공식 패치 런처입니다.

## 왜 패치가 필요한가

게임 안에는 이미 **공식 한국어 번역 데이터(KO_Sheet1/KO_Sheet2)와 한국어 폰트(Noto Sans CJK KR)** 가 들어 있습니다.
그런데 게임 코드(`Language.HasLanguageFile`)가 한국어·일본어·번체 중국어를 강제로 "파일 없음" 처리해서
설정 메뉴의 언어 목록에 한국어가 나오지 않습니다.

이 패치는 게임 파일을 **수정하지 않고** BepInEx 플러그인으로 그 검사만 풀어 줍니다.
추가로 공식 한국어 데이터에 일본어 원문이 그대로 남아 있던 세이지 캠페인 1장 대사 18줄과
비어 있거나 영어로 남은 UI 문구 몇 개를 보정 번역(`translations/KO_override.xml`)으로 덮어씁니다.

## 사용법

1. [Releases](../../releases) 에서 `WarpartyKoreanLauncher.exe` 를 받습니다.
2. 실행하면 Steam 라이브러리에서 Warparty 설치 폴더를 자동으로 찾습니다.
   (못 찾으면 **찾아보기…** 로 `warparty.exe` 를 선택)
3. **한글패치 설치** → **게임 실행**.
   - 첫 실행 때 게임 언어가 자동으로 한국어로 바뀝니다. 이후에는 게임 설정 > 언어에서 `한국어` 를 고를 수 있습니다.
4. 되돌리려면 **패치 제거 (원상복구)** 를 누르면 설치 전 상태로 돌아갑니다.

> 게임 폴더(`Program Files (x86)` 아래)에 쓰기 권한이 없으면 관리자 권한으로 다시 실행할지 묻습니다.
> 게임은 Steam 을 통해(`steam://rungameid/…`) 실행되므로 Steam 기능(멀티플레이, 업적)은 그대로 동작합니다.

### 설치되는 것

| 위치 (게임 폴더 기준) | 내용 |
|---|---|
| `winhttp.dll`, `doorstop_config.ini`, `BepInEx\core\` | BepInEx 5.4.23.4 모드 로더 |
| `BepInEx\plugins\WarpartyKorean\WarpartyKoreanPatch.dll` | 한국어 활성화 플러그인 |
| `BepInEx\plugins\WarpartyKorean\KO_override.xml` | 보정 번역 (직접 수정 가능) |
| `KoreanPatch\` | 설치 기록, 백업 (제거 시 사용) |

예전에 XUnity.AutoTranslator(ReiPatcher 방식)를 설치했던 흔적이 `warparty_Data\Managed` 에 남아 있으면
BepInEx 와 충돌하지 않도록 `KoreanPatch\legacy` 로 옮겨 두고, 패치를 제거하면 다시 되돌립니다.
패치 설치 후에는 예전 `warparty (Patch and Run)` 바로가기를 쓰지 마세요.

### 게임 업데이트 후

Steam 업데이트나 "게임 파일 무결성 검사"는 패치가 추가한 파일을 지우지 않으므로 보통 그대로 동작합니다.
한국어가 사라졌다면 런처에서 **다시 설치** 를 누르세요.

## 번역 보정하기

`translations/KO_override.xml` (설치 후에는 `게임폴더\BepInEx\plugins\WarpartyKorean\KO_override.xml`) 에
`<entry name="키">번역</entry>` 형식으로 추가하면 공식 번역 위에 덮어씁니다.
키 이름은 게임의 영어 데이터와 같습니다. 수정 후 게임을 다시 켜면 반영됩니다.

## 문제 해결

- 런처의 **게임 로그 열기** → `BepInEx\LogOutput.log` 에서 `Warparty Korean Patch` 줄을 확인하세요.
  `한국어 패치 적용 완료` 가 보이면 플러그인은 정상 로드된 것입니다.
- 언어 목록에 한국어가 없으면 로그와 함께 이슈를 남겨 주세요.

## 빌드

.NET SDK 8 이 필요합니다 (Linux/WSL/Git Bash). 플러그인 컴파일에 게임의 Unity DLL 을 참조하므로 게임 설치 경로가 필요합니다.

```bash
GAME_MANAGED="/mnt/c/Program Files (x86)/Steam/steamapps/common/Warparty/warparty_Data/Managed" tools/build.sh
# 결과: dist/WarpartyKoreanLauncher.exe (patch.zip 내장 단일 실행 파일)
```

구성:

- `plugin/` — BepInEx 플러그인 (net35, Harmony 로 `Language.HasLanguageFile`, `Language.GetLanguageSheets`, `SettingsSave.Load` 패치)
- `launcher/` — Windows 런처 (.NET Framework 4.8 WinForms, 윈도우 10/11 기본 포함 런타임)
- `translations/` — 보정 번역
- `tools/build.sh` — BepInEx 다운로드(SHA-256 검증) → 플러그인 빌드 → patch.zip → 런처 빌드

서드파티 라이선스는 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 참고.
