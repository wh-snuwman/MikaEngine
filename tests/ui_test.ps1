# 편집기를 자동으로 눌러 보는 시험.  powershell -File tests\ui_test.ps1 [-Script tests\ui_basic.txt] [-Shots 폴더]
# 시험용 프로젝트를 임시 폴더에 복사해서 쓰므로 만든 게임은 건드리지 않는다.
param([string]$Script = "tests\ui_basic.txt", [string]$Shots = "", [string]$Sample = "점프 게임", [int]$Timeout = 100)
$root = Split-Path $PSScriptRoot -Parent
$scriptPath = (Resolve-Path $Script).Path
$run = Join-Path $env:TEMP ("mika-ui-" + [guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory "$run\projects" -Force | Out-Null
Copy-Item "$root\samples" "$run\samples" -Recurse
Copy-Item "$root\src" "$run\src" -Recurse
New-Item -ItemType Directory "$run\bin" | Out-Null
Copy-Item "$root\bin\editor.exe" "$run\bin"
Copy-Item "$root\samples\$Sample" "$run\projects\t" -Recurse
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;using System.Runtime.InteropServices;
public class Win{[DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr h,IntPtr d,uint f);
[DllImport("user32.dll")]public static extern bool GetClientRect(IntPtr h,out R r);
[DllImport("user32.dll")]public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
public struct R{public int L,T,Ri,B;}}
"@
[Win]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$info = New-Object Diagnostics.ProcessStartInfo "$run\bin\editor.exe", "projects/t --test `"$scriptPath`""
$info.WorkingDirectory = $run; $info.UseShellExecute = $false; $info.RedirectStandardOutput = $true
$info.StandardOutputEncoding = [Text.Encoding]::UTF8
$p = [Diagnostics.Process]::Start($info)
$out = $p.StandardOutput.ReadToEndAsync()
$flag = "$run\.mika\shot.txt"
$end = (Get-Date).AddSeconds($Timeout)
while (-not $p.HasExited -and (Get-Date) -lt $end) {
    if (Test-Path $flag) {
        Start-Sleep -Milliseconds 120
        if ($Shots) {
            $name = (Get-Content $flag -Raw).Trim(); if (-not $h) { $p.Refresh(); $h = $p.MainWindowHandle }
            $r = New-Object Win+R; [Win]::GetClientRect($h, [ref]$r) | Out-Null
            $b = New-Object Drawing.Bitmap $r.Ri, $r.B; $g = [Drawing.Graphics]::FromImage($b); $d = $g.GetHdc()
            [Win]::PrintWindow($h, $d, 3) | Out-Null; $g.ReleaseHdc($d)
            $k = New-Object Drawing.Bitmap $b, 1460, ([int]($r.B * 1460 / $r.Ri)); $k.Save("$Shots\$name.png")
        }
        Remove-Item $flag
    }
    Start-Sleep -Milliseconds 30
}
$late = -not $p.HasExited
if ($late) { $p.Kill(); $p.WaitForExit() }
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$out.Result
if ($late) { "시간 초과"; $code = 1 } else { $code = $p.ExitCode }
if ($env:KEEP) { "폴더: $run" } else { Remove-Item $run -Recurse -Force }
exit $code
