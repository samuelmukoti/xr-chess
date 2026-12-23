#!/usr/bin/env bash
# Download or build official Stockfish for Android arm64 into a gitignored location.
# Stockfish is GPLv3 — never commit the binary or source into this MIT repo.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT_DIR="$ROOT/ThirdParty/Stockfish"
STREAM_DIR="$ROOT/Assets/StreamingAssets/Stockfish"
mkdir -p "$OUT_DIR" "$STREAM_DIR"

ANDROID_NAME="stockfish-android-arm64"
DEST="$OUT_DIR/$ANDROID_NAME"

echo "Fetching Stockfish (GPLv3) into $OUT_DIR (gitignored)…"

# Prefer a prebuilt Android arm64 binary from the official releases when available.
# Fallback: build from source with a local NDK if DOWNLOAD fails.
STOCKFISH_VERSION="${STOCKFISH_VERSION:-17}"
RELEASE_API="https://api.github.com/repos/official-stockfish/Stockfish/releases/latest"

download_ok=0
if command -v curl >/dev/null 2>&1; then
  # Try known asset naming patterns from Stockfish releases / community android builds.
  # Official repo primarily ships source; android binaries may need a local NDK build.
  TMP="$(mktemp -d)"
  cleanup() { rm -rf "$TMP"; }
  trap cleanup EXIT

  echo "Cloning Stockfish source (shallow)…"
  if git clone --depth 1 --branch "sf_${STOCKFISH_VERSION}" \
      https://github.com/official-stockfish/Stockfish.git "$TMP/Stockfish" 2>/dev/null \
      || git clone --depth 1 https://github.com/official-stockfish/Stockfish.git "$TMP/Stockfish"; then
    if [[ -n "${ANDROID_NDK_ROOT:-}" && -d "${ANDROID_NDK_ROOT}" ]]; then
      echo "Building Android arm64 with NDK at $ANDROID_NDK_ROOT…"
      pushd "$TMP/Stockfish/src" >/dev/null
      make clean >/dev/null 2>&1 || true
      make -j"$(sysctl -n hw.ncpu 2>/dev/null || nproc)" \
        build ARCH=armv8 \
        COMP=ndk \
        CXX="$ANDROID_NDK_ROOT/toolchains/llvm/prebuilt/darwin-x86_64/bin/aarch64-linux-android28-clang++" \
        || make -j"$(nproc 2>/dev/null || echo 4)" build ARCH=armv8
      if [[ -f stockfish ]]; then
        cp stockfish "$DEST"
        download_ok=1
      fi
      popd >/dev/null
    else
      echo "ANDROID_NDK_ROOT not set — attempting host binary for editor testing only."
      pushd "$TMP/Stockfish/src" >/dev/null
      if make -j"$(sysctl -n hw.ncpu 2>/dev/null || nproc 2>/dev/null || echo 4)" build ARCH=x86-64-avx2 2>/dev/null \
         || make -j4 profile-build ARCH=x86-64 2>/dev/null \
         || make -j4 build 2>/dev/null; then
        if [[ -f stockfish ]]; then
          cp stockfish "$OUT_DIR/stockfish"
          echo "Host Stockfish at $OUT_DIR/stockfish (editor / desktop)."
        fi
      fi
      popd >/dev/null
      echo "NOTE: Android arm64 binary was not built. Set ANDROID_NDK_ROOT and re-run for device."
    fi
  fi
fi

if [[ "$download_ok" -eq 1 && -f "$DEST" ]]; then
  cp "$DEST" "$STREAM_DIR/$ANDROID_NAME"
  chmod +x "$DEST" "$STREAM_DIR/$ANDROID_NAME" || true
  echo "Android Stockfish ready: $STREAM_DIR/$ANDROID_NAME"
else
  # Placeholder marker so StreamingAssets folder stays documented.
  cat > "$STREAM_DIR/README.txt" <<'EOF'
Stockfish (GPLv3) is not committed to this MIT repository.

Run scripts/fetch-stockfish.sh on the Mac (with ANDROID_NDK_ROOT set) to produce
stockfish-android-arm64 here before building the APK.

Without the binary, the app uses the built-in FallbackAlphaBeta engine.
EOF
  echo "Stockfish Android binary not produced. Fallback engine will be used."
  exit 0
fi
