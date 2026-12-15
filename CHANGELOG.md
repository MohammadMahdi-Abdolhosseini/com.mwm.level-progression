# Changelog

## [0.1.3] - 2026-12-15

- Add opt-in progression keyed by permanent level IDs, with inactive history and committed outcome replay.

## [0.1.2] - 2026-12-05

- Update the README and package adoption skill.

## [0.1.1] - 2026-11-29

- Persist selection and completion changes before publishing the new state. Return a copy of level progress.
- Add the package adoption skill and update the integration guidance.

## Unreleased

- Publish progression changes only after a successful save, serialize concurrent writes, and isolate returned level records.

## [0.1.0] - 2026-11-29

- Added current-level selection, sequential unlocks, completion tracking, and optional best-of-three-star scoring.
- Added snapshot persistence through MWM Persistence.
