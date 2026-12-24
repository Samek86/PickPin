using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace PickPin
{
    internal static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_LAYERED = 0x00080000;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        public static readonly IntPtr HWND_TOP = IntPtr.Zero;

        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint SWP_HIDEWINDOW = 0x0080;

        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        public const int DWMWA_CLOAKED = 14;
        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;

        // DWM_WINDOW_CORNER_PREFERENCE
        public const int DWMWCP_DEFAULT = 0;
        public const int DWMWCP_DONOTROUND = 1;
        public const int DWMWCP_ROUND = 2;
        public const int DWMWCP_ROUNDSMALL = 3;

        public const int SM_XVIRTUALSCREEN = 76;
        public const int SM_YVIRTUALSCREEN = 77;
        public const int SM_CXVIRTUALSCREEN = 78;
        public const int SM_CYVIRTUALSCREEN = 79;

        public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        public const uint EVENT_OBJECT_SHOW = 0x8002;
        public const uint EVENT_OBJECT_DESTROY = 0x8001;
        public const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
        public const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        public const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
        public const int OBJID_WINDOW = 0;

        public const int GA_ROOT = 2;
        public const int SW_RESTORE = 9;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;
            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
            public bool Contains(int x, int y)
            {
                return x >= Left && x < Right && y >= Top && y < Bottom;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X, Y;
        }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        public delegate void WinEventProc(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        public static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        public static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        public static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        public static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

        public static long GetExStyle(IntPtr hWnd)
        {
            return IntPtr.Size == 8
                ? GetWindowLongPtr64(hWnd, GWL_EXSTYLE).ToInt64()
                : GetWindowLong32(hWnd, GWL_EXSTYLE);
        }

        public static void SetExStyle(IntPtr hWnd, long style)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(hWnd, GWL_EXSTYLE, new IntPtr(style));
            else SetWindowLong32(hWnd, GWL_EXSTYLE, (int)style);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassNameW(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern IntPtr GetAncestor(IntPtr hWnd, uint gaFlags);

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            WinEventProc lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute,
            out RECT pvAttribute, int cbAttribute);

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute,
            out int pvAttribute, int cbAttribute);

        [StructLayout(LayoutKind.Sequential)]
        public struct DWM_THUMBNAIL_PROPERTIES
        {
            public int dwFlags;
            public RECT rcDestination;
            public RECT rcSource;
            public byte opacity;
            public bool fVisible;
            public bool fSourceClientAreaOnly;
        }

        public const int DWM_TNP_RECTDESTINATION = 0x00000001;
        public const int DWM_TNP_OPACITY = 0x00000004;
        public const int DWM_TNP_VISIBLE = 0x00000008;
        public const int DWM_TNP_SOURCECLIENTAREAONLY = 0x00000010;

        [DllImport("dwmapi.dll")]
        public static extern int DwmRegisterThumbnail(IntPtr hwndDestination, IntPtr hwndSource,
            out IntPtr phThumbnailId);

        [DllImport("dwmapi.dll")]
        public static extern int DwmUnregisterThumbnail(IntPtr hThumbnailId);

        [DllImport("dwmapi.dll")]
        public static extern int DwmUpdateThumbnailProperties(IntPtr hThumbnailId,
            ref DWM_THUMBNAIL_PROPERTIES ptnProperties);

        [DllImport("dwmapi.dll")]
        public static extern int DwmQueryThumbnailSourceSize(IntPtr hThumbnailId, out POINT pSize);

        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr hWnd);

        // ---- プロセスの整合性レベル(管理者権限判定) ----
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint TOKEN_QUERY = 0x0008;
        private const int TokenIntegrityLevel = 25;
        private const int SECURITY_MANDATORY_HIGH_RID = 0x3000;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess,
            bool bInheritHandle, uint dwProcessId);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr processHandle,
            uint desiredAccess, out IntPtr tokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(IntPtr tokenHandle,
            int tokenInformationClass, IntPtr tokenInformation,
            int tokenInformationLength, out int returnLength);

        [DllImport("advapi32.dll")]
        private static extern IntPtr GetSidSubAuthority(IntPtr sid, uint index);

        [DllImport("advapi32.dll")]
        private static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        /// <summary>
        /// 窓のプロセスが高い整合性レベル(管理者権限)で動いているか。
        /// 判定できない場合は null。トークンを開けないこと自体は
        /// 保護プロセス等でも起こるため、アクセス拒否だけでは
        /// 管理者権限とは断定しない(整合性レベルが実際に読めた
        /// ときだけ true)。
        /// </summary>
        public static bool? IsElevatedWindow(IntPtr hWnd)
        {
            uint pid = GetProcessId(hWnd);
            if (pid == 0) return null;
            IntPtr process = OpenProcess(
                PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (process == IntPtr.Zero) return null;
            try
            {
                IntPtr token;
                if (!OpenProcessToken(process, TOKEN_QUERY, out token))
                    return null;
                try
                {
                    int length;
                    GetTokenInformation(token, TokenIntegrityLevel,
                        IntPtr.Zero, 0, out length);
                    if (length <= 0) return null;
                    IntPtr buffer = Marshal.AllocHGlobal(length);
                    try
                    {
                        if (!GetTokenInformation(token, TokenIntegrityLevel,
                                buffer, length, out length))
                            return null;
                        // TOKEN_MANDATORY_LABEL: 先頭が SID ポインタ
                        IntPtr sid = Marshal.ReadIntPtr(buffer);
                        if (sid == IntPtr.Zero) return null;
                        int count = Marshal.ReadByte(
                            GetSidSubAuthorityCount(sid));
                        if (count <= 0) return null;
                        int rid = Marshal.ReadInt32(GetSidSubAuthority(
                            sid, (uint)(count - 1)));
                        return rid >= SECURITY_MANDATORY_HIGH_RID;
                    }
                    finally { Marshal.FreeHGlobal(buffer); }
                }
                finally { CloseHandle(token); }
            }
            finally { CloseHandle(process); }
        }

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint dwFlags);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFOEX lpmi);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct RTL_OSVERSIONINFOW
        {
            public uint dwOSVersionInfoSize;
            public uint dwMajorVersion;
            public uint dwMinorVersion;
            public uint dwBuildNumber;
            public uint dwPlatformId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szCSDVersion;
        }

        [DllImport("ntdll.dll")]
        private static extern int RtlGetVersion(ref RTL_OSVERSIONINFOW lpVersionInformation);

        private static int _osBuild = -1;

        /// <summary>実際の OS ビルド番号。マニフェストの supportedOS 宣言に
        /// 左右されないよう RtlGetVersion で取る。</summary>
        public static int OsBuild
        {
            get
            {
                if (_osBuild < 0)
                {
                    var info = new RTL_OSVERSIONINFOW();
                    info.dwOSVersionInfoSize = (uint)Marshal.SizeOf(typeof(RTL_OSVERSIONINFOW));
                    _osBuild = RtlGetVersion(ref info) == 0
                        ? (int)info.dwBuildNumber
                        : 0;
                }
                return _osBuild;
            }
        }

        public static bool IsWindows11OrLater { get { return OsBuild >= 22000; } }

        /// <summary>窓がモニター全体を覆っている(フルスクリーン)か。</summary>
        public static bool IsFullScreen(IntPtr hWnd)
        {
            IntPtr mon = MonitorFromWindow(hWnd, 2); // MONITOR_DEFAULTTONEAREST
            if (mon == IntPtr.Zero) return false;
            var mi = new MONITORINFOEX();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
            if (!GetMonitorInfoW(mon, ref mi)) return false;
            RECT r = GetFrameBounds(hWnd);
            return r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top &&
                   r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom;
        }

        /// <summary>
        /// 対象窓の見た目上の角丸半径(物理px)。
        /// Windows 10 は窓の角が直角なので 0。Windows 11 は
        /// DWMWA_WINDOW_CORNER_PREFERENCE に従い、最大化/フルスクリーン/
        /// DONOTROUND は 0、ROUNDSMALL は約4px、ROUND/既定は約8px
        /// (いずれも 100% DPI 基準で窓の DPI にスケール)。
        /// </summary>
        public static double GetCornerRadiusPx(IntPtr hWnd)
        {
            if (!IsWindows11OrLater) return 0;
            if (IsZoomed(hWnd) || IsFullScreen(hWnd)) return 0;
            int pref;
            int hr = DwmGetWindowAttribute(hWnd, DWMWA_WINDOW_CORNER_PREFERENCE,
                out pref, sizeof(int));
            double baseRadius;
            if (hr == 0 && pref == DWMWCP_DONOTROUND) return 0;
            else if (hr == 0 && pref == DWMWCP_ROUNDSMALL) baseRadius = 4;
            else baseRadius = 8; // ROUND / DEFAULT / 取得失敗
            uint dpi = GetDpiForWindow(hWnd);
            if (dpi == 0) dpi = 96;
            return baseRadius * dpi / 96.0;
        }

        // ---- helpers ----

        public static string GetTitle(IntPtr hWnd)
        {
            var sb = new StringBuilder(512);
            GetWindowTextW(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        public static string GetClassName(IntPtr hWnd)
        {
            var sb = new StringBuilder(256);
            GetClassNameW(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        public static uint GetProcessId(IntPtr hWnd)
        {
            uint pid;
            GetWindowThreadProcessId(hWnd, out pid);
            return pid;
        }

        private static readonly Dictionary<uint, string> ProcessNameCache =
            new Dictionary<uint, string>();

        public static string GetProcessName(IntPtr hWnd)
        {
            uint pid = GetProcessId(hWnd);
            if (pid == 0) return "";
            string cached;
            lock (ProcessNameCache)
            {
                if (ProcessNameCache.TryGetValue(pid, out cached)) return cached;
            }
            string name = "";
            try
            {
                using (var p = Process.GetProcessById((int)pid))
                    name = p.ProcessName;
            }
            catch { }
            lock (ProcessNameCache)
            {
                if (ProcessNameCache.Count > 512) ProcessNameCache.Clear();
                ProcessNameCache[pid] = name;
            }
            return name;
        }

        public static RECT GetFrameBounds(IntPtr hWnd)
        {
            RECT r;
            int hr = DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, out r,
                Marshal.SizeOf(typeof(RECT)));
            if (hr != 0 || r.Width <= 0 || r.Height <= 0)
                GetWindowRect(hWnd, out r);
            return r;
        }

        public static bool IsCloaked(IntPtr hWnd)
        {
            int cloaked;
            int hr = DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out cloaked, sizeof(int));
            return hr == 0 && cloaked != 0;
        }

        public static bool IsTopmost(IntPtr hWnd)
        {
            return (GetExStyle(hWnd) & WS_EX_TOPMOST) != 0;
        }

        private static readonly HashSet<string> ShellClasses = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
            "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland",
            "Windows.UI.Core.CoreWindow", "ApplicationFrameWindow",
            "#32768", "tooltips_class32", "MSCTFIME UI", "IME", "Default IME",
            "TaskListThumbnailWnd", "MultitaskingViewFrame", "XamlExplorerHostIslandWindow",
            "ForegroundStaging", "Shell_CharmWindow", "NativeHWNDHost"
        };

        /// <summary>
        /// 窓が固定対象として妥当か。ownPid の窓、シェル窓、cloaked、不可視を除外。
        /// ApplicationFrameWindow は UWP の外枠なので中身(CoreWindow)ではなく
        /// 外枠自体が対象になるべきだが、タイトル/プロセス名が取れないため除外し、
        /// 代わりに IsPinnableUwpFrame で別途判定する。
        /// </summary>
        public static bool IsPinnable(IntPtr hWnd, uint ownPid)
        {
            if (hWnd == IntPtr.Zero || !IsWindow(hWnd)) return false;
            if (!IsWindowVisible(hWnd) || IsIconic(hWnd)) return false;
            if (GetProcessId(hWnd) == ownPid) return false;
            if (IsCloaked(hWnd)) return false;
            string cls = GetClassName(hWnd);
            if (cls == "ApplicationFrameWindow")
            {
                // UWP 外枠: タイトルがあれば対象にする
                return GetTitle(hWnd).Length > 0;
            }
            if (ShellClasses.Contains(cls)) return false;
            RECT r = GetFrameBounds(hWnd);
            if (r.Width < 40 || r.Height < 30) return false;
            return true;
        }

        /// <summary>指定した物理座標にある最前面の固定可能窓を返す(Z順)。</summary>
        public static IntPtr WindowAtPoint(int x, int y, uint ownPid)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((hWnd, l) =>
            {
                if (!IsPinnable(hWnd, ownPid)) return true;
                RECT r = GetFrameBounds(hWnd);
                if (r.Contains(x, y))
                {
                    found = hWnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        public static List<IntPtr> AllPinnableWindows(uint ownPid)
        {
            var list = new List<IntPtr>();
            EnumWindows((hWnd, l) =>
            {
                if (IsPinnable(hWnd, ownPid)) list.Add(hWnd);
                return true;
            }, IntPtr.Zero);
            return list;
        }
    }
}
