# Hordozható Windows build készítése: dist\win-x64\ExamSystem.exe
# Egyetlen önálló exe (.NET telepítése nélkül fut), a frontend is benne van.
#
# Használat (a repó gyökeréből):   .\publish.ps1
# Tesztek nélkül:                  .\publish.ps1 -SkipTests

param([switch]$SkipTests)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

if (-not $SkipTests) {
    Write-Host 'Tesztek futtatása...' -ForegroundColor Cyan
    dotnet test ExamSystem.slnx
    if ($LASTEXITCODE -ne 0) { throw 'A tesztek elbuktak, a build megszakítva.' }
}

Write-Host 'Publikálás (win-x64, single-file, self-contained)...' -ForegroundColor Cyan
if (Test-Path dist\win-x64) { Remove-Item -Recurse -Force dist\win-x64 }
dotnet publish ExamSystem.Api\ExamSystem.Api.csproj -p:PublishProfile=win-x64
if ($LASTEXITCODE -ne 0) { throw 'A publikálás nem sikerült.' }

Copy-Item README.md dist\win-x64\README.md
Copy-Item docs\ExamSystem_dokumentacio.docx, docs\ExamSystem_dokumentacio.pdf dist\win-x64\

$exe = Get-Item dist\win-x64\ExamSystem.exe
Write-Host ''
Write-Host ("Kész: {0}  ({1:N1} MB)" -f $exe.FullName, ($exe.Length / 1MB)) -ForegroundColor Green
Write-Host 'Másold egy tetszőleges mappába, és indítsd el. Az adatok (exam.db, jwt.key) az exe mellé kerülnek.'
