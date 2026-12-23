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

`com.unity.collab-proxy` and `com.unity.modules.vr` are intentionally omitted — they do not compile / ship on 6.7.

---

## Versioning

Single source of truth: repo-root [`version.txt`](version.txt) (not `VERSION` — that name shadows the C++ `<version>` header on case-insensitive APFS during IL2CPP).

```
0.1.0
1
```

- Line 1 → `PlayerSettings.bundleVersion` / Git tag `v0.1.0`
- Line 2 → `PlayerSettings.Android.bundleVersionCode`

`scripts/build.sh` and `BuildScript.BuildAndroid` read this file. Bump both lines before each GitHub Release.

---

## Mac workflow (Sam-T9)

```bash
export UNITY=/Volumes/Sam-T9/Unity/Editors/6000.7.1f1/Unity.app/Contents/MacOS/Unity
```

### 1. Rules tests (no Unity required)

```bash
dotnet test XRChess.sln
# or: SKIP_UNITY_TESTS=1 ./scripts/test.sh
```

Perft gates: start@4 = **197281**, Kiwipete@3 = **97862**.

### 2. Bootstrap

```bash
./scripts/bootstrap.sh
```

Creates XR/URP/player settings and the procedural `Assets/Scenes/Main.unity` (idempotent). Batchmode creates XR settings via `GetOrCreateSettingsForBuildTarget` + `OpenXRPackageSettings.GetOrCreateInstance`, assigns the OpenXR loader through `XRPackageMetadataStore.AssignLoader`, refreshes features, enables Android XR + hand features, and **disables** `EyeGazeInteraction` (Aura has no eye tracking).

### 3. Optional Stockfish (GPLv3)

```bash
./scripts/fetch-stockfish.sh
```

Picks the newest NDK under `~/Library/Android/sdk/ndk` (or `$ANDROID_HOME/ndk`), uses the **darwin-x86_64** prebuilt toolchain on Apple Silicon, and builds with `make build ARCH=armv8 COMP=ndk`. Refuses to package anything that is not an **aarch64 ELF**. Output is gitignored.

### 4. Debug APK

```bash
./scripts/build.sh
# → Builds/xr-chess-v0.1.0.apk and Builds/xr-chess.apk
./scripts/adb-install.sh
```

### 5. Signed GitHub Release

**Back up the keystore.** Every update must be signed with the same key. Never commit keystores or passwords (already gitignored).

```bash
./scripts/make-keystore.sh ~/Keys/xr-chess-release.keystore

export XRCHESS_KEYSTORE=~/Keys/xr-chess-release.keystore
export XRCHESS_KEYSTORE_PASS='…'
export XRCHESS_KEY_ALIAS=xrchess
export XRCHESS_KEY_PASS='…'

# bump version.txt first, then:
./scripts/release.sh
# prerelease:
./scripts/release.sh --prerelease
# builds signed APK, then: gh release create vX.Y.Z Builds/xr-chess-vX.Y.Z.apk
```

Without the keystore env vars, `build.sh` falls back to **debug** signing.

### 6. In-app updates

On launch (at most once per day, and only when safe — not mid-game), the app GETs `https://api.github.com/repos/samuelmukoti/xr-chess/releases/latest`, compares `tag_name` / optional `versionCode:` in the release body to the installed version, and prompts **Install / Later**. Install downloads the `.apk` asset and uses Android `PackageInstaller` via FileProvider (`REQUEST_INSTALL_PACKAGES`). Offline failures are silent.

---

## Repo layout

```
version.txt                    Semver + versionCode (IL2CPP-safe name)
Assets/Scripts/Chess.Core/     Shared rules + AppVersion + release JSON parser
Assets/Scripts/Runtime/        Placement, BoardView, input, engine, UI, updates
Assets/Editor/                 ProjectBootstrap, BuildScript, Versioning
Assets/Plugins/Android/        App manifest + xrchess.androidlib (FileProvider paths)
scripts/                       bootstrap, build, test, fetch-stockfish, make-keystore, release, adb-install
```

Runtime board visuals live in namespace `XRChess.BoardView` (renamed so it cannot clash with `XRChess.Core.Board`).

---

## Gameplay features (M0–M5)

1. **Placement** — scene-understanding permission, horizontal planes (prefer Table), placement pad, AR anchor, re-place / reset, front-of-user fallback.
2. **Rules** — legal moves, check / mate / stalemate, castling, en passant, promotion (default queen), 50-move, threefold, insufficient material, FEN, undo.
3. **Input** — XRI grab, legal-square highlights, snap / reject, mouse/tap + HUD fallbacks.
4. **Engine** — async UCI Stockfish (Easy/Medium/Hard skill) + alpha-beta fallback.
5. **Visuals** — procedural lathe pieces, glossy PBR, oxblood / deep-blue (not true black), ~0.7 m board, shadow catcher, animations, check glow, audio hooks.
6. **HUD** — difficulty, new game, undo, re-place, status, update prompt.
7. **Perf intent** — 72–90 fps: shared/instanced materials, no HDR, post off, MSAA 4x, one directional light.

---

## Still unverified in Unity / on device

- Re-bootstrap on Sam-T9 after these compile fixes (XR settings creation + feature enable/disable).
- Stockfish arm64-v8a NDK build on the Mac with auto-detected NDK.
- Release signing end-to-end + `gh release create`.
- In-app updater: GitHub API reachability on Aura, FileProvider/`REQUEST_INSTALL_PACKAGES` / unknown-apps permission UX, AndroidX FileProvider merge.
- Hand tracking and table-anchor stability on device.

---

## Licensing note (Stockfish)

This repository is **MIT**. Stockfish is **GPLv3**. Binaries are obtained only via `scripts/fetch-stockfish.sh` into gitignored paths and spoken to over UCI as a separate process. Distributing an APK that includes Stockfish requires GPL compliance for that binary. The fallback engine has no GPL dependency.
