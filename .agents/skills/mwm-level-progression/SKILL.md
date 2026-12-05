---
name: mwm-level-progression
description: Use when adopting sequential level unlocks, selection, completion, or best-star scores in Unity.
---

# MWM Level Progression

## How to use

Inject one `ISaveStore` into `LevelProgressionService` with the game catalog size and `starCount`. Await `LoadAsync` before binding the level selector or accepting input. Keep the mapping from scene or catalog IDs to zero-based indexes in the game.

## Implementation

Use `IsUnlocked` to drive selection availability and await `SelectLevelAsync` before opening the selected level. At the final result, call and await `CompleteLevelAsync` before refreshing the level list. Configure `starCount: 0` and omit the score for completion-only progression.

## Best practices

Use stable save collection and entry keys. Keep indexes associated with the same levels across updates or explicitly migrate progress when reordering the catalog. Completion unlocks the next level when the current frontier is completed. A replay retains the best score. Present successful progress after persistence succeeds and handle save failures so the player can retry.

## Verify

Check a fresh profile, a locked level, completing the frontier, replaying with a lower score, and reading the same result after a restart.

For exact dependencies and supported versions, check the installed package's README and package.json and match them to the project's manifest and lockfile.
