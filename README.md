# NIGHTREIGN Boss Arena Extended · v1.1.0 Beta

[日本語](README.ja.md) · [Build the two DLLs](BUILD.md) · [Compare with the release](docs/REPRODUCIBILITY.md)

This source snapshot is for manual review of the [main file on Nexus Mods #980](https://www.nexusmods.com/eldenringnightreign/mods/980?tab=files). The mod lets an offline player choose weapon and relic effects before obtaining a new item. The two helpers run in the game process. The launcher requests a separate save. **Review and rebuild without running the launcher.** This repository does not contain a playable mod.

| Release identifier | Value |
|---|---|
| Main file | NIGHTREIGN Boss Arena Extended V1.1.0 Beta, version 1.1.0 |
| Build | Ver03-010, public edition |
| ZIP | `NIGHTREIGN_Boss_Arena_Extended_v1.1.0_Beta_RC_Ver03-010.zip` |
| Size | 63,470,383 bytes, 74 files |
| SHA-256 | `2CF214802932DB572EE86738CE654711D5FF44ACE2B494098510A8A5EB2778E8` |

The red cross for this upload links to the [existing VirusTotal report](https://www.virustotal.com/gui/file/2cf214802932db572ee86738ce654711d5ff44ace2b494098510a8a5eb2778e8). The quarantine message does not identify a specific file, rule or cause. This review applies only to the hash above.

## What a reviewer can check

1. Compare the [archive](evidence/RELEASE-SHA256.txt) and [every member](evidence/PAYLOAD-SHA256.txt). The latter includes the original manifest itself.
2. Inspect [the host](src/Bridge.il), [the worker](src/Session.cs), [assembly attributes](src/ForgeInfo.cs) and the [three launcher files](launcher/). These six inputs are [hashed individually](evidence/SOURCE-SHA256.txt).
3. Follow [BUILD.md](BUILD.md) using Windows tools only. [Dependencies](DEPENDENCIES.md) separate build requirements from the external runtime. Two clean builds reproduced the method IL. Timestamps and module IDs differ. See the [measurements](evidence/rebuild-comparison.json) and optional read-only [comparison tool](verify.py).
4. Review [startup, file access and residual risks](docs/SECURITY.md), [memory access boundaries](docs/MEMORY.md) and [network evidence](docs/NETWORK.md). The sandbox UDP endpoint has no identified sending process or query in the available report.

## Scope and rights

Only the author's helper sources, original launcher and profile, review text, checks and measurements are provided. The verification tool was written for this review and is absent from the mod. No game assets, derivative game scripts, game-derived data tables, third-party implementations, binaries, saves or private logs are included. Release member names and hashes identify omitted files. This builds the two DLLs only. No permission to redistribute the game or third-party material is implied. No endorsement or clearance by Nexus Mods is claimed.
