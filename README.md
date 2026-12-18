# SchummelPartie with Clickable Controls

A fork of [Lyzev/SchummelPartie](https://github.com/Lyzev/SchummelPartie) for Pummel Party. The companion mod adds clickable board, item, minigame, practice and cosmetics controls, saved presets and a first-run setup. The original settings menu remains available.

See the [complete mod guide](MOD_GUIDE.md) for setup, features, hotkeys, and in-game test status.

## Build locally

You need a .NET SDK and a 64-bit Mono installation of Pummel Party with MelonLoader and UrGUI installed. The source was developed against Pummel Party 1.14.1k, MelonLoader 0.7.3, and UrGUI 1.1.2.

```powershell
.\Build.ps1 -GameDirectory 'C:\Games\Pummel Party'
```

The two DLLs appear in `build/`. With the game closed, copy both to its `Mods/` folder. Use **Open Mod Controls** in the upper-right corner after launching the game.

`-SelfTest` adds a developer self-test that drives local bot matches and quits the game. It only runs when `UserData/SchummelPartie/selftest.request` exists. Do not ship those builds.

## Features

- **First-run setup** picks a preset and the assists that start enabled, and shows how to reopen the menu. It can be closed without changing anything and reopened from **Settings > Run setup again**.
- **Presets**: Normal Play, Board Testing and Minigame Practice are built in. You can create, rename, delete and switch custom presets. The selected preset and its settings are saved in `UserData/SchummelPartie/companion.json`. Changes to a custom preset are saved automatically. Switching presets only changes settings; it never gives items, teleports or unlocks cosmetics. Existing `settings.json` values become the custom preset "My Settings" on first launch.
- **Board** has dice buttons, teleportation, key controls and game speed. The dice buttons queue the game's own dice action, so the turn continues normally.
- **Items** shows game icons, categories, search, favorites and the selected recipient's inventory. Items and keys can go to any player, including one whose turn it isn't. The item pickup popup can be hidden. Icons and names come from the installed game at runtime.
- **Minigame** shows switches for the current round and a list of supported minigames. The list shows whether each assist is on, keeping implementation status apart from live-test status.
- **Practice** starts any minigame offline with 1–7 bots from the main menu. The picked minigame repeats until you finish. You can replay the current round, skip the wait between rounds, or finish the series after the current round.
- **Cosmetics** can unlock local loadout cosmetics.

Unavailable controls say why, for example "Host only", "Wait for your dice" or "Select a recipient". The status line reports success only after the game confirms the action. The Speed module is off by default because it makes movement feel slippery.

Board actions such as item grants require hosting. Use gameplay changes in local matches or private matches where players agree to them.

## Companion assists

| Assist | Minigame in 1.14.1k | Live test |
| --- | --- | --- |
| Route to nearest reachable key | Morphing Maze | 1.14.1k, 2026-12-19: route drawn in a practice match with bots |
| Aim shots at visible opponents | Tunneling Tanks | 1.14.1k, 2026-12-19: a scripted shot was redirected; real mouse aiming is untested |
| God Mode (local player) | None; no minigame uses `HorseFighterController` | Not testable on 1.14.1k |

See [the upstream README](UPSTREAM.md) for original features and [the project license](LICENSE) for redistribution terms.

## Fork changes

This fork modifies the upstream loader, debug controls, local-player checks, the Speed default, settings saving, and the Finder and Memory Menu overlays. It also adds the separate clickable-controls companion. See the Git history and source for details. The original copyright and AGPL-3.0 license are retained.
