PokoHex
=====

![License](https://img.shields.io/badge/License-GPLv3-blue.svg)

Proof of Concept Save Editor for Pokopia (Poko a Pokemon)

Edits savedata dumped from the Nintendo Switch 2.

* Bring your own save file data; this program does not dump it from your console.

## Builds

**Windows**: Download `PokoHex-win-x64.zip` from the [Releases](https://github.com/berichan/PokoHex/releases), extract it, and run `PokoHex.exe`.

**All Platforms/Browser**: Use this repository's GitHub Pages, click here -> [PokoHex.Web](https://berichan.github.io/PokoHex/)

Self-host the web editor
------------------------

With the .NET 10 SDK installed, run `sh PokoHex.Web/publish-static.sh` from the repository root. The static site is generated in `artifacts/web/wwwroot/`. Serve that directory with Nginx (or copy its contents to the document root), with `index.html` as the index. Enable Nginx's `mime.types` so `.wasm` is served as `application/wasm`. No .NET runtime is needed on the web server.

The web editor supports 3.0 saves with common format `0x02000258` from a folder or ZIP. The existing player, inventory, villager, map, flag, Photo Ops, and catalogue editors are available. Unrecognized items in the main inventory and secondary bar allow count-only edits (1–99); they cannot be replaced or cleared. ZIP export preserves all other item data and keeps other unrecognized slots unchanged. Existing map edit restrictions still apply, and Photo Ops reset is disabled when unsupported photo data would make it unsafe. The editor uses the bundled item and feature catalogues; this does not add every new 3.0 entry.

## Other

Based on the style of [NHSE](https://github.com/kwsch/NHSE)

**We do not support or condone cheating at the expense of others.** Please be responsible!

> [!WARNING]
> Always keep save backups of your save from your console and edits before editing or restoring any savefiles!
