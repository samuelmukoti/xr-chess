#!/usr/bin/env bash
# Create a release keystore for XR Chess. NEVER commit the keystore or passwords.
# Usage:
#   ./scripts/make-keystore.sh /secure/path/xr-chess-release.keystore
set -euo pipefail

OUT="${1:-}"
if [[ -z "$OUT" ]]; then
  echo "Usage: $0 /absolute/or/relative/path/to/xr-chess-release.keystore" >&2
  exit 1
fi

if [[ -e "$OUT" ]]; then
  echo "Refusing to overwrite existing file: $OUT" >&2
  exit 1
fi

if ! command -v keytool >/dev/null 2>&1; then
  echo "keytool not found. Install a JDK (Unity's JDK is fine) and put keytool on PATH." >&2
  exit 1
fi

mkdir -p "$(dirname "$OUT")"
ALIAS="${XRCHESS_KEY_ALIAS:-xrchess}"

echo "Creating keystore at: $OUT"
echo "Alias: $ALIAS"
echo "Back this file up offline. Every Play/sideload update MUST be signed with the same key."
echo

keytool -genkeypair -v \
  -keystore "$OUT" \
  -storetype PKCS12 \
  -alias "$ALIAS" \
  -keyalg RSA \
  -keysize 2048 \
  -validity 10000 \
  -dname "CN=XR Chess, OU=Open Source, O=samuelmukoti, L=Los Angeles, ST=CA, C=US"

echo
echo "Done. Export these for signed builds (do not commit):"
echo "  export XRCHESS_KEYSTORE=\"$(cd "$(dirname "$OUT")" && pwd)/$(basename "$OUT")\""
echo "  export XRCHESS_KEYSTORE_PASS='…'"
echo "  export XRCHESS_KEY_ALIAS='$ALIAS'"
echo "  export XRCHESS_KEY_PASS='…'"
