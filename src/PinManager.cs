using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Threading;

namespace PickPin
{
    public class PinnedWindow
    {
        public IntPtr Hwnd;
        public string Title;
        public string ProcessName;
    }

    public enum ToggleResult
    {
        Pinned, Unpinned, Excluded, Failed, Invalid,
        /// <summary>対象が管理者権限の窓で、通常権限では固定できなかった。</summary>
        FailedElevated
    }

    /// <summary>固定状態の管理。SetWindowPos による最前面化、自動固定ルール、
    /// 閉じられた窓の自動除去を担当する。</summary>
    internal class PinManager : IDisposable
    {
        private readonly Settings _settings;
        private readonly Dictionary<IntPtr, PinnedWindow> _pinned =
            new Dictionary<IntPtr, PinnedWindow>();
        private readonly uint _ownPid = (uint)Process.GetCurrentProcess().Id;
        private readonly List<IntPtr> _hooks = new List<IntPtr>();
        private Native.WinEventProc _hookProc; // GC 回収防止
        private DispatcherTimer _poll;

        public event Action Changed;
        public event Action<PinnedWindow> Pinned;
        public event Action<PinnedWindow> Unpinned;
        public event Action<IntPtr> LocationChanged;
        /// <summary>固定中の窓が前面に出たとき。枠オーバーレイを
        /// その窓のすぐ下へ挿入し直すために使う。</summary>
        public event Action<IntPtr> ForegroundChanged;

        public PinManager(Settings settings)
        {
            _settings = settings;
        }

        public uint OwnPid { get { return _ownPid; } }

        public List<PinnedWindow> PinnedWindows
        {
            get { return new List<PinnedWindow>(_pinned.Values); }
        }

        public bool IsPinned(IntPtr hWnd)
        {
            return _pinned.ContainsKey(hWnd) && Native.IsWindow(hWnd);
        }

        public void Start()
        {
            _hookProc = OnWinEvent;
            _hooks.Add(Native.SetWinEventHook(Native.EVENT_SYSTEM_FOREGROUND,
                Native.EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _hookProc, 0, 0,
                Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS));
            _hooks.Add(Native.SetWinEventHook(Native.EVENT_OBJECT_DESTROY,
                Native.EVENT_OBJECT_SHOW, IntPtr.Zero, _hookProc, 0, 0,
                Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS));
            _hooks.Add(Native.SetWinEventHook(Native.EVENT_OBJECT_LOCATIONCHANGE,
                Native.EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, _hookProc, 0, 0,
                Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS));

            _poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            _poll.Tick += (s, e) => Poll();
            _poll.Start();

            // 起動時点で既に開いている自動固定対象を拾う
            foreach (var h in Native.AllPinnableWindows(_ownPid))
                TryAutoPin(h);
        }

        private void OnWinEvent(IntPtr hook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint thread, uint time)
        {
            if (hwnd == IntPtr.Zero || idObject != Native.OBJID_WINDOW) return;
            try
            {
                if (eventType == Native.EVENT_OBJECT_LOCATIONCHANGE)
                {
                    if (_pinned.ContainsKey(hwnd))
                    {
                        var h = LocationChanged;
                        if (h != null) h(hwnd);
                    }
                    return;
                }
                if (eventType == Native.EVENT_OBJECT_DESTROY)
                {
                    if (_pinned.Remove(hwnd)) RaiseChanged();
                    return;
                }
                if (eventType == Native.EVENT_SYSTEM_FOREGROUND &&
                    _pinned.ContainsKey(hwnd))
                {
                    var f = ForegroundChanged;
                    if (f != null) f(hwnd);
                }
                // SHOW / FOREGROUND: 自動固定の判定
                if (Native.GetAncestor(hwnd, Native.GA_ROOT) == hwnd)
                    TryAutoPin(hwnd);
            }
            catch { }
        }

