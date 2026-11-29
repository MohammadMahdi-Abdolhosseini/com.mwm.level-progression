# com.mwm.level-progression

## Use in a game

Install Persistence 0.1.1 and create one `LevelProgressionService` with the game's `ISaveStore`, ordered catalog count and star count. Await `LoadAsync`, use `IsUnlocked` and `SelectLevelAsync` for menu selection, and call `CompleteLevelAsync` with the earned stars. Use `starCount: 0` and omit the star argument for completion-only tracking. See [README.md](README.md) and [package.json](package.json) for installation and dependencies.

## Current game implementations

Deck-Fleet splits unlocks (`highest_unlocked_level` in PlayerPrefs) and per-level completion/best stars across `Assets/Scripts/Mono/Level/LevelSession.cs` and `LevelDataSaver.cs`. Cobal's `DrawingCard` uses per-content unlock and entitlement data, so sequential progression has no direct counterpart for those cards.

Source review of the Deck-Fleet checkout (Unity 6000.4.11f1) and the Cobal checkout (Unity 6000.0.25f1). Neither game lists this package in its UPM manifest or lockfile. Runtime behavior in those projects was not exercised.

## Functional gaps and adoption work

Deck-Fleet needs an importer for the existing unlock key and per-level saves. The package snapshot is index-based, so reordering a catalog needs an explicit mapping. `SelectLevelAsync` mutates the selection before persistence, then returns early for an unchanged selection. After a failed save, retrying that index can report success without saving. `GetProgress` also exposes mutable stored state.

## Verify changes

Use shipped save fixtures and a failing `ISaveStore`. Verify retries, replays, best stars, the last level and catalog edits.
