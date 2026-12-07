# MonitorNanugi 빌드 스크립트
# Windows에 기본 포함된 .NET Framework 4 C# 컴파일러(csc.exe)만 사용한다. 별도 설치 불필요.
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe를 찾을 수 없습니다: $csc" }

$out = Join-Path $here 'bin'
New-Item -ItemType Directory -Force $out | Out-Null

& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 `
    "/win32manifest:$here\app.manifest" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "/out:$out\MonitorNanugi.exe" "$here\MonitorNanugi.cs"
if ($LASTEXITCODE -ne 0) { throw "빌드 실패 (exit $LASTEXITCODE)" }
Write-Host "빌드 완료: $out\MonitorNanugi.exe"
