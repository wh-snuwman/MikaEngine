# 모든 시험을 동시에 돌린다. 진짜 Claude는 부르지 않는다(가짜 서버 사용).  build.ps1 -Test 가 부른다.
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$log = Join-Path $env:TEMP ("mika-test-" + [guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory $log | Out-Null
$ps = "-NoProfile -ExecutionPolicy Bypass -File tests\ui_test.ps1 -Script"
$list = @(@("실행기", "$root\bin\engine_test.exe", " "), @("편집기 기본", "powershell", "$ps tests\ui_basic.txt"), @("블록과 코드", "powershell", "$ps tests\ui_code.txt"),
    @("고치기와 빌드", "powershell", "$ps tests\ui_more.txt"), @("한글 조합", "powershell", "$ps tests\ui_hangul.txt"), @("그룹과 블록 끌기", "powershell", "$ps tests\ui_tree.txt"), @("무대에 끼워 실행", "powershell", "$ps tests\ui_embed.txt"),
    @("블록 자유 배치", "powershell", "$ps tests\ui_free.txt"), @("블록 마구 끌기", "powershell", "$ps tests\ui_toss.txt"), @("메뉴와 설정", "powershell", "$ps tests\ui_menu.txt"), @("오브젝트 가져오기", "powershell", "$ps tests\ui_import.txt"), @("단축키와 소스", "powershell", "$ps tests\ui_keys.txt"), @("값 블록과 함수", "powershell", "$ps tests\ui_value.txt"), @("Mika 문법 블록", "powershell", "$ps tests\ui_mika.txt -Sample ..\tests\language"))
$bash = "C:\Program Files\Git\bin\bash.exe"
if (Test-Path $bash) { $list += , @("즉시 실행 = exe", $bash, "tests/parity.sh bin/engine_test.exe `"$log`"") }
$server = $null; $old = $env:ANTHROPIC_BASE_URL, $env:ANTHROPIC_API_KEY, $env:MIKA_AI_MODEL
if (Get-Command python -ErrorAction SilentlyContinue) {
    $port = Get-Random -Minimum 20000 -Maximum 40000
    $server = Start-Process python "tests\fake_ai.py $port" -PassThru -WindowStyle Hidden
    $list += , @("AI", "powershell", "$ps tests\ui_ai.txt")
} else { Write-Host "python이 없어서 AI 시험은 건너뛰어요" }
$bad = 0
try {
    $env:ANTHROPIC_BASE_URL = "http://127.0.0.1:$port"; $env:ANTHROPIC_API_KEY = "test-key"; $env:MIKA_AI_MODEL = $null
    # 한꺼번에 다 띄우면 창끼리 느려져 시간 초과가 난다. 몇 개씩만 돌리고 긴 것부터 시작한다
    $jobs = if ($env:MIKA_TEST_JOBS) { [int]$env:MIKA_TEST_JOBS } else { [Math]::Max(2, [int]([Environment]::ProcessorCount * 3 / 4)) }
    $slow = "고치기와 빌드", "즉시 실행 = exe", "그룹과 블록 끌기", "블록과 코드", "블록 자유 배치", "블록 마구 끌기"
    $order = 1..($list.Count - 1) | Sort-Object { $at = [array]::IndexOf($slow, $list[$_][0]); if ($at -lt 0) { 99 } else { $at } }
    $running = @{}; $took = @{}; $started = @{}
    function Start-Case($i) {
        $p = Start-Process $list[$i][1] $list[$i][2] -PassThru -NoNewWindow -RedirectStandardOutput "$log\$i.txt"
        $null = $p.Handle
        $running[$i] = $p; $started[$i] = Get-Date
    }
    function Wait-Case {
        while ($true) {
            $done = @($running.Keys | Where-Object { $running[$_].HasExited -and -not $took.ContainsKey($_) })
            foreach ($i in $done) { $took[$i] = ((Get-Date) - $started[$i]).TotalSeconds }
            if ($done.Count) { return }
            Start-Sleep -Milliseconds 100
        }
    }
    Start-Case 0; Wait-Case   # 실행기 시험은 속도를 재므로 혼자 돌린다
    foreach ($i in $order) {
        while ($running.Count - $took.Count -ge $jobs) { Wait-Case }
        Start-Case $i
    }
    while ($took.Count -lt $list.Count) { Wait-Case }
    for ($i = 0; $i -lt $list.Count; $i++) {
        $ok = $running[$i].ExitCode -eq 0
        Write-Host ("{0}: {1} ({2:n0}초)" -f $list[$i][0], $(if ($ok) { "통과" } else { "실패" }), $took[$i])
        if (-not $ok) { $bad++; Get-Content "$log\$i.txt" -Encoding UTF8 | Write-Host }
    }
} finally {
    $env:ANTHROPIC_BASE_URL, $env:ANTHROPIC_API_KEY, $env:MIKA_AI_MODEL = $old
    if ($server -and -not $server.HasExited) { $server.Kill() }
    Remove-Item $log -Recurse -Force
}
exit $bad
