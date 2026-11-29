---
name: mwm-level-progression
description: Use when adopting com.mwm.level-progression for sequential level unlocks, completion, selection, or best-star scores in Unity.
---

# MWM level progression

## Implementations

Create `LevelProgressionService` with an `ISaveStore` and a stable ordered catalog. Await `LoadAsync` before reading progress. Use `SelectLevelAsync` and `CompleteLevelAsync`; use a star count of zero for completion-only catalogs.

## Best practices

A legacy game may keep the highest unlocked index in `highest_unlocked_level` and per-level stars and completion in separate saves. Preserve both in migration and validate catalog index mapping. Keep content entitlements in game-owned policy. When migrating older releases, verify selection retries against a failing save store.

## Verify the integration

Use legacy fixtures and a failing store to verify import, retry, replay and last-level unlock behavior.

## Use cases

Unlock the next level after a win. Keep the best star total when a player replays a completed level.

For complete setup and dependency details, read README.md and package.json from the installed package or its matching Git tag. Check the project manifest and lockfile for the revision actually in use.
