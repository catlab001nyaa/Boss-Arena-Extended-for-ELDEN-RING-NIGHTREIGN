# Security design and remaining risks

[Source index](../README.md) · [Memory access](MEMORY.md) · [Network investigation](NETWORK.md)

This document describes the **shipped** Ver03-010 public build. Suggested changes at the end have not been applied. Paths below are relative to the distributed mod folder unless indicated otherwise.

## Before launch

1. The [CMD file](../launcher/Launch%20Boss%20Arena%20Extended.cmd#L5) selects Windows PowerShell by its system path and the adjacent `Launch.ps1`. It requests `-NoProfile` and `-ExecutionPolicy Bypass` for that process. This is a meaningful review point. The script does not persist an execution policy or write antivirus exclusions. See [Microsoft execution policy scopes](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_execution_policies?view=powershell-5.1).
2. [Launch.ps1 L95–103](../launcher/Launch.ps1#L95-L103) obtains a session-local mutex and checks for a running game. [Package checks](../launcher/Launch.ps1#L23-L58) compare listed SHA-256 values, reject reparse points on listed file paths, require six named core entries and at least ten processed lines, reject visible unlisted files in `mod` and look for specific older components. The profile check looks for one natives section, a fixed host path, offline status and the separate filename.
3. These checks catch ordinary damage and mixed installations. They do not authenticate a replaced manifest or a script already executing. Malformed lines can be skipped, duplicates can count, hidden/system extras are skipped, and the profile is checked with partial text matches. Paths are used before a comprehensive containment check. The provided [external list](../evidence/PAYLOAD-SHA256.txt) covers more than the launcher's minimum.
4. [Discovery](../launcher/Launch.ps1#L60-L93) uses the local Steam process, current user's install and active-account registry values, library VDF and application manifest. A constant converts the active account number into a folder name. This is a fixed conversion base shared across accounts. The script requires exactly one game path. It warns on a version other than 1.3.3.0 and resolves the first `me3.exe` application found by command lookup. Neither a trustworthy executable nor a supported build is guaranteed by these checks.

## Save boundary

[Launch.ps1 L109–125](../launcher/Launch.ps1#L109-L125) uses the active account's application-data directory. If `NR_BossArenaExtended_B1.sl2` is absent, an orphaned dedicated backup causes a stop. The launcher checks the official `NR0000.sl2` path for links, copies it to a unique temporary name, compares SHA-256 and moves the copy to the dedicated name without requesting overwrite. It tries to remove its temporary file in a finally block. A pre-existing dedicated file is reused. The launcher contains no intended write to the official file. Game writes and loader behavior are separate.

The existing dedicated file is not independently validated for reparse points, hard-link identity, emptiness or structural validity. A path or active account can change between checks and use. The mutex does not cover every possible process. [ME3's own save handling](https://github.com/garyttierney/me3/blob/v0.13.0/crates/mod-host/src/savefile.rs#L25-L71) can also copy a missing override under its conditions. These are reasons to retain dedicated-file verification and to avoid assuming that a name alone guarantees separation.

## Loader and worker

- The [profile](../launcher/NIGHTREIGN_Sandbox.me3) requests one native initializer, `NRForgeHost.dll`, function `Start`, the `mod` package, game `nightreign`, offline mode and the dedicated filename. The launcher passes the executable, profile and explicit offline and crash-reporting settings. ME3 is a separately installed application.
- [Bridge.il](../src/Bridge.il#L19-L37) resolves `NRForge.dll` from its own directory and invokes `NRForge.Session.Start` by reflection. These names are fixed. It does not take a URL, user-selected module or script as input. Assembly resolution, replacement after validation and prior loads remain trust boundaries. The host lacks a local exception handler and returns void. [ME3 v0.13.0](https://github.com/garyttierney/me3/blob/v0.13.0/crates/mod-host/src/host.rs#L94-L104) expects a Boolean from this initializer. A successful return and a usable item generator cannot be inferred from this contract.
- [Session.Start](../src/Session.cs#L112-L129) uses a one-time guard and checks the current process name before starting its background thread. This check occurs after the host loads the worker. A process name alone does not verify origin. The worker reads two local JSON files, checks structure, row membership and slot constraints, then looks for in-process mod data. [Exceptions](../src/Session.cs#L117-L128) can end the worker or cause a retry. Public diagnostics are limited. Validation failure, readiness and successful item acquisition are separate events.
- The shipped worker has no direct save-file writer, arbitrary target-process selector, network client, registry writer, persistent service or updater in the reviewed source. PowerShell checks local process status and reads registry values. The game and external loader can perform additional operations. No game session was observed in this review.

## Future hardening, in priority order

1. Verify release identity through an independent channel before running anything. Require exact file membership, canonical local paths, fixed profile semantics and known executable identities. Check again immediately before use.
2. Reject linked, aliased, empty or ambiguous save targets. Recheck account and file identity. Keep the same dedicated name and preserve the non-overwriting first copy.
3. Validate the host/worker pair before loading. Contain ordinary initialization exceptions and distinguish acceptance from later readiness. Do not continue generation after uncertainty about memory ownership or delivery.
4. Evaluate a signed launcher that respects policy and preserves preflight checks. Keep the current launch surface visible during review. No safeguards or detection settings should be disabled for this analysis.

## 日本語要旨

CMDはPowerShell起動時に実行ポリシーの指定を含みます。現在のハッシュ検査には改変された一覧を信頼する限界があります。専用セーブは初回に一時コピーと照合を経て作成され、既存ファイルは再利用されます。既存ファイル自体のリンクや同一性、ME3の選択、DLLの差し替え、初期化例外と準備状態には改善余地があります。ここで述べた対策は未実装です。
