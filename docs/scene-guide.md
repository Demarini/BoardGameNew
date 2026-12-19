# Scene guide — `Assets/Scenes/VRCDefaultWorldScene.unity`

Object-by-object map of the world scene: what each thing is, whether it's live, and which script owns it.
The game-flow walkthrough (turn loop, dice, mystery, sync) lives in the
`board-game-project-architecture` skill; this file is about **what is in the hierarchy and why**.

Status legend: **LIVE** = used at runtime · **THEME** = seasonal decoration, swapped per event ·
**DORMANT** = present but not wired to anything current · **TEMP** = test scaffolding, safe to ignore ·
**?** = purpose not confirmed, see "Open questions" at the bottom.

---

## Root objects

| Object | Status | What it is |
|---|---|---|
| `VRCWorld` | LIVE | VRChat scene descriptor + pipeline manager. Spawn point. Also carries the network-ID table for every UdonBehaviour. |
| `Main Camera` | LIVE | Editor/default camera. VRChat replaces it at runtime. |
| `Directional Light` | LIVE | Sun. |
| `EventSystem` | LIVE | Unity UI input. Required for the world-space canvases. |
| `BoardGame` | LIVE | **The game.** Every gameplay script, the physical board, cameras, audio, and menu UI live under here. See the next section. |
| `Cylinder` | LIVE | The ground. A 35-unit-wide flat cylinder at y -1 that the board sits on. Always present regardless of theme; themes decorate on top of it. |
| `WaterLarge-Calm` | LIVE | 500×500 water plane at y -5. The "island" surround so the world isn't floating in empty space. |
| `Floor` (inactive) | DORMANT | 30×30 flat plane at y 0. Off. Pre-`Cylinder` floor, kept only as a leftover. |
| `TempCamera` ×2 | TEMP | Two plain cameras with no scripts. Used to frame screenshots / thumbnails. |
| `USharpVideo - *` ×7 (all inactive) | LIVE | The music players and the game-start anthem. See `docs/music-player.md`. |
| `HalloweenStuff 1` (or whichever theme prefab is currently in) | THEME | Seasonal set dressing from `Assets/MapVersions/`. Lives at root so the game object never has to change. |

### Theme prefabs (`Assets/MapVersions/`)

Each holiday is one prefab instanced at root. Only one should be in the scene at a time. Their **root transform position is baked in** and is what centers the decorations on the board, so do not reset them to origin; leave the position that the prefab carries.

| Prefab | Notes |
|---|---|
| `HalloweenStuff 1.prefab` | Current, full set: gravestones, fences, crypt, spider webs, mist, blood decals, `Mikeys` jump-scare pool + `Scripts` (`RunMikeyPlayer`, `MikeyRotate`) + `AmbientAudio`. |
| `HalloweenStuff.prefab` | Older, fences only. Superseded. |
| `ThanksgivingStuff.prefab` | Removed from the scene 2026-09-23. |
| `ChristmasStuff.prefab`, `NewYears.prefab`, `StPaddys.prefab`, `Spring.prefab`, `Spring2.prefab`, `FourthOfJuly.prefab`, `FourthOfJuly 1.prefab`, `FourthOfJulyFireworks.prefab`, `Brits.prefab`, `BritStuff.prefab`, `ForestStuff.prefab`, `Gay.prefab` | Other themes. `FourthOfJulyFireworks` is also used inside `BoardGame/WinnerGameObject/Fireworks`. |

The `RunSanta.cs` script under `Assets/Scripts/MiscScripts/` belongs to the Christmas theme.

---

## `BoardGame/` — the game object

```
BoardGame/
  Scripts/               <- every gameplay UdonSharpBehaviour, grouped by folder
  Board/                 <- the physical board (49 spaces)
  CreateCustomBoard/     <- per-space data + the prefabs UpdateBoard copies
  DiceRollerObjects/     <- the dice, its click target, and its camera
  Cameras/               <- 64 player-portrait cameras
  UIBackground1/         <- the menu panel (join / leave / start / etc.)
  DisplayUIAnimator/     <- the "current player" display + 64 portrait panels
  Audio/                 <- one AudioSource per space effect
  WinnerGameObject/      <- end-of-game celebration (inactive until a win)
  Logs/       (inactive) <- old game-log panel
  Canvas/                <- current game-log panel
  FollowPlayer           <- empty transform, unused
```

### `Scripts/`

One empty GameObject per behaviour. This is where you look for any script reference.

