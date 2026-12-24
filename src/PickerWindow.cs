using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace PickPin
{
    /// <summary>
    /// 選択モード: 仮想画面全体を覆う透明オーバーレイ。
    /// カーソル下の最前面窓にグロウ枠 + ラベルを出し、クリックで固定/解除する。
    /// </summary>
    internal class PickerWindow : Window
    {
        private readonly PinManager _pins;
        private readonly Settings _settings;
        private readonly Canvas _canvas;
        private readonly Rectangle _glow;
        private readonly Rectangle _glowOuter;
        private readonly Rectangle _frame;
        private readonly Border _label;
        private readonly TextBlock _labelTitle;
        private readonly TextBlock _labelSub;
        private readonly Border _hint;

        private IntPtr _target = IntPtr.Zero;
        private bool _targetPinned;
        private bool _finished;

        // 仮想画面の物理座標原点と、このオーバーレイの DPI スケール
        private int _virtX, _virtY;
        private double _scaleX = 1.0, _scaleY = 1.0;

        public event Action Closed2;

        public PickerWindow(PinManager pins, Settings settings)
        {
            _pins = pins;
            _settings = settings;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)); // ほぼ透明だがヒットする
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Cursor = LoadPinCursor();

            _canvas = new Canvas();
            Content = _canvas;

            var accent = Theme.BorderAccent;
            _glow = new Rectangle
            {
                Stroke = new SolidColorBrush(accent),
                StrokeThickness = 3.5,
                RadiusX = 0,
                RadiusY = 0,
                Fill = new SolidColorBrush(Color.FromArgb(28, accent.R, accent.G, accent.B)),
                Effect = new DropShadowEffect
                {
                    Color = accent,
                    BlurRadius = 36,
                    ShadowDepth = 0,
                    Opacity = 0.95
                },
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            _glowOuter = new Rectangle
            {
                Stroke = new SolidColorBrush(
                    Color.FromArgb(120, accent.R, accent.G, accent.B)),
                StrokeThickness = 11,
                RadiusX = 0,
                RadiusY = 0,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Effect = new BlurEffect { Radius = 16 }
            };
            _frame = new Rectangle
            {
                Stroke = Brushes.White,
                StrokeThickness = 1.2,
                RadiusX = 0,
                RadiusY = 0,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            _canvas.Children.Add(_glowOuter);
            _canvas.Children.Add(_glow);
            _canvas.Children.Add(_frame);

            _labelTitle = new TextBlock
            {
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 420
            };
            _labelSub = new TextBlock
            {
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255))
            };
            var labelStack = new StackPanel();
            labelStack.Children.Add(_labelTitle);
            labelStack.Children.Add(_labelSub);
            _label = new Border
            {
                Background = new SolidColorBrush(Theme.BorderLabelBg),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 6, 10, 7),
                Child = labelStack,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black, BlurRadius = 14, ShadowDepth = 2, Opacity = 0.4
                }
            };
            _canvas.Children.Add(_label);

            _hint = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(215, 16, 21, 28)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 7, 12, 7),
                Child = new TextBlock
                {
                    Text = "クリックで固定　·　Shift+クリックで連続選択　·　Esc / 右クリックでキャンセル",
                    FontSize = 12,
                    Foreground = Brushes.White
                },
                IsHitTestVisible = false
            };
            _canvas.Children.Add(_hint);

            MouseMove += OnMouseMove;
            MouseLeftButtonDown += OnLeftDown;
            MouseRightButtonDown += (s, e) => Finish();
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Finish(); };
            Deactivated += (s, e) => Finish();
            Loaded += OnLoaded;
            // 選択中に Windows テーマが変わったら枠・ラベルの色を付け直す
            Theme.WindowsThemeChanged += OnWindowsThemeChanged;
            Closed += (s, e) => Theme.WindowsThemeChanged -= OnWindowsThemeChanged;
        }

        private static Cursor LoadPinCursor()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("PickPin.pin.cur"))
                {
                    if (stream != null) return new Cursor(stream);
                }
            }
            catch { }
            return Cursors.Cross;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _virtX = Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN);
            _virtY = Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN);
            int virtW = Native.GetSystemMetrics(Native.SM_CXVIRTUALSCREEN);
            int virtH = Native.GetSystemMetrics(Native.SM_CYVIRTUALSCREEN);

            var dpi = VisualTreeHelper.GetDpi(this);
            _scaleX = dpi.DpiScaleX;
            _scaleY = dpi.DpiScaleY;

            // 物理座標で仮想画面全体へ配置
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, _virtX, _virtY, virtW, virtH,
                Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);

            // ヒントを下部中央へ(プライマリ画面基準ではなく仮想画面基準)
            _hint.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(_hint, (virtW / _scaleX - _hint.DesiredSize.Width) / 2);
            Canvas.SetTop(_hint, virtH / _scaleY - _hint.DesiredSize.Height - 28);

            Activate();
            Focus();
            UpdateTarget();
        }

        private Point PhysToDip(int x, int y)
        {
            return new Point((x - _virtX) / _scaleX, (y - _virtY) / _scaleY);
        }

        private void OnWindowsThemeChanged()
        {
            Dispatcher.BeginInvoke(new Action(UpdateTarget));
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            UpdateTarget();
        }

        private void UpdateTarget()
        {
            Native.POINT pt;
            if (!Native.GetCursorPos(out pt)) return;
            IntPtr found = Native.WindowAtPoint(pt.X, pt.Y, _pins.OwnPid);
            _target = found;
            if (found == IntPtr.Zero)
            {
                _glow.Visibility = Visibility.Collapsed;
                _glowOuter.Visibility = Visibility.Collapsed;
                _frame.Visibility = Visibility.Collapsed;
                _label.Visibility = Visibility.Collapsed;
                return;
            }

            _targetPinned = _pins.IsPinned(found);
            var rect = Native.GetFrameBounds(found);
            var tl = PhysToDip(rect.Left, rect.Top);
            double w = rect.Width / _scaleX;
            double h = rect.Height / _scaleY;

            var color = _targetPinned
                ? Theme.BorderPinnedAccent
                : Theme.BorderAccent;
            _glow.Stroke = new SolidColorBrush(color);
            _glowOuter.Stroke = new SolidColorBrush(
                Color.FromArgb(130, color.R, color.G, color.B));
            _glow.Fill = new SolidColorBrush(Color.FromArgb(28, color.R, color.G, color.B));
            ((DropShadowEffect)_glow.Effect).Color = color;

            // 枠の内側の縁が窓の外形に隙間なく接するよう、
            // 各 Rectangle のパス(ストローク中心線)を太さの半分だけ
            // 窓の外へずらす。角半径は中心線基準で窓半径+ずれ量。
            // Windows 10 は窓が直角なので半径 0、Windows 11 は
            // DWM の角丸(DONOTROUND/最大化/フルスクリーンは 0)に合わせる。
            double winRadius = Native.GetCornerRadiusPx(found) / _scaleX;
            PlaceFrame(_glowOuter, tl, w, h, winRadius);
            PlaceFrame(_glow, tl, w, h, winRadius);
            PlaceFrame(_frame, tl, w, h, winRadius);

            string title = Native.GetTitle(found);
            string proc = Native.GetProcessName(found);
            _labelTitle.Text = title.Length > 0 ? title : proc;
            _labelSub.Text = _targetPinned
                ? proc + "　·　固定中 — クリックで解除"
                : proc + "　·　クリックで最前面に固定";
            _label.Background = new SolidColorBrush(
                _targetPinned ? Theme.BorderPinnedLabelBg : Theme.BorderLabelBg);
            _label.Visibility = Visibility.Visible;
            _label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double labelW = _label.DesiredSize.Width;
            double labelH = _label.DesiredSize.Height;
            double lx = Math.Max(8, Math.Min(tl.X, ActualWidth - labelW - 8));
            double ly = tl.Y - labelH - 10;
            if (ly < 8) ly = tl.Y + 10; // 上に入らなければ窓の内側上部へ
            Canvas.SetLeft(_label, lx);
            Canvas.SetTop(_label, ly);
        }

        private static void PlaceFrame(Rectangle r, Point tl, double w, double h,
            double winRadius)
        {
            double offset = r.StrokeThickness / 2;
            Canvas.SetLeft(r, tl.X - offset);
            Canvas.SetTop(r, tl.Y - offset);
            r.Width = w + offset * 2;
            r.Height = h + offset * 2;
            double radius = winRadius <= 0 ? 0 : winRadius + offset;
            r.RadiusX = radius;
            r.RadiusY = radius;
            r.Visibility = Visibility.Visible;
        }

        private void OnLeftDown(object sender, MouseButtonEventArgs e)
        {
            if (_target == IntPtr.Zero) return;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            var result = _pins.Toggle(_target);
            if (result == ToggleResult.Excluded)
            {
                App.Current.ShowToast("除外リストのアプリのため固定できません", isError: true);
            }
            else if (result == ToggleResult.Failed ||
                     result == ToggleResult.FailedElevated)
            {
                App.Current.OnPinFailed(result);
            }
            if (shift)
            {
                UpdateTarget(); // 色を更新して選択を続ける
            }
            else
            {
                Finish();
            }
        }

        private void Finish()
        {
            if (_finished) return;
            _finished = true;
            Close();
            var h = Closed2;
            if (h != null) h();
        }
    }
}
