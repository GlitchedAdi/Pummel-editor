# SchummelPartie with Clickable Controls

A fork of [Lyzev/SchummelPartie](https://github.com/Lyzev/SchummelPartie) for Pummel Party. The companion mod adds clickable board, minigame, and cosmetics controls. The original settings menu remains available.

## Build locally

You need a .NET SDK and a 64-bit Mono installation of Pummel Party with MelonLoader and UrGUI installed. The source was developed against Pummel Party 1.14.1k, MelonLoader 0.7.3, and UrGUI 1.1.2.

```powershell
.\Build.ps1 -GameDirectory 'C:\Games\Pummel Party'
```

The two DLLs appear in `build/`. With the game closed, copy both to its `Mods/` folder. Use **Open Mod Controls** in the upper-right corner after launching the game.

## Features

- **Board** offers dice selection, teleportation, key controls, and a searchable item picker with a recipient selector.
- **Minigame** shows switches for the current round. The companion adds local-player protection for Horse Fighter, shot aiming for Tanks, and route hints for Winter Maze.
- **Cosmetics** can unlock local loadout cosmetics.

Board actions such as item grants require hosting. Use gameplay changes in local matches or private matches where players agree to them.

See [the upstream README](UPSTREAM.md) for original features and [the project license](LICENSE) for redistribution terms.

## Fork changes

This fork modifies the upstream loader, debug controls, local-player checks, and the Finder and Memory Menu overlays. It also adds the separate clickable-controls companion. See the Git history and source for details. The original copyright and AGPL-3.0 license are retained.
