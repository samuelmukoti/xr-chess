#!/usr/bin/env bash
# Run Chess.Core via dotnet, then Unity EditMode tests.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="${UNITY:-/Volumes/Sam-T9/Unity/Editors/6000.7.1f1/Unity.app/Contents/MacOS/Unity}"

echo "== dotnet test (Chess.Core perft + rules) =="
dotnet test "$ROOT/XRChess.sln" --verbosity minimal

if [[ "${SKIP_UNITY_TESTS:-0}" == "1" ]]; then
  echo "Skipping Unity EditMode tests (SKIP_UNITY_TESTS=1)."
  exit 0
fi

if [[ ! -x "$UNITY" ]]; then
  echo "Unity not found at: $UNITY — skipped EditMode tests." >&2
  echo "Set UNITY or SKIP_UNITY_TESTS=1." >&2
  exit 0
fi

echo "== Unity EditMode tests =="
mkdir -p "$ROOT/Logs"
"$UNITY" -batchmode -nographics -quit \
  -projectPath "$ROOT" \
  -executeMethod XRChess.Editor.BuildScript.RunEditModeTests \
  -logFile "$ROOT/Logs/editmode-tests.log"

echo "EditMode log: $ROOT/Logs/editmode-tests.log"
