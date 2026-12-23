Stockfish (GPLv3) is not committed to this MIT repository.

Run scripts/fetch-stockfish.sh on the Mac. It uses ~/Library/Android/sdk/ndk
(newest), the darwin-x86_64 NDK toolchain, and: make build ARCH=armv8 COMP=ndk.
The result must be an aarch64 ELF.

Without the binary, the app uses the built-in FallbackAlphaBeta engine.
