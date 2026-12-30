# Daybreak compatibility for Tarnished Edition

**Tarnished 0.4.0 · Daybreak 2.1.9 Hotfix 1 · Patch v10**

[Download the patch ZIP](https://github.com/roaringtyphoon08/mmv-compatibility-tarnished-edition/releases/download/Ver0.4.0/Tarnished-0.4.0-Daybreak-2.1.9-Hotfix1-v10.zip)

Daybreak was previously called More Map Variations (MMV). This patch combines Daybreak's maps and encounters with Tarnished's character, equipment, movesets and offline save. It builds the combined files on your PC. Download both mods separately.

## Before you start

- Install [Tarnished Edition 0.4.0](https://github.com/roaringtyphoon08/nightreign-tarnished-edition/releases/tag/Ver0.4.0) in its own folder. The installer and standalone editions both work.
- Download the original [Daybreak](https://www.nexusmods.com/eldenringnightreign/mods/578) **2.1.9 Hotfix 1** ZIP. Daybreak requires **The Forsaken Hollows**. Use English for the merged text.
- Close the game and launcher. Back up your offline save and companion files. Use a fresh installation if you have an older MMV patch.

## Install

1. Put the unopened Daybreak ZIP beside the installed `Launch.cmd` and `install-receipt.json`. Leave at least **17 GiB free** on that drive after copying it.
2. Extract the **patch ZIP** into that folder. Allow it to replace `Launch.cmd`. The `Daybreak` folder and `Remove Daybreak.cmd` should sit beside it.
3. Open `Launch.cmd`. The first launch builds and checks `Daybreak-Combined`. Textures and shaders can take several minutes each. Keep the window open.

Future launches reuse the combined files. You can move the original Daybreak ZIP after the first successful launch. You won't need the original Tarnished installer ZIP. Use only the Tarnished launcher for offline play. Skip Daybreak's own loader and save copier.

## Verify or remove

Run `Launch.cmd --check-only` to prepare the patch without starting the game or `Launch.cmd --verify` for a full check. Close the game and run `Remove Daybreak.cmd` before updating either mod. This restores the original profile and launcher and keeps your saves. Keep the backup folder in place if preparation is interrupted.

The patch excludes Daybreak's optional DLLs and online tools. Custom boss audio, drop glows and encounter settings that depend on those DLLs may be unavailable. See [the installation notes](Daybreak%20-%20Read%20Me.txt) for details.
