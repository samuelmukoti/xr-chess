# Third-party notices

## Stockfish (optional opponent)

- **License:** GNU General Public License v3.0 (GPLv3)
- **Project:** https://github.com/official-stockfish/Stockfish
- **How this repo uses it:** Stockfish source and binaries are **not** committed. `scripts/fetch-stockfish.sh` downloads or builds an official Android arm64 binary into gitignored paths (`ThirdParty/Stockfish/`, `Assets/StreamingAssets/Stockfish/`). At runtime the app may launch that binary as a **separate process** and speak UCI through `StockfishUciEngine`.
- **This repository’s license:** MIT. Distributing an APK that includes Stockfish requires GPL compliance for that binary. The built-in `FallbackAlphaBeta` engine has no GPL dependency.

## Procedural meshes / materials

Starter piece meshes are generated in code (`ProceduralChessMeshes`). Optional future CC0 assets (e.g. Innerscene Staunton GLB, Poly Haven textures) should be fetched separately and tracked with Git LFS; they are not required to build this PR.
