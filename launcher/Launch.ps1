# NIGHTREIGN Boss Arena Extended - launcher (public edition, Ver03-010 / method B1).
# Started by "Launch Boss Arena Extended.cmd" with the Windows PowerShell 5.1 that ships with Windows.
# What it does:
# - Checks that the files listed in SHA256SUMS.txt are present and unchanged, that the list names the
#   profile, both DLLs, the two data files and regulation.bin, that mod\ holds no file the list does not
#   name, and that no file of an older version (recipe journal, account file, bundled PowerShell) is in
#   this folder.
# - Finds NIGHTREIGN through Steam's own library files and the active Steam account's save folder.
# - On the first launch only, copies the official save NR0000.sl2 to the separate save
#   NR_BossArenaExtended_B1.sl2 in the same folder (the official save is only read; the copy is checked
#   with SHA-256). Later launches use the existing separate save.
# - Starts the game through ME3 with this folder's profile (mod folder, offline, separate save,
#   NRForgeHost.dll) and waits until the game closes.
# Reads: this folder's files, Steam registry values (install path, active account), Steam library
# files, the save folder.
# Writes: only NR_BossArenaExtended_B1.sl2, on the first launch. No network, no other file, no setting.
# ASCII only.
$ErrorActionPreference = 'Stop'
$Package = $PSScriptRoot
$SaveName = 'NR_BossArenaExtended_B1.sl2'
$ProfilePath = Join-Path $Package 'NIGHTREIGN_Sandbox.me3'

function Assert-NoLink([string]$Path) {
    for ($item = Get-Item -LiteralPath $Path -Force; $item; $item = $(if ($item.PSIsContainer) { $item.Parent } else { $item.Directory })) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked folders or files are not supported: $($item.FullName)" }
    }
}

