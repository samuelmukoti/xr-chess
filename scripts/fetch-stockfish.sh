#!/usr/bin/env bash
# Build official Stockfish for Android arm64-v8a into a gitignored location.
# Stockfish is GPLv3 — never commit the binary or source into this MIT repo.
#
# On macOS arm64 hosts, uses the NDK's darwin-x86_64 prebuilt toolchain (Rosetta)
# with: make build ARCH=armv8 COMP=ndk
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
    printf '%s\n' "$ANDROID_NDK_ROOT"
    return
  fi

  # Prefer the standard macOS SDK location (newest NDK folder).
  local sdk="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-$HOME/Library/Android/sdk}}"
  if [[ -d "$sdk/ndk" ]]; then
    local newest
    newest="$(ls -1 "$sdk/ndk" 2>/dev/null | sort -V | tail -1 || true)"
    if [[ -n "$newest" && -d "$sdk/ndk/$newest" ]]; then
      printf '%s\n' "$sdk/ndk/$newest"
      return
    fi
  fi

  local unity_bin="${UNITY:-/Volumes/Sam-T9/Unity/Editors/6000.7.1f1/Unity.app/Contents/MacOS/Unity}"
  if [[ -x "$unity_bin" ]]; then
    local editor_dir
    editor_dir="$(cd "$(dirname "$unity_bin")/../.." && pwd)"
    local unity_ndk="$editor_dir/Data/PlaybackEngines/AndroidPlayer/NDK"
    if [[ -d "$unity_ndk" ]]; then
      printf '%s\n' "$unity_ndk"
      return
    fi
  fi

  if [[ -n "${UNITY_EDITOR_DIR:-}" && -d "$UNITY_EDITOR_DIR/Data/PlaybackEngines/AndroidPlayer/NDK" ]]; then
    printf '%s\n' "$UNITY_EDITOR_DIR/Data/PlaybackEngines/AndroidPlayer/NDK"
    return
  fi

  printf '%s\n' ""
}

# Stockfish COMP=ndk and Apple Silicon Macs: always prefer darwin-x86_64 prebuilts.
ndk_prebuilt_dir() {
  local ndk="$1"
  local base="$ndk/toolchains/llvm/prebuilt"
  if [[ -d "$base/darwin-x86_64" ]]; then
    printf '%s\n' "$base/darwin-x86_64"
    return
  fi
  if [[ -d "$base/darwin-arm64" ]]; then
    printf '%s\n' "$base/darwin-arm64"
    return
  fi
  if [[ -d "$base/linux-x86_64" ]]; then
    printf '%s\n' "$base/linux-x86_64"
    return
  fi
  printf '%s\n' ""
}

is_aarch64_elf() {
  local bin="$1"
  [[ -f "$bin" ]] || return 1
  local info
  info="$(file -b "$bin" 2>/dev/null || true)"
  if echo "$info" | grep -Eqi 'ELF.*(aarch64|ARM aarch64|ARM64)'; then
    return 0
  fi
  # Fallback: read ELF e_machine (183 = EM_AARCH64) when `file` is vague.
  if command -v readelf >/dev/null 2>&1; then
    readelf -h "$bin" 2>/dev/null | grep -Eqi 'AArch64|AARCH64' && return 0
  fi
  if command -v llvm-readobj >/dev/null 2>&1; then
    llvm-readobj -h "$bin" 2>/dev/null | grep -Eqi 'AArch64|AARCH64' && return 0
  fi
  # Hex dump e_machine at offset 18 (little-endian 0xB7 0x00).
  if command -v od >/dev/null 2>&1; then
    local em
    em="$(od -An -t x1 -j 18 -N 2 "$bin" 2>/dev/null | tr -d ' \n')"
    [[ "$em" == "b700" || "$em" == "00b7" ]] && return 0
  fi
  return 1
}

echo "Fetching Stockfish (GPLv3) into $OUT_DIR (gitignored)…"

ANDROID_NDK_ROOT="$(resolve_ndk)"
export ANDROID_NDK_ROOT
export ANDROID_NDK="${ANDROID_NDK:-$ANDROID_NDK_ROOT}"
export NDK_ROOT="${NDK_ROOT:-$ANDROID_NDK_ROOT}"

