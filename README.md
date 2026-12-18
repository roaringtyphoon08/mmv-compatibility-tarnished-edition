# mmv-compatibility-tarnished-edition
The compatibility patch for MMV for the Elden Ring Nightreign Tarnished Edition Mod.

Use this patch with Tarnished 0.3.8. If you installed a new copy of
Tarnished, follow the steps below.

Install instructions:

1. Close Nightreign. Extract this patch into the installed Tarnished folder
   that contains Launch.cmd and install-receipt.json. Accept replacement
   of Launch.cmd. Keep your mod folder as it is.
2. Put the original More Map Variations 2.1.8 hotfix 3 ZIP beside Launch.cmd.
   Leave that ZIP compressed. Its filename can vary.
3. Double-click Launch.cmd. The first run checks your downloads, combines
   the files and starts Tarnished offline. Allow 14 GiB free for preparation.
   Textures and shaders may take several minutes each. Leave the window open.

Download More Map Variations separately from the authors at
https://www.nexusmods.com/eldenringnightreign/mods/578
Follow the mod's game and DLC requirements. Use its original 2.1.8.3 ZIP.
Different versions need a compatible patch, so you'll have to wait for me to update.

After the first successful launch, you can move the MMV ZIP elsewhere.
Launch.cmd reuses the combined files. No original Tarnished installer ZIP,
separate runtime installation, file picker or extra setup command is needed.

Before experimenting with mods, back up your Tarnished save and companion
files. The patch keeps the existing offline CHR_TARNISHED.sl2 profile.
It preserves the original mod folder. It uses Tarnished's player animations
and resolves shared attack IDs in favor of Tarnished. It excludes MMV's
server tools, alternate save profile and custom item glow DLL. Use only
the included offline launch path.

Removal
Close the game and run Remove MMV.cmd before replacing either mod. It restores
the original 0.3.8 launcher and profile and checks the generated files
before removing them. It leaves your ZIP and saves alone. If files have
changed, read the message before proceeding. Once removal succeeds, you can
delete the MMV and MMV Patch folders, Remove MMV.cmd and this text file.

Troubleshooting
If the game fails to start, check the message in the launch window.
For a full check without starting the game, run Launch.cmd --verify from
this folder. The normal launcher checks file sizes and the shared files.
A full check verifies every combined file and can take longer. If setup
was interrupted, keep the profile backup. Close any preparation window,
then retry Launch.cmd. Use Remove MMV.cmd to return to standalone play.

This patch contains compatibility code, hashes, rules and software
dependencies. All game and mod assets are obtained from your own files.

