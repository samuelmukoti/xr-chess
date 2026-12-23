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
STOCKFISH_VERSION="${STOCKFISH_VERSION:-17}"

resolve_ndk() {
  if [[ -n "${ANDROID_NDK_ROOT:-}" && -d "${ANDROID_NDK_ROOT}" ]]; then
    echo "$ANDROID_NDK_ROOT"
    return
  fi

  local sdk="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-$HOME/Library/Android/sdk}}"
  if [[ -d "$sdk/ndk" ]]; then
    local newest
    newest="$(ls -1 "$sdk/ndk" 2>/dev/null | sort -V | tail -1 || true)"
    if [[ -n "$newest" && -d "$sdk/ndk/$newest" ]]; then
      echo "$sdk/ndk/$newest"
      return
    fi
  fi

  # Unity bundled NDK (derive from UNITY binary path when possible).
  local unity_bin="${UNITY:-/Volumes/Sam-T9/Unity/Editors/6000.7.1f1/Unity.app/Contents/MacOS/Unity}"
  local editor_dir
  editor_dir="$(cd "$(dirname "$unity_bin")/../.." && pwd)"
  local unity_ndk="$editor_dir/Data/PlaybackEngines/AndroidPlayer/NDK"
  if [[ -d "$unity_ndk" ]]; then
    echo "$unity_ndk"
    return
  fi

  # UNITY_EDITOR_DIR override
  if [[ -n "${UNITY_EDITOR_DIR:-}" && -d "$UNITY_EDITOR_DIR/Data/PlaybackEngines/AndroidPlayer/NDK" ]]; then
    echo "$UNITY_EDITOR_DIR/Data/PlaybackEngines/AndroidPlayer/NDK"
    return
  fi

  echo ""
}

find_clangxx() {
  local ndk="$1"
  local candidates=(
    "$ndk/toolchains/llvm/prebuilt/darwin-x86_64/bin/aarch64-linux-android28-clang++"
    "$ndk/toolchains/llvm/prebuilt/darwin-arm64/bin/aarch64-linux-android28-clang++"
    "$ndk/toolchains/llvm/prebuilt/linux-x86_64/bin/aarch64-linux-android28-clang++"
  )
  # Prefer API 28, then any aarch64 android clang++.
  local c
  for c in "${candidates[@]}"; do
    if [[ -x "$c" ]]; then echo "$c"; return; fi
  done
  local found
  found="$(find "$ndk/toolchains/llvm/prebuilt" -type f -name 'aarch64-linux-android*-clang++' 2>/dev/null | sort | tail -1 || true)"
  if [[ -n "$found" ]]; then echo "$found"; return; fi
  echo ""
}

echo "Fetching Stockfish (GPLv3) into $OUT_DIR (gitignored)…"

ANDROID_NDK_ROOT="$(resolve_ndk)"
export ANDROID_NDK_ROOT
if [[ -n "$ANDROID_NDK_ROOT" ]]; then
  echo "Using ANDROID_NDK_ROOT=$ANDROID_NDK_ROOT"
else
  echo "WARNING: No Android NDK found. Will try host binary only."
fi

download_ok=0
TMP="$(mktemp -d)"
cleanup() { rm -rf "$TMP"; }
trap cleanup EXIT

echo "Cloning Stockfish source (shallow)…"
if git clone --depth 1 --branch "sf_${STOCKFISH_VERSION}" \
    https://github.com/official-stockfish/Stockfish.git "$TMP/Stockfish" 2>/dev/null \
    || git clone --depth 1 https://github.com/official-stockfish/Stockfish.git "$TMP/Stockfish"; then

  if [[ -n "$ANDROID_NDK_ROOT" && -d "$ANDROID_NDK_ROOT" ]]; then
    CXX_BIN="$(find_clangxx "$ANDROID_NDK_ROOT")"
    if [[ -z "$CXX_BIN" ]]; then
      echo "Could not find aarch64-linux-android clang++ under NDK." >&2
    else
      echo "Building Android arm64-v8a with $CXX_BIN …"
      pushd "$TMP/Stockfish/src" >/dev/null
      make clean >/dev/null 2>&1 || true
      # Stockfish ARCH=armv8 targets 64-bit ARM (arm64-v8a).
      if make -j"$(sysctl -n hw.ncpu 2>/dev/null || nproc 2>/dev/null || echo 4)" \
          build ARCH=armv8 \
          COMP=clang \
          CXX="$CXX_BIN" \
          EXTRACXXFLAGS="-static-libstdc++" \
          EXTRALDFLAGS="-static-libstdc++"; then
        if [[ -f stockfish ]]; then
          cp stockfish "$DEST"
          download_ok=1
        fi
      fi
      popd >/dev/null
    fi
  fi

  if [[ "$download_ok" -ne 1 ]]; then
    echo "Android build unavailable — building host binary for editor testing only."
    pushd "$TMP/Stockfish/src" >/dev/null
    if make -j"$(sysctl -n hw.ncpu 2>/dev/null || nproc 2>/dev/null || echo 4)" build ARCH=x86-64-avx2 2>/dev/null \
       || make -j4 build ARCH=x86-64 2>/dev/null \
       || make -j4 build 2>/dev/null; then
      if [[ -f stockfish ]]; then
        cp stockfish "$OUT_DIR/stockfish"
        echo "Host Stockfish at $OUT_DIR/stockfish (editor / desktop)."
      fi
    fi
    popd >/dev/null
  fi
fi

if [[ "$download_ok" -eq 1 && -f "$DEST" ]]; then
  cp "$DEST" "$STREAM_DIR/$ANDROID_NAME"
  chmod +x "$DEST" "$STREAM_DIR/$ANDROID_NAME" || true
  file "$DEST" || true
  echo "Android Stockfish (arm64-v8a) ready: $STREAM_DIR/$ANDROID_NAME"
else
  cat > "$STREAM_DIR/README.txt" <<'EOF'
Stockfish (GPLv3) is not committed to this MIT repository.

Run scripts/fetch-stockfish.sh on the Mac. The script auto-detects ANDROID_NDK_ROOT from
$ANDROID_HOME/ndk, ~/Library/Android/sdk/ndk, or Unity's bundled AndroidPlayer/NDK.

Without the binary, the app uses the built-in FallbackAlphaBeta engine.
EOF
  echo "Stockfish Android binary not produced. Fallback engine will be used."
  exit 0
fi
