# XR Chess

Android XR chess demo for **XREAL Aura / Project Aura** glasses (optical see-through, ~70° FOV) with the Android XR puck. Place a large board on a real table, walk around it, and play against the computer.

**License:** MIT (this repository).  
**Stockfish:** GPLv3 — **not** committed here. Fetch or build it at packaging time (see below). Without Stockfish the built-in `FallbackAlphaBeta` engine still plays a full game.

---

## Stack

| Layer | Choice | Version (pinned for Unity **6000.7.1f1**) |
| --- | --- | --- |
| Editor | Unity 6.7 LTS | `6000.7.1f1` |
| Render | URP + Vulkan | `com.unity.render-pipelines.universal` **17.6.0** |
| XR | OpenXR + Android XR | `com.unity.xr.openxr` **1.19.1**, `com.unity.xr.androidxr-openxr` **1.5.2** |
| AR | AR Foundation | **6.7.1** |
| Input | XR Hands + XRI 3.x | Hands **1.10.0**, Interaction Toolkit **3.7.0** |
| Rules | Plain C# (`XRChess.Core`) | netstandard2.1, no `UnityEngine` |
| Opponent | Stockfish UCI process **or** fallback alpha-beta | Stockfish fetched separately |

### Why these package versions

Unity’s **6000.7** released-package list pins Android XR OpenXR to **1.5.x** (currently **1.5.2**), not 1.3.x. 1.5.x raises the AR Foundation dependency to **6.7.1**, which matches the editor. XRI **3.7.0**, XR Hands **1.10.0**, and OpenXR **1.19.1** are the released companions for 6000.7. URP **17.6.0** is the graphics line documented for Unity 6000.7.

---

## Repo layout

```
Assets/Scripts/Chess.Core/     Shared rules library (also built by Chess.Core.csproj)
Assets/Scripts/Runtime/        Placement, board, input, engine, UI, visuals
Assets/Editor/                 ProjectBootstrap + BuildScript (batchmode entry points)
Chess.Core.Tests/              NUnit perft + rules tests (dotnet test)
scripts/                       bootstrap, build, test, fetch-stockfish, adb-install
Packages/manifest.json         Pinned packages
ProjectSettings/ProjectVersion.txt
```

Scenes and XR/URP assets are **created by bootstrap** on the Mac (not hand-authored YAML in this PR).

---

## Mac workflow (Sam-T9)

Default Unity path (override with `UNITY=…`):

```bash
export UNITY=/Volumes/Sam-T9/Unity/Editors/6000.7.1f1/Unity.app/Contents/MacOS/Unity
```

### 1. Rules tests (also run in CI / cloud; no Unity required)

```bash
dotnet test XRChess.sln
# or
./scripts/test.sh
# SKIP_UNITY_TESTS=1 ./scripts/test.sh   # dotnet only
```

Perft gates:

- Start position depth 4 → **197281**
- Kiwipete depth 3 → **97862**

### 2. Bootstrap (player/XR/URP + procedural Main scene)

```bash
./scripts/bootstrap.sh
# equivalent:
# "$UNITY" -batchmode -nographics -quit -projectPath "$(pwd)" \
#   -executeMethod XRChess.Editor.ProjectBootstrap.Run -logFile Logs/bootstrap.log
```

Menu alternative after opening the project: **XR Chess → Bootstrap Project**.

### 3. Optional Stockfish (GPLv3)

```bash
export ANDROID_NDK_ROOT=/path/to/ndk   # required for Android arm64
./scripts/fetch-stockfish.sh
```

Output lands in `ThirdParty/Stockfish/` and `Assets/StreamingAssets/Stockfish/` (gitignored). The MIT tree never contains Stockfish source or binaries.

### 4. Build APK

```bash
./scripts/build.sh
# → Builds/xr-chess.apk
```

### 5. Install on Aura puck

Developer mode on, USB to the puck charging port:

```bash
./scripts/adb-install.sh
# or: adb install -r Builds/xr-chess.apk
```

---

## Gameplay features (M0–M5 scope)

1. **Placement** — scene-understanding permission, horizontal planes (prefer Table), placement pad (nudge / rotate / scale), AR anchor, re-place / reset, front-of-user fallback.
2. **Rules** — legal moves, check / mate / stalemate, castling, en passant, promotion (default queen), 50-move, threefold, insufficient material, FEN, undo.
3. **Input** — XRI grab on pieces, legal-square highlights, snap / reject, mouse/tap fallback, HUD buttons (puck-friendly).
4. **Engine** — async UCI Stockfish adapter (skill presets Easy/Medium/Hard) + shallow alpha-beta fallback.
5. **Visuals** — procedural Staunton-style lathe meshes, glossy PBR, oxblood “black” pieces / deep-blue dark squares, ~0.7 m board, shadow-catcher plane, move/capture motion, check glow, spatial audio hooks.
6. **HUD** — difficulty, new game, undo, re-place, turn/status (bright UI for additive displays).
7. **Perf targets** — 72–90 fps intent: shared/instanced materials, no HDR, post off, MSAA 4x, one directional light.

---

## What this PR could not verify without the editor or device

- OpenXR Android XR feature enablement against live `OpenXRSettings` asset creation on first import.
- AR plane Table classification and anchor stability on Aura hardware.
- Hand tracking pinch quality; fallbacks are implemented for that reason.
- Stockfish Android process spawn + `chmod` on device.
- Actual APK size / frame timing / Vulkan validation.
- XR Interaction Simulator sample import (install from XRI package samples in the Package Manager).
- Exact `XRGeneralSettingsPerBuildTarget` first-time asset paths (bootstrap logs a warning if missing; re-run after opening XR Plug-in Management once).

Unity API namespaces targeted: `UnityEngine.XR.ARFoundation`, `UnityEngine.XR.Interaction.Toolkit(.Interactables|.Interactors)`, `UnityEngine.XR.OpenXR`, `UnityEngine.Rendering.Universal`, Input System.

---

## Licensing note (Stockfish)

This demo repository is **MIT**. Stockfish is **GPLv3**. We keep Stockfish behind `IChessEngine`, run it as a **separate process** over UCI, and only obtain the binary via `scripts/fetch-stockfish.sh` into gitignored paths. If you distribute an APK that includes Stockfish, you must comply with the GPL for that binary (and review how you ship it). The fallback engine has no GPL dependency.
