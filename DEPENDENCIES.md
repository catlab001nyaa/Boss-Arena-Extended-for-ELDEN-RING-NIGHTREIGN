# Dependencies · 依存関係

## Rebuilding the DLLs

| Component | Use | Recorded verification environment |
|---|---|---|
| 64-bit Windows | Local build tools | x64 |
| Microsoft .NET Framework 4.8, Framework64 v4.0.30319 tools | `csc.exe` compiles the public worker, `ilasm.exe` assembles the host | 14.8.10001.0 and 4.8.10001.0 respectively |
| PowerShell | Console for the commands in [BUILD.md](BUILD.md) | 7.6.9 x64 in this review |
| Framework assemblies | Forge references mscorlib, System, System.Core, System.Web.Extensions for typed JSON. Host declares mscorlib. | See [measured references](evidence/rebuild-comparison.json) |
| Python | Optional offline verifier only | 3.12.10, standard library |

No game files, ME3 SDK, NuGet packages, third-party DLLs or network downloads are required by the build commands. Use the Framework compiler and matching references. A different compiler or SDK may produce a different layout.

## External runtime of the original package

| Component | How it is used |
|---|---|
| Windows CMD and Windows PowerShell 5.1 | The shipped CMD calls the Windows PowerShell executable with a fixed adjacent script. This is separate from the build console. |
| .NET Framework CLR and Windows kernel32 | In-process managed helpers. The only managed platform import recorded for Forge is `VirtualQuery`. Host exposes `Start` through an IL export. |
| [ME3 v0.13.0](https://github.com/garyttierney/me3/releases/tag/v0.13.0) | Independently installed loader. Version reviewed by source tag. The launcher finds `me3.exe` via command lookup and does not pin its version or hash. |
| ELDEN RING NIGHTREIGN for Windows and Steam | Game version 1.3.3.0 is the launcher's comparison target. Other versions trigger a warning. Steam library records and active account are used for local path selection. |
| Payload | `mod/` content, `data/catalog.json` and `data/fixed-Sandbox.json` supply runtime game data. Their [hashes](evidence/PAYLOAD-SHA256.txt) are provided. These files are omitted here. |

No ME3 distribution, bundled PowerShell runtime, JournalCheck program, translation model or updater is part of the reviewed ZIP. The game and separately installed programs have their own behavior and licensing.

## 日本語

DLLの作成にはWindows x64と.NET Framework 4.8付属のC#コンパイラ、ILアセンブラを使用します。上表のPowerShell 7は再ビルド確認に使ったコンソールです。配布CMDから呼ばれるのはWindows PowerShell 5.1です。Pythonは照合時だけ使います。ゲーム、Steam、ME3、配布データはDLLの再ビルドには不要です。ME3の照合対象はv0.13.0で、実行時にこの版を強制する処理はありません。
