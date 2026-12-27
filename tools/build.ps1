# 편집기를 만든다.  powershell -ExecutionPolicy Bypass -File tools\build.ps1 [-Test]
param([switch]$Test)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
Set-Location $root
$mika = (Get-Command mika -ErrorAction SilentlyContinue).Source
if (-not $mika) { $mika = Join-Path $root "..\mika\build\mika.exe" }
if (-not (Test-Path $mika)) { throw "mika 컴파일러를 찾을 수 없어요. PATH에 mika를 넣어 주세요." }
# 편집기의 한글 입력(src\editor\ime.mika)과 제목 표시줄(titlebar.mika), 쉬는 시간(idle.mika)이 쓰는 윈도우 라이브러리. clang에 링크 옵션을 더한다
$env:CCC_OVERRIDE_OPTIONS = "#+-limm32 +-ldwmapi +-lwinmm +src/assets/icon.o"
New-Item -ItemType Directory bin -Force | Out-Null
$jobs = @(@("src\main.mika", "bin\editor.exe"), @("src\mikasound.mika", "bin\mikasound-new.exe"))
if ($Test) { $jobs += , @("src\engine_test.mika", "bin\engine_test.exe"); $jobs += , @("src\physics_test.mika", "bin\physics_test.exe"); $jobs += , @("src\math_test.mika", "bin\math_test.exe"); $jobs += , @("src\terrain_test.mika", "bin\terrain_test.exe"); $jobs += , @("src\net_test.mika", "bin\net_test.exe") }
$running = foreach ($j in $jobs) {
    $p = Start-Process $mika "build $($j[0]) -o $($j[1])" -NoNewWindow -PassThru
    $null = $p.Handle   # ExitCode를 읽으려면 핸들을 잡아 둬야 한다
    $p
}
$running | Wait-Process
if ($running | Where-Object { $_.ExitCode -ne 0 }) { throw "빌드 실패" }
$env:CCC_OVERRIDE_OPTIONS = $null   # 게임 빌드에는 쓰지 않는다
Remove-Item src\*.o, main.o -ErrorAction SilentlyContinue

# 콘솔 창 없이 열리도록 실행 파일 종류를 GUI로 바꾼 사본을 만든다 (PE 헤더의 Subsystem 값)
function Copy-AsWindowApp($from, $to) {
    $b = [IO.File]::ReadAllBytes($from)
    $pe = [BitConverter]::ToInt32($b, 0x3c)
    $b[$pe + 24 + 68] = 2
    [IO.File]::WriteAllBytes($to, $b)
}
# 엔진이 켜져 있으면 덮어쓸 수 없으므로 쓰던 파일은 bin으로 비켜 둔다. 켜 둔 엔진은 그대로 돌고, 다시 열면 새 것이다
Remove-Item "$root\bin\old-*.exe" -ErrorAction SilentlyContinue
$app = "$root\Mika Engine.exe"
$old = "$root\SNUWFIELD.exe"   # 예전 이름
if (Test-Path $old) { Move-Item $old "$root\bin\old-$([guid]::NewGuid().ToString('N').Substring(0, 8)).exe" }
if (Test-Path $app) { Move-Item $app "$root\bin\old-$([guid]::NewGuid().ToString('N').Substring(0, 8)).exe" }
Copy-AsWindowApp "$root\bin\editor.exe" $app
Remove-Item "$root\bin\old-*.exe" -ErrorAction SilentlyContinue
# 소리 파일을 트는 프로그램. 콘솔 창이 없어야 하고, 쓰는 중이면 다음에 바꾼다
try { Copy-AsWindowApp "$root\bin\mikasound-new.exe" "$root\bin\mikasound.exe" } catch { Write-Host "mikasound.exe가 켜져 있어 바꾸지 못했어요" }
Remove-Item "$root\bin\mikasound-new.exe" -ErrorAction SilentlyContinue
# C#으로 만든 도구를 소스가 바뀌었을 때만 다시 만든다. tools\<이름> -> bin\<이름>\<파일>.exe
function Publish-Tool($name, $file) {
    $exe = "$root\bin\$name\$file.exe"
    $newest = (Get-ChildItem "tools\$name", tools\tester\Native.cs, src\assets\*.ico -File | Sort-Object LastWriteTime | Select-Object -Last 1).LastWriteTime
    if (-not (Test-Path $exe) -or (Get-Item $exe).LastWriteTime -lt $newest) {
        dotnet publish "tools\$name" -c Release -v q -o "bin\$name" | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "tools\$name 빌드 실패 (.NET SDK 10 이상이 필요해요)" }
        (Get-Item $exe).LastWriteTime = Get-Date
    }
    return $exe
}
# 터미널에서 AI와 대화하며 만드는 프로그램
if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    $cli = Publish-Tool "cli" "mikaengine"
    try { Copy-Item $cli "$root\Mika Engine CLI.exe" } catch { Write-Host "Mika Engine CLI.exe가 켜져 있어 바꾸지 못했어요" }
    Remove-Item "$root\mikaengine.exe" -ErrorAction SilentlyContinue   # 예전 이름
} else { Write-Host ".NET SDK가 없어서 Mika Engine CLI.exe는 만들지 않았어요" }
# 바깥 AI와 사람이 볼 프로젝트 형식 설명서를 블록 목록에서 뽑는다
New-Item -ItemType Directory docs -Force | Out-Null
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$guide = (& .\bin\editor.exe --guide) -join "`n"
if ($LASTEXITCODE -ne 0) { throw "설명서를 만들지 못했어요" }
[IO.File]::WriteAllText("$root\docs\PROJECT_FORMAT.md", $guide + "`n")
if ($Test) {
    # 테스트 프로그램(tools\tester). 시험 창은 숨은 데스크톱에서 돌아서 화면을 가리지 않는다
    $tester = Publish-Tool "tester" "mikatest"
    Remove-Item "$root\Mika Engine Test.exe" -ErrorAction SilentlyContinue   # 예전 자리
    $window = "$root\bin\Mika Engine Test.exe"
    if (-not (Test-Path $window) -or (Get-Item $window).LastWriteTime -lt (Get-Item $tester).LastWriteTime) {
        try { Copy-AsWindowApp $tester $window } catch { Write-Host "Mika Engine Test.exe가 켜져 있어 바꾸지 못했어요" }
    }
    & $tester --cli | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "시험 실패" }
}
# 쓰는 사람에게 필요 없는 것은 탐색기에서 숨긴다. 파일에 숨김을 걸면 덮어쓰기가 실패하므로 폴더에만 건다
foreach ($name in "bin", "compiler", "data", "src", "tests", "tools", ".claude", ".mika") {
    $item = Get-Item "$root\$name" -Force -ErrorAction SilentlyContinue
    if ($item) { $item.Attributes = $item.Attributes -bor [IO.FileAttributes]::Hidden }
}
Write-Host "완료: Mika Engine.exe"
