#!/usr/bin/env bash
# Warparty 한글패치 런처 빌드 스크립트 (Linux/macOS/WSL/Git Bash, .NET SDK 8 필요)
#
# 사용법:
#   GAME_MANAGED="/path/to/Warparty/warparty_Data/Managed" tools/build.sh
#
# GAME_MANAGED 에서는 플러그인 컴파일용 참조(UnityEngine.dll, UnityEngine.CoreModule.dll)만 읽고,
# 게임 파일은 결과물에 포함하지 않는다.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
BUILD="$ROOT/build"
DIST="$ROOT/dist"
BEPINEX_VERSION="5.4.23.4"
BEPINEX_SHA256="f881201b79da03e513bf97cdf39607ffa7f9e0d31a519b1aeeca8eb60f8309e7"
BEPINEX_URL="https://github.com/BepInEx/BepInEx/releases/download/v${BEPINEX_VERSION}/BepInEx_win_x64_${BEPINEX_VERSION}.zip"

: "${GAME_MANAGED:?GAME_MANAGED 에 게임의 warparty_Data/Managed 경로를 지정하세요}"

rm -rf "$BUILD" && mkdir -p "$BUILD/bepinex" "$BUILD/patch" "$DIST"

echo "== BepInEx ${BEPINEX_VERSION} 다운로드"
curl -fsSL -o "$BUILD/bepinex.zip" "$BEPINEX_URL"
echo "${BEPINEX_SHA256}  $BUILD/bepinex.zip" | sha256sum -c -
(cd "$BUILD/bepinex" && unzip -q ../bepinex.zip)

echo "== 한국어 플러그인 빌드"
dotnet build "$ROOT/plugin/WarpartyKoreanPatch.csproj" -c Release \
  -p:GameManagedDir="$GAME_MANAGED" -p:BepInExCoreDir="$BUILD/bepinex/BepInEx/core" \
  -o "$BUILD/plugin" --nologo -v q

echo "== patch.zip 구성"
cp -r "$BUILD/bepinex/." "$BUILD/patch/"
rm -f "$BUILD/patch/changelog.txt"
find "$BUILD/patch/BepInEx/core" -name '*.xml' -delete
mkdir -p "$BUILD/patch/BepInEx/plugins/WarpartyKorean"
cp "$BUILD/plugin/WarpartyKoreanPatch.dll" "$BUILD/patch/BepInEx/plugins/WarpartyKorean/"
cp "$ROOT/translations/KO_override.xml" "$BUILD/patch/BepInEx/plugins/WarpartyKorean/"
cp "$ROOT/THIRD_PARTY_NOTICES.md" "$BUILD/patch/BepInEx/plugins/WarpartyKorean/"
(cd "$BUILD/patch" && rm -f ../patch.zip && zip -q -r -X ../patch.zip .)

echo "== 런처 빌드"
dotnet build "$ROOT/launcher/WarpartyKoreanLauncher.csproj" -c Release \
  -p:PatchZip="$BUILD/patch.zip" -o "$BUILD/launcher" --nologo -v q

cp "$BUILD/launcher/WarpartyKoreanLauncher.exe" "$DIST/"
(cd "$DIST" && rm -f WarpartyKoreanPatch.zip && zip -q -j WarpartyKoreanPatch.zip WarpartyKoreanLauncher.exe "$ROOT/README.md" "$ROOT/THIRD_PARTY_NOTICES.md")
echo "== 완료: $DIST/WarpartyKoreanLauncher.exe"
ls -la "$DIST"