| Path | Component | Role |
|---|---|---|
| `GameScripts/GameVariables` | `GameVariables_BoardGame` | Almost all `[UdonSynced]` state. Owner is master. Fans out change-detection to every subsystem in `OnPreSerialization` / `OnDeserialization`. |
| `GameScripts/GameController` | `GameController_BoardGame` | Orchestrator: start/end game, turn handoff, dice gating, `Process*` space effects, music player on/off, intro (anthem) window. |
| `GameScripts/RollDiceHelper` | `RollDiceHelper_BoardGame` | Master-only dice math, rubber-banding, landing pipeline. |
| `GameScripts/RunDiceTimer` | `RunDiceTimer` | Idle-prompt timer (nags a player who hasn't rolled). |
| `GameScripts/UpdateSpaces` | `UpdateSpaces` | Red/blue outline highlighting on the board. |
| `GameScripts/SyncHelper` | `SyncedHelper` | `IsReady()` guard for code that can run before first sync. |
| `GameScripts/MysteryManager` | `MysteryManager` + AudioSource | Mystery-space slot-machine spin and result application. Also holds the spin tick sound. |
| `GameScripts/PlayerChoiceRelay` | `PlayerChoiceRelay` | Client → master channel for "pick a player" spaces. |
| `GameScripts/IntroVideoSync` | `IntroVideoSync` | Keys an intro animation to the master's anthem video start. (`IntroVideoSync_BoardGame.cs` is a byte-identical duplicate with a different class name; only `IntroVideoSync` is in the scene.) |
| `PlayerScripts/PlayerLists` | `PlayerList_BoardGame` | Roster: ids, names, statuses. Synced. |
| `PlayerScripts/PlayerFunctions` | `PlayerFunctions_BoardGame` | Add/remove player, client → master relay for join/leave. |
| `UIScripts/GameFunctions` | `GameFunctions_BoardGame` | Every menu button lands here. Plays the click sound then calls into GameController / PlayerFunctions. |
| `UIScripts/RotateHourglass` | `RotateHourglass` | Spins the hourglass idle visual. Its `followPlayer` field is unused (the code that used it is commented out). |
| `UIScripts/SpacePopupHUD` | `SpacePopupHUD` | Head-tracking popup ("Roll the Dice!", space results). Children: `Canvas` (the popup), `SonicDronwing` (drowning-music AudioSource used by the roll timer), `RollTimer` (`RollTimerBar` — the countdown bar above the popup, auto-rolls on timeout). |
| `UIScripts/PlayerChoiceMenuCanvasObject` | – | Holds `PlayerChoiceMenuCanvas` → `ChoiceMenu` (`PlayerChoiceMenu`) with a pool of 64 `PlayerChoiceButton`s. Generated by `BoardGame → Create Choice Menu` / `Populate Choice Menu Buttons`. |
| `CameraScripts/CameraFollowHead` | `CameraFollowHead` | Moves the 64 portrait cameras to each player's head and takes the pictures. |
| `CameraScripts/UpdatePlayerCamerasOnSpace` | `UpdatePlayerCamerasOnSpace_BoardGame` | Decides which portrait cameras render, tiered by player count. |
| `AudioScripts/ToggleGameAudio` | `ToggleGameAudio_BoardGame` | Turns synced effect counters into the right clip under `BoardGame/Audio`. |
| `HelperFunctions` | `HelperFunctions_BoardGame` | `DataList` ↔ JSON helpers. |

### `Board/`

- `Spaces/Space - 0` … `Space - 48` — the 49 visual spaces, laid out by `BoardGame → Generate Board From JSON`. Each is a copy of `CreateCustomBoard/Prefabs/Space`.
- `OldBoard` (inactive, empty) — leftover.

Each `Space - N` has 14 children in a **fixed order that scripts index by number**:

| Index | Child | Purpose |
|---|---|---|
| 0–6 | `BoardGame4/9/16/25/36/49/64` | Legacy sub-grids for the old square-board generator. Inactive. |
| 7 | `Canvas` | `Text` = space number, `Text (1)` = effect description (mutated during a mystery spin). |
| 8 | `PlayerBorder1` | **Red** outline, front half. |
| 9 | `PlayerBorder2` | **Red** outline, back half. |
| 10 | `CurrentBorder1` | **Blue** outline, front half. |
| 11 | `CurrentBorder2` | **Blue** outline, back half. |
| 12 | `WhiteBorder` | Neutral border, always on. |
| 13 | `SpaceImage` | The face material (mutated during a mystery spin). |

Outline rules (`UpdateSpaces.UpdateOutlineSpaces`): last roller's space → red (8+9); your space → blue (10+11); same player → blue only; two different players on the same space → red back + blue front (9+10), which is the "halved" look.

### `CreateCustomBoard/`

The scene-side half of board generation. Paths are hard-coded in `Assets/Editor/UpdateBoard.cs`.

| Path | Purpose |
|---|---|
| `Prefabs/Space` (inactive) | Visual template that `UpdateBoard` clipboard-copies per space. |
| `Prefabs/SpaceSetting` (inactive) | `SpaceSettings` data template, copied per space. |
| `Scripts/SpaceSettings` | Parent of the 49 live `SpaceSettings` instances. `GameController.GetSpace(i)` is `GetChild(i)` here. Child order **must** match `Board/Spaces`. |
| `Scripts/BoardSettings` | Legacy square-board size enum. Superseded by JSON. |
| `Scripts/ImageSettings` | Material per space type. |
| `Scripts/TextSettings` | Description-text templates per space type. |

`MysteryManager` is *not* here; it's under `Scripts/GameScripts` and is found by type. Per-space audio was once going to live here too (an empty `AudioSettings` placeholder), but it ended up as `BoardGame/Audio` + `ToggleGameAudio`.

### `DiceRollerObjects/DiceRoller/`

| Child | Status | Purpose |
|---|---|---|
| `6sidedDice` | LIVE | The die mesh + Animator. `GameVariables.RollTheDiceAnim` sets `RollOne`…`RollSix` bools. |
| `DiceInteract` (inactive by default) | LIVE | BoxCollider + `RollDiceInteract_BoardGame`. This is the thing players click. `GameController.CheckToUpdateDiceClickerInteract` turns it on only for the current player, and off during the intro / after a roll. Also holds the network ID used by `RollTimerBar`'s auto-roll. |
| `Circle`, `Circle.001` | LIVE | Decorative rings under the die. |
| `Camera` | LIVE | Renders the dice close-up (has an AudioListener; VRChat ignores extra listeners). |
| `Cube` (inactive) | DORMANT | Old click target. |
| `HourglassRotationAnimator` (inactive) | DORMANT | Old idle hourglass. `RotateHourglass` script still exists but this object is off. |

### `Cameras/`

`CameraPivot (1)` … `(64)`, each with one `Camera (1)` (inactive until needed). `CameraFollowHead.cameras` points at these; each renders one player's face into a RenderTexture shown on the matching `DisplayUIAnimator/DisplayUI/PlayerPanels/Player (N)` quad and on the board space they occupy. `UpdatePlayerCamerasOnSpace` enables only the ones for players in the game.

### `UIBackground1/` — the menu panel

A prefab instance of `Assets/BoardGame/Prefabs/UIBackground1.prefab`. Rename candidate ("MenuPanel" would be clearer), but the name isn't referenced by any script so renaming is safe.

```
UIBackground1  (backing quad + BoxCollider)
  UI/
    Click                      <- click AudioSource (GameFunctions.clickAudio)
    BoardGameUI (Canvas, VRCUiShape)
      MainPanel/MenuPanel      <- PLAYER menu
        AddToGame        -> GameFunctions.JoinClicked
        RemoveFromGame   -> GameFunctions.LeaveClicked
        PlayersInGameButton     (leftover "Players in World" button, no handler, hidden in-game)
        UpdatePictures   -> GameFunctions.UpdatePicturesClicked
        Master                  (text: current master name)
        VolumeSliderTitle       (label only, the slider itself is inside the music player)
      MainPanel/MenuPanel (1)   <- two TitleText images, decorative
      MainPanel (1)/MenuPanel   <- MASTER menu (handlers early-out for non-master)
        StartGame        -> GameFunctions.StartGameClicked
        NextPlayer       -> GameFunctions.NextPlayerClicked
        ForceLeaveGame   -> GameFunctions.ForceRemovePlayer   (kicks the current player; button text says "force player leave game")
        EndGame          -> GameFunctions.EndGameClicked
        ToggleMusic      -> GameFunctions.ToggleMusic2        (turns the music player ON for everyone)
```

`ForceLeaveGame` is a scene-level rename of the prefab's `PreviousPlayer` object; the prefab asset still uses the old name.

### `DisplayUIAnimator/DisplayUI/`

The Animator on `DisplayUIAnimator` used to raise the board when Start was pressed. It's no longer driven; the display is always up. The children are still live:

| Child | Purpose |
|---|---|
| `UIBackground1 (1)` | Backing quad. |
| `DisplayUICanvas/MainPanel/CurrentPlayer` + `Player` | "Current player" label and name (`GameController.currentPlayerText` is the `Player` Text). |
| `Plane` | Backing. |
| `PlayerPanels/Player (1)…(64)` | Portrait quads fed by `Cameras/`. Inactive until a player fills that slot. |

### `Audio/`

One inactive AudioSource per cue. `ToggleGameAudio` plays a cue by toggling the object off → on (play-on-awake). Current cues: `Click`, `NotifyAudio`, `ChooseSomeoneToDrink`, `Drink`, `DrinkWithHost`, `EveryoneDrink`, `GirlsDrink`, `GuysDrink`, `SpookySendBackToStart`, `SwapWithFirst`, `SwapWithLast`, `RollAgain`, `Immune`, `DrinkWhatYouRoll`, `MissTurn`, `Chosen`, `LeaderDrink`, `PatriotsDrink`, `CommiesDrink`, `ChooseSomeoneToSwap`, `SwapHappened`, `ChosenToSwap`.

To reskin a cue for a theme, swap the AudioClip on the AudioSource; the object name is what the script references.

### `WinnerGameObject/` (inactive)

Enabled by `GameVariables.DoWinnerActivities()` for 360 s after a win, then disabled. Contains `WinnerAudio`, three confetti particle systems, a `Canvas` (winner name), `FridayNight` (animated set piece), and `Fireworks/FourthOfJulyFireworks` (the fireworks show + sounds prefab reused from the July theme). While it's up, `GameController.TurnOffMusicPlayerVolume()` zeroes the music player's slider and restores it afterwards.

### `Logs/` (inactive) and `Canvas/`

Both carry a `GameLogDisplay` component that rebuilds a scrolling text log from `GameVariables.gameLogDataList` whenever `GameLogIncrement` changes.

- `Logs/DisplayUI/…` is the **old** log panel: a copy of the display-UI backing + its own canvas. Inactive and superseded.
- `Canvas/` (root child of BoardGame, has `VRCUiShape`) is the **current** log panel: `Panel` + `Scroll View`.

`Logs` can be deleted. Its network ID entry on `VRCWorld` will clean itself up on next save.

### `FollowPlayer`

Empty transform. `RotateHourglass.followPlayer` points here, but the code that used it is commented out. Unused.

---

## Where the persistent references live

If you move or rename something and the game breaks, these are the inspector fields that hold scene references (all on objects under `BoardGame/Scripts`):

| Script | Field | Points at |
|---|---|---|
| `GameController` | `boardGameSpaceSettings` | `CreateCustomBoard/Scripts/SpaceSettings` |
| `GameController` | `diceObjectInteract` | `DiceRollerObjects/DiceRoller/DiceInteract` |
| `GameController` | `currentPlayerText` | `DisplayUIAnimator/DisplayUI/DisplayUICanvas/MainPanel/Player` |
| `GameController` | `musicPlayerObject`, `musicPlayerVolumes[3]`, `volumeSlider` | the active `USharpVideo - *` root, its three AudioSources, its volume slider — see `docs/music-player.md` |
| `GameController` | `gameStartIntroObject`, `introVideoSync` | `USharpVideo - NationalAnthems`, `Scripts/GameScripts/IntroVideoSync` |
| `GameFunctions` | `clickAudio`, `musicPlayer`, `audioSources` | `Audio/Click`, active music player root, its `AudioSources` child |
| `GameVariables` | `winnerGameObject`, `rollDiceAnim` | `WinnerGameObject`, `6sidedDice` Animator |
| `CameraFollowHead` | `cameras[64]` | `Cameras/CameraPivot (N)` |
| `UpdatePlayerCamerasOnSpace` | `displayPanelPlayerCameras[64]`, `boardGameSpacesObject` | portrait cameras, `Board/Spaces` |
| `ToggleGameAudio` | one field per cue | `Audio/<cue>` |

---

## Removed on 2026-09-23 (for anyone reading old commits)

- `AnyomBoard` root object, `BoardGame/Board (1)`, and `AnyomBoard.cs` — abandoned "alternate board for one player" idea; the script body was empty.
- `TestObjects`, `TestScript`, `TestUI`, `PlayerList` and the `TestScript.cs` / `Player.cs` scripts — SetActive perf-testing scaffolding.
- `CreateCustomBoard/Scripts/AudioSettings` and `OldSpaces` — empty placeholder transforms.

## Open questions

- `GameFunctions.ToggleMusic` (local AudioSources toggle) and `TurnOnMusic` / `TurnOffMusic` (both set the synced flag to **false**; `TurnOnMusic` looks like a copy-paste slip) aren't wired to any button. Probably leftovers; left in place until someone wants an "off" button.
