#!/usr/bin/env bash
# Build a signed release APK from version.txt and publish a GitHub Release.
# Requires: UNITY, gh auth, and XRCHESS_KEYSTORE / _PASS / _KEY_ALIAS / _KEY_PASS.
#
# Usage:
#   ./scripts/release.sh
#   ./scripts/release.sh --prerelease
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="${UNITY:-/Volumes/Sam-T9/Unity/Editors/6000.7.1f1/Unity.app/Contents/MacOS/Unity}"
VERSION_FILE="$ROOT/version.txt"
PRERELEASE=0

for arg in "$@"; do
  case "$arg" in
    --prerelease) PRERELEASE=1 ;;
    -h|--help)
      echo "Usage: $0 [--prerelease]"
      exit 0
      ;;
    *)
      echo "Unknown argument: $arg" >&2
      echo "Usage: $0 [--prerelease]" >&2
      exit 1
      ;;
  esac
done

if [[ ! -f "$VERSION_FILE" ]]; then
  echo "version.txt missing at repo root" >&2
  exit 1
fi

VERSION_LINE="$(sed -n '1p' "$VERSION_FILE" | tr -d '[:space:]')"
VERSION_CODE="$(sed -n '2p' "$VERSION_FILE" | tr -d '[:space:]')"
TAG="v${VERSION_LINE}"
APK_NAME="xr-chess-${TAG}.apk"
APK_PATH="$ROOT/Builds/$APK_NAME"

if [[ -z "${XRCHESS_KEYSTORE:-}" || -z "${XRCHESS_KEYSTORE_PASS:-}" || -z "${XRCHESS_KEY_ALIAS:-}" || -z "${XRCHESS_KEY_PASS:-}" ]]; then
  echo "Release signing env vars required:" >&2
  echo "  XRCHESS_KEYSTORE XRCHESS_KEYSTORE_PASS XRCHESS_KEY_ALIAS XRCHESS_KEY_PASS" >&2
  exit 1
fi

if [[ ! -f "$XRCHESS_KEYSTORE" ]]; then
  echo "Keystore not found: $XRCHESS_KEYSTORE" >&2
  exit 1
fi

if ! command -v gh >/dev/null 2>&1; then
  echo "GitHub CLI (gh) is required for release.sh" >&2
  exit 1
fi

if [[ "$PRERELEASE" -eq 1 ]]; then
  echo "Releasing $TAG as prerelease (versionCode=$VERSION_CODE)"
else
  echo "Releasing $TAG (versionCode=$VERSION_CODE)"
fi

"$ROOT/scripts/build.sh"

if [[ ! -f "$APK_PATH" ]]; then
  echo "Expected APK missing: $APK_PATH" >&2
  echo "Check Logs/build-android.log" >&2
  exit 1
fi

NOTES_FILE="$(mktemp)"
{
  echo "XR Chess $TAG"
  echo
  echo "versionCode: $VERSION_CODE"
  echo
  echo "Signed Android arm64 APK for XREAL Aura / Android XR."
  if [[ "$PRERELEASE" -eq 1 ]]; then
    echo
    echo "This is a prerelease build."
  fi
} > "$NOTES_FILE"

GH_ARGS=(release create "$TAG" "$APK_PATH"
  --repo samuelmukoti/xr-chess
  --title "XR Chess $TAG"
  --notes-file "$NOTES_FILE")
if [[ "$PRERELEASE" -eq 1 ]]; then
  GH_ARGS+=(--prerelease)
fi

gh "${GH_ARGS[@]}"

rm -f "$NOTES_FILE"
echo "Published GitHub Release $TAG with $APK_NAME"
echo "Next: bump version.txt before the following release."
