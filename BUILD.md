# Build and verify · DLL 再ビルド手順

[Review index](README.md) · [日本語の案内](README.ja.md) · [Dependencies](DEPENDENCIES.md)

## 1. Prepare a clean source directory

Use a new local directory with these files, without changing their encodings or line endings. Use a 64-bit PowerShell console on Windows with .NET Framework 4.8 and the [IL assembler](https://learn.microsoft.com/en-us/dotnet/framework/tools/ilasm-exe-il-assembler). No administrator rights or game directory are required. Start in the repository root containing `src`, `launcher` and `evidence`. Leave the launcher untouched.

新規のローカルフォルダに展開し、文字コードと改行を維持します。64ビットWindowsで.NET Framework 4.8のコンパイラを用意し、リポジトリ直下でPowerShellを開きます。管理者権限、ゲーム、セーブは不要です。ランチャーを実行しないでください。

The following optional commands print the compiler versions and input hashes. Compare with [SOURCE-SHA256.txt](evidence/SOURCE-SHA256.txt).

```powershell
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
Get-Item -LiteralPath "$fx\csc.exe","$fx\ilasm.exe" | Select-Object Name,@{Name='Version';Expression={$_.VersionInfo.FileVersion}}
Get-ChildItem -LiteralPath .\src,.\launcher -File | Get-FileHash -Algorithm SHA256 | Format-List Hash,Path
```

## 2. Compile the public edition

Copy the complete block below. If `build` exists, use a fresh source directory. The output file names, compiler options, reference and source order matter. `NR_PUBLIC` excludes the development UI. The host has one IL input and no edition switch.

下のブロックを順に実行します。`build`が既にある場合は別の新規フォルダで実施します。公開版の指定、ソース順、出力名を変えないでください。HostはVer03-009由来の`Bridge.il`だけを使います。

```powershell
$ErrorActionPreference='Stop'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$src = (Resolve-Path -LiteralPath '.\src').Path
$out = (New-Item -ItemType Directory -Path '.\build').FullName
if ((Test-Path -LiteralPath "$out\NRForge.dll") -or (Test-Path -LiteralPath "$out\NRForgeHost.dll")) { throw 'Use an empty directory' }
& "$fx\csc.exe" /nologo /target:library /platform:x64 /optimize+ /warnaserror- /define:NR_PUBLIC /r:System.Web.Extensions.dll "/out:$out\NRForge.dll" "$src\Session.cs" "$src\ForgeInfo.cs"
if ($LASTEXITCODE -ne 0) { throw 'Forge build failed' }
& "$fx\ilasm.exe" "$src\Bridge.il" /dll /x64 /pe64 /quiet "/output=$out\NRForgeHost.dll"
if ($LASTEXITCODE -ne 0) { throw 'Host build failed' }
Get-FileHash -Algorithm SHA256 -LiteralPath "$out\NRForge.dll","$out\NRForgeHost.dll" | Select-Object -ExpandProperty Hash
```

Expected outputs are `build\NRForge.dll` (25,600 bytes) and `build\NRForgeHost.dll` (3,072 bytes) with the [recorded tool versions](DEPENDENCIES.md). Stop if compilation fails. Output hashes normally differ from the release. Do not substitute the rebuilt DLLs into a release.

想定サイズは順に25,600バイトと3,072バイトです。時刻とモジュール識別子が生成されるためファイル全体のハッシュは通常変わります。再ビルドしたDLLを配布物に上書きする必要はありません。

## 3. Optional independent comparison

Use Python 3.12 with its standard library. The first command uses reference measurements. For stronger verification, the second form also checks an **existing local copy** of the original ZIP. Substitute its actual path. Keep that archive outside this source tree. No archive is required to compile.

```powershell
python -B .\verify.py .\build
```

```powershell
python -B .\verify.py .\build --archive "..\NIGHTREIGN_Boss_Arena_Extended_v1.1.0_Beta_RC_Ver03-010.zip"
```

Expected counts are 6 source and launcher files, 25,544 fixed bytes for Forge and 3,048 for Host. With the archive, also expect 74 payload files and 73 original manifest entries. `byte-identical: False` is expected for new builds. A layout error or a difference outside the documented fields requires investigation. Stop on a nonzero exit code. The comparison reads the DLLs as data. It never calls their entry points.

Python 3.12標準ライブラリで任意の検証ができます。上の例は測定記録を参照します。手元に対象ZIPがある場合のみ下の例でパスを指定し、配布ZIP、全74件、元の一覧73件も検査します。原本6件と、Forgeの25,544バイト、Hostの3,048バイトの一致を確認してください。終了コードが0以外の場合は[判定方法](docs/REPRODUCIBILITY.md)に戻り、ツール版と入力を調べてください。

No dependency restore, game launch, ME3 invocation, Steam operation or save access is part of these steps. This build does not recreate the full game-data archive.
