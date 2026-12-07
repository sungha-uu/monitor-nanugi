# MonitorNanugi 배포용 ZIP 생성
# 결과: Scripts\monitor_split\dist\MonitorNanugi_Setup_v<버전>.zip (버전은 VERSION 파일)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
& (Join-Path $here 'build.ps1')

$pkg = Join-Path $here 'package'
# Windows PowerShell 5.1이 한글을 읽도록 설치 스크립트는 UTF-8 BOM으로 저장한다
foreach ($n in 'install.ps1', 'uninstall.ps1') {
    $p = Join-Path $pkg $n
    $t = [IO.File]::ReadAllText($p, [Text.Encoding]::UTF8)
    [IO.File]::WriteAllText($p, $t, (New-Object Text.UTF8Encoding $true))
}

$dist = Join-Path $here 'dist'
$stage = Join-Path $dist 'MonitorNanugi'
Remove-Item $dist -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item (Join-Path $here 'bin\MonitorNanugi.exe') $stage
Copy-Item (Join-Path $pkg '*') $stage

Add-Type -AssemblyName System.IO.Compression.FileSystem
$version = (Get-Content (Join-Path $here 'VERSION') -TotalCount 1).Trim()
$zip = Join-Path $dist ("MonitorNanugi_Setup_v$version.zip")
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [IO.Compression.CompressionLevel]::Optimal, $true, [Text.Encoding]::UTF8)
Write-Host "패키지 완료: $zip"
