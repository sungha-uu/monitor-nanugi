# MonitorNanugi 설치 스크립트
# 현재 사용자 계정에만 설치한다 (관리자 권한 불필요).
$ErrorActionPreference = 'Stop'
$src = Split-Path -Parent $MyInvocation.MyCommand.Path
$dest = Join-Path $env:LOCALAPPDATA 'Programs\MonitorNanugi'
$exe = Join-Path $dest 'MonitorNanugi.exe'

Write-Host '모니터 나누기(MonitorNanugi) 설치를 시작합니다.'

# 실행 중이면 종료 (분할된 창은 원래대로 돌아간다)
Get-Process MonitorNanugi -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }
Start-Sleep -Seconds 1
Get-Process MonitorNanugi -ErrorAction SilentlyContinue | Stop-Process -Force

# 이전 이름(MonitorSplit)으로 설치된 것이 있으면 정리한다 (설정은 프로그램이 새 이름으로 옮겨 온다)
Get-Process MonitorSplit -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }
Start-Sleep -Milliseconds 500
Get-Process MonitorSplit -ErrorAction SilentlyContinue | Stop-Process -Force
$legacyDir = Join-Path $env:LOCALAPPDATA 'Programs\MonitorSplit'
if (Test-Path $legacyDir) { Remove-Item $legacyDir -Recurse -Force -ErrorAction SilentlyContinue }
Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) '모니터 분할.lnk') -Force -ErrorAction SilentlyContinue
Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'MonitorSplit' -ErrorAction SilentlyContinue

New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item (Join-Path $src 'MonitorNanugi.exe') $exe -Force
Copy-Item (Join-Path $src 'uninstall.ps1') (Join-Path $dest 'uninstall.ps1') -Force
Copy-Item (Join-Path $src '제거.cmd') (Join-Path $dest '제거.cmd') -Force
Copy-Item (Join-Path $src '사용법.txt') (Join-Path $dest '사용법.txt') -Force
# 인터넷에서 받은 파일 표시(차단) 해제
Get-ChildItem $dest | Unblock-File -ErrorAction SilentlyContinue

# 시작 메뉴 바로가기
$shell = New-Object -ComObject WScript.Shell
$startMenu = Join-Path ([Environment]::GetFolderPath('Programs')) '모니터 나누기.lnk'
$lnk = $shell.CreateShortcut($startMenu)
$lnk.TargetPath = $exe
$lnk.WorkingDirectory = $dest
$lnk.Description = '모니터 하나를 두 화면처럼 나눠 쓰기'
$lnk.Save()

$answer = Read-Host 'Windows 시작 시 자동으로 실행할까요? (Y/N)'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if ($answer -match '^[Yy]') {
    Set-ItemProperty -Path $runKey -Name 'MonitorNanugi' -Value "`"$exe`""
    Write-Host '자동 실행을 켰습니다. (트레이 메뉴에서 언제든 끌 수 있습니다)'
}

Start-Process $exe
Write-Host ''
Write-Host "설치 완료: $dest"
Write-Host '트레이 아이콘이 생기고, Ctrl+Alt+S 로 분할을 켜고 끕니다.'
Write-Host "제거하려면 설치 폴더($dest)의 `"제거.cmd`" 를 실행하세요."
