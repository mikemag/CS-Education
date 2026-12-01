#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")"
project=ILGPU_Verify/ILGPU_Verify.csproj
if [[ $# -eq 0 ]]; then
  set -- win-x64 win-arm64 osx-arm64 osx-x64 linux-x64 linux-arm64
fi
mkdir -p build
stage=$(mktemp -d "$PWD/build/.publish.XXXXXX")
trap 'rm -rf "$stage"' EXIT

for rid in "$@"; do
  case "$rid" in
    win-x64|win-arm64) app=ILGPU_Verify.exe ;;
    osx-arm64|osx-x64|linux-x64|linux-arm64) app=ILGPU_Verify ;;
    *) echo "Unsupported runtime: $rid" >&2; exit 1 ;;
  esac
  out="$stage/$rid"
  dotnet publish "$project" -c Release -r "$rid" --self-contained true -o "$out" \
    -p:RestoreConfigFile="$PWD/release.NuGet.Config" -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None
  test -s "$out/$app"
  cp ILGPU_Verify/RUN.txt "$out/"
  mkdir -p "$out/licenses"
  for notice in LICENSE.txt LICENSE-3RD-PARTY.txt; do
    unzip -p ILGPU_Verify/feed/ILGPU.*.nupkg "$notice" > "$out/licenses/ILGPU-$notice"
  done
  unzip -p ILGPU_Verify/feed/system.numerics.tensors.*.nupkg THIRD-PARTY-NOTICES.TXT \
    > "$out/licenses/Tensors-THIRD-PARTY-NOTICES.txt"
  archive="ILGPU_Verify-$rid.zip"
  (cd "$out" && zip -qr "$stage/$archive" .)
  unzip -tq "$stage/$archive"
  unzip -Z1 "$stage/$archive" | grep -Fx "$app" >/dev/null
  mv -f "$stage/$archive" "build/$archive"
  # Preserve the filename used by the original student download.
  if [[ "$rid" == win-x64 ]]; then
    cp "build/$archive" "$stage/ILGPU_Verify.zip"
    mv -f "$stage/ILGPU_Verify.zip" build/ILGPU_Verify.zip
  fi
  echo "Built build/$archive"
done
