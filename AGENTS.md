# com.mwm.level-progression

## Use in a game

Install Persistence 0.1.1 and create one `LevelProgressionService` with the game's `ISaveStore`, ordered catalog count and star count. Await `LoadAsync`, use `IsUnlocked` and `SelectLevelAsync` for menu selection, and call `CompleteLevelAsync` with the earned stars. Use `starCount: 0` and omit the star argument for completion-only tracking. See [README.md](README.md) and [package.json](package.json) for installation and dependencies.

## Functional gaps and adoption work

When migrating an existing game, import the unlock key and per-level saves once. Preserve catalog index mappings. A failed write leaves the published selection unchanged, and GetProgress returns a copy.

## Verify changes

Use shipped save fixtures and a failing `ISaveStore`. Verify retries, replays, best stars, the last level and catalog edits.
