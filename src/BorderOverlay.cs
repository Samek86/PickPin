using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PickPin
{
    /// <summary>固定中ウィンドウの外枠に追従するクリック透過の枠。
    /// 1窓につき1オーバーレイ。最大化/最小化時は隠す。</summary>
    internal class BorderOverlay : Window
    {
        private readonly IntPtr _target;
        private IntPtr _hwnd;

        public BorderOverlay(IntPtr target)
        {
            _target = target;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            IsHitTestVisible = false;
            Focusable = false;
            ShowActivated = false;

            var accent = Theme.Accent;
            Content = new Border
            {
                BorderBrush = new SolidColorBrush(
                    Color.FromArgb(200, accent.R, accent.G, accent.B)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(9)
            };
            SourceInitialized += OnSourceInitialized;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            long style = Native.GetExStyle(_hwnd);
            style |= Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED |
                     Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
            Native.SetExStyle(_hwnd, style);
            UpdatePosition();
        }

        public void UpdatePosition()
        {
            if (_hwnd == IntPtr.Zero) return;
            if (!Native.IsWindow(_target) || !Native.IsWindowVisible(_target) ||
                Native.IsIconic(_target) || Native.IsZoomed(_target) ||
                Native.IsCloaked(_target))
            {
                Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE |
                    Native.SWP_HIDEWINDOW);
                return;
            }
            var r = Native.GetFrameBounds(_target);
            Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST,
                r.Left - 2, r.Top - 2, r.Width + 4, r.Height + 4,
                Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
        }
    }

    internal class BorderManager : IDisposable
    {
        private readonly PinManager _pins;
        private readonly Settings _settings;
        private readonly Dictionary<IntPtr, BorderOverlay> _overlays =
            new Dictionary<IntPtr, BorderOverlay>();
        private DispatcherTimer _timer;

        public BorderManager(PinManager pins, Settings settings)
        {
            _pins = pins;
            _settings = settings;
            _pins.Changed += Sync;
            _pins.LocationChanged += OnLocationChanged;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _timer.Tick += (s, e) => UpdateAll();
            _timer.Start();
        }

        private void OnLocationChanged(IntPtr hwnd)
        {
            BorderOverlay ov;
            if (_overlays.TryGetValue(hwnd, out ov))
                Application.Current.Dispatcher.BeginInvoke(new Action(ov.UpdatePosition));
        }

        public void Sync()
        {
            var wanted = new HashSet<IntPtr>();
            if (_settings.ShowBorder)
            {
                foreach (var p in _pins.PinnedWindows) wanted.Add(p.Hwnd);
            }
            var remove = new List<IntPtr>();
            foreach (var kv in _overlays)
            {
                if (!wanted.Contains(kv.Key)) remove.Add(kv.Key);
            }
            foreach (var h in remove)
            {
                _overlays[h].Close();
                _overlays.Remove(h);
            }
            foreach (var h in wanted)
            {
                if (!_overlays.ContainsKey(h))
                {
                    var ov = new BorderOverlay(h);
                    _overlays[h] = ov;
                    ov.Show();
                }
            }
            UpdateAll();
        }

        private void UpdateAll()
        {
            foreach (var ov in _overlays.Values) ov.UpdatePosition();
        }

        public void Dispose()
        {
            if (_timer != null) _timer.Stop();
            foreach (var ov in _overlays.Values) ov.Close();
            _overlays.Clear();
        }
    }
}
