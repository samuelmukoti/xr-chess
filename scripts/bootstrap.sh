#!/usr/bin/env bash
# Bootstrap Unity project settings and procedural Main scene (idempotent).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="${UNITY:-/Volumes/Sam-T9/Unity/Editors/6000.7.1f1/Unity.app/Contents/MacOS/Unity}"

if [[ ! -x "$UNITY" ]]; then
  echo "Unity not found at: $UNITY" >&2
  echo "Set UNITY=/path/to/Unity and retry." >&2
  exit 1
fi

mkdir -p "$ROOT/Builds" "$ROOT/Logs"
"$UNITY" -batchmode -nographics -quit \
  -projectPath "$ROOT" \
  -executeMethod XRChess.Editor.ProjectBootstrap.Run \
  -logFile "$ROOT/Logs/bootstrap.log"

echo "Bootstrap finished. Log: $ROOT/Logs/bootstrap.log"
