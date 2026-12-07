// MonitorNanugi
// 모니터 하나를 두 영역(세로 모니터는 위/아래, 가로 모니터는 좌/우)으로 나눠
//  - 창을 최대화하면 해당 영역 안에서만 최대화되게 하고
//  - Windows 작업표시줄이 없는 영역에는 간소화된 작업표시줄(실행 중인 앱 + 고정 앱)을 띄운다.
// 트레이 아이콘 또는 Ctrl+Alt+S 로 분할을 켜고 끈다.
// .NET Framework 4 기본 컴파일러(C# 5)로 빌드하므로 최신 C# 문법을 쓰지 않는다.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MonitorNanugi
{
    // ───────────────────────── Win32 구조체 ─────────────────────────
    [StructLayout(LayoutKind.Sequential)]
    struct RECT
    {
        public int Left, Top, Right, Bottom;
        public RECT(int l, int t, int r, int b) { Left = l; Top = t; Right = r; Bottom = b; }
        public int Width { get { return Right - Left; } }
        public int Height { get { return Bottom - Top; } }
        public int CX { get { return (Left + Right) / 2; } }
        public int CY { get { return (Top + Bottom) / 2; } }
        public bool Contains(int x, int y) { return x >= Left && x < Right && y >= Top && y < Bottom; }
        public bool Same(RECT o) { return Left == o.Left && Top == o.Top && Right == o.Right && Bottom == o.Bottom; }
        public static RECT Intersect(RECT a, RECT b)
        {
            RECT r = new RECT(Math.Max(a.Left, b.Left), Math.Max(a.Top, b.Top), Math.Min(a.Right, b.Right), Math.Min(a.Bottom, b.Bottom));
            if (r.Right < r.Left) r.Right = r.Left;
            if (r.Bottom < r.Top) r.Bottom = r.Top;
            return r;
        }
        public override string ToString() { return string.Format("({0},{1})-({2},{3})", Left, Top, Right, Bottom); }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    struct WINDOWPLACEMENT
    {
        public int length, flags, showCmd;
        public POINT ptMinPosition, ptMaxPosition;
        public RECT rcNormalPosition;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    // ───────────────────────── Win32 API ─────────────────────────
    static class W
    {
        public delegate void WinEventProc(IntPtr hHook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        public delegate bool EnumWindowsProc(IntPtr h, IntPtr l);
        public delegate bool MonitorEnumProc(IntPtr hMon, IntPtr hdc, ref RECT rc, IntPtr data);

        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr hmod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc p, IntPtr d);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr hMon, ref MONITORINFOEX mi);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT wp);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] public static extern int GetWindowLong(IntPtr h, int idx);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] public static extern IntPtr GetClassLongPtr(IntPtr h, int idx);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint PrivateExtractIcons(string file, int idx, int cx, int cy, IntPtr[] icons, uint[] ids, uint n, uint flags);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr hMon, int type, out uint x, out uint y);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT val, int size);
        [DllImport("user32.dll")] public static extern bool SetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT wp);
        [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindowDpiAwarenessContext(IntPtr h);
        [DllImport("user32.dll")] public static extern int GetAwarenessFromDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromRect(ref RECT r, uint flags);
        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern int GetApplicationUserModelId(IntPtr hProcess, ref uint len, StringBuilder sb);

        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        public const uint EVENT_SYSTEM_MOVESIZESTART = 0x000A, EVENT_SYSTEM_MOVESIZEEND = 0x000B;
        public const uint WM_NCHITTEST = 0x84;
        public const uint EVENT_OBJECT_SHOW = 0x8002;
        public const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
        public const uint WINEVENT_OUTOFCONTEXT = 0, WINEVENT_SKIPOWNPROCESS = 2;
        public const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10,
                          SWP_SHOWWINDOW = 0x40, SWP_NOOWNERZORDER = 0x200, SWP_ASYNCWINDOWPOS = 0x4000;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        public const int WS_EX_TOPMOST = 0x8, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80,
                         WS_EX_APPWINDOW = 0x40000, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000;
        public const uint GW_OWNER = 4, GA_ROOT = 2, MONITOR_DEFAULTTONEAREST = 2;
        public const int SW_MAXIMIZE = 3, SW_MINIMIZE = 6, SW_RESTORE = 9;
        public const uint WM_CLOSE = 0x10, WM_GETICON = 0x7F, WM_HOTKEY = 0x312, WM_MOUSEACTIVATE = 0x21;
        public const int DWMWA_CLOAKED = 14;
        public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000;
    }

    // ───────────────────────── 창 정보 도우미 ─────────────────────────
    static class Win
    {
        static readonly uint OwnPid = (uint)Process.GetCurrentProcess().Id;
        static readonly Dictionary<uint, string> exeCache = new Dictionary<uint, string>();
        static DateTime exeCacheTime = DateTime.Now;

        public static string ClassOf(IntPtr h)
        {
            StringBuilder sb = new StringBuilder(256);
            W.GetClassName(h, sb, sb.Capacity);
            return sb.ToString();
        }

        public static string Title(IntPtr h)
        {
            int n = W.GetWindowTextLength(h);
            if (n <= 0) return "";
            StringBuilder sb = new StringBuilder(n + 1);
            W.GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        public static bool IsOwn(IntPtr h)
        {
            uint pid;
            W.GetWindowThreadProcessId(h, out pid);
            return pid == OwnPid;
        }

        static bool IsShellClass(string cls)
        {
            return cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd";
        }

        public static bool IsCloaked(IntPtr h)
        {
            int cloaked;
            return W.DwmGetWindowAttribute(h, W.DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0;
        }

        // Alt+Tab·작업표시줄에 나타나는 창인지 판정
        public static bool IsTaskWindow(IntPtr h)
        {
            if (!W.IsWindowVisible(h)) return false;
            int ex = W.GetWindowLong(h, W.GWL_EXSTYLE);
            bool app = (ex & W.WS_EX_APPWINDOW) != 0;
            if ((ex & W.WS_EX_TOOLWINDOW) != 0 && !app) return false;
            if (W.GetWindow(h, W.GW_OWNER) != IntPtr.Zero && !app) return false;
            if ((ex & W.WS_EX_NOACTIVATE) != 0 && !app) return false;
            if (IsCloaked(h)) return false;
            if (W.GetWindowTextLength(h) == 0) return false;
            if (IsShellClass(ClassOf(h))) return false;
            if (IsOwn(h)) return false;
            return true;
        }

        // 최대화 처리 대상이 될 수 있는 최상위 창인지 판정
        public static bool IsManageable(IntPtr h)
        {
            if (!W.IsWindowVisible(h)) return false;
            if (W.GetAncestor(h, W.GA_ROOT) != h) return false;
            int ex = W.GetWindowLong(h, W.GWL_EXSTYLE);
            if ((ex & W.WS_EX_TOOLWINDOW) != 0) return false;
            if (IsShellClass(ClassOf(h))) return false;
            if (IsOwn(h)) return false;
            return true;
        }

        public static RECT Rect(IntPtr h)
        {
            RECT r;
            W.GetWindowRect(h, out r);
            return r;
        }

        // 눈에 보이는 창 테두리 (투명한 크기 조절 테두리를 뺀 영역)
        public static RECT Frame(IntPtr h)
        {
            RECT f;
            if (W.DwmGetWindowAttribute(h, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, out f, Marshal.SizeOf(typeof(RECT))) == 0 && f.Width > 0)
                return f;
            return Rect(h);
        }

        // 최대화 상태에서 창을 옮기면 Windows가 그 위치를 '최대화 위치'로 기억한다.
        // 분할을 끈 뒤에 엉뚱한 위치로 최대화되지 않도록 기억된 값을 지운다.
        public static void ResetMaxPosition(IntPtr h)
        {
            WINDOWPLACEMENT wp = new WINDOWPLACEMENT();
            wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
            if (!W.GetWindowPlacement(h, ref wp)) return;
            if (wp.ptMaxPosition.X == -1 && wp.ptMaxPosition.Y == -1) return;
            if (W.IsZoomed(h)) return;
            wp.ptMaxPosition.X = -1; wp.ptMaxPosition.Y = -1;
            wp.ptMinPosition.X = -1; wp.ptMinPosition.Y = -1;
            bool restoreToMax = (wp.flags & 2) != 0;
            wp.flags = restoreToMax ? 2 : 0;
            wp.showCmd = W.IsIconic(h) ? 7 /* SW_SHOWMINNOACTIVE */ : 4 /* SW_SHOWNOACTIVATE */;
            W.SetWindowPlacement(h, ref wp);
        }

        // 복원(일반) 상태 위치. 작업 영역 좌표를 화면 좌표로 바꿔 돌려준다.
        public static RECT NormalRect(IntPtr h, POINT workspaceOffset)
        {
            WINDOWPLACEMENT wp = new WINDOWPLACEMENT();
            wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
            W.GetWindowPlacement(h, ref wp);
            RECT r = wp.rcNormalPosition;
            int ex = W.GetWindowLong(h, W.GWL_EXSTYLE);
            if ((ex & W.WS_EX_TOOLWINDOW) == 0)
            {
                r.Left += workspaceOffset.X; r.Right += workspaceOffset.X;
                r.Top += workspaceOffset.Y; r.Bottom += workspaceOffset.Y;
            }
            return r;
        }

        public static string ExePath(IntPtr h)
        {
            uint pid;
            W.GetWindowThreadProcessId(h, out pid);
            if (pid == 0) return null;
            if ((DateTime.Now - exeCacheTime).TotalSeconds > 60) { exeCache.Clear(); exeCacheTime = DateTime.Now; }
            string path;
            if (exeCache.TryGetValue(pid, out path)) return path;
            path = null;
            IntPtr hp = W.OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
            if (hp != IntPtr.Zero)
            {
                StringBuilder sb = new StringBuilder(1024);
                int size = sb.Capacity;
                if (W.QueryFullProcessImageName(hp, 0, sb, ref size)) path = sb.ToString();
                W.CloseHandle(hp);
            }
            exeCache[pid] = path;
            return path;
        }

        // 스토어(패키지) 앱의 앱 ID. 패키지 앱은 exe를 직접 실행할 수 없어 shell:AppsFolder\<AUMID> 로 실행한다.
        public static string Aumid(IntPtr h)
        {
            uint pid;
            W.GetWindowThreadProcessId(h, out pid);
            IntPtr hp = W.OpenProcess(0x1000, false, pid);
            if (hp == IntPtr.Zero) return null;
            try
            {
                uint len = 512;
                StringBuilder sb = new StringBuilder((int)len);
                return W.GetApplicationUserModelId(hp, ref len, sb) == 0 ? sb.ToString() : null;
            }
            finally { W.CloseHandle(hp); }
        }

        public static void Activate(IntPtr h)
        {
            if (W.IsIconic(h)) W.ShowWindow(h, W.SW_RESTORE);
            if (!W.SetForegroundWindow(h))
            {
                // 포그라운드 잠금 우회: Alt 키를 한 번 눌렀다 떼면 SetForegroundWindow가 허용된다
                W.keybd_event(0x12, 0, 0, UIntPtr.Zero);
                W.keybd_event(0x12, 0, 2, UIntPtr.Zero);
                W.SetForegroundWindow(h);
            }
        }
    }

    // ───────────────────────── 모니터 정보 ─────────────────────────
    class MonitorDesc
    {
        public IntPtr Handle;
        public string Device;
        public RECT Bounds, Work;
        public bool Primary;
        public uint Dpi;
    }

    static class Monitors
    {
        public static List<MonitorDesc> All()
        {
            List<MonitorDesc> list = new List<MonitorDesc>();
            W.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr hMon, IntPtr hdc, ref RECT rc, IntPtr d)
            {
                MONITORINFOEX mi = new MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
                if (W.GetMonitorInfo(hMon, ref mi))
                {
                    MonitorDesc m = new MonitorDesc();
                    m.Handle = hMon; m.Device = mi.szDevice; m.Bounds = mi.rcMonitor; m.Work = mi.rcWork;
                    m.Primary = (mi.dwFlags & 1) != 0;
                    uint dx, dy;
                    m.Dpi = W.GetDpiForMonitor(hMon, 0, out dx, out dy) == 0 ? dx : 96;
                    list.Add(m);
                }
                return true;
            }, IntPtr.Zero);
            return list;
        }
    }

    // ───────────────────────── 분할 배치 계산 ─────────────────────────
    class SplitLayout
    {
        public MonitorDesc Monitor;
        public RECT Mon, Work;
        public bool Stacked;            // true: 위/아래, false: 좌/우
        public RECT[] Regions = new RECT[2];
        public RECT[] RegionWork = new RECT[2];
        public bool[] HasOwnBar = new bool[2];
        public RECT[] BarRect = new RECT[2];
        public RECT Divider;
        public float Scale;
        public POINT WorkspaceOffset;

        public static SplitLayout Compute(string device, bool allowOwnBar)
        {
            List<MonitorDesc> all = Monitors.All();
            if (all.Count == 0) return null;
            MonitorDesc target = null;
            if (!string.IsNullOrEmpty(device))
                foreach (MonitorDesc m in all) if (string.Equals(m.Device, device, StringComparison.OrdinalIgnoreCase)) target = m;
            if (target == null)
                foreach (MonitorDesc m in all)
                    if (target == null || (long)m.Bounds.Width * m.Bounds.Height > (long)target.Bounds.Width * target.Bounds.Height) target = m;

            SplitLayout L = new SplitLayout();
            L.Monitor = target;
            L.Mon = target.Bounds;
            L.Work = target.Work;
            L.Scale = target.Dpi / 96f;
            foreach (MonitorDesc m in all)
                if (m.Primary) { L.WorkspaceOffset.X = m.Work.Left - m.Bounds.Left; L.WorkspaceOffset.Y = m.Work.Top - m.Bounds.Top; }

            RECT M = L.Mon;
            L.Stacked = M.Height > M.Width;
            int thick = Math.Max(2, (int)Math.Round(1.5f * L.Scale));
            if (L.Stacked)
            {
                int mid = M.Top + M.Height / 2;
                L.Regions[0] = new RECT(M.Left, M.Top, M.Right, mid);
                L.Regions[1] = new RECT(M.Left, mid, M.Right, M.Bottom);
                L.Divider = new RECT(M.Left, mid - thick / 2, M.Right, mid - thick / 2 + thick);
            }
            else
            {
                int mid = M.Left + M.Width / 2;
                L.Regions[0] = new RECT(M.Left, M.Top, mid, M.Bottom);
                L.Regions[1] = new RECT(mid, M.Top, M.Right, M.Bottom);
                L.Divider = new RECT(mid - thick / 2, M.Top, mid - thick / 2 + thick, M.Bottom);
            }

            bool winBarVisible = !L.Work.Same(L.Mon);   // 작업표시줄 자동 숨김이면 Work == Mon
            int barH = (int)Math.Round(44 * L.Scale);
            for (int i = 0; i < 2; i++)
            {
                L.RegionWork[i] = RECT.Intersect(L.Regions[i], L.Work);
                // Windows 작업표시줄이 닿지 않는 영역에만 자체 작업표시줄을 둔다
                // (이 모니터에 Windows 작업표시줄이 없으면 Work == Mon 이 되어 어느 영역에도 만들지 않는다)
                L.HasOwnBar[i] = allowOwnBar && winBarVisible && L.RegionWork[i].Same(L.Regions[i]);
                if (L.HasOwnBar[i])
                {
                    RECT r = L.Regions[i];
                    L.BarRect[i] = new RECT(r.Left, r.Bottom - barH, r.Right, r.Bottom);
                    L.RegionWork[i].Bottom -= barH;
                }
            }
            return L;
        }

        public int RegionAt(int x, int y)
        {
            for (int i = 0; i < 2; i++) if (Regions[i].Contains(x, y)) return i;
            return -1;
        }

        public string RegionName(int i)
        {
            if (Stacked) return i == 0 ? "위" : "아래";
            return i == 0 ? "왼쪽" : "오른쪽";
        }
    }

    // ───────────────────────── 설정 ─────────────────────────
    class Config
    {
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonitorNanugi");
        static readonly string FilePath = Path.Combine(Dir, "settings.ini");

        public bool Enabled = true;
        public string Monitor = "";
        public bool SnapOnCross = true;       // 다른 영역으로 끌어 놓으면 그 영역에 최대화
        public bool OwnTaskbar = true;        // 자체 작업표시줄: 켜기 = 자동(조건이 맞으면 표시), 끄기 = 항상 숨김
        public double RestoreRatio = 0.5;     // 스냅으로 최대화된 창의 복원 크기 (영역 대비 비율)
        public List<string> Pinned = new List<string>();
        // 고정 앱의 실행 대상 (일반 앱은 exe 자체, 스토어 앱은 shell:AppsFolder\AUMID)
        public Dictionary<string, string> LaunchTargets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // 이전 이름(MonitorSplit) 시절의 설정 폴더
        static readonly string LegacyDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonitorSplit");

        public static Config Load()
        {
            Config c = new Config();
            try
            {
                // 이전 이름의 설정이 있고 새 설정이 없으면 그대로 옮겨 온다 (고정 앱 목록 유지)
                string legacy = Path.Combine(LegacyDir, "settings.ini");
                if (!File.Exists(FilePath) && File.Exists(legacy))
                {
                    Directory.CreateDirectory(Dir);
                    File.Copy(legacy, FilePath);
                }
                if (File.Exists(FilePath))
                {
                    foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                        string v = line.Substring(eq + 1).Trim();
                        if (k == "enabled") c.Enabled = v == "1" || v.ToLowerInvariant() == "true";
                        else if (k == "monitor") c.Monitor = v;
                        else if (k == "snap_on_cross") c.SnapOnCross = v == "1" || v.ToLowerInvariant() == "true";
                        else if (k == "own_taskbar") c.OwnTaskbar = v == "1" || v.ToLowerInvariant() == "true";
                        else if (k == "restore_ratio")
                        {
                            double d;
                            if (double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d) && d >= 0.2 && d <= 1.0)
                                c.RestoreRatio = d;
                        }
                        else if (k == "pin" && v.Length > 0)
                        {
                            // 형식: pin=<exe 경로>  또는  pin=<exe 경로>|<실행 대상>
                            int bar = v.IndexOf('|');
                            string exe = bar >= 0 ? v.Substring(0, bar) : v;
                            c.Pinned.Add(exe);
                            if (bar >= 0 && bar + 1 < v.Length) c.LaunchTargets[exe] = v.Substring(bar + 1);
                        }
                    }
                }
            }
            catch { }
            return c;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                List<string> lines = new List<string>();
                lines.Add("# MonitorNanugi 설정");
                lines.Add("enabled=" + (Enabled ? "1" : "0"));
                lines.Add("# 비워 두면 가장 큰 모니터를 자동 선택 (예: \\\\.\\DISPLAY2)");
                lines.Add("monitor=" + Monitor);
                lines.Add("# 창을 다른 영역으로 끌어 놓으면 그 영역에 최대화 (Shift를 누른 채 끌면 해제)");
                lines.Add("snap_on_cross=" + (SnapOnCross ? "1" : "0"));
                lines.Add("# 자체 작업표시줄 (1: Windows 작업표시줄이 닿지 않는 영역에 자동 표시, 0: 항상 숨김)");
                lines.Add("own_taskbar=" + (OwnTaskbar ? "1" : "0"));
                lines.Add("# 스냅으로 최대화된 창을 복원할 때 크기 (영역 대비 비율, 0.2~1.0)");
                lines.Add("restore_ratio=" + RestoreRatio.ToString(System.Globalization.CultureInfo.InvariantCulture));
                foreach (string p in Pinned)
                {
                    string target;
                    lines.Add("pin=" + p + (LaunchTargets.TryGetValue(p, out target) ? "|" + target : ""));
                }
                File.WriteAllLines(FilePath, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        public bool IsPinned(string exe)
        {
            foreach (string p in Pinned) if (string.Equals(p, exe, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static void Log(string msg)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.AppendAllText(Path.Combine(Dir, "error.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + msg + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }
    }

    // ───────────────────────── 아이콘 캐시 ─────────────────────────
    static class Icons
    {
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm); }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public short bmPlanes, bmBitsPixel; public IntPtr bmBits; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int c, ref BITMAP b);

        // Windows 작업표시줄과 같은 경로: 셸이 고른 가장 알맞은 아이콘을 원하는 크기로 받는다.
        // 스토어 앱은 shell:AppsFolder\<AUMID> 로 요청하면 패키지의 선명한 로고가 나온다.
        static Bitmap ShellImage(string path, int size)
        {
            IShellItemImageFactory fac;
            if (SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out fac) != 0 || fac == null) return null;
            try
            {
                SIZE sz; sz.cx = size; sz.cy = size;
                IntPtr hb;
                if (fac.GetImage(sz, 0x4 /* SIIGBF_ICONONLY */, out hb) != 0 || hb == IntPtr.Zero) return null;
                try
                {
                    BITMAP bm = new BITMAP();
                    GetObject(hb, Marshal.SizeOf(typeof(BITMAP)), ref bm);
                    if (bm.bmBits == IntPtr.Zero || bm.bmBitsPixel != 32) return null;
                    Bitmap res = new Bitmap(bm.bmWidth, bm.bmHeight, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    System.Drawing.Imaging.BitmapData d = res.LockBits(new Rectangle(0, 0, bm.bmWidth, bm.bmHeight),
                        System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    byte[] buf = new byte[bm.bmWidthBytes * bm.bmHeight];
                    Marshal.Copy(bm.bmBits, buf, 0, buf.Length);
                    for (int y = 0; y < bm.bmHeight; y++)   // DIB는 아래에서 위로 저장된다
                        Marshal.Copy(buf, (bm.bmHeight - 1 - y) * bm.bmWidthBytes, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), bm.bmWidth * 4);
                    res.UnlockBits(d);
                    return res;
                }
                finally { DeleteObject(hb); }
            }
            finally { Marshal.ReleaseComObject(fac); }
        }

        public static Bitmap ForExe(string exe, int size, IntPtr fallbackWindow, string shellPath)
        {
            string key = (shellPath ?? exe ?? ("hwnd:" + fallbackWindow.ToInt64())) + "|" + size;
            Bitmap bmp;
            if (cache.TryGetValue(key, out bmp)) return bmp;
            bmp = null;
            try
            {
                if (shellPath != null) bmp = ShellImage(shellPath, size);
                if (bmp == null && exe != null && File.Exists(exe)) bmp = ShellImage(exe, size);
            }
            catch { bmp = null; }
            try
            {
                if (bmp == null && exe != null && File.Exists(exe))
                {
                    IntPtr[] icons = new IntPtr[1];
                    uint[] ids = new uint[1];
                    if (W.PrivateExtractIcons(exe, 0, size, size, icons, ids, 1, 0) > 0 && icons[0] != IntPtr.Zero)
                    {
                        using (Icon ic = Icon.FromHandle(icons[0])) bmp = new Bitmap(ic.ToBitmap());
                        W.DestroyIcon(icons[0]);
                    }
                }
            }
            catch { }
            if (bmp == null && fallbackWindow != IntPtr.Zero)
            {
                try
                {
                    IntPtr hIcon;
                    W.SendMessageTimeout(fallbackWindow, W.WM_GETICON, new IntPtr(1), IntPtr.Zero, 2 /* ABORTIFHUNG */, 100, out hIcon);
                    if (hIcon == IntPtr.Zero) hIcon = W.GetClassLongPtr(fallbackWindow, -14 /* GCLP_HICON */);
                    if (hIcon != IntPtr.Zero) using (Icon ic = Icon.FromHandle(hIcon)) bmp = new Bitmap(ic.ToBitmap());
                }
                catch { }
            }
            if (bmp == null)
            {
                // 기본 아이콘은 캐시하지 않는다 (나중에 창이 생기면 그 창 아이콘을 다시 시도)
                return SystemIcons.Application.ToBitmap();
            }
            cache[key] = bmp;
            return bmp;
        }
    }

    // ───────────────────────── 작업표시줄 항목 ─────────────────────────
    class AppItem
    {
        public string Key;          // exe 경로(소문자) 또는 hwnd 기반 키
        public string Exe;          // 실행 파일 경로 (없으면 null)
        public string ShellPath;    // 스토어 앱의 shell:AppsFolder\<AUMID> (아이콘용)
        public string Name;
        public bool Pinned;
        public bool Pinnable;
        public List<IntPtr> Windows = new List<IntPtr>();
        public Rectangle Bounds;
    }

    // ───────────────────────── 간소화 작업표시줄 ─────────────────────────
    class TaskBarForm : Form
    {
        readonly AppMain app;
        readonly int region;
        float scale = 1f;
        List<AppItem> items = new List<AppItem>();
        string signature = "";
        IntPtr activeWindow = IntPtr.Zero;
        int hover = -1;
        readonly ToolTip tip = new ToolTip();

        static readonly Color Back = Color.FromArgb(28, 28, 30);
        static readonly Color Accent = Color.FromArgb(76, 160, 255);

        public TaskBarForm(AppMain app, int region)
        {
            this.app = app;
            this.region = region;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Back;
            DoubleBuffered = true;
            Text = "MonitorNanugi 작업표시줄";
            tip.ShowAlways = true;
            tip.InitialDelay = 350;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= W.WS_EX_TOOLWINDOW | W.WS_EX_NOACTIVATE | W.WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void WndProc(ref Message m)
        {
            // 클릭해도 활성화되지 않게 해서, 직전 포그라운드 창(=토글 대상)을 유지한다
            if (m.Msg == (int)W.WM_MOUSEACTIVATE) { m.Result = new IntPtr(3 /* MA_NOACTIVATE */); return; }
            base.WndProc(ref m);
        }

        public void Place(RECT r, float s)
        {
            scale = s;
            if (!Visible) Show();
            W.SetWindowPos(Handle, W.HWND_TOPMOST, r.Left, r.Top, r.Width, r.Height, W.SWP_NOACTIVATE | W.SWP_SHOWWINDOW);
            signature = "";
            Invalidate();
        }

        public void ReassertTopmost()
        {
            W.SetWindowPos(Handle, W.HWND_TOPMOST, 0, 0, 0, 0, W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOACTIVATE);
        }

        int Px(float v) { return (int)Math.Round(v * scale); }

        public void SetItems(List<AppItem> list, IntPtr fg)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(fg.ToInt64()).Append('|').Append(Width).Append('|');
            foreach (AppItem it in list)
            {
                sb.Append(it.Key).Append(it.Pinned ? "*" : "").Append(':');
                foreach (IntPtr h in it.Windows) sb.Append(h.ToInt64()).Append(W.IsIconic(h) ? "m" : "").Append(',');
                sb.Append(';');
            }
            string sig = sb.ToString();
            if (sig == signature) return;
            signature = sig;
            items = list;
            activeWindow = fg;
            int btn = Px(48), x = Px(6);
            foreach (AppItem it in items)
            {
                it.Bounds = new Rectangle(x, 0, btn, Height);
                x += btn + Px(2);
            }
            if (hover >= items.Count) hover = -1;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Back);
            using (Pen top = new Pen(Color.FromArgb(60, 60, 64), Math.Max(1, Px(1))))
                g.DrawLine(top, 0, 0, Width, 0);

            if (items.Count == 0)
            {
                using (Font f = new Font("Segoe UI", 9f))
                using (Brush b = new SolidBrush(Color.FromArgb(140, 140, 145)))
                {
                    string msg = app.RegionLabel(region) + " 화면에 실행 중인 앱이 없습니다";
                    SizeF sz = g.MeasureString(msg, f);
                    g.DrawString(msg, f, b, Px(14), (Height - sz.Height) / 2);
                }
                return;
            }

            int iconSize = Px(24);
            for (int i = 0; i < items.Count; i++)
            {
                AppItem it = items[i];
                Rectangle r = it.Bounds;
                bool active = it.Windows.Contains(activeWindow) && !W.IsIconic(activeWindow);
                Rectangle bg = new Rectangle(r.X + Px(2), r.Y + Px(4), r.Width - Px(4), r.Height - Px(8));
                if (i == hover || active)
                {
                    using (Brush b = new SolidBrush(Color.FromArgb(i == hover ? 38 : 22, 255, 255, 255)))
                    using (GraphicsPath p = Rounded(bg, Px(6)))
                        g.FillPath(b, p);
                }
                Bitmap ic = Icons.ForExe(it.Exe, iconSize, it.Windows.Count > 0 ? it.Windows[0] : IntPtr.Zero, it.ShellPath);
                // 원래 크기 그대로면 보간하지 않는다 (1:1 고품질 보간은 오히려 흐려진다)
                bool exact = ic.Width == iconSize && ic.Height == iconSize;
                g.InterpolationMode = exact ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(ic, new Rectangle(r.X + (r.Width - iconSize) / 2, r.Y + (r.Height - iconSize) / 2 - Px(1), iconSize, iconSize));
                g.PixelOffsetMode = PixelOffsetMode.Default;

                if (it.Windows.Count > 0)
                {
                    int w = active ? Px(16) : Px(6);
                    int h = Math.Max(2, Px(3));
                    Rectangle bar = new Rectangle(r.X + (r.Width - w) / 2, r.Bottom - Px(7), w, h);
                    using (Brush b = new SolidBrush(active ? Accent : Color.FromArgb(150, 150, 155)))
                    using (GraphicsPath p = Rounded(bar, h / 2))
                        g.FillPath(b, p);
                }
            }
        }

        static GraphicsPath Rounded(Rectangle r, int rad)
        {
            GraphicsPath p = new GraphicsPath();
            int d = Math.Max(1, rad * 2);
            if (d > r.Height) d = r.Height;
            if (d > r.Width) d = r.Width;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        int HitTest(Point pt)
        {
            for (int i = 0; i < items.Count; i++) if (items[i].Bounds.Contains(pt)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h != hover)
            {
                hover = h;
                Invalidate();
                if (h >= 0)
                {
                    AppItem it = items[h];
                    string text = it.Name;
                    if (it.Windows.Count == 1) text = Win.Title(it.Windows[0]);
                    else if (it.Windows.Count > 1) text = it.Name + " (" + it.Windows.Count + "개 창)";
                    tip.SetToolTip(this, text);
                }
                else tip.SetToolTip(this, null);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            tip.SetToolTip(this, null);
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            int i = HitTest(e.Location);
            if (i < 0) return;
            AppItem it = items[i];
            if (e.Button == MouseButtons.Left)
            {
                if (it.Windows.Count == 0) app.Launch(it.Exe, region);
                else if (it.Windows.Count == 1) app.ToggleWindow(it.Windows[0]);
                else ShowWindowMenu(it, false);
            }
            else if (e.Button == MouseButtons.Middle)
            {
                if (it.Exe != null) app.Launch(it.Exe, region);
            }
            else if (e.Button == MouseButtons.Right)
            {
                ShowWindowMenu(it, true);
            }
        }

        void ShowWindowMenu(AppItem it, bool full)
        {
            ContextMenuStrip cm = new ContextMenuStrip();
            cm.ShowImageMargin = false;
            foreach (IntPtr h in it.Windows)
            {
                IntPtr hw = h;
                string t = Win.Title(hw);
                if (t.Length > 60) t = t.Substring(0, 57) + "...";
                ToolStripMenuItem mi = new ToolStripMenuItem(t);
                mi.Click += delegate { Win.Activate(hw); };
                cm.Items.Add(mi);
            }
            if (full || it.Windows.Count == 0)
            {
                if (cm.Items.Count > 0) cm.Items.Add(new ToolStripSeparator());
                if (it.Exe != null)
                {
                    ToolStripMenuItem run = new ToolStripMenuItem("새로 실행 (" + it.Name + ")");
                    run.Click += delegate { app.Launch(it.Exe, region); };
                    cm.Items.Add(run);
                }
                if (it.Pinnable)
                {
                    ToolStripMenuItem pin = new ToolStripMenuItem(it.Pinned ? "작업표시줄에서 고정 해제" : "작업표시줄에 고정");
                    pin.Click += delegate { app.TogglePin(it.Exe, it.Windows.Count > 0 ? it.Windows[0] : IntPtr.Zero); };
                    cm.Items.Add(pin);
                }
                if (it.Windows.Count > 0)
                {
                    ToolStripMenuItem close = new ToolStripMenuItem(it.Windows.Count > 1 ? "모든 창 닫기" : "창 닫기");
                    close.Click += delegate { foreach (IntPtr h in it.Windows) W.PostMessage(h, W.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); };
                    cm.Items.Add(close);
                }
            }
            else
            {
                cm.Items.Add(new ToolStripSeparator());
                if (it.Exe != null)
                {
                    ToolStripMenuItem run = new ToolStripMenuItem("새로 실행");
                    run.Click += delegate { app.Launch(it.Exe, region); };
                    cm.Items.Add(run);
                }
            }
            cm.Closed += delegate { BeginInvoke(new MethodInvoker(cm.Dispose)); };
            cm.Show(this, new Point(it.Bounds.X, 0), ToolStripDropDownDirection.AboveRight);
        }
    }

    // ───────────────────────── 분할 경계선 ─────────────────────────
    class DividerForm : Form
    {
        public DividerForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(76, 160, 255);
            Text = "MonitorNanugi 경계선";
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // 클릭이 통과하는 투명 창
                cp.ExStyle |= W.WS_EX_TOOLWINDOW | W.WS_EX_NOACTIVATE | W.WS_EX_TOPMOST | W.WS_EX_TRANSPARENT | W.WS_EX_LAYERED;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public void Place(RECT r)
        {
            if (!Visible) { Opacity = 0.85; Show(); }
            W.SetWindowPos(Handle, W.HWND_TOPMOST, r.Left, r.Top, r.Width, r.Height, W.SWP_NOACTIVATE | W.SWP_SHOWWINDOW);
        }

        public void ReassertTopmost()
        {
            W.SetWindowPos(Handle, W.HWND_TOPMOST, 0, 0, 0, 0, W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOACTIVATE);
        }
    }

    // ───────────────────────── 스냅 미리보기 (파란 하이라이트) ─────────────────────────
    class HighlightForm : Form
    {
        float scale = 1f;

        public HighlightForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(40, 110, 220);
            Text = "MonitorNanugi 미리보기";
            DoubleBuffered = true;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= W.WS_EX_TOOLWINDOW | W.WS_EX_NOACTIVATE | W.WS_EX_TRANSPARENT | W.WS_EX_LAYERED;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        // 끌고 있는 창 바로 아래에 영역 크기로 표시한다
        public void ShowAt(RECT r, IntPtr below, float s)
        {
            scale = s;
            if (!Visible) { Opacity = 0.38; Show(); }
            W.SetWindowPos(Handle, below, r.Left, r.Top, r.Width, r.Height, W.SWP_NOACTIVATE | W.SWP_SHOWWINDOW);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int b = Math.Max(3, (int)Math.Round(3 * scale));
            using (Pen p = new Pen(Color.FromArgb(150, 205, 255), b))
            {
                p.Alignment = PenAlignment.Inset;
                e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            }
        }
    }

    // ───────────────────────── 전역 단축키 ─────────────────────────
    class HotkeyWindow : NativeWindow, IDisposable
    {
        public event EventHandler Pressed;
        public bool Registered;

        public HotkeyWindow()
        {
            CreateHandle(new CreateParams());
            Registered = W.RegisterHotKey(Handle, 1, W.MOD_CONTROL | W.MOD_ALT | W.MOD_NOREPEAT, (uint)Keys.S);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == (int)W.WM_HOTKEY && Pressed != null) Pressed(this, EventArgs.Empty);
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Registered) W.UnregisterHotKey(Handle, 1);
            DestroyHandle();
        }
    }

    // ───────────────────────── 메인 컨트롤러 ─────────────────────────
    class AppMain : ApplicationContext
    {
        readonly Config cfg;
        SplitLayout layout;
        bool enabled;

        readonly NotifyIcon tray = new NotifyIcon();
        IntPtr trayIconHandle = IntPtr.Zero;
        readonly TaskBarForm[] bars = new TaskBarForm[2];
        DividerForm divider;
        readonly HotkeyWindow hotkey;
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer relayout = new System.Windows.Forms.Timer();

        readonly W.WinEventProc winEventProc;   // GC 방지를 위해 필드로 보관
        IntPtr hookShow = IntPtr.Zero, hookLoc = IntPtr.Zero;

        readonly Dictionary<IntPtr, List<DateTime>> adjustHistory = new Dictionary<IntPtr, List<DateTime>>();
        readonly Dictionary<string, long> firstSeen = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        long seenCounter = 0;

        // 작업표시줄에서 실행한 앱의 새 창을 해당 영역으로 옮기기 위한 대기 목록
        class PendingLaunch { public string Exe; public int Region; public DateTime Expire; }
        readonly List<PendingLaunch> pending = new List<PendingLaunch>();
        class PendingMove { public IntPtr Hwnd; public int Region; public DateTime Due; }
        readonly List<PendingMove> pendingMoves = new List<PendingMove>();

        // 크로미엄 계열(엣지·크롬·Electron 앱)은 최대화 상태에서 외부 크기 변경을 거부한다.
        // 이런 창은 최대화를 풀고 영역에 딱 맞춘 '가짜 최대화'로 처리하고, 원래 복원 위치를 기억해 둔다.
        readonly Dictionary<IntPtr, RECT> fakeMax = new Dictionary<IntPtr, RECT>();   // hwnd → 원래 복원 위치(작업 영역 좌표)
        readonly Dictionary<IntPtr, int> fakeRegion = new Dictionary<IntPtr, int>();
        readonly HashSet<string> stubbornExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        class PendingVerify { public IntPtr Hwnd; public int Region; public DateTime Due; public RECT PreFrame; }
        readonly List<PendingVerify> verifies = new List<PendingVerify>();
        IntPtr correcting = IntPtr.Zero;   // PlaceFrameExact 로 보정 중인 창 (그동안 이벤트로 다시 옮기지 않음)
        readonly System.Windows.Forms.Timer verifyTimer = new System.Windows.Forms.Timer();

        // 창 끌기(이동) 상태: 다른 영역으로 넘어가면 미리보기를 띄우고, 놓으면 그 영역에 최대화
        IntPtr hookMove = IntPtr.Zero;
        IntPtr dragHwnd = IntPtr.Zero;
        int dragStartRegion = -1;
        int dragTarget = -1;
        bool dragIsResize;
        DateTime dragStartTime;
        Size dragLastSize;
        HighlightForm highlight;
        readonly System.Windows.Forms.Timer dragTimer = new System.Windows.Forms.Timer();

        public AppMain()
        {
            cfg = Config.Load();
            winEventProc = OnWinEvent;

            tray.Visible = true;
            tray.DoubleClick += delegate { Toggle(); };
            tray.ContextMenuStrip = new ContextMenuStrip();
            tray.ContextMenuStrip.Opening += delegate { BuildTrayMenu(); };

            hotkey = new HotkeyWindow();
            hotkey.Pressed += delegate { Toggle(); };

            tick.Interval = 400;
            tick.Tick += delegate { SafeRun(OnTick); };
            dragTimer.Interval = 30;
            dragTimer.Tick += delegate { SafeRun(OnDragTick); };
            verifyTimer.Interval = 120;
            verifyTimer.Tick += delegate { SafeRun(ProcessVerifies); };
            relayout.Interval = 1200;
            relayout.Tick += delegate { relayout.Stop(); SafeRun(Relayout); };
            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            Application.ApplicationExit += delegate { Shutdown(); };

            MigrateLegacyAutoStart();
            if (cfg.Enabled) Enable(true); else UpdateTray();
            if (!hotkey.Registered)
                tray.ShowBalloonTip(3000, "모니터 나누기", "Ctrl+Alt+S 단축키를 등록하지 못했습니다. 트레이 아이콘으로 켜고 끄세요.", ToolTipIcon.Warning);
        }

        static void SafeRun(MethodInvoker a)
        {
            try { a(); } catch (Exception ex) { Config.Log(ex.ToString()); }
        }

        // 설정 폴더에 debug.flag 파일이 있으면 error.log 에 동작 기록을 남긴다
        static readonly bool Debug = File.Exists(Path.Combine(Config.Dir, "debug.flag"));

        public string RegionLabel(int i) { return layout == null ? "" : layout.RegionName(i); }

        // ── 켜기 / 끄기 ──
        void Toggle()
        {
            if (enabled) Disable(true); else Enable(true);
        }

        void Enable(bool notify)
        {
            layout = SplitLayout.Compute(cfg.Monitor, cfg.OwnTaskbar);
            if (layout == null) return;
            if (Debug) Config.Log("enable " + layout.Monitor.Device + " work=" + layout.Work + " r0=" + layout.RegionWork[0] + " r1=" + layout.RegionWork[1]);
            enabled = true;
            cfg.Enabled = true; cfg.Save();

            if (hookLoc == IntPtr.Zero)
                hookLoc = W.SetWinEventHook(W.EVENT_OBJECT_LOCATIONCHANGE, W.EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, winEventProc, 0, 0, W.WINEVENT_OUTOFCONTEXT | W.WINEVENT_SKIPOWNPROCESS);
            if (hookShow == IntPtr.Zero)
                hookShow = W.SetWinEventHook(W.EVENT_OBJECT_SHOW, W.EVENT_OBJECT_SHOW, IntPtr.Zero, winEventProc, 0, 0, W.WINEVENT_OUTOFCONTEXT | W.WINEVENT_SKIPOWNPROCESS);
            if (hookMove == IntPtr.Zero)
                hookMove = W.SetWinEventHook(W.EVENT_SYSTEM_MOVESIZESTART, W.EVENT_SYSTEM_MOVESIZEEND, IntPtr.Zero, winEventProc, 0, 0, W.WINEVENT_OUTOFCONTEXT | W.WINEVENT_SKIPOWNPROCESS);

            ApplyBars();
            // 이미 최대화돼 있는 창들도 영역에 맞춘다
            foreach (IntPtr h in TopWindows())
                if (W.IsZoomed(h) && Win.IsManageable(h) && OnTarget(h)) AdjustMaximized(h, -1);

            tick.Start();
            UpdateTray();
            if (notify)
                tray.ShowBalloonTip(1500, "모니터 나누기 켜짐", layout.Monitor.Device + " 를 " + (layout.Stacked ? "위/아래" : "좌/우") + "로 나눴습니다. (Ctrl+Alt+S)", ToolTipIcon.Info);
        }

        void Disable(bool notify)
        {
            enabled = false;
            cfg.Enabled = false; cfg.Save();
            tick.Stop();
            UnhookAll();
            RestoreAll();
            HideOverlays();
            pending.Clear(); pendingMoves.Clear();
            UpdateTray();
            if (notify) tray.ShowBalloonTip(1500, "모니터 나누기 꺼짐", "원래 모니터 하나로 돌아갔습니다.", ToolTipIcon.Info);
        }

        void UnhookAll()
        {
            if (hookLoc != IntPtr.Zero) { W.UnhookWinEvent(hookLoc); hookLoc = IntPtr.Zero; }
            if (hookShow != IntPtr.Zero) { W.UnhookWinEvent(hookShow); hookShow = IntPtr.Zero; }
            if (hookMove != IntPtr.Zero) { W.UnhookWinEvent(hookMove); hookMove = IntPtr.Zero; }
            EndDrag();
        }

        void HideOverlays()
        {
            for (int i = 0; i < 2; i++) if (bars[i] != null) bars[i].Hide();
            if (divider != null) divider.Hide();
        }

        void ApplyBars()
        {
            for (int i = 0; i < 2; i++)
            {
                if (layout.HasOwnBar[i])
                {
                    if (bars[i] == null || bars[i].IsDisposed) bars[i] = new TaskBarForm(this, i);
                    bars[i].Place(layout.BarRect[i], layout.Scale);
                }
                else if (bars[i] != null) bars[i].Hide();
            }
            if (divider == null || divider.IsDisposed) divider = new DividerForm();
            divider.Place(layout.Divider);
        }

        void OnDisplayChanged(object sender, EventArgs e)
        {
            relayout.Stop();
            relayout.Start();
        }

        void Relayout()
        {
            if (!enabled) return;
            SplitLayout old = layout;
            SplitLayout next = SplitLayout.Compute(cfg.Monitor, cfg.OwnTaskbar);
            if (next == null) return;

            // 이전 배치의 영역에 맞춰져 있던 창(진짜·가짜 최대화)은 같은 영역의 새 크기로 옮긴다
            List<KeyValuePair<IntPtr, int>> moves = new List<KeyValuePair<IntPtr, int>>();
            if (old != null && old.Monitor.Device == next.Monitor.Device)
            {
                foreach (IntPtr h in TopWindows())
                {
                    if (!Win.IsManageable(h) || W.IsIconic(h) || !OnTarget(h)) continue;
                    if (!W.IsZoomed(h) && !fakeRegion.ContainsKey(h)) continue;
                    int i = MatchedRegion(Win.Frame(h));
                    if (i >= 0) moves.Add(new KeyValuePair<IntPtr, int>(h, i));
                }
            }

            layout = next;
            ApplyBars();
            HashSet<IntPtr> moved = new HashSet<IntPtr>();
            foreach (KeyValuePair<IntPtr, int> m in moves)
            {
                PlaceFrameExact(m.Key, layout.RegionWork[m.Value]);
                if (fakeRegion.ContainsKey(m.Key)) fakeRegion[m.Key] = m.Value;
                moved.Add(m.Key);
            }
            foreach (IntPtr h in TopWindows())
                if (!moved.Contains(h) && W.IsZoomed(h) && Win.IsManageable(h) && OnTarget(h)) AdjustMaximized(h, -1);
        }

        void Shutdown()
        {
            SafeRun(delegate
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
                tick.Stop();
                UnhookAll();
                // 종료할 때는 설정(enabled)은 그대로 두고 창만 원래대로 돌린다
                if (enabled) RestoreAll();
                hotkey.Dispose();
                tray.Visible = false;
                tray.Dispose();
            });
        }

        // ── 창 목록 ──
        static List<IntPtr> TopWindows()
        {
            List<IntPtr> list = new List<IntPtr>();
            W.EnumWindows(delegate(IntPtr h, IntPtr l) { list.Add(h); return true; }, IntPtr.Zero);
            return list;
        }

        bool OnTarget(IntPtr h)
        {
            return layout != null && W.MonitorFromWindow(h, W.MONITOR_DEFAULTTONEAREST) == layout.Monitor.Handle;
        }

        // 창이 속한 영역 (-1: 대상 모니터 밖)
        int RegionOfWindow(IntPtr h)
        {
            RECT r = (W.IsIconic(h) || W.IsZoomed(h)) ? Win.NormalRect(h, layout.WorkspaceOffset) : Win.Rect(h);
            if (W.IsZoomed(h) && !W.IsIconic(h))
            {
                // 이미 영역에 맞춰진 최대화 창은 현재 위치가 정답
                int rc = MatchedRegion(Win.Frame(h));
                if (rc >= 0) return rc;
            }
            return layout.RegionAt(r.CX, r.CY);
        }

        // 최대화할 영역 결정: 복원 위치 중심 → 마우스 위치 → 가까운 쪽
        int TargetRegionForMaximize(IntPtr h)
        {
            RECT n = Win.NormalRect(h, layout.WorkspaceOffset);
            int r = layout.RegionAt(n.CX, n.CY);
            if (r >= 0) return r;
            POINT p;
            W.GetCursorPos(out p);
            r = layout.RegionAt(p.X, p.Y);
            if (r >= 0) return r;
            if (layout.Stacked) return n.CY < layout.Regions[0].Bottom ? 0 : 1;
            return n.CX < layout.Regions[0].Right ? 0 : 1;
        }

        static bool Near(RECT a, RECT b)
        {
            return Math.Abs(a.Left - b.Left) <= 2 && Math.Abs(a.Top - b.Top) <= 2 && Math.Abs(a.Right - b.Right) <= 2 && Math.Abs(a.Bottom - b.Bottom) <= 2;
        }

        // 보이는 테두리가 이미 어떤 영역에 딱 맞는지 (-1: 아님)
        int MatchedRegion(RECT frame)
        {
            for (int i = 0; i < 2; i++) if (Near(frame, layout.RegionWork[i])) return i;
            return -1;
        }

        // 보이는 테두리가 area 에 오도록 창 위치를 정한다 (투명 테두리 두께는 그대로 유지)
        static void PlaceFrame(IntPtr h, RECT area)
        {
            RECT cur = Win.Rect(h), f = Win.Frame(h);
            int dl = f.Left - cur.Left, dt = f.Top - cur.Top, dr = cur.Right - f.Right, db = cur.Bottom - f.Bottom;
            W.SetWindowPos(h, IntPtr.Zero, area.Left - dl, area.Top - dt, area.Width + dl + dr, area.Height + dt + db,
                W.SWP_NOZORDER | W.SWP_NOACTIVATE | W.SWP_NOOWNERZORDER | W.SWP_ASYNCWINDOWPOS);
        }

        // PlaceFrame 의 동기 버전. 결과를 재서 어긋나면 고쳐 가며 다시 놓는다.
        // 시스템 DPI 인식(또는 DPI 미인식) 앱은 창의 투명 테두리가 배율이 다른 옆 모니터에 걸치면
        // Windows가 좌표를 모서리마다 다른 배율로 환산해 크기·위치가 틀어진다(Notepad++ 등).
        // 변환 결과가 거의 선형이므로 가장자리마다 할선법으로 몇 번 보정하면 맞춰진다.
        static bool PlaceFrameExact(IntPtr h, RECT area)
        {
            RECT cur = Win.Rect(h), f = Win.Frame(h);
            int dl = f.Left - cur.Left, dt = f.Top - cur.Top, dr = cur.Right - f.Right, db = cur.Bottom - f.Bottom;
            int[] want = { area.Left - dl, area.Top - dt, area.Right + dr, area.Bottom + db };
            const uint flags = W.SWP_NOZORDER | W.SWP_NOACTIVATE | W.SWP_NOOWNERZORDER;
            if (W.IsHungAppWindow(h)) return false;
            // 1차: DPI 가상화되는 앱이면 그 앱의 논리 좌표로 직접 놓는다 (Windows의 환산을 거치지 않음)
            if (PlaceLogical(h, area, want, flags)) return true;
            int[] req = (int[])want.Clone();
            int[] prevReq = null, prevAct = null;
            for (int k = 0; k < 6; k++)
            {
                if (W.IsHungAppWindow(h)) return false;
                W.SetWindowPos(h, IntPtr.Zero, req[0], req[1], req[2] - req[0], req[3] - req[1], flags);
                if (Near(Win.Frame(h), area)) return true;
                RECT a = Win.Rect(h);
                int[] act = { a.Left, a.Top, a.Right, a.Bottom };
                int[] next = new int[4];
                for (int e = 0; e < 4; e++)
                {
                    double slope = 1;
                    if (prevReq != null && Math.Abs(req[e] - prevReq[e]) >= 3)
                    {
                        double s = (double)(act[e] - prevAct[e]) / (req[e] - prevReq[e]);
                        if (s > 0.3 && s < 3) slope = s;
                    }
                    next[e] = req[e] + (int)Math.Round((want[e] - act[e]) / slope);
                }
                prevReq = req; prevAct = act; req = next;
            }
            return Near(Win.Frame(h), area);
        }

        // 시스템 DPI 인식·DPI 미인식 창은 Windows가 좌표를 가상화한다(그 앱은 논리 좌표로 본다).
        // 우리 스레드를 그 창과 같은 DPI 인식 모드로 바꾸고 논리 좌표로 놓으면, 모서리마다 다르게 환산되는 문제를 피한다.
        // 논리↔물리 변환은 모니터 배치에 따라 달라 계산으로 추정하지 않고, 같은 창의 사각형을 두 모드로 읽어 실측한다.
        static bool IsDpiVirtualized(IntPtr h)
        {
            IntPtr ctx = W.GetWindowDpiAwarenessContext(h);
            return ctx != IntPtr.Zero && W.GetAwarenessFromDpiAwarenessContext(ctx) != 2;
        }

        static bool PlaceLogical(IntPtr h, RECT area, int[] want, uint flags)
        {
            IntPtr ctx = W.GetWindowDpiAwarenessContext(h);
            if (ctx == IntPtr.Zero || W.GetAwarenessFromDpiAwarenessContext(ctx) == 2) return false;   // 모니터별 인식 앱은 필요 없음
            // 배율이 같아도 필요하다: 창 모서리가 배율이 다른 옆 모니터에 걸치면 그 모서리만 다르게 환산되기 때문
            int[] req = null;
            double[] slope = new double[4];   // 논리 좌표 1 변화당 물리 좌표 변화 (가장자리별)
            int[] prevReq = null, prevAct = null;
            for (int k = 0; k < 4; k++)
            {
                if (W.IsHungAppWindow(h)) return false;
                RECT P = Win.Rect(h), L = LogicalRect(h, ctx);
                if (req == null)
                {
                    // 현재 창의 물리·논리 사각형으로 축마다 1차 변환식(논리 = a·물리 + b)을 구한다
                    double ax = P.Width > 0 ? (double)L.Width / P.Width : 1, ay = P.Height > 0 ? (double)L.Height / P.Height : 1;
                    if (ax <= 0.2 || ax >= 5) ax = 1;
                    if (ay <= 0.2 || ay >= 5) ay = 1;
                    double bx = L.Left - ax * P.Left, by = L.Top - ay * P.Top;
                    req = new int[] {
                        (int)Math.Round(ax * want[0] + bx), (int)Math.Round(ay * want[1] + by),
                        (int)Math.Round(ax * want[2] + bx), (int)Math.Round(ay * want[3] + by) };
                    slope[0] = slope[2] = 1 / ax; slope[1] = slope[3] = 1 / ay;
                    if (Debug) Config.Log("logical map " + h.ToInt64() + " phys=" + P + " logical=" + L + " a=(" + ax + "," + ay + ")");
                }
                IntPtr old = W.SetThreadDpiAwarenessContext(ctx);
                try { W.SetWindowPos(h, IntPtr.Zero, req[0], req[1], req[2] - req[0], req[3] - req[1], flags); }
                finally { W.SetThreadDpiAwarenessContext(old); }
                RECT f = Win.Frame(h);
                if (Debug) Config.Log("logical place #" + k + " " + h.ToInt64() + " req=(" + req[0] + "," + req[1] + ")-(" + req[2] + "," + req[3] + ") → frame=" + f + " area=" + area);
                if (Near(f, area)) return true;
                // 어긋났으면 가장자리마다 할선법으로 논리 좌표를 보정한다
                RECT a = Win.Rect(h);
                int[] act = { a.Left, a.Top, a.Right, a.Bottom };
                int[] next = new int[4];
                for (int e = 0; e < 4; e++)
                {
                    if (prevReq != null && Math.Abs(req[e] - prevReq[e]) >= 3)
                    {
                        double s = (double)(act[e] - prevAct[e]) / (req[e] - prevReq[e]);
                        if (s > 0.2 && s < 5) slope[e] = s;
                    }
                    next[e] = req[e] + (int)Math.Round((want[e] - act[e]) / slope[e]);
                }
                prevReq = req; prevAct = act; req = next;
            }
            return Near(Win.Frame(h), area);
        }

        // 창 자신의 DPI 인식 모드로 읽은 창 사각형 (그 앱이 보는 논리 좌표)
        static RECT LogicalRect(IntPtr h, IntPtr ctx)
        {
            IntPtr old = W.SetThreadDpiAwarenessContext(ctx);
            try { return Win.Rect(h); }
            finally { W.SetThreadDpiAwarenessContext(old); }
        }

        bool Throttle(IntPtr h)
        {
            List<DateTime> hist;
            if (!adjustHistory.TryGetValue(h, out hist)) { hist = new List<DateTime>(); adjustHistory[h] = hist; }
            DateTime now = DateTime.Now;
            hist.RemoveAll(delegate(DateTime t) { return (now - t).TotalSeconds > 3; });
            if (hist.Count >= 6) return false;   // 앱이 계속 되돌리면 포기 (무한 반복 방지)
            hist.Add(now);
            if (adjustHistory.Count > 500) adjustHistory.Clear();
            return true;
        }

        // 모니터 전체로 최대화된 창을 영역 크기로 줄인다 (최대화 상태는 유지)
        bool AdjustMaximized(IntPtr h, int forceRegion)
        {
            RECT f = Win.Frame(h);
            if (MatchedRegion(f) >= 0) return false;      // 이미 영역에 맞춰져 있음
            // 방금 옮긴 창은 확인(ProcessVerifies)이 끝날 때까지 다시 옮기지 않는다 (보정과 충돌 방지)
            if (h == correcting) return false;
            foreach (PendingVerify pv in verifies) if (pv.Hwnd == h) return false;
            // 가짜 최대화 상태에서 사용자가 다시 최대화를 누름 → 원래 크기로 복원 (최대화/복원 토글)
            if (fakeMax.ContainsKey(h)) { RestoreFromFake(h); return true; }
            int r = forceRegion >= 0 ? forceRegion : TargetRegionForMaximize(h);
            if (!Throttle(h)) return false;
            string exe = Win.ExePath(h);
            if (exe != null && stubbornExes.Contains(exe))
            {
                FakeMaximize(h, r);
                return true;
            }
            if (Debug) Config.Log("adjust " + h.ToInt64() + " frame=" + f + " region=" + r + " target=" + layout.RegionWork[r]);
            // DPI 가상화 앱은 처음부터 논리 좌표로 정확히 놓는다
            if (IsDpiVirtualized(h))
            {
                correcting = h;
                bool ok;
                try { ok = PlaceFrameExact(h, layout.RegionWork[r]); }
                finally { correcting = IntPtr.Zero; }
                if (ok) return true;
            }
            PlaceFrame(h, layout.RegionWork[r]);
            // 적용됐는지 잠시 뒤 확인 → 거부하는 앱이면 가짜 최대화로 전환
            PendingVerify v = new PendingVerify();
            v.Hwnd = h; v.Region = r; v.Due = DateTime.Now.AddMilliseconds(250); v.PreFrame = f;
            verifies.Add(v);
            verifyTimer.Start();
            return true;
        }

        void ProcessVerifies()
        {
            DateTime now = DateTime.Now;
            for (int i = verifies.Count - 1; i >= 0; i--)
            {
                PendingVerify v = verifies[i];
                if (v.Due > now) continue;
                verifies.RemoveAt(i);
                if (!enabled || !W.IsWindow(v.Hwnd) || !W.IsZoomed(v.Hwnd) || W.IsIconic(v.Hwnd)) continue;
                RECT now2 = Win.Frame(v.Hwnd);
                if (MatchedRegion(now2) >= 0) continue;   // 정상 적용됨
                // 움직이긴 했는데 엉뚱한 곳에 놓였으면(DPI 환산 어긋남) 보정해서 다시 놓는다
                if (!Near(now2, v.PreFrame))
                {
                    correcting = v.Hwnd;
                    bool ok;
                    try { ok = PlaceFrameExact(v.Hwnd, layout.RegionWork[v.Region]); }
                    finally { correcting = IntPtr.Zero; }
                    if (Debug) Config.Log("correct " + v.Hwnd.ToInt64() + " ok=" + ok + " frame=" + Win.Frame(v.Hwnd));
                    if (ok) continue;
                }
                string exe = Win.ExePath(v.Hwnd);
                if (exe != null) stubbornExes.Add(exe);
                if (Debug) Config.Log("stubborn " + exe + " → 가짜 최대화");
                FakeMaximize(v.Hwnd, v.Region);
            }
            if (verifies.Count == 0) verifyTimer.Stop();
        }

        static RECT ToWorkspace(RECT r, POINT off)
        {
            return new RECT(r.Left - off.X, r.Top - off.Y, r.Right - off.X, r.Bottom - off.Y);
        }

        // 최대화를 풀고 창을 영역에 딱 맞춘다. 원래 복원 위치는 기억해 둔다.
        void FakeMaximize(IntPtr h, int region)
        {
            WINDOWPLACEMENT wp = new WINDOWPLACEMENT();
            wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
            if (!W.GetWindowPlacement(h, ref wp)) return;
            RECT original = wp.rcNormalPosition;
            RECT area = layout.RegionWork[region];
            wp.flags = 0;
            wp.showCmd = 1; // SW_SHOWNORMAL (이미 앞에 있는 창이므로 활성화돼도 무방)
            wp.ptMaxPosition.X = -1; wp.ptMaxPosition.Y = -1;
            wp.ptMinPosition.X = -1; wp.ptMinPosition.Y = -1;
            wp.rcNormalPosition = ToWorkspace(area, layout.WorkspaceOffset);
            W.SetWindowPlacement(h, ref wp);
            // 복원 상태의 투명 테두리 두께를 다시 재서 보이는 테두리를 정확히 맞춘다 (DPI 환산 어긋남도 보정)
            PlaceFrameExact(h, area);
            fakeMax[h] = original;
            fakeRegion[h] = region;
            if (Debug) Config.Log("fake max " + h.ToInt64() + " region=" + region + " original=" + original + " now=" + Win.Rect(h));
        }

        // 가짜 최대화를 풀고 원래 복원 위치로 되돌린다
        void RestoreFromFake(IntPtr h)
        {
            RECT original;
            if (!fakeMax.TryGetValue(h, out original)) return;
            fakeMax.Remove(h);
            fakeRegion.Remove(h);
            WINDOWPLACEMENT wp = new WINDOWPLACEMENT();
            wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
            if (!W.GetWindowPlacement(h, ref wp)) return;
            wp.flags = 0;
            wp.showCmd = 1;
            wp.ptMaxPosition.X = -1; wp.ptMaxPosition.Y = -1;
            wp.ptMinPosition.X = -1; wp.ptMinPosition.Y = -1;
            wp.rcNormalPosition = original;
            W.SetWindowPlacement(h, ref wp);
            if (Debug) Config.Log("fake restore " + h.ToInt64() + " → " + Win.Rect(h));
        }

        // 사용자가 가짜 최대화 창을 직접 옮기거나 크기를 바꾸면 더 이상 최대화로 취급하지 않는다
        void CheckFakeMoved(IntPtr h)
        {
            int region;
            if (!fakeRegion.TryGetValue(h, out region)) return;
            if (!W.IsWindow(h)) { fakeMax.Remove(h); fakeRegion.Remove(h); return; }
            if (W.IsIconic(h) || W.IsZoomed(h)) return;
            if (!Near(Win.Frame(h), layout.RegionWork[region])) { fakeMax.Remove(h); fakeRegion.Remove(h); }
        }

        // 분할을 끌 때: 영역 크기로 최대화된 창을 모니터 전체 최대화로 되돌린다
        void RestoreFullMaximize(IntPtr h)
        {
            if (MatchedRegion(Win.Frame(h)) < 0) return;
            bool ok = PlaceFrameExact(h, layout.Work);
            if (Debug) Config.Log("full max " + h.ToInt64() + " ok=" + ok + " frame=" + Win.Frame(h) + " work=" + layout.Work);
        }

        // 분할을 끌 때: 대상 모니터의 모든 창에 대해 원래대로 되돌린다
        void RestoreAll()
        {
            if (layout == null) return;
            // 가짜 최대화 창: 원래 복원 위치를 되돌려 놓고 진짜(전체) 최대화로 바꾼다
            IntPtr fg = W.GetForegroundWindow();
            foreach (KeyValuePair<IntPtr, RECT> kv in new List<KeyValuePair<IntPtr, RECT>>(fakeMax))
            {
                IntPtr h = kv.Key;
                int region;
                if (!W.IsWindow(h) || !fakeRegion.TryGetValue(h, out region)) continue;
                if (W.IsIconic(h) || !Near(Win.Frame(h), layout.RegionWork[region])) continue;
                WINDOWPLACEMENT wp = new WINDOWPLACEMENT();
                wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
                if (!W.GetWindowPlacement(h, ref wp)) continue;
                wp.flags = 0;
                wp.showCmd = 3; // SW_SHOWMAXIMIZED
                wp.ptMaxPosition.X = -1; wp.ptMaxPosition.Y = -1;
                wp.rcNormalPosition = kv.Value;
                W.SetWindowPlacement(h, ref wp);
            }
            fakeMax.Clear(); fakeRegion.Clear();
            if (fg != IntPtr.Zero && W.IsWindow(fg)) W.SetForegroundWindow(fg);

            foreach (IntPtr h in TopWindows())
            {
                if (!Win.IsManageable(h) && !W.IsIconic(h)) continue;
                if (!OnTarget(h) || Win.IsOwn(h)) continue;
                try
                {
                    if (W.IsZoomed(h) && !W.IsIconic(h)) RestoreFullMaximize(h);
                    else Win.ResetMaxPosition(h);
                }
                catch (Exception ex) { Config.Log(ex.ToString()); }
            }
        }

        // 창을 특정 영역으로 옮긴다 (작업표시줄에서 실행한 앱용)
        void MoveToRegion(IntPtr h, int region)
        {
            if (!W.IsWindow(h)) return;
            bool wasMax = W.IsZoomed(h);
            if (wasMax)
            {
                RECT now = Win.Rect(h);
                if (layout.RegionAt(now.CX, now.CY) == region && OnTarget(h)) return;
                W.ShowWindow(h, W.SW_RESTORE);
            }
            else
            {
                RECT now = Win.Rect(h);
                if (OnTarget(h) && layout.RegionAt(now.CX, now.CY) == region) return;
            }
            RECT cur = Win.Rect(h);
            RECT a = layout.RegionWork[region];
            int w = Math.Min(cur.Width, a.Width), hh = Math.Min(cur.Height, a.Height);
            W.SetWindowPos(h, IntPtr.Zero, a.Left + (a.Width - w) / 2, a.Top + (a.Height - hh) / 2, w, hh, W.SWP_NOZORDER | W.SWP_NOACTIVATE);
            if (wasMax) W.ShowWindow(h, W.SW_MAXIMIZE);   // 이후 이벤트 훅이 영역 최대화로 맞춘다
        }

        // ── 이벤트 훅 ──
        void OnWinEvent(IntPtr hook, uint ev, IntPtr h, int idObject, int idChild, uint thread, uint time)
        {
            if (idObject != 0 || idChild != 0 || h == IntPtr.Zero || !enabled || layout == null) return;
            try
            {
                if (ev == W.EVENT_SYSTEM_MOVESIZESTART) { BeginDrag(h); return; }
                if (ev == W.EVENT_SYSTEM_MOVESIZEEND) { FinishDrag(h); return; }
                if (W.GetAncestor(h, W.GA_ROOT) != h) return;
                if (Debug && W.IsZoomed(h) && OnTarget(h)) Config.Log("event " + ev.ToString("X") + " " + h.ToInt64() + " rect=" + Win.Rect(h));
                if (ev == W.EVENT_OBJECT_SHOW && pending.Count > 0) CheckPendingLaunch(h);
                if (W.IsZoomed(h) && !W.IsIconic(h) && OnTarget(h) && Win.IsManageable(h))
                    AdjustMaximized(h, -1);
                else if (fakeRegion.Count > 0 && ev == W.EVENT_OBJECT_LOCATIONCHANGE)
                    CheckFakeMoved(h);
            }
            catch (Exception ex) { Config.Log(ex.ToString()); }
        }

        // ── 끌어서 다른 영역으로 옮기기 (스냅) ──
        void BeginDrag(IntPtr h)
        {
            EndDrag();
            if (!cfg.SnapOnCross || !Win.IsManageable(h)) return;
            POINT p;
            W.GetCursorPos(out p);
            dragHwnd = h;
            dragStartRegion = layout.RegionAt(p.X, p.Y);   // 대상 모니터 밖에서 시작하면 -1
            dragTarget = -1;
            dragStartTime = DateTime.Now;
            RECT r = Win.Rect(h);
            dragLastSize = new Size(r.Width, r.Height);
            // 테두리를 잡고 크기를 바꾸는 중이면 스냅하지 않는다
            IntPtr res;
            IntPtr lp = new IntPtr(((p.Y & 0xFFFF) << 16) | (p.X & 0xFFFF));
            W.SendMessageTimeout(h, W.WM_NCHITTEST, IntPtr.Zero, lp, 2, 50, out res);
            int ht = res.ToInt32();
            dragIsResize = ht >= 10 && ht <= 17;
            dragUnknownHit = ht == 0;
            dragTimer.Start();
        }

        bool dragUnknownHit;

        void OnDragTick()
        {
            if (dragHwnd == IntPtr.Zero || !enabled || layout == null || !W.IsWindow(dragHwnd)) { EndDrag(); return; }
            RECT r = Win.Rect(dragHwnd);
            Size sz = new Size(r.Width, r.Height);
            // 판정이 불확실하면 크기 변화로 크기 조절 여부를 추정 (최대화 창 끌기 직후의 복원은 제외)
            if (dragUnknownHit && (DateTime.Now - dragStartTime).TotalMilliseconds > 300 && sz != dragLastSize) dragIsResize = true;
            dragLastSize = sz;

            int target = -1;
            bool shift = (W.GetAsyncKeyState(0x10) & 0x8000) != 0;
            if (!dragIsResize && !shift)
            {
                POINT p;
                W.GetCursorPos(out p);
                int rg = layout.RegionAt(p.X, p.Y);
                if (rg >= 0 && rg != dragStartRegion) target = rg;
            }
            if (target == dragTarget) return;
            dragTarget = target;
            if (target >= 0)
            {
                if (highlight == null || highlight.IsDisposed) highlight = new HighlightForm();
                highlight.ShowAt(layout.RegionWork[target], dragHwnd, layout.Scale);
            }
            else if (highlight != null) highlight.Hide();
        }

        void EndDrag()
        {
            dragTimer.Stop();
            dragHwnd = IntPtr.Zero;
            dragTarget = -1;
            if (highlight != null && !highlight.IsDisposed) highlight.Hide();
        }

        void FinishDrag(IntPtr h)
        {
            if (h != dragHwnd) { EndDrag(); return; }
            OnDragTick();   // 놓는 순간의 위치로 한 번 더 판정
            int target = dragTarget;
            EndDrag();
            if (target < 0) return;
            // 이동 루프가 완전히 끝난 뒤 적용
            System.Windows.Forms.Timer once = new System.Windows.Forms.Timer();
            once.Interval = 60;
            once.Tick += delegate { once.Stop(); once.Dispose(); SafeRun(delegate { SnapToRegion(h, target); }); };
            once.Start();
        }

        // 창을 영역에 최대화한다. 복원 크기는 영역 정중앙의 RestoreRatio 크기로 정해 둔다.
        void SnapToRegion(IntPtr h, int region)
        {
            if (!enabled || !W.IsWindow(h)) return;
            RECT a = layout.RegionWork[region];
            int w = (int)(a.Width * cfg.RestoreRatio), hh = (int)(a.Height * cfg.RestoreRatio);
            RECT half = new RECT(a.Left + (a.Width - w) / 2, a.Top + (a.Height - hh) / 2, 0, 0);
            half.Right = half.Left + w; half.Bottom = half.Top + hh;

            fakeMax.Remove(h); fakeRegion.Remove(h);
            WINDOWPLACEMENT wp = new WINDOWPLACEMENT();
            wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
            if (!W.GetWindowPlacement(h, ref wp)) return;
            wp.flags = 0;
            wp.ptMaxPosition.X = -1; wp.ptMaxPosition.Y = -1;
            wp.ptMinPosition.X = -1; wp.ptMinPosition.Y = -1;
            wp.rcNormalPosition = ToWorkspace(half, layout.WorkspaceOffset);
            string exe = Win.ExePath(h);
            if (Debug) Config.Log("snap " + h.ToInt64() + " region=" + region + " restore=" + half);
            if (exe != null && stubbornExes.Contains(exe))
            {
                wp.showCmd = 1;
                W.SetWindowPlacement(h, ref wp);
                FakeMaximize(h, region);      // 원래 복원 위치 = 정중앙 절반 크기
            }
            else
            {
                wp.showCmd = 3;               // 최대화 → 이벤트 훅이 복원 위치 중심(=대상 영역)에 맞춘다
                W.SetWindowPlacement(h, ref wp);
            }
        }

        void CheckPendingLaunch(IntPtr h)
        {
            DateTime now = DateTime.Now;
            pending.RemoveAll(delegate(PendingLaunch p) { return p.Expire < now; });
            if (pending.Count == 0 || !Win.IsTaskWindow(h)) return;
            string exe = Win.ExePath(h);
            if (exe == null) return;
            for (int i = 0; i < pending.Count; i++)
            {
                if (!string.Equals(pending[i].Exe, exe, StringComparison.OrdinalIgnoreCase)) continue;
                PendingMove m = new PendingMove();
                m.Hwnd = h; m.Region = pending[i].Region; m.Due = now.AddMilliseconds(250);
                pendingMoves.Add(m);
                pending.RemoveAt(i);
                return;
            }
        }

        // ── 주기 작업: 작업표시줄 갱신, 전체화면 감지 ──
        void OnTick()
        {
            if (!enabled || layout == null) return;

            DateTime now = DateTime.Now;
            for (int i = pendingMoves.Count - 1; i >= 0; i--)
            {
                if (pendingMoves[i].Due > now) continue;
                PendingMove m = pendingMoves[i];
                pendingMoves.RemoveAt(i);
                MoveToRegion(m.Hwnd, m.Region);
            }

            IntPtr fg = W.GetForegroundWindow();
            bool fullscreen = IsFullscreen(fg);
            if (fullscreen)
            {
                HideOverlays();
                return;
            }
            if (divider != null && !divider.Visible) ApplyBars();

            // 영역별 창 모으기
            List<IntPtr>[] perRegion = { new List<IntPtr>(), new List<IntPtr>() };
            foreach (IntPtr h in TopWindows())
            {
                if (!Win.IsTaskWindow(h) || !OnTarget(h)) continue;
                int r = RegionOfWindow(h);
                if (r >= 0) perRegion[r].Add(h);
            }

            for (int i = 0; i < 2; i++)
            {
                if (bars[i] == null || !layout.HasOwnBar[i]) continue;
                bars[i].SetItems(BuildItems(perRegion[i]), fg);
            }

            // 다른 최상위 창에 가려지지 않게 주기적으로 맨 위 유지
            if (now.Second % 3 == 0)
            {
                for (int i = 0; i < 2; i++) if (bars[i] != null && bars[i].Visible) bars[i].ReassertTopmost();
                if (divider != null && divider.Visible) divider.ReassertTopmost();
            }
        }

        bool IsFullscreen(IntPtr fg)
        {
            if (fg == IntPtr.Zero || Win.IsOwn(fg) || !OnTarget(fg)) return false;
            string cls = Win.ClassOf(fg);
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return false;
            RECT r = Win.Rect(fg);
            return r.Left <= layout.Mon.Left && r.Top <= layout.Mon.Top && r.Right >= layout.Mon.Right && r.Bottom >= layout.Mon.Bottom
                   && !W.IsZoomed(fg);
        }

        List<AppItem> BuildItems(List<IntPtr> windows)
        {
            Dictionary<string, AppItem> map = new Dictionary<string, AppItem>(StringComparer.OrdinalIgnoreCase);
            List<AppItem> pinnedItems = new List<AppItem>();
            foreach (string p in cfg.Pinned)
            {
                if (map.ContainsKey(p)) continue;
                AppItem it = new AppItem();
                it.Key = p; it.Exe = p; it.Pinned = true; it.Pinnable = true; it.Name = DisplayName(p);
                string target;
                if (cfg.LaunchTargets.TryGetValue(p, out target) && target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                    it.ShellPath = target;
                map[p] = it;
                pinnedItems.Add(it);
            }
            List<AppItem> running = new List<AppItem>();
            foreach (IntPtr h in windows)
            {
                string exe = Win.ExePath(h);
                bool frameHost = exe != null && exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
                string key = (exe == null || frameHost) ? "hwnd:" + h.ToInt64() : exe;
                AppItem it;
                if (!map.TryGetValue(key, out it))
                {
                    it = new AppItem();
                    it.Key = key;
                    it.Exe = frameHost ? null : exe;
                    it.Pinnable = exe != null && !frameHost;
                    it.Name = frameHost || exe == null ? Win.Title(h) : DisplayName(exe);
                    map[key] = it;
                    running.Add(it);
                    if (!firstSeen.ContainsKey(key)) firstSeen[key] = ++seenCounter;
                }
                if (it.ShellPath == null && exe != null && !frameHost && exe.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0)
                    it.ShellPath = PackagedShellPath(exe, h);
                it.Windows.Add(h);
            }
            // 실행 중 항목은 처음 본 순서로 고정 (포커스가 바뀌어도 순서가 흔들리지 않게)
            running.Sort(delegate(AppItem a, AppItem b) { return firstSeen[a.Key].CompareTo(firstSeen[b.Key]); });
            // 창 순서도 핸들 기준으로 고정
            foreach (AppItem it in map.Values) it.Windows.Sort(delegate(IntPtr a, IntPtr b) { return a.ToInt64().CompareTo(b.ToInt64()); });
            List<AppItem> all = new List<AppItem>(pinnedItems);
            all.AddRange(running);
            return all;
        }

        // 스토어 앱 exe → shell:AppsFolder\<AUMID> (실패해도 다시 묻지 않도록 null도 캐시)
        readonly Dictionary<string, string> aumidCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string PackagedShellPath(string exe, IntPtr h)
        {
            string path;
            if (aumidCache.TryGetValue(exe, out path)) return path;
            string aumid = Win.Aumid(h);
            path = string.IsNullOrEmpty(aumid) ? null : "shell:AppsFolder\\" + aumid;
            aumidCache[exe] = path;
            return path;
        }

        static readonly Dictionary<string, string> nameCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static string DisplayName(string exe)
        {
            string n;
            if (nameCache.TryGetValue(exe, out n)) return n;
            n = Path.GetFileNameWithoutExtension(exe);
            try
            {
                FileVersionInfo vi = FileVersionInfo.GetVersionInfo(exe);
                if (!string.IsNullOrEmpty(vi.FileDescription)) n = vi.FileDescription;
            }
            catch { }
            nameCache[exe] = n;
            return n;
        }

        // ── 작업표시줄 동작 ──
        public void ToggleWindow(IntPtr h)
        {
            if (W.GetForegroundWindow() == h && !W.IsIconic(h)) W.ShowWindowAsync(h, W.SW_MINIMIZE);
            else Win.Activate(h);
        }

        public void Launch(string exe, int region)
        {
            if (exe == null) return;
            try
            {
                string target;
                if (!cfg.LaunchTargets.TryGetValue(exe, out target)) target = exe;
                ProcessStartInfo psi = new ProcessStartInfo(target);
                psi.UseShellExecute = true;
                if (target == exe) psi.WorkingDirectory = Path.GetDirectoryName(exe);
                Process.Start(psi);
                PendingLaunch p = new PendingLaunch();
                p.Exe = exe; p.Region = region; p.Expire = DateTime.Now.AddSeconds(15);
                pending.Add(p);
            }
            catch (Exception ex)
            {
                tray.ShowBalloonTip(3000, "실행 실패", Path.GetFileName(exe) + ": " + ex.Message, ToolTipIcon.Error);
            }
        }

        public void TogglePin(string exe, IntPtr sampleWindow)
        {
            if (exe == null) return;
            if (cfg.IsPinned(exe))
            {
                cfg.Pinned.RemoveAll(delegate(string p) { return string.Equals(p, exe, StringComparison.OrdinalIgnoreCase); });
                cfg.LaunchTargets.Remove(exe);
            }
            else
            {
                cfg.Pinned.Add(exe);
                if (exe.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0 && sampleWindow != IntPtr.Zero)
                {
                    string aumid = Win.Aumid(sampleWindow);
                    if (!string.IsNullOrEmpty(aumid)) cfg.LaunchTargets[exe] = "shell:AppsFolder\\" + aumid;
                }
            }
            cfg.Save();
            OnTick();
        }

        // ── 트레이 ──
        void UpdateTray()
        {
            bool stacked = layout == null || layout.Stacked;
            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    Rectangle frame = stacked ? new Rectangle(7, 1, 18, 30) : new Rectangle(1, 6, 30, 20);
                    Color on1 = Color.FromArgb(76, 160, 255), on2 = Color.FromArgb(40, 110, 220), off = Color.FromArgb(150, 150, 150);
                    if (enabled)
                    {
                        Rectangle a, b;
                        if (stacked) { a = new Rectangle(frame.X, frame.Y, frame.Width, frame.Height / 2 - 1); b = new Rectangle(frame.X, frame.Y + frame.Height / 2 + 1, frame.Width, frame.Height / 2 - 1); }
                        else { a = new Rectangle(frame.X, frame.Y, frame.Width / 2 - 1, frame.Height); b = new Rectangle(frame.X + frame.Width / 2 + 1, frame.Y, frame.Width / 2 - 1, frame.Height); }
                        using (Brush br = new SolidBrush(on1)) g.FillRectangle(br, a);
                        using (Brush br = new SolidBrush(on2)) g.FillRectangle(br, b);
                    }
                    else
                    {
                        using (Pen p = new Pen(off, 2)) g.DrawRectangle(p, frame);
                    }
                }
                IntPtr hIcon = bmp.GetHicon();
                tray.Icon = Icon.FromHandle(hIcon);
                if (trayIconHandle != IntPtr.Zero) W.DestroyIcon(trayIconHandle);
                trayIconHandle = hIcon;
            }
            tray.Text = enabled ? "모니터 나누기: 켜짐 (Ctrl+Alt+S)" : "모니터 나누기: 꺼짐 (Ctrl+Alt+S)";
        }

        void BuildTrayMenu()
        {
            ContextMenuStrip cm = tray.ContextMenuStrip;
            cm.Items.Clear();
            cm.ShowItemToolTips = true;

            ToolStripMenuItem toggle = new ToolStripMenuItem(enabled ? "분할 끄기" : "분할 켜기");
            toggle.Font = new Font(toggle.Font, FontStyle.Bold);
            toggle.ShortcutKeyDisplayString = "Ctrl+Alt+S";
            toggle.Click += delegate { Toggle(); };
            cm.Items.Add(toggle);

            ToolStripMenuItem monMenu = new ToolStripMenuItem("대상 모니터");
            ToolStripMenuItem auto = new ToolStripMenuItem("자동 (가장 큰 모니터)");
            auto.Checked = string.IsNullOrEmpty(cfg.Monitor);
            auto.Click += delegate { SetMonitor(""); };
            monMenu.DropDownItems.Add(auto);
            foreach (MonitorDesc m in Monitors.All())
            {
                string dev = m.Device;
                ToolStripMenuItem mi = new ToolStripMenuItem(string.Format("{0}  {1}×{2}{3}", dev.Replace("\\\\.\\", ""), m.Bounds.Width, m.Bounds.Height, m.Primary ? "  (주 모니터)" : ""));
                mi.Checked = string.Equals(cfg.Monitor, dev, StringComparison.OrdinalIgnoreCase);
                mi.Click += delegate { SetMonitor(dev); };
                monMenu.DropDownItems.Add(mi);
            }
            cm.Items.Add(monMenu);

            ToolStripMenuItem snap = new ToolStripMenuItem("다른 영역으로 끌면 그 영역에 최대화 (Shift: 해제)");
            snap.Checked = cfg.SnapOnCross;
            snap.Click += delegate { cfg.SnapOnCross = !cfg.SnapOnCross; cfg.Save(); };
            cm.Items.Add(snap);

            ToolStripMenuItem bar = new ToolStripMenuItem("자체 작업표시줄 표시");
            bar.Checked = cfg.OwnTaskbar;
            bar.ToolTipText =
                "켜기: Windows 작업표시줄이 닿지 않는 영역에 자동으로 표시합니다.\n" +
                "  · 세로 모니터(작업표시줄 아래): 위쪽 영역에 표시\n" +
                "  · 가로 모니터: 두 영역 모두 Windows 작업표시줄을 같이 쓰므로 표시 안 함\n" +
                "  · 이 모니터에 Windows 작업표시줄이 없으면 표시 안 함\n" +
                "    (예: '모든 디스플레이에 작업 표시줄 표시'를 끈 보조 모니터, 작업표시줄 자동 숨김)\n" +
                "끄기: 조건이 맞아도 표시하지 않고, 그 영역도 화면 끝까지 최대화합니다.";
            bar.Click += delegate
            {
                cfg.OwnTaskbar = !cfg.OwnTaskbar;
                cfg.Save();
                Relayout();
            };
            cm.Items.Add(bar);

            ToolStripMenuItem autostart = new ToolStripMenuItem("Windows 시작 시 자동 실행");
            autostart.Checked = AutoStart;
            autostart.Click += delegate { AutoStart = !AutoStart; };
            cm.Items.Add(autostart);

            ToolStripMenuItem folder = new ToolStripMenuItem("설정 폴더 열기");
            folder.Click += delegate
            {
                Directory.CreateDirectory(Config.Dir);
                Process.Start("explorer.exe", "\"" + Config.Dir + "\"");
            };
            cm.Items.Add(folder);

            cm.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem exit = new ToolStripMenuItem("종료");
            exit.Click += delegate { ExitThread(); };
            cm.Items.Add(exit);
        }

        void SetMonitor(string dev)
        {
            bool was = enabled;
            if (was) Disable(false);
            cfg.Monitor = dev;
            cfg.Save();
            if (was) Enable(true);
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        // 이전 이름(MonitorSplit)으로 자동 실행이 등록돼 있으면 새 이름으로 바꿔 등록한다
        void MigrateLegacyAutoStart()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null || k.GetValue("MonitorSplit") == null) return;
                    k.DeleteValue("MonitorSplit", false);
                    k.SetValue("MonitorNanugi", "\"" + Application.ExecutablePath + "\"");
                }
            }
            catch (Exception ex) { Config.Log(ex.ToString()); }
        }
        bool AutoStart
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue("MonitorNanugi") != null;
            }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue("MonitorNanugi", "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue("MonitorNanugi", false);
                }
            }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool created;
            using (Mutex m = new Mutex(true, "Local\\MonitorNanugi_SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("모니터 나누기 프로그램이 이미 실행 중입니다. 트레이 아이콘을 확인하세요.", "모니터 나누기");
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Config.Log(e.Exception.ToString()); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Config.Log(e.ExceptionObject.ToString()); };
                Application.Run(new AppMain());
            }
        }
    }
}
