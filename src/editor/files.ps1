# File dialogs and project packages for the editor. ASCII only: Korean text comes from the UTF-8 input file.
# files.ps1 open|save|pack|unpack|window input.txt output.txt
param([string]$Mode, [string]$In, [string]$Out)
$ErrorActionPreference = "Stop"
$a = [IO.File]::ReadAllLines((Resolve-Path $In).Path, [Text.Encoding]::UTF8)
$outPath = Join-Path (Get-Location) $Out
$lines = @()
if ($Mode -eq "open" -or $Mode -eq "save") {
    Add-Type -AssemblyName System.Windows.Forms
    $owner = New-Object Windows.Forms.Form -Property @{ TopMost = $true; ShowInTaskbar = $false; Opacity = 0; StartPosition = "CenterScreen" }
    $owner.Show(); $owner.Activate()
    if ($Mode -eq "open") { $d = New-Object Windows.Forms.OpenFileDialog; $d.Multiselect = $a[2] -eq "many" }
    else { $d = New-Object Windows.Forms.SaveFileDialog; $d.FileName = $a[2] }
    $d.Title = $a[0]; $d.Filter = $a[1]
    if ($d.ShowDialog($owner) -eq "OK") { $lines = $d.FileNames }
    $owner.Close()
}
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
if ($Mode -eq "pack") {
    $root = (Resolve-Path -LiteralPath $a[0]).Path.TrimEnd("\")
    $tmp = $a[1] + ".tmp"
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp }
    $zip = [IO.Compression.ZipFile]::Open($tmp, "Create", [Text.Encoding]::UTF8)
    foreach ($f in Get-ChildItem -LiteralPath $root -Recurse -File) {
        $name = $f.FullName.Substring($root.Length + 1).Replace("\", "/")
        # What players saved in a server's database stays on this computer
        if ($name -like "db/*") { continue }
        # An .obj among the sources is a 3D model, anywhere else a compiler leftover
        if ($f.Extension -in ".exe", ".o", ".pdb", ".mikaproj", ".snuw" -or $f.Extension -eq ".obj" -and $name -notlike "sources/*") { continue }
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $f.FullName, $name) | Out-Null
    }
    $zip.Dispose()
    Move-Item -LiteralPath $tmp -Destination $a[1] -Force
}
# Turn a console program into one that opens without a console window
if ($Mode -eq "window") {
    $p = (Resolve-Path -LiteralPath $a[0]).ProviderPath
    $b = [IO.File]::ReadAllBytes($p)
    $b[[BitConverter]::ToInt32($b, 0x3c) + 92] = 2
    [IO.File]::WriteAllBytes($p, $b)
}
if ($Mode -eq "unpack") {
    $zip = [IO.Compression.ZipFile]::OpenRead($a[0])
    try {
        # The project may sit in one folder inside the package
        $main = $zip.Entries | Where-Object { $_.FullName.Replace("\", "/") -match "^([^/]+/)?project\.mika$" } | Select-Object -First 1
        if (-not $main) { exit 2 }
        $skip = $main.FullName.Length - "project.mika".Length
        $prefix = $main.FullName.Substring(0, $skip).Replace("\", "/")
        $base = [IO.Path]::GetFullPath((Join-Path (Get-Location) $a[1])) + "\"
        $fresh = -not (Test-Path -LiteralPath $base)
        $done = $false
        # A tiny package must not be able to fill the disk
        if ($zip.Entries.Count -gt 20000 -or ($zip.Entries | Measure-Object Length -Sum).Sum -gt 1GB) { exit 4 }
        # The sizes written in a package can lie, so count what really comes out
        $left = 1GB
        $part = New-Object byte[] 1MB
        foreach ($e in $zip.Entries) {
            $name = $e.FullName.Replace("\", "/")
            if (-not $name.StartsWith($prefix, [StringComparison]::Ordinal) -or $name.EndsWith("/", [StringComparison]::Ordinal)) { continue }
            if ([IO.Path]::GetExtension($name) -notin ".mika", ".png", ".jpg", ".jpeg", ".bmp", ".wav", ".mp3", ".glb", ".gltf", ".bin", ".obj", ".mtl", ".json", ".txt", ".md") { continue }
            $to = [IO.Path]::GetFullPath((Join-Path $base $name.Substring($skip)))
            # The default comparison skips invisible characters and would let a sibling folder through
            if (-not $to.StartsWith($base, [StringComparison]::OrdinalIgnoreCase)) { exit 3 }
            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to)) | Out-Null
            $from = $e.Open()
            $file = [IO.File]::Open($to, "CreateNew")
            try {
                while (($n = $from.Read($part, 0, $part.Length)) -gt 0) {
                    $left -= $n
                    if ($left -lt 0) { exit 4 }
                    $file.Write($part, 0, $n)
                }
            } finally { $file.Dispose(); $from.Dispose() }
        }
        $done = $true
    } finally {
        $zip.Dispose()
        # Leave nothing half done. Only a folder that was not there before is removed
        if ($fresh -and -not $done -and (Test-Path -LiteralPath $base)) { [IO.Directory]::Delete($base, $true) }
    }
}
[IO.File]::WriteAllLines($outPath, [string[]]$lines, (New-Object Text.UTF8Encoding $false))
