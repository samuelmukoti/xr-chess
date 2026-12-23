#!/usr/bin/env bash
# Install Builds/xr-chess.apk (or a versioned APK path) to the Aura puck.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
APK="${1:-}"

if [[ -z "$APK" ]]; then
  if [[ -f "$ROOT/version.txt" ]]; then
    VERSION_LINE="$(sed -n '1p' "$ROOT/version.txt" | tr -d '[:space:]')"
    CANDIDATE="$ROOT/Builds/xr-chess-v${VERSION_LINE}.apk"
    if [[ -f "$CANDIDATE" ]]; then
      APK="$CANDIDATE"
    fi
  fi
  APK="${APK:-$ROOT/Builds/xr-chess.apk}"
fi

if [[ ! -f "$APK" ]]; then
  echo "APK not found: $APK" >&2
  echo "Run scripts/build.sh first." >&2
  exit 1
fi

if ! command -v adb >/dev/null 2>&1; then
  echo "adb not on PATH. Install Android platform-tools." >&2
  exit 1
fi

echo "Installing $APK"
adb devices
adb install -r "$APK"
echo "Launch: adb shell am start -n com.samuelmukoti.xrchess/com.unity3d.player.UnityPlayerGameActivity"
