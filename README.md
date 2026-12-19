# The Stubborn Gull

[![Unity](https://img.shields.io/badge/Unity-6000.6.12f1-000000?logo=unity&logoColor=white)](https://unity.com/releases/editor/archive)
[![C#](https://img.shields.io/badge/C%23-.NET%20Standard%202.1-512BD4?logo=dotnet&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/)
[![Render Pipeline](https://img.shields.io/badge/Render%20Pipeline-URP%202D-1f6feb)](https://docs.unity3d.com/Manual/urp/urp-introduction.html)
[![Input](https://img.shields.io/badge/Input-New%20Input%20System-1f6feb)](https://docs.unity3d.com/Packages/com.unity.inputsystem@latest)
[![Platform](https://img.shields.io/badge/Platform-Windows%20x64-0078D6?logo=windows&logoColor=white)](#building)
[![Art](https://img.shields.io/badge/Art-Kenney%20Pirate%20Pack%20(CC0)-2ea44f)](https://kenney.nl/assets/pirate-pack)
[![Course](https://img.shields.io/badge/Course-EC--334%20Game%20Design%20%26%20Development-6f42c1)](#course-context)

A top-down 2D naval adventure about wind, debt and one torn sea chart.

You play Kesh, a fisher's kid from the starving island of Low Tide. With a patched-up sloop called the *Stubborn Gull*, you sail the Salt Ring, beat the guardian warships of four Harbor Lords, and take back the four pieces of your grandfather's chart. Every guardian you beat surrenders, and you decide whether to plunder it or let it go. Those choices decide how the story ends.

---

## Table of Contents

- [Features](#features)
- [Getting Started](#getting-started)
- [Controls](#controls)
- [Gameplay](#gameplay)
- [Project Structure](#project-structure)
- [Architecture](#architecture)
- [Building](#building)
- [Autopilot Demo Build](#autopilot-demo-build)
- [Automated Testing](#automated-testing)
- [Course Context](#course-context)
- [Credits and Licences](#credits-and-licences)

---

## Features

- **Wind-driven sailing.** Three sail levels and a wind that shifts every 30 seconds. Sailing downwind is up to 1.3x faster; sailing into it drops to about 0.3x.
- **Broadside combat.** Cannons fire only from the port and starboard sides, each side reloads on its own, and every shot uses ammunition.
- **Readable, fair enemies.** Enemy ships run a seven-state AI and their gun ports glow 0.45 s before every volley, so the player can dodge.
- **A moral choice with consequences.** Plunder or mercy changes your rewards, how each harbor talks to you, and which of the two endings you reach.
- **Economy.** Gold and shot come from fights and plunder, and go on repairs and ammunition. Sinking costs half your gold.
- **Game feel.** Trauma-based screen shake, pooled explosions, smoke, splashes and wake foam, damage-stage ship sprites, sinking animation and floating damage numbers.
- **Procedural audio.** All twelve sound effects and the ocean ambience are synthesised in code at start-up. The project contains no audio files.
- **Runtime-built world.** One scene and one `Bootstrap` script build the islands on Tilemaps, the harbors, forts, ships, camera and UI from data.

---

## Getting Started

### Requirements

| Requirement | Version |
|---|---|
| Unity Editor | **6000.6.12f1** (Unity 6), installed through Unity Hub |
| Operating system | Windows 10 or 11 (x64) for the build target |
| IDE (optional) | Visual Studio 2022 or later with the Unity workload |

### Open the project

1. Clone the repository:
   ```bash
   git clone https://github.com/Smmedy06/the-stubborn-gull.git
   ```
2. In Unity Hub choose **Add > Add project from disk** and select the cloned folder.
3. Open it with Unity **6000.6.12f1**. The first import rebuilds the `Library` folder and takes a few minutes.
4. Open `Assets/Scenes/StubbornGull.unity` and press **Play**.

> The scene contains only a `Bootstrap` object. Everything else is created when you press Play.

---

## Controls

| Input | Action |
|---|---|
| `W` / `S` or `Up` / `Down` | Raise or lower the sail (three levels) |
| `A` / `D` or `Left` / `Right` | Steer |
| `Q` / `E` (or `J` / `L`) | Fire the port (left) or starboard (right) broadside |
| `F` or `Enter` | Dock at a harbor, or board a surrendered guardian |
| Mouse wheel | Zoom |
| `Esc` | Pause; the pause screen lists all controls |

**Gamepad:** left stick steers, triggers or D-pad change the sail, shoulder buttons fire, the south button docks.

---

## Gameplay

| Island | Lord | Guardian | Guardian hull | Guns per side |
|---|---|---|---|---|
| Low Tide (home) | Old Maren | none (safe waters) | - | - |
| Brinehold | Lord Varrow | The Red Toll | 170 | 3 |
| Ironkeep | Lady Ilse | The Gilded Debt | 210 | 3 |
| Gullwatch | Lady Sennet | The Green Warden | 250 | 4 |
| Saltspire | Lord Oruk | The Long Tithe | 290 | 4 |

1. A Lord's harbor stays chained shut until its guardian is beaten.
2. At 25% hull a guardian surrenders. Board it and choose:
   - **Plunder:** +90 gold and +30 shot. Feared +1.
   - **Mercy:** +20 shot and free repairs at that harbor. Respected +1.
3. Dock at the opened harbor to recover that Lord's chart piece. Docking also sets your respawn point.
4. With all four pieces, sail into the **Undertow Reef** in the far north.
   - Respected >= Feared: **The Free Sea**
   - Otherwise: **Same Sea, New Flag**

| Economy | Value |
|---|---|
| Starting gold / shot | 40 / 60 (hold carries 120) |
| Repair | 6 gold per 10 hull |
| Ammunition | 15 shot for 8 gold |
| Sinking | Lose half your gold, return to the last harbor |

---

## Project Structure

```
Assets/
  Editor/
    ProjectSetup.cs          Scene creation and build menu items
    PirateSpriteImporter.cs  Import settings for the Kenney sprites
  Resources/
    Pirate/                  Kenney Pirate Pack sprites (CC0)
    Fonts/                   Luckiest Guy, Lilita One, Varela Round (with licences)
  Scenes/
    StubbornGull.unity       The game scene
  Scripts/
    Core/     Bootstrap, GameFlow, GameManager, GameConfig, AudioManager,
              Pool, SpriteLibrary, AutoTest, Autopilot
    Ships/    ShipMovement, Health, Cannons, ShipVisual, PlayerController,
              EnemyAI, EnemyFactory, PlayerGuides
    Combat/   Cannonball, Effect (Fx)
    World/    WorldBuilder, Harbor (FortTower, Reef), PatrolZone
              (WaveField, CameraFollow), WindSystem
    UI/       UIManager, UIFactory (ButtonFx, Fader), Minimap
Packages/                    Unity package manifest
ProjectSettings/             Unity project settings
```

All tuning numbers, island layout, prices and dialogue live in `Assets/Scripts/Core/GameConfig.cs`.

---

## Architecture

| Pattern | Where it is used |
|---|---|
| **Component composition** | A ship is `ShipMovement` + `Health` + `Cannons` + `ShipVisual`, plus either `PlayerController` or `EnemyAI` as its brain. Three enemy types, no subclasses. |
| **Observer (C# events)** | `Health.Changed / Damaged / Died`, `Cannons.Fired / AmmoChanged`, `GameManager.GoldChanged / ReputationChanged / ChartChanged`, `GameFlow.StateChanged`, `WindSystem.WindShifting` |
| **State machine** | `EnemyAI`: Patrol, Chase, Broadside, Return, Surrender, Leaving, Sunk. `GameFlow`: Title, Playing, Dialogue, Menu, GameOver, Ending |
| **Singleton** | `GameManager`, `AudioManager`, `GameFlow`, `UIManager`, `WindSystem` |
| **Factory** | `EnemyFactory` builds the player, skiffs, brigs and guardians from `ShipStats` data |
| **Object pool** | `Pool<T>` and `Fx`: cannonballs, explosions, smoke, splashes, wake foam |
| **Interface** | `IShipPilot` lets the AutoTest bot and the Autopilot drive the player ship without `PlayerController` knowing |

Engine techniques:

- **Physics.** Ships are dynamic `Rigidbody2D` bodies moved in `FixedUpdate`. Islands use `TilemapCollider2D` + `CompositeCollider2D`, harbors are triggers, and cannonballs sweep with `Physics2D.CircleCastAll` so they cannot tunnel.
- **Game state and pause.** `GameFlow.SetState` sets `Time.timeScale` together with the state. Menus animate with `unscaledDeltaTime`.
- **Camera.** Follows in `LateUpdate` with frame-rate independent smoothing `1 - exp(-k * dt)`, leads ahead of the ship and zooms out with speed.
- **UI.** One canvas with **Scale With Screen Size** (1440 x 810 reference). The HUD uses events for values that change occasionally and polls the reload bars every frame.

---

## Building

Use the Unity menu **The Stubborn Gull**:

| Menu item | Output |
|---|---|
| **Build for Windows** | `Builds/Windows/TheStubbornGull.exe` (the normal game) |
| **Build Autopilot Demo (separate)** | `Builds/Autopilot/TheStubbornGull-Autopilot.exe` |
| **Rebuild Game Scene** | Regenerates `Assets/Scenes/StubbornGull.unity` |

Command line:

```bash
Unity.exe -batchmode -quit -projectPath <path> -executeMethod StubbornGull.EditorTools.ProjectSetup.BuildWindows
```

The `Builds/` folder is not tracked in the repository.

---

## Autopilot Demo Build

A separate build that plays the whole game from start to finish. Click **Set sail** and an AI captain takes over:

- reads each dialogue line at a normal pace;
- plans routes around the islands with A* pathfinding;
- fights patrols and all four guardians with broadsides;
- spares each guardian, docks, repairs and buys shot;
- crosses the Undertow Reef to *The Free Sea* ending.

Press `F1` to take the helm back, and `F1` again to return it to the autopilot.

The autopilot code is wrapped in `#if AUTOPILOT` and is compiled only into this build (scripting define `AUTOPILOT`). The normal game and Play mode in the editor do not contain it. It drives the ship through the same `IShipPilot` interface as the test bot, so every action goes through the normal game rules. Two safety nets keep the demo from failing: the hull never falls below 12%, and the hold is topped up when it is nearly empty.

---

## Automated Testing

`Core/AutoTest.cs` is an automated play-through that runs only when the player is started with an argument:

```bash
TheStubbornGull.exe -autotest "C:\path\to\output"
```

It plays the opening of the game, fights the first guardian, makes the choice and docks. Along the way it writes `autotest.log` (position, hull, ammunition, gold, frame rate) and saves screenshots.

The autopilot build has a matching full-run check:

```bash
TheStubbornGull-Autopilot.exe -autopilot-selftest "C:\path\to\output"
```

---

## Course Context

Final project for **EC-334 Game Design and Development**. The design maps onto the course material:

- Layered Tetrad, MDA, the eight kinds of fun and Fullerton's formal elements (design)
- GameObjects and components, MonoBehaviour lifecycle, physics, input, Tilemaps (engine)
- UI, audio, juice, object-oriented design, events and game state (systems)

---

## Credits and Licences

| Asset | Author | Licence |
|---|---|---|
| Pirate Pack sprites | [Kenney](https://kenney.nl/assets/pirate-pack) | CC0 1.0 (`Assets/Resources/Pirate/Kenney_License.txt`) |
| Luckiest Guy font | Astigmatic | Apache License 2.0 (`Assets/Resources/Fonts/LICENSE-LuckiestGuy.txt`) |
| Lilita One font | Juan Montoreano | SIL Open Font License 1.1 (`Assets/Resources/Fonts/OFL-LilitaOne.txt`) |
| Varela Round font | The Varela Round Project Authors | SIL Open Font License 1.1 (`Assets/Resources/Fonts/OFL-VarelaRound.txt`) |
| Sound effects | Generated in code (`AudioManager.cs`) | Part of this project |

Game design, code and procedural audio by the EC-334 project group.
