# 아이콘을 바꿀 때: src\assets의 engine.png(엔진)나 cli.png(CLI)를 새 그림으로 갈아 끼우고 이것을 한 번 돌린 뒤 tools\build.ps1을 돌린다.
#   powershell -ExecutionPolicy Bypass -File tools\icons.ps1     (windres 필요)
$ErrorActionPreference = "Stop"
Set-Location "$PSScriptRoot\..\src\assets"
Add-Type -AssemblyName System.Drawing
$here = (Get-Location).Path
function Resize($image, $size) {
    $b = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($b)
    $g.InterpolationMode = "HighQualityBicubic"; $g.PixelOffsetMode = "HighQuality"; $g.CompositingMode = "SourceCopy"
    $g.DrawImage($image, 0, 0, $size, $size)
    $g.Dispose()
    return $b
}
function Write-Ico($name) {
    $image = [Drawing.Image]::FromFile("$here\$name.png")
    $sizes = 256, 128, 64, 48, 32, 24, 16
    $parts = foreach ($n in $sizes) {
        $b = Resize $image $n
        $m = New-Object IO.MemoryStream
        $w = New-Object IO.BinaryWriter $m
        # 비트맵 머리말. 높이는 투명도 그림까지 두 배로 쓴다
        foreach ($v in 40, $n, ($n * 2)) { $w.Write([int]$v) }
        $w.Write([int16]1); $w.Write([int16]32)
        foreach ($v in 0, 0, 0, 0, 0, 0) { $w.Write([int]$v) }
        $data = $b.LockBits((New-Object Drawing.Rectangle 0, 0, $n, $n), "ReadOnly", "Format32bppArgb")
        $row = New-Object byte[] ($n * 4)
        for ($y = $n - 1; $y -ge 0; $y--) {
            [Runtime.InteropServices.Marshal]::Copy([IntPtr]($data.Scan0.ToInt64() + $y * $data.Stride), $row, 0, $row.Length)
            $w.Write($row)
        }
        $b.UnlockBits($data); $b.Dispose()
        $w.Write((New-Object byte[] ([Math]::Ceiling($n / 32) * 4 * $n)))
        , $m.ToArray()
    }
    $image.Dispose()
    $out = New-Object IO.MemoryStream
    $w = New-Object IO.BinaryWriter $out
    foreach ($v in 0, 1, $sizes.Count) { $w.Write([int16]$v) }
    $at = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $w.Write([byte]($sizes[$i] % 256)); $w.Write([byte]($sizes[$i] % 256)); $w.Write([int16]0)
        $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$parts[$i].Length); $w.Write([int]$at)
        $at += $parts[$i].Length
    }
    foreach ($p in $parts) { $w.Write([byte[]]$p) }
    [IO.File]::WriteAllBytes("$here\$name.ico", $out.ToArray())
}
Write-Ico "engine"
Write-Ico "cli"
# 편집기 제목 줄의 작은 그림
$image = [Drawing.Image]::FromFile("$here\engine.png")
$small = Resize $image 128
$small.Save("$here\logo.png", [Drawing.Imaging.ImageFormat]::Png)
$small.Dispose(); $image.Dispose()
windres icon.rc icon.o
if ($LASTEXITCODE -ne 0) { throw "windres 실패" }
