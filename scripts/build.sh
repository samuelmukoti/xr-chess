#!/usr/bin/env bash
# Build Android arm64 APK. Reads version.txt for bundleVersion / versionCode (via BuildScript).
# Output: Builds/xr-chess-vX.Y.Z.apk and Builds/xr-chess.apk
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="${UNITY:-/Volumes/Sam-T9/Unity/Editors/6000.7.1f1/Unity.app/Contents/MacOS/Unity}"
VERSION_FILE="$ROOT/version.txt"

if [[ ! -x "$UNITY" ]]; then
  echo "Unity not found at: $UNITY" >&2
  exit 1
fi

if [[ ! -f "$VERSION_FILE" ]]; then
  echo "version.txt missing at repo root" >&2
  exit 1
fi

VERSION_LINE="$(sed -n '1p' "$VERSION_FILE" | tr -d '[:space:]')"
VERSION_CODE="$(sed -n '2p' "$VERSION_FILE" | tr -d '[:space:]')"
echo "Building XR Chess v${VERSION_LINE} (versionCode=${VERSION_CODE:-?})"

# Optional release signing via env (see scripts/make-keystore.sh / scripts/release.sh).
if [[ -n "${XRCHESS_KEYSTORE:-}" ]]; then
  echo "Release keystore: $XRCHESS_KEYSTORE"
else
  echo "Debug signing (set XRCHESS_KEYSTORE* for release)."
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

echo "Build finished."
echo "  Versioned APK: $ROOT/Builds/xr-chess-v${VERSION_LINE}.apk"
echo "  Stable path:   $ROOT/Builds/xr-chess.apk"
echo "  Log: $ROOT/Logs/build-android.log"