if [[ -n "$ANDROID_NDK_ROOT" ]]; then
  echo "Using ANDROID_NDK_ROOT=$ANDROID_NDK_ROOT"
else
  echo "WARNING: No Android NDK found under ~/Library/Android/sdk/ndk or UNITY. Host-only fallback."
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
    PREBUILT="$(ndk_prebuilt_dir "$ANDROID_NDK_ROOT")"
    if [[ -z "$PREBUILT" ]]; then
      echo "Could not find NDK llvm prebuilt directory under $ANDROID_NDK_ROOT" >&2
    else
      echo "NDK prebuilt toolchain: $PREBUILT"
      # Ensure COMP=ndk / clang wrappers are on PATH (Stockfish Makefile expects them).
      export PATH="$PREBUILT/bin:$PATH"

      # Prefer API 28 aarch64 clang++ for Android XR min SDK territory.
      CXX_BIN=""
      for api in 28 26 24 21 29 30 31 33 34 35; do
        cand="$PREBUILT/bin/aarch64-linux-android${api}-clang++"
        if [[ -x "$cand" ]]; then
          CXX_BIN="$cand"
          break
        fi
      done
      if [[ -z "$CXX_BIN" ]]; then
        CXX_BIN="$(ls "$PREBUILT/bin"/aarch64-linux-android*-clang++ 2>/dev/null | sort | tail -1 || true)"
      fi

      pushd "$TMP/Stockfish/src" >/dev/null
      make clean >/dev/null 2>&1 || true
      JOBS="$(sysctl -n hw.ncpu 2>/dev/null || nproc 2>/dev/null || echo 4)"

      echo "Building Android arm64-v8a: make -j$JOBS build ARCH=armv8 COMP=ndk"
      build_ok=0
      if make -j"$JOBS" build ARCH=armv8 COMP=ndk; then
        build_ok=1
      elif [[ -n "$CXX_BIN" ]]; then
        echo "COMP=ndk default failed; retrying with explicit CXX=$CXX_BIN"
        make clean >/dev/null 2>&1 || true
        if make -j"$JOBS" build ARCH=armv8 COMP=ndk CXX="$CXX_BIN"; then
          build_ok=1
        fi
      fi

      if [[ "$build_ok" -eq 1 && -f stockfish ]]; then
        if is_aarch64_elf stockfish; then
          cp stockfish "$DEST"
          download_ok=1
          echo "Verified aarch64 ELF: $(file -b stockfish)"
        else
          echo "ERROR: stockfish built but is not an aarch64 ELF:" >&2
          file stockfish >&2 || true
          echo "Refusing to package a host/non-ARM binary as Android arm64." >&2
          rm -f stockfish
        fi
      fi
      popd >/dev/null
    fi
  fi

  if [[ "$download_ok" -ne 1 ]]; then
    echo "Android arm64 build unavailable — building host binary for editor testing only."
    pushd "$TMP/Stockfish/src" >/dev/null
    make clean >/dev/null 2>&1 || true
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
  if ! is_aarch64_elf "$DEST"; then
    echo "ERROR: $DEST failed aarch64 ELF check; not copying to StreamingAssets." >&2
    file "$DEST" >&2 || true
    exit 1
  fi
  cp "$DEST" "$STREAM_DIR/$ANDROID_NAME"
  chmod +x "$DEST" "$STREAM_DIR/$ANDROID_NAME" || true
  file "$DEST" || true
  echo "Android Stockfish (arm64-v8a) ready: $STREAM_DIR/$ANDROID_NAME"
else
  cat > "$STREAM_DIR/README.txt" <<'EOF'
Stockfish (GPLv3) is not committed to this MIT repository.

Run scripts/fetch-stockfish.sh on the Mac. It picks the newest NDK under
~/Library/Android/sdk/ndk (or $ANDROID_HOME/ndk), uses the darwin-x86_64
prebuilt toolchain on Apple Silicon, and builds with:

  make build ARCH=armv8 COMP=ndk

The script refuses to package anything that is not an aarch64 ELF.

Without the binary, the app uses the built-in FallbackAlphaBeta engine.
EOF
  echo "Stockfish Android binary not produced. Fallback engine will be used."
  exit 0
fi