function Assert-Package {
    $list = Join-Path $Package 'SHA256SUMS.txt'
    if (!(Test-Path -LiteralPath $list -PathType Leaf)) { throw 'SHA256SUMS.txt is missing. Extract the whole ZIP again.' }
    $count = 0
    $listed = @{}
    foreach ($line in [IO.File]::ReadAllLines($list)) {
        $parts = $line -split '  ', 2
        if ($parts.Count -ne 2) { continue }
        $listed[$parts[1]] = $true
        $path = Join-Path $Package $parts[1]
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing file: $($parts[1]). Extract the whole ZIP again." }
        Assert-NoLink $path
        if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -cne $parts[0]) { throw "Changed file: $($parts[1]). Extract the whole ZIP again into a new folder." }
        $count++
    }
    if ($count -lt 10) { throw 'SHA256SUMS.txt is incomplete. Extract the whole ZIP again.' }
    foreach ($name in 'NIGHTREIGN_Sandbox.me3', 'NRForge.dll', 'NRForgeHost.dll', 'data/catalog.json', 'data/fixed-Sandbox.json', 'mod/regulation.bin') {
        if (!$listed.ContainsKey($name)) { throw "SHA256SUMS.txt is incomplete ($name). Extract the whole ZIP again." }
    }
    # ME3 loads every file under mod\ whose path matches a game file, so files of another version must not be there.
    $root = $Package.TrimEnd('\', '/')
    foreach ($file in [IO.Directory]::EnumerateFiles((Join-Path $root 'mod'), '*', [IO.SearchOption]::AllDirectories)) {
        if ([IO.File]::GetAttributes($file) -band ([IO.FileAttributes]::Hidden -bor [IO.FileAttributes]::System)) { continue }
        $name = $file.Substring($root.Length + 1).Replace('\', '/')
        if (!$listed.ContainsKey($name)) { throw "File not in this version: $name. Extract this version into a new, empty folder." }
    }
    foreach ($old in 'JournalCheck.exe', 'data/pool-Sandbox.json', 'data/owned-Sandbox.json', 'data/stage1-save-owner.txt', 'src', 'runtime') {
        if (Test-Path -LiteralPath (Join-Path $Package $old)) { throw "Files of an older version were found ($old). Extract this version into a new, empty folder." }
    }
}

function Find-Nightreign {
    $steamPath = (Get-ItemProperty -LiteralPath 'HKCU:\Software\Valve\Steam' -Name SteamPath).SteamPath
    if ([string]::IsNullOrWhiteSpace($steamPath) -or ![IO.Path]::IsPathRooted($steamPath)) { throw 'Steam install path not found.' }
    $libraries = New-Object System.Collections.Generic.List[string]
    $libraries.Add($steamPath)
    $vdf = Join-Path $steamPath 'steamapps/libraryfolders.vdf'
    if (Test-Path -LiteralPath $vdf -PathType Leaf) {
        foreach ($m in [regex]::Matches([IO.File]::ReadAllText($vdf), '(?im)^\s*"path"\s*"([^"\r\n]+)"\s*$')) { $libraries.Add($m.Groups[1].Value.Replace('\\', '\')) }
    }
    $found = @{}
    foreach ($library in $libraries) {
        if (![IO.Path]::IsPathRooted($library)) { continue }
        $manifest = Join-Path $library 'steamapps/appmanifest_2622380.acf'
        if (!(Test-Path -LiteralPath $manifest -PathType Leaf)) { continue }
        $v = [regex]::Match([IO.File]::ReadAllText($manifest), '(?im)^\s*"installdir"\s*"([^"\\/:\x00-\x1f]+)"\s*$')
        if (!$v.Success -or $v.Groups[1].Value -in '.', '..') { continue }
        $exe = [IO.Path]::GetFullPath((Join-Path $library ('steamapps/common/' + $v.Groups[1].Value + '/Game/nightreign.exe')))
        if (Test-Path -LiteralPath $exe -PathType Leaf) { $found[$exe.ToLowerInvariant()] = $exe }
    }
    if ($found.Count -ne 1) { throw "NIGHTREIGN installation not identified (found $($found.Count))." }
    @($found.Values)[0]
}

function Get-SaveFolder {
    if (!(Get-Process steam -ErrorAction SilentlyContinue)) { throw 'Sign in to Steam with the account you use for NIGHTREIGN first.' }
    $active = Get-ItemProperty -LiteralPath 'HKCU:\Software\Valve\Steam\ActiveProcess' -Name ActiveUser -ErrorAction SilentlyContinue
    if (!$active -or !$active.ActiveUser) { throw 'Active Steam account not identified.' }
    $short = [BitConverter]::ToUInt32([BitConverter]::GetBytes([int]$active.ActiveUser), 0)
    $id = ([uint64]76561197960265728 + [uint64]$short).ToString([Globalization.CultureInfo]::InvariantCulture)
    $dir = Join-Path (Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'Nightreign') $id
    if (!(Test-Path -LiteralPath $dir -PathType Container)) { throw 'No NIGHTREIGN save folder for the active Steam account. Start NIGHTREIGN once without mods first.' }
    Assert-NoLink $dir
    $dir
}

$guard = New-Object Threading.Mutex($false, 'Local\NightreignBossArenaExtendedLauncher')
$locked = $false
try {
    try { $locked = $guard.WaitOne(0) } catch [Threading.AbandonedMutexException] { $locked = $true }
    if (!$locked -or (Get-Process nightreign -ErrorAction SilentlyContinue)) { throw 'Close NIGHTREIGN and any other Boss Arena Extended launcher first.' }
    Assert-Package
    $text = [IO.File]::ReadAllText($ProfilePath)
    $natives = [regex]::Matches($text, '(?im)^\s*\[\[natives\]\]')
    if ($natives.Count -ne 1 -or $text -notmatch '(?m)^path = "NRForgeHost\.dll"\r?$' -or $text -notmatch '(?m)^start_online = false\r?$' -or $text -notmatch ('(?m)^savefile = "' + [regex]::Escape($SaveName) + '"\r?$')) { throw 'Unexpected NIGHTREIGN_Sandbox.me3. Extract the whole ZIP again.' }
    $me3 = Get-Command me3.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (!$me3) { throw 'ME3 (me3.exe) was not found. Install ME3 with its official installer.' }
    $exe = Find-Nightreign
    $version = (Get-Item -LiteralPath $exe).VersionInfo.FileVersion
    if ($version -ne '1.3.3.0') { Write-Warning "Game version is $version. This version was made for 1.3.3.0." }
    $dir = Get-SaveFolder
    $save = Join-Path $dir $SaveName
    if (!(Test-Path -LiteralPath $save -PathType Leaf)) {
        if (Test-Path -LiteralPath "$save.bak") { throw "$SaveName.bak exists without $SaveName. Check the save folder." }
        $official = Join-Path $dir 'NR0000.sl2'
        if (!(Test-Path -LiteralPath $official -PathType Leaf)) { throw 'The official save NR0000.sl2 was not found.' }
        Assert-NoLink $official
        $tmp = "$save.$([Guid]::NewGuid().ToString('N')).tmp"
        try {
            [IO.File]::Copy($official, $tmp, $false)
            if ((Get-FileHash -LiteralPath $tmp -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $official -Algorithm SHA256).Hash) { throw 'Copy check failed.' }
            [IO.File]::Move($tmp, $save)
        } finally { if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Force } }
        Write-Host "Created the separate save $SaveName from your official save (the official save was not changed)."
    }
    Write-Host 'Starting NIGHTREIGN Boss Arena Extended (offline, separate save).'
    & $me3.Source --crash-reporting false launch --profile $ProfilePath --game nightreign --exe $exe --online false
    if ($LASTEXITCODE -ne 0) { throw "ME3 exit code $LASTEXITCODE" }
    Start-Sleep -Seconds 5
    Get-Process nightreign -ErrorAction SilentlyContinue | Wait-Process -ErrorAction SilentlyContinue
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
} finally {
    if ($locked) { $guard.ReleaseMutex() }
    $guard.Dispose()
}
