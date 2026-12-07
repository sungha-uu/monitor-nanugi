# MonitorNanugi 제거 스크립트
$ErrorActionPreference = 'SilentlyContinue'
$dest = Join-Path $env:LOCALAPPDATA 'Programs\MonitorNanugi'

Write-Host '모니터 나누기(MonitorNanugi)을 제거합니다.'
# 정상 종료를 먼저 시도해 분할된 창을 원래대로 돌린다
Get-Process MonitorNanugi | ForEach-Object { $_.CloseMainWindow() | Out-Null }
Start-Sleep -Seconds 1
Get-Process MonitorNanugi | Stop-Process -Force

Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'MonitorNanugi'
Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) '모니터 나누기.lnk') -Force

$answer = Read-Host '설정(고정 앱 목록 등)도 지울까요? (Y/N)'
if ($answer -match '^[Yy]') { Remove-Item (Join-Path $env:APPDATA 'MonitorNanugi') -Recurse -Force }

# 이 스크립트가 들어 있는 폴더는 창이 닫힌 뒤 지운다
Start-Process cmd.exe -ArgumentList "/c timeout /t 2 >nul & rmdir /s /q `"$dest`"" -WindowStyle Hidden
Write-Host '제거 완료.'
