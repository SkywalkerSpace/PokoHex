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

The web editor can open 3.0 saves with common format `0x02000258` from a folder or ZIP, edit recognized items in the inventory and secondary bar, and export a ZIP copy. Unrecognized slots are locked and copied unchanged. Item paint, Collection registration, and all other 3.0 save data are not edited.

## Other

Based on the style of [NHSE](https://github.com/kwsch/NHSE)

**We do not support or condone cheating at the expense of others.** Please be responsible!

> [!WARNING]
> Always keep save backups of your save from your console and edits before editing or restoring any savefiles!
