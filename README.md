# 모니터 나누기 (MonitorNanugi)

모니터 하나를 두 영역으로 나눠 **두 대의 모니터처럼** 쓰게 해 주는 Windows 프로그램입니다. 세로 모니터는 위/아래로, 가로 모니터는 좌/우로 나눕니다.

- 창을 최대화하면 그 창이 있던 영역 안에서만 최대화됩니다.
- 창을 끌어서 다른 영역으로 넘기면 파란 미리보기가 뜨고, 놓으면 그 영역에 최대화됩니다.
- Windows 작업표시줄이 없는 영역에는 그 영역의 앱만 보여 주는 간소화 작업표시줄이 생깁니다. 앱 고정도 됩니다.
- `Ctrl+Alt+S`로 분할을 켜고 끕니다.

## 다운로드 및 설치

1. [Releases](../../releases/latest)에서 `MonitorNanugi_Setup.zip`을 받습니다.
2. 압축을 풀고 `설치.cmd`를 더블클릭합니다.
   - 서명되지 않은 프로그램이라 Windows "PC 보호" 창이 뜰 수 있습니다. "추가 정보"를 누른 뒤 "실행"을 누르세요.
   - 관리자 권한 없이 현재 사용자 계정에만 설치됩니다(`%LOCALAPPDATA%\Programs\MonitorNanugi`).
3. 제거는 설치 폴더의 `제거.cmd`로 합니다.

## 사용법

| 동작 | 방법 |
|---|---|
| 분할 켜기/끄기 | `Ctrl+Alt+S` 또는 트레이 아이콘 더블클릭 |
| 다른 영역에 최대화 | 창을 끌어 다른 영역으로 넘긴 뒤 놓기 |
| 최대화 없이 옮기기 | `Shift`를 누른 채 끌기 |
| 작업표시줄 | 왼쪽 클릭: 창 전환/최소화<br>오른쪽 클릭: 고정/해제, 새로 실행, 창 닫기 |
| 트레이 메뉴 | 대상 모니터 선택, 끌기 스냅 켜고 끄기, 자동 실행, 설정 폴더, 종료 |

- 끌어서 최대화한 창을 복원하면 영역 정중앙에 절반 크기로 놓입니다.
- 설정 파일은 `%APPDATA%\MonitorNanugi\settings.ini`입니다.
  - `restore_ratio`: 복원할 때의 크기 비율(기본 0.5)
  - `snap_on_cross`: 끌기 스냅 사용 여부(기본 1)

## 빌드

Windows에 기본으로 들어 있는 .NET Framework 4 C# 컴파일러만 사용하므로 별도 설치가 필요 없습니다.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1          # bin\MonitorNanugi.exe
powershell -ExecutionPolicy Bypass -File make_package.ps1   # dist\MonitorNanugi_Setup.zip
```

## 동작 원리

- `SetWinEventHook`으로 창 위치 변경, 표시, 끌기 시작·끝 이벤트를 감시합니다. 다른 프로세스에 DLL을 주입하지 않습니다.
- 최대화된 창의 보이는 테두리(`DWMWA_EXTENDED_FRAME_BOUNDS`)를 영역의 작업 영역에 맞춥니다. 최대화 상태는 유지합니다.
- 크로미엄 계열(엣지, 크롬, Electron 앱)은 최대화 상태에서 외부의 크기 변경을 거부합니다. 이런 앱은 자동으로 감지해, 최대화를 풀고 영역에 딱 맞추는 방식으로 처리합니다. 최대화 버튼을 한 번 더 누르면 원래 크기로 돌아갑니다.
- 간소화 작업표시줄의 아이콘은 Windows 작업표시줄과 같은 방식(`IShellItemImageFactory`)으로 가져옵니다.

## 한계

- 동영상이나 게임 같은 전체화면은 모니터 전체를 덮습니다.
- 관리자 권한으로 실행된 창은 이 프로그램도 관리자 권한으로 실행해야 적용됩니다.
- 최대화하는 순간 한 프레임 정도 모니터 전체로 펼쳐졌다가 줄어들 수 있습니다.
