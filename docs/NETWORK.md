# External communications review · 17 December 2026

[Release and hash](../README.md) · [Original report](https://www.virustotal.com/gui/file/2cf214802932db572ee86738ce654711d5ff44ace2b494098510a8a5eb2778e8) · [Sandbox behavior](https://www.virustotal.com/gui/file/2cf214802932db572ee86738ce654711d5ff44ace2b494098510a8a5eb2778e8/behavior) · [Relations](https://www.virustotal.com/gui/file/2cf214802932db572ee86738ce654711d5ff44ace2b494098510a8a5eb2778e8/relations) · [URL locations](../evidence/url-origins.csv)

**Finding.** The existing Zenbox record shows one UDP endpoint. The visible evidence identifies neither the process responsible nor a DNS question. The three domain names can all be explained by literal text in the archive. We found no explicit network request in the author's shipped launcher, profile or DLL code. Offline game settings do not isolate a Windows process from the network.

## 1. What was observed

The red cross on the Nexus Mods main file links to the SHA-256 in the [release manifest](../evidence/RELEASE-SHA256.txt). The [file details](https://www.virustotal.com/gui/file/2cf214802932db572ee86738ce654711d5ff44ace2b494098510a8a5eb2778e8/details) displayed first and last submission at 2026-12-09 11:01:14 UTC and last analysis at 11:23:05 UTC. A saved early result on 9 December recorded 0/65 detections. The view on 17 December showed 0/63. Counts and available behavior data can change. No new sample or reanalysis was requested for this review. Neither count certifies safety.

| Filtered view | Visible evidence | Limit |
|---|---|---|
| Zenbox | `unarchiver.exe` (7164), `7za.exe` (4864), `conhost.exe` (6460). One traffic row for UDP `162.159.36.2:53`. Three memory pattern domains and five URLs. | The endpoint row did not identify a process or include a query, answer or payload. No game, ME3, BAE launcher or helper execution was visible in that tree. The tree may be incomplete. |
| CAPE | Separate CMD and PowerShell activity, including PowerShell PID 3664, and sandbox `rundll32.exe` invocations for Forge (5936 → 6036) and Host (4764 → 1684). | No network row shown for this filter. The mod does not invoke rundll32. These invocations do not reproduce the intended ME3 load path. |
| Relations | One contacted IP, AS13335. No corresponding contacted domain was shown. | A memory pattern is a different kind of observation. The IP and the strings cannot be joined without additional evidence. |

See the [VirusTotal behavior summary model](https://docs.virustotal.com/reference/file-behaviour-summary). Sandbox views must be kept separate. For example, CAPE's PowerShell PID does not identify a Zenbox sender. One endpoint row does not determine the number of packets. The visible data contain no HTTP request, TLS session or file transfer tied to the names below.

## 2. The UDP endpoint

UDP port 53 is consistent with [DNS transport](https://www.rfc-editor.org/rfc/rfc1035#section-4.2.1). The address is within [Cloudflare's published 162.158.0.0/15 range](https://www.cloudflare.com/ips-v4/). Ownership alone does not establish a particular resolver, a service role, the direction of a DNS message or the site being looked up. No DNS question name, record type, response code, answer, originating PID or purpose can be recovered from this row.

The extraction context makes sandbox or background resolver activity plausible. A [historical Zenbox observation](https://www.virustotal.com/gui/file/789ee528a8fbe4f79882ff605a13d9d5e41648c917445e023d0a4db2a4778aee/behavior) on a different, older helper recorded the same endpoint. This supports investigating the shared environment. It does not identify the sender. That helper, JournalCheck.exe, is absent from this release. A BAE-originated lookup has no supporting execution trace in the filtered Zenbox tree.

To resolve attribution, an existing, authorized capture would need to match sandbox instance, UTC timestamp, protocol, both IPs and ports, process identity and DNS question/response. A process start identifier is useful because PIDs can be reused. In logs that already exist, [Sysmon network and DNS events 3 and 22](https://learn.microsoft.com/en-us/sysinternals/downloads/sysmon) can help distinguish an application request from a resolver service packet. A packet by itself may not identify a process. No such correlated record was available here.

## 3. Origin of all five URLs

The ZIP was read member by member. We checked all 74 byte streams for the three names and the literal IP in case-insensitive ASCII, UTF-16LE and UTF-16BE. All eight domain occurrences were ordinary text. The IP literal was absent. The [CSV](../evidence/url-origins.csv) gives the exact URL, one-based line and zero-based byte position of the domain in each member. Internal game formats were not recursively decoded. The locations establish an available source for each string, not the identity of the process that held a memory buffer.

| Link in the archive | Location | Reason present |
|---|---|---|
| www.nexusmods.com, mod 449 | CREDITS.txt L5, README_EN.txt L108, README_JP.txt L94 | Original Boss Arena credit |
| www.nexusmods.com, mod 457 | CREDITS.txt L8 | Japanese menu translation credit |
| huggingface.co, VoragoStudios/gct-m2m100-418m-ct2 | CREDITS.txt L18 | Development-time translation model attribution. No model download code was found. |
| github.com, garyttierney/me3 release v0.13.0 | README_EN.txt L16, README_JP.txt L15 | Manual installation reference |
| github.com, El-Fonz0/EldenRingNightreignHKS | mod/action/script/c0000.hks L4 | Existing script comment. The script is omitted from this source review. |

No match occurred in either DLL, CMD, Launch.ps1, the profile or the two JSON files. A decompressor can hold text without opening any of the URLs. There is no basis for removing the credits.

## 4. Code and indirect dependencies

- **Worker.** [Session.cs](../src/Session.cs#L112-L150) reads two fixed local JSON names. [JavaScriptSerializer](https://learn.microsoft.com/en-us/dotnet/api/system.web.script.serialization.javascriptserializer?view=netframework-4.8.1) deserializes their contents into typed records. The reference to System.Web.Extensions is explained by JSON conversion. The only platform import in the worker is kernel32!VirtualQuery. No direct DNS, socket, HTTP, model API, upload or updater call was found.
- **Host.** [Bridge.il](../src/Bridge.il#L19-L36) uses its own location and a fixed file, type and method. [Assembly.LoadFrom](https://learn.microsoft.com/en-us/dotnet/api/system.reflection.assembly.loadfrom?view=netframework-4.8.1) is a code-loading boundary. A remote or redirected directory could involve Windows file services. The original release specifies no remote assembly URL.
- **Launcher.** We parsed the [PowerShell script](../launcher/Launch.ps1) without executing it and inspected CMD and [the ME3 profile](../launcher/NIGHTREIGN_Sandbox.me3). File hashing, local process checks, Steam registry reads, path discovery, first-copy logic and invocation of ME3 were found. No web request or shell download was found. A rooted path need not be local. Redirected application data, network drives, library paths, command lookup and links can require Windows networking. No such path was observed in the Zenbox tree.
- **ME3.** The launcher requests `--crash-reporting false` and `--online false`. In the reviewed v0.13.0 source the [CLI merges command-line options last](https://github.com/garyttierney/me3/blob/v0.13.0/crates/cli/src/main.rs#L106-L131) using [explicit option precedence](https://github.com/garyttierney/me3/blob/v0.13.0/crates/cli/src/config.rs#L103-L112), passes the [reporting flag](https://github.com/garyttierney/me3/blob/v0.13.0/crates/cli/src/commands/launch.rs#L501-L511) and gates [Sentry setup](https://github.com/garyttierney/me3/blob/v0.13.0/crates/telemetry/src/lib.rs#L245-L287). The [GitHub update request](https://github.com/garyttierney/me3/blob/v0.13.0/crates/cli/src/commands/windows.rs#L76-L123) belongs to the [update command](https://github.com/garyttierney/me3/blob/v0.13.0/crates/cli/src/main.rs#L140-L154). The mod selects launch. The separately installed executable and its actual environment are outside this archive.
- **Windows and .NET.** A [Windows resolver](https://learn.microsoft.com/en-us/windows-server/networking/dns/queries-lookups), certificate-chain processing or [error reporting](https://learn.microsoft.com/en-us/windows/win32/wer/windows-error-reporting) may have independent activity under specific conditions. [Framework publisher evidence](https://learn.microsoft.com/en-us/dotnet/framework/configure-apps/file-schema/runtime/generatepublisherevidence-element) is configuration- and runtime-dependent. No certificate check, crash report or managed network call was correlated with the UDP row. In particular there is no basis to assume a download on every DLL load.
- **Other processes.** Steam, the game, unrelated mods and sandbox infrastructure have their own policies. No end-to-end gameplay trace was taken. This review covers the shipped, author-controlled code and available observations. It cannot exclude all possible communications by other programs or replaced components.

## 5. Action

There is no identified outbound call to remove from this release. Keep attribution in place. For a future revision, restrict file and executable resolution to verified local locations before any file operation, preserve the offline and crash-reporting settings, and reject unsupported storage with a clear message. If verified evidence later identifies an unnecessary call under author control, remove that call and its trigger, keep required assets local, and recheck the specific behavior without reducing visibility.

## 日本語要旨

ZenboxのUDP記録から送信元PID、DNS名、応答、目的は判定できません。展開の過程で観測された可能性があります。CAPEの別のプロセスを送信元とする根拠はありません。3ドメイン、5 URL、8か所の格納位置は[一覧](../evidence/url-origins.csv)のとおりで、いずれも文書とコメントです。確認した自作処理には直接の外部通信を見つけていません。別途導入するME3、OSのサービス、外部ストレージなどの間接経路には条件があり、今回のUDPとの因果関係は不明です。
