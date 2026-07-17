# Configuration storage

This directory contains only the read-only templates distributed with the mod. Do not keep personal rules or runtime state here.

After initialization, mutable data is stored under `DataManager.LocalPath("QudAutopilot")`. A typical layout is:

```text
CavesOfQud/Local/QudAutopilot/
|-- rules/
|-- state/
|-- validation/
|-- logs/
|-- backups/
`-- migration/
```

- `state/<GameID>/` isolates external state by the original save ID. Qud Autopilot does not add custom save-required types to the save.
- `state/appearance-baselines.json` is a strict, atomic, create-once map keyed by GameID. It stores exact vanilla Render recovery fields and is retained after restoration.
- Valid Local files are authoritative. Invalid files are preserved byte-for-byte and pause only their affected feature.
- Migration and writing are isolated per file and use strict schemas, source hashes, exact backups, and atomic commits.
- `automation_settings.json` currently uses schema version 3. Older versions are backed up before upgrade.
- Disassembly migrates only exact-blueprint legacy rules into the settings allowlist, once. The old rule file is not rewritten.
- Buy and sell automation uses only exact blueprints stored in `automation_settings.json`. The packaged `buy.json` and `sell.json` files are compatibility placeholders; runtime trade ignores advanced rules in them. Vanilla `Treat as Scrap` is queried live and is never copied into the sell list.
- `liquids.json` permits only 18 classified ordinary vanilla pure liquids. Configuration cannot enable dangerous, special, mixed, unknown, modded, or same-ID replacement liquids.
- Last-known-good data is available only through explicit diagnostic recovery. It is never used silently to run destructive actions after the primary configuration becomes invalid.

See `../Docs/UserGuide.md` for player use and safety boundaries. See `../Docs/Uninstall.md` for the disable and removal procedure.
