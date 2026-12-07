# MonitorNanugi 배포용 ZIP 생성
# 결과: Scripts\monitor_split\dist\MonitorNanugi_Setup.zip
# ZIP 이름은 고정(최신 다운로드 링크 유지), 안의 폴더 이름에 버전을 붙인다: MonitorNanugi_v<버전> (버전은 VERSION 파일)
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
$version = (Get-Content (Join-Path $here 'VERSION') -TotalCount 1).Trim()
$stage = Join-Path $dist ("MonitorNanugi_v$version")
Remove-Item $dist -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item (Join-Path $here 'bin\MonitorNanugi.exe') $stage
Copy-Item (Join-Path $pkg '*') $stage

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = Join-Path $dist 'MonitorNanugi_Setup.zip'
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [IO.Compression.CompressionLevel]::Optimal, $true, [Text.Encoding]::UTF8)
Write-Host "패키지 완료: $zip"
