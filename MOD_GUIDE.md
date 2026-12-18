# SchummelPartie Mod Guide

SchummelPartie with Clickable Controls is a Pummel Party mod based on [Lyzev’s original SchummelPartie](https://github.com/Lyzev/SchummelPartie). It adds a mouse-driven panel for board actions, items, minigame assists, offline practice, cosmetics, and presets. The original SchummelPartie menu is still available. Use gameplay changes in local matches or private matches where everyone agrees to them.

## Install and open the mod

The development build targets **Pummel Party 1.14.1k** on 64-bit Windows with the Mono runtime, **MelonLoader 0.7.3**, and **UrGUI 1.1.2**. Other game versions have not been verified.

1. Install MelonLoader for Pummel Party and place `UrGUI.dll` in the game’s `UserLibs` folder.
2. With the game closed, place `SchummelPartie.dll` and `ZZ_PartyCameraFix.dll` in its `Mods` folder.
3. Launch the game and click **Open Mod Controls** in the upper-right corner.
4. Pick a preset in the first-run setup or dismiss the screen. You can reopen it under **Settings → Run setup again**.

## Clickable controls

| Tab | Features |
| --- | --- |
| **Board** | Choose a dice result while your die is rolling, toggle free camera, set or restore the FPS cap, change game speed, give or remove one key per player, teleport the selected current player to a tile, or spawn a key on a tile. |
| **Items** | Choose any recipient, preview their keys and inventory, give or remove keys, and grant an active item. Search by name, browse by category, or save favorites. Item names and icons come from the installed game. |
| **Minigame** | View controls for the current round, change individual assists, open detailed settings, or end the round as host. The support list distinguishes implemented assists from tests observed in a particular game version. |
| **Practice** | Select a minigame, add 1–7 bots, choose their difficulty, and start an offline Minigames Only match. You can use an existing local lobby, auto-start loaded rounds, replay, skip the between-round wait, or finish after the current round. Some minigames require a specific player count. |
| **Cosmetics** | Unlock local loadout cosmetics through the game’s unlock system. The original settings window separately includes an achievement button. |
| **Settings** | Select a preset, create, rename or delete custom presets, and reopen first-run setup. |

### Board and inventory details

- **Dice:** Choose a number while the die is rolling. The mod queues the game’s board action so the turn can advance normally.
- **Teleport:** Activate the button while the intended player is current, then click a destination tile. The mod remembers that player while you select the destination.
- **Keys and items:** Select a recipient on the Items tab. You can grant items such as Magnet and Nuclear Waste Barrel when they are active in the current ruleset, including to players whose turn it is not.
- **Pickup effects:** **Hide item pickup popup** suppresses the grant animation at the source. Players may still see the item when it is equipped or used. Remote visibility has not been verified.
- **Status messages:** The panel explains disabled actions, such as **Host only**, **Wait for your dice**, or **Select a recipient**. Board grants and dice results are checked against game state before reporting success.
- **Local cosmetics:** This unlocks the cosmetics directly. It leaves recorded wins and spendable trophy balances alone.

### Presets and saved settings

**Normal Play**, **Board Testing**, and **Minigame Practice** are built in. Existing `settings.json` values are migrated into **My Settings** on first use. Custom preset changes and the selected preset persist in `UserData/SchummelPartie/companion.json`. Item favorites and practice preferences also persist there. Switching presets changes settings without triggering one-time actions such as item grants, teleport, or unlocks. The Speed override starts off on a fresh install because it changes how quickly characters accelerate and stop.

## Hotkeys

Most actions have clickable equivalents. The original game’s Debug shortcuts below come from the [upstream controls reference](UPSTREAM.md#modules). Their availability depends on Debug mode, the current screen, and the game build.

| Key | Action |
| --- | --- |
| **Insert** or **Right Shift** | Open or close the original SchummelPartie settings window. |
| **F11** or **Ctrl + F8** | Toggle free camera. Ctrl + F8 uses the companion camera. |
| **W/A/S/D**, **arrow keys**, **Q/E**, **Left Shift** | In the companion free camera, move, look, descend or rise, and move faster, respectively. |
| **Number key** | Select a dice result while the die rolls. Use the Board panel to see the available results. |
| **Left Ctrl + left-click** twice | In the original Debug controls, select a player and then click the destination tile. |
| **Left Shift + left-click** | Spawn a key at the board location under the cursor. |
| **P / O** | Give everyone one key or take one away. |
| **Minus (-)** | Give the current player five keys and a random item. This can affect a bot if it is the bot’s turn. |
| **Shift + E** | End the active minigame as host with Debug enabled. |
| **Numpad − / Numpad +** | Slow or speed animations in the upstream Debug controls. |
| **Up Arrow** | Toggle board arrows in the upstream Debug controls. It also looks up while the companion free camera is active. |
| **F9** | Force 15 FPS in the upstream Debug controls. |
| **Backtick** | Open the game console in the upstream Debug controls. |
| **Shift + F10 / Shift + F11** | Upstream connection test shortcuts. |
| **T / C** | Add trophies or crowns while the Unlocks controls are active with Debug enabled. |
| **Period held + R** | Reset unlocks in the Debug controls. This can erase unlock progress. |
| **F** | Trigger the shotgun shortcut in Barn Brawl when its module is active. |

## Minigame assists

Individual options can depend on the active minigame, your preset, and whether you are hosting. For the exact switches available on your build, use the **Minigame** tab during the round.

| Minigame or module | Assist |
| --- | --- |
| Animal Arithmetic | Show the answer, answer automatically, or both. |
| Mystery Maze | Show the route toward the exit. |
| Mortar Mayhem | Show the answer. |
| Batty Batter | Automatically swing at the ball. |
| Spooky Spikes | Automatically crouch or jump. |
| Rockin Rhythm | Automatically hit notes. |
| Pack and Pile | Automatically place boxes. |
| Treasure Hunt | Show a path toward treasure. |
| Swift Shooters | Automatically shoot valid targets. |
| Bomber | Unlimited bombs. |
| Finder | Show player and beacon positions. |
| Barn Brawl | God Mode, infinite shotgun, burst shotgun, player tracking, and optional camera-shake changes. |
| Presents | Automatically collect preferred presents. |
| Selfish Stride | Highlight the target bridge. |
| Memory Menu | Highlight target food. |
| Tanks / Tunneling Tanks | Rapid fire and companion aim assist that redirects a shot toward a visible opponent when you fire. |
| Sidestep Slope | God Mode. |
| Speedy Spotlights | Show player positions. |
| Daring Dogfight | God Mode, burst fire, player tracking, and a Kill All option. |
| Elemental Mages | Instant crystal pickup as host and optional camera-shake changes. |
| Crown Capture | Punch interval, stun, and crown options. |
| Explosive Exchange | Punch interval, stun, and bomb options. |
| Morphing Maze | Companion route hint to the nearest reachable key. |
| Horse Fighter | Companion damage protection for the local host character. Version 1.14.1k has no playable minigame using this controller. |
| AirJump / Speed / player tracking | Cross-minigame controls where the game supports them. |
| Force Present | Select the outcome of opening a present item. |

## What has been verified

| Area | Evidence on 1.14.1k |
| --- | --- |
| Board and items | Local bot matches confirmed turn-order and regular dice, movement and turn handoff, off-turn item and key grants, bulk key changes, teleport, and key spawning. The latest teleport and spawn checks called the tile action directly. Mouse tile selection was not part of that check. |
| Presets | A custom preset and its values survived a restart. Migration was compared with the pre-test settings. |
| Practice | Started Morphing Maze, replayed it, switched to Tunneling Tanks and finished the practice series in a local match. **Use this lobby** and **Skip wait** still need live checks. |
| Minigame assists | Player tracking was seen in Word Wars, the Morphing Maze route was drawn, and a scripted Tanks shot redirected toward a bot. Real mouse aiming remains unverified. |
| Items UI and online play | The picker and inventory panel are implemented. Search and favorites still need live checks. A grant with pickup effects enabled changed inventory, but the visual popup was not separately checked. Remote synchronization and visibility are unverified. |

## Build, develop, and troubleshoot

From the repository root, with a .NET SDK installed:

```powershell
.\Build.ps1 -GameDirectory 'C:\Games\Pummel Party'
```

The script uses dependencies from the installed game and writes both DLLs under `build/`. Use a normal build for play. The optional `-SelfTest` build responds to `UserData/SchummelPartie/selftest.request`, runs local diagnostics, and may launch matches or quit the game. Its outputs are local and should stay out of Git.

- `src/SchummelPartie/` contains the upstream fork and compatibility fixes, including safe player lookups in Finder and Memory Menu, settings writes, and the host round-ending handler.
- `src/PartyCameraFix/` contains the clickable panel, camera fallback, board controls, practice, items, presets, setup, feedback, and support records.
- If the panel is missing, check `MelonLoader/Latest.log` for startup errors and confirm both DLLs are in the game’s `Mods` directory.
- If movement feels slippery, disable **Speed** and start a fresh minigame to restore its standard movement settings.
- If an assist is missing, check the current round, the active preset, and the support list. Local-only features do not carry over to online play, and hosting does not install this mod for your friends.

See the [upstream documentation](UPSTREAM.md) for original controls and project history. This fork retains the original attribution and [AGPL-3.0 license](LICENSE).
