#!/usr/bin/env bash
# Build Android arm64 APK to Builds/xr-chess.apk
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="${UNITY:-/Volumes/Sam-T9/Unity/Editors/6000.7.1f1/Unity.app/Contents/MacOS/Unity}"

if [[ ! -x "$UNITY" ]]; then
  echo "Unity not found at: $UNITY" >&2
  exit 1
fi

# Fetch Stockfish into StreamingAssets before packaging (optional; fallback engine always works).
if [[ "${FETCH_STOCKFISH:-1}" == "1" ]]; then
  "$ROOT/scripts/fetch-stockfish.sh" || echo "Warning: Stockfish fetch failed; APK will use fallback engine."
fi

mkdir -p "$ROOT/Builds" "$ROOT/Logs"
"$UNITY" -batchmode -nographics -quit \
  -projectPath "$ROOT" \
  -executeMethod XRChess.Editor.BuildScript.BuildAndroid \
  -logFile "$ROOT/Logs/build-android.log"

echo "Build finished. APK: $ROOT/Builds/xr-chess.apk"
echo "Log: $ROOT/Logs/build-android.log"
