# Böngészős végigkattintás (Microsoft Edge + Playwright) a hordozható exe-n.
#
# 1. first_run_test.py   – üres indítás (csak superadmin), mindent a felületen hoz létre
# 2. demo_data_test.py   – demo adatokkal (--Seed:DemoData=true)
#
# Előfeltétel (egyszer):  py -m pip install playwright   (a gépen lévő Edge-et használja, böngészőt nem tölt le)
# Futtatás a repó gyökeréből (előbb .\publish.ps1):   .\e2e\run.ps1

param(
    [string]$Exe = "$PSScriptRoot\..\dist\win-x64\ExamSystem.exe",
    [string]$Python = "py"
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path $Exe)) { throw "Nincs meg az exe: $Exe – futtasd előbb a .\publish.ps1-et." }

$work = Join-Path ([IO.Path]::GetTempPath()) ("examsystem-e2e-" + [guid]::NewGuid().ToString('N'))
$failed = 0

function Start-Instance($name, $port, $extraArgs) {
    $dir = Join-Path $work $name
    New-Item -ItemType Directory -Force (Join-Path $dir 'shots') | Out-Null
    Copy-Item $Exe $dir
    $log = Join-Path $dir 'server.log'
    $args = @('--OpenBrowser=false', "--urls=http://localhost:$port") + $extraArgs
    $proc = Start-Process -FilePath (Join-Path $dir 'ExamSystem.exe') -ArgumentList $args -WorkingDirectory $dir `
        -RedirectStandardOutput $log -PassThru -WindowStyle Hidden
    for ($i = 0; $i -lt 30; $i++) {
        try { Invoke-WebRequest "http://localhost:$port/" -UseBasicParsing -TimeoutSec 2 | Out-Null; break } catch { Start-Sleep 1 }
    }
    return @{ Proc = $proc; Dir = $dir; Log = $log; Url = "http://localhost:$port" }
}

try {
    # A Python a hibákat (traceback) a stderr-re írja; Windows PowerShellben ez 'Stop' mellett
    # megszakítaná a futtatót, ezért a tesztek alatt csak a kilépési kódot figyeljük.
    $ErrorActionPreference = 'Continue'

    $clean = Start-Instance 'first-run' 5480 @()
    Write-Host "`n=== Üres indítás ===" -ForegroundColor Cyan
    & $Python "$PSScriptRoot\first_run_test.py" $clean.Url $clean.Log (Join-Path $clean.Dir 'shots') 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) { $failed++ }

    $demo = Start-Instance 'demo' 5481 @('--Seed:DemoData=true')
    Write-Host "`n=== Demo adatokkal ===" -ForegroundColor Cyan
    & $Python "$PSScriptRoot\demo_data_test.py" $demo.Url (Join-Path $demo.Dir 'shots') 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) { $failed++ }
}
finally {
    Get-Process ExamSystem -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$work*" } | Stop-Process -Force
    Write-Host "`nKépernyőképek: $work"
}

if ($failed -gt 0) { throw "$failed böngészős teszt elbukott." }
