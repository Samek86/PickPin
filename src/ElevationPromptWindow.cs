using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;

namespace PickPin
{
    /// <summary>
    /// 管理者権限の窓を固定できなかったときの切り替え確認。
    /// 「切り替える」を選んだら true で閉じる。
    /// </summary>
    internal class ElevationPromptWindow : Window
    {
        public bool Confirmed { get; private set; }

        public ElevationPromptWindow()
        {
            Title = "PickPin";
            Width = 400;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            FontFamily = Ui.Font;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var chrome = new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(0),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(14)
            };
            WindowChrome.SetWindowChrome(this, chrome);

            var root = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(22, 20, 22, 18)
            };
            root.SetResourceReference(Border.BackgroundProperty, "Bg");
            root.SetResourceReference(Border.BorderBrushProperty, "Border");
            Content = root;

            var layout = new StackPanel();
            root.Child = layout;

            var title = Ui.Text("管理者権限のウィンドウです", 15, "Text",
                FontWeights.Bold);
            title.Margin = new Thickness(0, 0, 0, 10);
            layout.Children.Add(title);

            var body = Ui.Text(
                "このウィンドウは管理者権限で実行されています。" +
                "PickPinを管理者モードに切り替えますか？",
                12.5, "SubText");
            body.TextWrapping = TextWrapping.Wrap;
            body.TextTrimming = TextTrimming.None;
            body.LineHeight = 19;
            layout.Children.Add(body);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };
            var cancelBtn = Ui.Button("キャンセル", "Surface2", "Text", 12.5,
                new Thickness(16, 8, 16, 8));
            cancelBtn.Click += (s, e) => Close();
            buttons.Children.Add(cancelBtn);

            var okBtn = Ui.Button("管理者モードに切り替える",
                "AccentGradient", "OnAccent", 12.5,
                new Thickness(16, 8, 16, 8));
            okBtn.Foreground = Brushes.White;
            okBtn.Margin = new Thickness(8, 0, 0, 0);
            okBtn.Click += (s, e) =>
            {
                Confirmed = true;
                Close();
            };
            buttons.Children.Add(okBtn);
            layout.Children.Add(buttons);
        }
    }
}
