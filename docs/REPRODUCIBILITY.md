# Source-to-binary correspondence

[Build](../BUILD.md) · [Measured values and hashes](../evidence/rebuild-comparison.json) · [Release file list](../evidence/PAYLOAD-SHA256.txt)

## Release identity

The [reported archive](https://www.virustotal.com/gui/file/2cf214802932db572ee86738ce654711d5ff44ace2b494098510a8a5eb2778e8) has SHA-256 `2CF214802932DB572EE86738CE654711D5FF44ACE2B494098510A8A5EB2778E8`. Its 74 uncompressed members matched the preserved public directory byte for byte. Its own `SHA256SUMS.txt` lists the other 73 members. It cannot authenticate itself. The original [source inputs](../evidence/SOURCE-SHA256.txt) and all three launcher files have also been checked. These measurements are for a single release, dated 9 December 2026.

| Original member | Size | SHA-256 |
|---|---:|---|
| NRForge.dll | 25,600 | `F1DC2B9F6AE651BCC7AFAEEDC9067D8870E94332112E309FF9DC7D61C6EA6DAF` |
| NRForgeHost.dll | 3,072 | `9A8EB545E0F6975ABF26F8EE8277EE34E0D478AA10657C4DC9A9A60AC690FC64` |

### NRForge.dll

The preserved Ver03-010 public compiler output has the exact SHA-256 above. Inputs are [Session.cs](../src/Session.cs) followed by [ForgeInfo.cs](../src/ForgeInfo.cs), with `NR_PUBLIC` defined. The assembly version is 1.3.0.0. The source includes conditional branches for the development edition. Development-only UI files are neither included here nor compiled in this configuration.

### NRForgeHost.dll

The [Bridge.il](../src/Bridge.il) provided here comes from Ver03-009. Its SHA-256 is `7AE14C38C6FB83098E48C7F0C837E67F2E913C9B747CBDB3FFB18C278B4FEDC2`. The Ver03-010 copy is byte-identical. Both revisions assemble this one input using `ilasm /dll /x64 /pe64 /quiet`. There is no development-only branch in that IL.

1. The Ver03-009 assembly output selected for its staging directory and the staged host are byte-identical.
2. Ver03-010 compiled a public worker and copied the **existing staged Ver03-009 host** into the public package. That host and the ZIP member have the original hash above. The host assembly version is 1.1.0.0. Its informational version is `1.2.0 Ver03-009`.
3. A separate public-build host generated during Ver03-010 has SHA-256 `265AE3F3EB104CAD96E343E6E343E561CA90195F8D91BD21E728A1ABD83FA33E`. It was **not shipped**. Its fixed bytes also matched. Do not use its raw hash for the release.

The assembly versions are independent of the mod version. Archived build records and source comparisons establish the chain above. The private build environment and historical files are not included.

## Two clean rebuild directories

Each run used the three provided source files with the tools and options in [BUILD.md](../BUILD.md). The output files were read as data. The PE metadata reader found identical assembly references, type references, member references and platform imports. It compared the method names, addresses, IL lengths and SHA-256 of every IL body in metadata order. No DLL entry point was invoked.

| Measurement | NRForge.dll | NRForgeHost.dll |
|---|---:|---:|
| Matching IL method bodies per build | 94 of 94 | 1 of 1 |
| Bytes with different values from original, run A / B | 48 / 48 | 22 / 22 |
| Total size of validated variable fields | 56 | 24 |
| Remaining bytes compared, all equal | 25,544 | 3,048 |

A field can contain some unchanged bytes. Offsets below are zero-based file offsets. All sizes are bytes.

| DLL | Offset | Length | Field and check |
|---|---|---:|---|
| Both | 0x88 | 4 | PE signature position + 8, COFF time stamp |
| Forge | 0x499E | 36 | Text of the same module GUID inside the compiler-generated private implementation type name in #Strings |
| Forge | 0x5038 | 16 | Single #GUID entry referenced by Module.Mvid |
| Host | 0x5F8 | 16 | Single #GUID entry referenced by Module.Mvid |
| Host | 0x80C | 4 | Export directory time stamp, equal to that file's COFF time stamp |

The [review tool](../verify.py) validates this layout and hashes the concatenation of all remaining byte ranges in file order. With `--archive` the comparison also derives the reference from the original ZIP after checking its exact SHA-256. Without it, the tool relies on the recorded measurements. The tool does not emit patched binaries or run a separate IL reader. IL counts above come from the additional static metadata check. The full-file hash remains the criterion for exact release identity. A different toolchain, layout or any unexplained difference is outside this finding.

## 日本語での判定

配布ForgeはVer03-010公開ビルド原本、HostはVer03-009で組み立て、同版の配備先を経てVer03-010にコピーされた原本と一致しました。010で別途生成したHostは配布に使われていません。両世代のHostソースは同一です。

2回の再ビルドで、全メソッドのILと上表の時刻・モジュール識別子に関係しない全バイトが一致しました。比較では各欄の位置と相互関係を検査しています。再ビルドしたファイル全体のSHA-256は配布原本と異なります。これはソース対応を強く裏付けますが、署名、過去のビルド環境全体の証明、動作の安全保証は含みません。