        private void Poll()
        {
            bool changed = false;
            var dead = new List<IntPtr>();
            foreach (var kv in _pinned)
            {
                if (!Native.IsWindow(kv.Key))
                {
                    dead.Add(kv.Key);
                    continue;
                }
                string title = Native.GetTitle(kv.Key);
                if (title.Length > 0 && title != kv.Value.Title)
                {
                    kv.Value.Title = title;
                    changed = true;
                }
            }
            foreach (var h in dead)
            {
                _pinned.Remove(h);
                changed = true;
            }
            if (changed) RaiseChanged();
        }

        private void TryAutoPin(IntPtr hWnd)
        {
            if (_pinned.ContainsKey(hWnd)) return;
            if (!Native.IsPinnable(hWnd, _ownPid)) return;
            string proc = Native.GetProcessName(hWnd);
            if (!_settings.IsAutoPin(proc)) return;
            if (_settings.IsExcluded(proc)) return;
            Pin(hWnd, silent: true);
        }

        public ToggleResult Toggle(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !Native.IsWindow(hWnd)) return ToggleResult.Invalid;
            if (IsPinned(hWnd))
            {
                Unpin(hWnd);
                return ToggleResult.Unpinned;
            }
            string proc = Native.GetProcessName(hWnd);
            if (_settings.IsExcluded(proc)) return ToggleResult.Excluded;
            if (Pin(hWnd, silent: false)) return ToggleResult.Pinned;
            // 権限が原因と判断できるときだけ区別する(通常の失敗では
            // 管理者モードへの切り替えを促さない)。
            if (!Elevation.IsElevated &&
                Native.IsElevatedWindow(hWnd) == true)
                return ToggleResult.FailedElevated;
            return ToggleResult.Failed;
        }

        public bool Pin(IntPtr hWnd, bool silent)
        {
            if (hWnd == IntPtr.Zero || !Native.IsWindow(hWnd)) return false;
            bool ok = Native.SetWindowPos(hWnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            if (!ok || !Native.IsTopmost(hWnd)) return false;

            var info = new PinnedWindow
            {
                Hwnd = hWnd,
                Title = Native.GetTitle(hWnd),
                ProcessName = Native.GetProcessName(hWnd)
            };
            if (info.Title.Length == 0) info.Title = info.ProcessName;
            _pinned[hWnd] = info;
            RaiseChanged();
            if (!silent)
            {
                var h = Pinned;
                if (h != null) h(info);
            }
            return true;
        }

        public void Unpin(IntPtr hWnd)
        {
            PinnedWindow info;
            bool had = _pinned.TryGetValue(hWnd, out info);
            if (Native.IsWindow(hWnd))
            {
                Native.SetWindowPos(hWnd, Native.HWND_NOTOPMOST, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }
            _pinned.Remove(hWnd);
            RaiseChanged();
            if (had)
            {
                var h = Unpinned;
                if (h != null) h(info);
            }
        }

        public void UnpinAll()
        {
            var all = new List<IntPtr>(_pinned.Keys);
            foreach (var h in all)
            {
                if (Native.IsWindow(h))
                    Native.SetWindowPos(h, Native.HWND_NOTOPMOST, 0, 0, 0, 0,
                        Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }
            _pinned.Clear();
            RaiseChanged();
        }

        public void BringToFront(IntPtr hWnd)
        {
            if (!Native.IsWindow(hWnd)) return;
            if (Native.IsIconic(hWnd)) Native.ShowWindow(hWnd, Native.SW_RESTORE);
            Native.SetForegroundWindow(hWnd);
        }

        private void RaiseChanged()
        {
            var h = Changed;
            if (h != null) h();
        }

        public void Dispose()
        {
            if (_poll != null) _poll.Stop();
            foreach (var hook in _hooks)
                if (hook != IntPtr.Zero) Native.UnhookWinEvent(hook);
            _hooks.Clear();
        }
    }
}
