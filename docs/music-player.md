# Music player

The in-world music is a **USharpVideo** player (`Assets/USharpVideo/USharpVideo.prefab`) whose built-in
playlist is a list of YouTube URLs. There are seven instances at the scene root, all **inactive** in the
saved scene. Exactly one is "the music player" at any time, and one other is the game-start anthem.

## The instances

| Root object | Role | Playlist |
|---|---|---|
| `USharpVideo - Normal` | **Current music player** | 1 Vimeo intro clip, then 14 × the same YouTube video (placeholder list). |
| `USharpVideo - Normal (1)` | Alternate music player | 15 YouTube tracks (general party mix). |
| `USharpVideo - White People Turnt` | Alternate | Vimeo intro + 14 YouTube tracks. |
| `USharpVideo - White People Turnt (1)` | Alternate | 39 YouTube tracks (biggest list). |
| `USharpVideo - Christmas` | Alternate (Christmas theme) | 40 YouTube tracks. |
| `USharpVideo - Irish` | Alternate (St. Paddy's theme) | 15 YouTube tracks. |
| `USharpVideo - NationalAnthems` | **Game-start intro**, not music | 1 Vimeo anthem video + 14 padding entries. `loopPlaylist` off, volume 1. |

All music players share the same settings: stream mode on, loop playlist on, shuffle off, default volume 0.748.

Each instance is a full USharpVideo prefab: `ControlsUI` (URL field, progress, `Volume/Slider`, loop, sync
toggle), `AudioSources` (`VideoAudioSource`, `StreamAudioSourceL`, `StreamAudioSourceR`), `VideoScreen`, and
`Internals` (Unity + AVPro players). The screen is positioned at the same spot for all seven, so only one
should ever be active.

## How it turns on

The player is off until the **master** presses the `ToggleMusic` button on the master menu
(`BoardGame/UIBackground1/UI/BoardGameUI/MainPanel (1)/MenuPanel/ToggleMusic`).

```
ToggleMusic button
  -> GameFunctions_BoardGame.ToggleMusic2()          master-only guard
       gameVariables.MusicPlayerEnabled = true        [UdonSynced] bool
       gameVariables.RequestSerialization()
  -> every client, in OnPreSerialization / OnDeserialization / RollTheDiceAnim:
       if (MusicPlayerEnabled) gameController.TurnOnMusicPlayer()
       else                    gameController.TurnOffMusicPlayer()
  -> GameController_BoardGame.TurnOnMusicPlayer()
       musicPlayerObject.SetActive(true)
  -> USharpVideoPlayer.Start() runs on first activation
       owner (master) calls PlayNextVideoFromPlaylist(); everyone else syncs to the owner's URL/time
```

Notes:

- There is **no button that turns it off**. `TurnOffMusic()` exists but isn't wired. Once on, it stays on for the instance. (`TurnOnMusic()` also sets the flag to `false`; that's a copy-paste slip, also unwired.)
- `GameFunctions.ToggleMusic()` (no "2") is a **local** mute: it flips the `AudioSources` child of the music player on/off for the clicking player only. Not wired to any button either.
- `tmpMusicPlayerEnabled` is never updated, so `TurnOnMusicPlayer()` is re-called on every sync while enabled. Harmless: `SetActive(true)` on an active object is a no-op.
- While the winner celebration runs (`GameVariables.DoWinnerActivities`, 360 s), `GameController.TurnOffMusicPlayerVolume()` zeroes the player's `Volume/Slider` and restores the previous value afterwards. That's why `GameController.volumeSlider` must point at the **active player's** slider.
- The `NationalAnthems` instance is separate: `GameController.gameStartIntroObject` enables it for `gameStartIntroSeconds` when the game starts (currently **0 s, so the intro is skipped**) and `IntroVideoSync` keys the flag animation to it.

## The five references that define "the music player"

Switching which USharpVideo instance is the music player means re-pointing all of these, on two scripts:

| Script (`BoardGame/Scripts/…`) | Field | Must be |
|---|---|---|
| `GameScripts/GameController` | `musicPlayerObject` | the instance's root GameObject |
| `GameScripts/GameController` | `musicPlayerVolumes` | its `AudioSources/VideoAudioSource`, `StreamAudioSourceR`, `StreamAudioSourceL` |
| `GameScripts/GameController` | `volumeSlider` | its `ControlsUI/Volume/Slider` |
| `UIScripts/GameFunctions` | `musicPlayer` | the same root GameObject |
| `UIScripts/GameFunctions` | `audioSources` | its `AudioSources` child |

Missing one of them is the classic failure: music plays from player A while the winner-mute or local mute acts on player B.

## Switching players: `BoardGame → Music Player Switcher`

`Assets/Editor/MusicPlayerSwitcher.cs` adds an editor window that does the re-pointing for you.

1. Open **BoardGame → Music Player Switcher**.
2. It lists every root `USharpVideoPlayer` in the open scene with its playlist length and first URL, marks the one currently wired as **ACTIVE**, and marks the intro instance.
3. Click **Use as music player** on the one you want. The window sets all five references above, leaves every instance inactive (runtime turns the chosen one on), and marks the scene dirty.
4. Save the scene. Commit the `.unity` file.

Nothing at runtime changes; it's purely an inspector-wiring shortcut. If you'd rather do it by hand, set the five fields from the table.

## Changing what a player plays

The playlist is the `playlist` array on the instance's `USharpVideoPlayer` component (root object). Edit URLs in the inspector; the first entry plays first, and with loop on it cycles. Because `defaultStreamMode` is on, these go through AVPro, which is what makes YouTube links work in VRChat.

To make a new themed player: duplicate any `USharpVideo - *` root, rename it (`USharpVideo - <Theme>`), replace the playlist, keep it inactive, then pick it in the switcher.
