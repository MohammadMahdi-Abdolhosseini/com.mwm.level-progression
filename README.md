# MWM Level Progression

A Unity independent progression service for ordered level catalogs. It tracks the current selection, sequential unlocks, completion, and the best score from zero to three stars. Configure `starCount` as `0` for completion-only progression; in that mode star scores are not stored.

Requires Unity 6.0 and [MWM Persistence](https://github.com/MohammadMahdi-Abdolhosseini/com.mwm.persistence/tree/v0.1.1) 0.1.1. The package declares this dependency. For separate Git package installations, also install `com.mwm.persistence` into the consuming project's manifest.

## Setup

Create the persistence adapter at the game's composition root and inject its `ISaveStore`. Call and await `LoadAsync` before reading or changing progression. The game owns its level catalog, mapping catalog entries to the zero-based indexes used here, and owns scene transitions and UI.

```csharp
var progression = new LevelProgressionService(saveStore, levelCount: catalog.Count, starCount: 3);
await progression.LoadAsync();

if (progression.IsUnlocked(levelIndex))
    await progression.SelectLevelAsync(levelIndex);

await progression.CompleteLevelAsync(levelIndex, earnedStars: 2);
```

Set `starCount: 0` and omit the score (or pass `-1`) when completing a level:

```csharp
var progression = new LevelProgressionService(saveStore, catalog.Count, starCount: 0);
await progression.LoadAsync();
await progression.CompleteLevelAsync(levelIndex);
```

The service unlocks the next level when the currently highest unlocked level is completed. Lower-level replays do not unlock past levels. Replaying levels retains the maximum star score and completion state. Indexes are zero-based and the first level is initially unlocked. The service persists a single snapshot at the supplied collection and key; choose stable values to preserve saved progress.

## Ownership and lifecycle

The game creates one service for the catalog and save store, awaits its load once during bootstrap, and passes it to game-owned UI and gameplay code. The service holds in-memory state and does not use Unity APIs. Persistence errors and cancellation are surfaced from `ISaveStore`; retry by calling the operation again. No scenes, prefabs, catalog assets, or UI are included.

## Version

Targets Unity 6.0. API and save snapshot introduced in 0.1.0. Verify on each player target used by the consuming project.

## Adoption guide

Use `KeyedLevelProgressionService` for catalogs that change order or temporarily remove levels. Give
the keyed service its own save address. Supply a catalog version, permanent case-sensitive active IDs
in campaign order, and a deterministic function that returns additional earned unlocks. The function
receives recorded progress by ID and the active order. Completion and earned unlocks survive removal.
If the current selection becomes unavailable or complete, the service makes the first active incomplete
level playable and selects it. A null selection indicates all active levels are complete.

```csharp
var catalog = new KeyedLevelCatalog(catalogVersion, orderedLevelIds, resolveEarnedUnlocks);
var progression = new KeyedLevelProgressionService(store, new SaveAddress("profile", "progress"), catalog);
await progression.LoadAsync();
await progression.CompleteLevelAsync(levelId);
```

Use `ApplyCommittedCompletionAsync` when replaying a game-validated persisted receipt. Supply the
original level ID, score, and earned unlocks even if the level is inactive in the current catalog.
Keep the game catalog and reward rules at the game boundary. For existing indexed saves, import only
with the exact previous index-to-ID map. Keep that source data and use a separate keyed destination.
Run `dotnet run --project Tests~/LevelProgression.Tests.csproj` from the package root for verified
Windows .NET coverage.

Wait for completion saves before refreshing the selector. Keep catalog indexes stable across updates or migrate existing saves when reordering levels.

See the [package skill](.agents/skills/mwm-level-progression/SKILL.md) for implementation, migration, and verification guidance.
