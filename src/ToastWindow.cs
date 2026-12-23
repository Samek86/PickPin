using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace PickPin
{
    /// <summary>画面右下に出る小さな通知。クリック透過、フォーカスを奪わない。</summary>
    internal class ToastWindow : Window
    {
        private readonly DispatcherTimer _timer;

        public ToastWindow(string message, bool isError)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            IsHitTestVisible = false;
            Focusable = false;
            ShowActivated = false;
            SizeToContent = SizeToContent.WidthAndHeight;

            var dot = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(7),
                Background = new SolidColorBrush(
                    isError ? (Color)ColorConverter.ConvertFromString("#B45309")
                            : Theme.AccentDeep),
                Child = new TextBlock
                {
                    Text = isError ? "!" : "P",
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.Bold,
                    FontSize = 13,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                },
                Margin = new Thickness(0, 0, 10, 0)
            };
            var text = new TextBlock
            {
                Text = message,
                FontSize = 13,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 380,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(dot);
            row.Children.Add(text);

            Content = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(235, 16, 21, 28)),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(12, 10, 16, 10),
                Child = row
            };

            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2200) };
            _timer.Tick += (s, e) => FadeOut();
            Loaded += OnLoaded;
            SourceInitialized += OnSourceInitialized;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            long style = Native.GetExStyle(hwnd);
            style |= Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW |
                     Native.WS_EX_NOACTIVATE;
            Native.SetExStyle(hwnd, style);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - ActualWidth - 18;
            Top = area.Bottom - ActualHeight - 18;
            Opacity = 0;
            BeginAnimation(OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
            _timer.Start();
        }

        private void FadeOut()
        {
            _timer.Stop();
            var anim = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(220));
            anim.Completed += (s, e) => Close();
            BeginAnimation(OpacityProperty, anim);
        }
    }
}
