using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PickPin
{
    /// <summary>固定中ウィンドウの外枠に追従するクリック透過の枠。
    /// 1窓につき1オーバーレイ。最大化/最小化時は隠す。
    /// z-order は対象窓のすぐ下に置く。枠線は窓の外側に描くので
    /// そのまま見え、対象より前にある窓と重なった部分だけが
    /// 自然に隠れる(固定窓同士が重なっても後ろの枠が前に出ない)。</summary>
    internal class BorderOverlay : Window
    {
        private readonly IntPtr _target;
        private readonly Border _border;
        private IntPtr _hwnd;

        public BorderOverlay(IntPtr target)
        {
            _target = target;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            // WPF の Topmost は HWND_TOPMOST への再配置を繰り返して
            // 対象窓のすぐ下という順序を壊すので使わない。
            // WS_EX_TOPMOST は OnSourceInitialized で手動で付け、
            // 最前面バンドの中に留めたまま対象のすぐ下に挿入する。
            Topmost = false;
            IsHitTestVisible = false;
            Focusable = false;
            ShowActivated = false;

            _border = new Border
            {
                BorderBrush = new SolidColorBrush(Theme.BorderAccent),
                BorderThickness = new Thickness(2),
                // 実際の半径は UpdatePosition で OS/窓ごとに決める
                // (Windows 10 は直角、Windows 11 は DWM の角丸に合わせる)
                CornerRadius = new CornerRadius(0)
            };
            Content = _border;
            SourceInitialized += OnSourceInitialized;
        }

        /// <summary>Windows テーマに合わせて枠色を付け直す。</summary>
        public void RefreshColor()
        {
            _border.BorderBrush = new SolidColorBrush(Theme.BorderAccent);
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            long style = Native.GetExStyle(_hwnd);
            style |= Native.WS_EX_TOPMOST | Native.WS_EX_TRANSPARENT |
                     Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW |
                     Native.WS_EX_NOACTIVATE;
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
                Native.SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER |
                    Native.SWP_NOACTIVATE | Native.SWP_HIDEWINDOW);
                return;
            }
            var r = Native.GetFrameBounds(_target);
            // 枠は窓の外側に描き、内側の縁が窓の外形に隙間なく接する。
            // 拡張量(物理px)と枠の太さ(DIP換算)を一致させることで、
            // どの DPI スケールでも内縁がちょうど窓の縁に合う。
            uint dpi = Native.GetDpiForWindow(_hwnd);
            if (dpi == 0) dpi = Native.GetDpiForWindow(_target);
            double scale = dpi == 0 ? 1.0 : dpi / 96.0;
            int expand = Math.Max(2, (int)Math.Round(2 * scale));
            _border.BorderThickness = new Thickness(expand / scale);
            // 外側の角半径 = 窓の角半径 + 枠の太さ。Windows 10 は 0+太さ
            // ではなく直角にするため、窓半径 0 のときは半径 0 のまま。
            double winRadiusPx = Native.GetCornerRadiusPx(_target);
            double outerRadiusDip = winRadiusPx <= 0
                ? 0
                : (winRadiusPx + expand) / scale;
            _border.CornerRadius = new CornerRadius(outerRadiusDip);
            // 対象窓のすぐ下に挿入する(SWP_NOZORDER なし)。
            // 対象が最前面バンド内にある限り枠もその中に留まり、
            // 対象より前の窓に重なった部分だけが隠れる。
            Native.SetWindowPos(_hwnd, _target,
                r.Left - expand, r.Top - expand,
                r.Width + expand * 2, r.Height + expand * 2,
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
            _pins.ForegroundChanged += OnLocationChanged;
            Theme.WindowsThemeChanged += OnWindowsThemeChanged;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _timer.Tick += (s, e) => UpdateAll();
            _timer.Start();
        }

        private void OnWindowsThemeChanged()
        {
            Application.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                foreach (var ov in _overlays.Values) ov.RefreshColor();
            }));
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
            _pins.Changed -= Sync;
            _pins.LocationChanged -= OnLocationChanged;
            _pins.ForegroundChanged -= OnLocationChanged;
            Theme.WindowsThemeChanged -= OnWindowsThemeChanged;
            if (_timer != null) _timer.Stop();
            foreach (var ov in _overlays.Values) ov.Close();
            _overlays.Clear();
        }
    }
}
