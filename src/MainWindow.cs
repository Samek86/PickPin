using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace PickPin
{
    internal class MainWindow : Window
    {
        private readonly PinManager _pins;
        private readonly Settings _settings;
        private readonly StackPanel _list;
        private readonly ScrollViewer _scroll;
        private readonly TextBlock _countLabel;
        private readonly Button _unpinAllButton;
        private readonly TextBlock _hotkeyWarning;
        private readonly TextBlock _pickSub;
        private string _pickLabel = "Win + Ctrl + P";

        private class ThumbReg
        {
            public IntPtr Source;
            public IntPtr ThumbId;
            public Border Placeholder;
        }
        private readonly List<ThumbReg> _thumbs = new List<ThumbReg>();

        public MainWindow(PinManager pins, Settings settings)
        {
            _pins = pins;
            _settings = settings;

            Title = "PickPin";
            Width = 472;
            Height = 664;
            MinWidth = 400;
            MinHeight = 480;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            FontFamily = Ui.Font;
            // 固定窓に覆われても設定できるよう、アプリ自身も常に最前面。
            // 固定窓をクリックするとその窓がバンドの最上位に来るため、
            // App が定期的に HWND_TOPMOST へ再挿入して上を保つ。
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var chrome = new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(14)
            };
            WindowChrome.SetWindowChrome(this, chrome);

            var root = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1)
            };
            root.SetResourceReference(Border.BackgroundProperty, "Bg");
            root.SetResourceReference(Border.BorderBrushProperty, "Border");
            Content = root;

            var layout = new Grid { Margin = new Thickness(18, 12, 18, 14) };
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition
            {
                Height = new GridLength(1, GridUnitType.Star)
            });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.Child = layout;

            // ---- ヘッダー ----
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = new Image
            {
                Width = 36,
                Height = 36,
                Source = LoadIconImage(),
                Margin = new Thickness(0, 0, 11, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            header.Children.Add(icon);

            var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titles.Children.Add(Ui.Text("PickPin", 18, "Text", FontWeights.Bold));
            titles.Children.Add(Ui.Text("ウィンドウを最前面に固定", 11, "SubText"));
            Grid.SetColumn(titles, 1);
            header.Children.Add(titles);

            var headerButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Top
            };
            var settingsBtn = Ui.Button("設定", "Surface2", "Text", 12,
                new Thickness(12, 6, 12, 6));
            settingsBtn.Click += (s, e) => App.Current.OpenSettings(this);
            var minBtn = Ui.TextButton("—", "SubText", 13);
            minBtn.Margin = new Thickness(6, 0, 0, 0);
            minBtn.Click += (s, e) => WindowState = WindowState.Minimized;
            var closeBtn = Ui.TextButton("✕", "SubText", 13);
            closeBtn.Margin = new Thickness(2, 0, 0, 0);
            closeBtn.Click += (s, e) => Close();
            headerButtons.Children.Add(settingsBtn);
            headerButtons.Children.Add(minBtn);
            headerButtons.Children.Add(closeBtn);
            Grid.SetColumn(headerButtons, 2);
            header.Children.Add(headerButtons);
            header.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 1) DragMove();
            };
            layout.Children.Add(header);

            // ---- 大きい選択ボタン ----
            var pickContent = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var pickTitle = new TextBlock
            {
                Text = "ウィンドウを選んで固定",
                FontSize = 15.5,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                FontFamily = Ui.Font
            };
            _pickSub = new TextBlock
            {
                Text = "クリックした窓を最前面に　·　" + _pickLabel,
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Center,
                FontFamily = Ui.Font,
                Margin = new Thickness(0, 3, 0, 0)
            };
            pickContent.Children.Add(pickTitle);
            pickContent.Children.Add(_pickSub);
            var pickBtn = new Button
            {
                Content = pickContent,
                Height = 66,
                Margin = new Thickness(0, 16, 0, 0),
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(0),
                Template = Ui.RoundedButtonTemplate(13)
            };
            pickBtn.SetResourceReference(Control.BackgroundProperty, "AccentGradient");
            pickBtn.Click += (s, e) => App.Current.StartPicker();
            Grid.SetRow(pickBtn, 1);
            layout.Children.Add(pickBtn);

            _hotkeyWarning = Ui.Text("", 11, "Danger");
            _hotkeyWarning.Margin = new Thickness(2, 8, 0, 0);
            _hotkeyWarning.Visibility = Visibility.Collapsed;
            Grid.SetRow(_hotkeyWarning, 2);
            layout.Children.Add(_hotkeyWarning);

            // ---- セクション見出し ----
            var section = new Grid { Margin = new Thickness(2, 16, 0, 10) };
            section.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            section.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sectionTitle = new StackPanel { Orientation = Orientation.Horizontal };
            sectionTitle.Children.Add(Ui.Text("固定中のウィンドウ", 13, "Text",
                FontWeights.SemiBold));
            _countLabel = Ui.Text("0", 12, "Accent", FontWeights.Bold);
            _countLabel.Margin = new Thickness(7, 1, 0, 0);
            sectionTitle.Children.Add(_countLabel);
            section.Children.Add(sectionTitle);
            _unpinAllButton = Ui.TextButton("すべて解除", "Accent", 12);
            _unpinAllButton.Click += (s, e) => _pins.UnpinAll();
            Grid.SetColumn(_unpinAllButton, 1);
            section.Children.Add(_unpinAllButton);
            Grid.SetRow(section, 3);
            layout.Children.Add(section);

            // ---- 一覧 ----
            _list = new StackPanel();
            _scroll = new ScrollViewer
            {
                Content = _list,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            Ui.ApplyThinScrollBar(_scroll);
            _scroll.ScrollChanged += (s, e) => UpdateThumbnails();
            Grid.SetRow(_scroll, 4);
            layout.Children.Add(_scroll);

            // ---- フッター ----
            var footer = new Grid { Margin = new Thickness(2, 10, 0, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.Children.Add(Ui.Text(
                "Win + Ctrl + T で活性ウィンドウを切り替え　·　閉じるとトレイに常駐", 10.5, "SubText"));
            var ver = Ui.Text("v0.1.0", 10.5, "SubText");
            Grid.SetColumn(ver, 1);
            footer.Children.Add(ver);
            Grid.SetRow(footer, 5);
            layout.Children.Add(footer);

            SizeChanged += (s, e) => UpdateThumbnails();
            LocationChanged += (s, e) => UpdateThumbnails();
            IsVisibleChanged += (s, e) => UpdateThumbnails();
            _pins.Changed += RefreshList;
            RefreshList();
        }

        public void SetPickHotkeyLabel(string label)
        {
            _pickLabel = label;
            _pickSub.Text = "クリックした窓を最前面に　·　" + label;
            RefreshList();
        }

        public void SetHotkeyWarning(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                _hotkeyWarning.Visibility = Visibility.Collapsed;
            }
            else
            {
                _hotkeyWarning.Text = message;
                _hotkeyWarning.Visibility = Visibility.Visible;
            }
        }

        private static BitmapImage LoadIconImage()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("PickPin.pickpin.png"))
                {
                    if (stream == null) return null;
                    var img = new BitmapImage();
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.StreamSource = stream;
                    img.EndInit();
                    img.Freeze();
                    return img;
                }
            }
            catch { return null; }
        }

        private void RefreshList()
        {
            double offset = _scroll.VerticalOffset;
            ClearThumbnails();
            _list.Children.Clear();

            var pinned = _pins.PinnedWindows;
            _countLabel.Text = pinned.Count.ToString();
            _unpinAllButton.IsEnabled = pinned.Count > 0;

            if (pinned.Count == 0)
            {
                var empty = Ui.Card();
                empty.Padding = new Thickness(16, 22, 16, 22);
                var stack = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                var t1 = Ui.Text("まだ固定中のウィンドウはありません", 12.5, "SubText",
                    FontWeights.SemiBold);
                t1.HorizontalAlignment = HorizontalAlignment.Center;
                var t2 = Ui.Text("上のボタンか " + _pickLabel + " で窓を選んでください",
                    11, "SubText");
                t2.HorizontalAlignment = HorizontalAlignment.Center;
                t2.Margin = new Thickness(0, 5, 0, 0);
                stack.Children.Add(t1);
                stack.Children.Add(t2);
                empty.Child = stack;
                _list.Children.Add(empty);
                return;
            }

            foreach (var p in pinned)
                _list.Children.Add(BuildCard(p));

            _scroll.ScrollToVerticalOffset(offset);
            Dispatcher.BeginInvoke(new Action(RegisterThumbnails),
                DispatcherPriority.Loaded);
        }

        private Border BuildCard(PinnedWindow p)
        {
            var card = Ui.Card();
            card.Cursor = Cursors.Hand;
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var thumb = new Border
            {
                Width = 132,
                Height = 76,
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            thumb.SetResourceReference(Border.BackgroundProperty, "Surface2");
            var initial = Ui.Text(
                p.ProcessName.Length > 0
                    ? p.ProcessName.Substring(0, 1).ToUpperInvariant() : "?",
                22, "Accent", FontWeights.Bold);
            initial.HorizontalAlignment = HorizontalAlignment.Center;
            initial.VerticalAlignment = VerticalAlignment.Center;
            thumb.Child = initial;
            grid.Children.Add(thumb);
            _thumbs.Add(new ThumbReg { Source = p.Hwnd, Placeholder = thumb });

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(Ui.Text(p.Title, 13, "Text", FontWeights.SemiBold));
            var proc = Ui.Text(p.ProcessName + ".exe", 11, "SubText");
            proc.Margin = new Thickness(0, 2, 0, 7);
            info.Children.Add(proc);
            var badgeRow = new StackPanel { Orientation = Orientation.Horizontal };
            badgeRow.Children.Add(Ui.Badge("固定中"));
            if (_settings.IsAutoPin(p.ProcessName))
            {
                var auto = Ui.Badge("常に固定");
                auto.Margin = new Thickness(6, 0, 0, 0);
                badgeRow.Children.Add(auto);
            }
            info.Children.Add(badgeRow);
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 7, 0, 0)
            };
            var alwaysBtn = Ui.TextButton("このアプリを常に固定", "Accent", 11);
            alwaysBtn.Click += (s, e) =>
            {
                if (_settings.AddAutoPin(p.ProcessName))
                {
                    App.Current.ShowToast(p.ProcessName + " を常に固定するようにしました");
                    RefreshList();
                }
            };
            var excludeBtn = Ui.TextButton("除外する", "SubText", 11);
            excludeBtn.Margin = new Thickness(8, 0, 0, 0);
            excludeBtn.Click += (s, e) =>
            {
                if (_settings.AddExclude(p.ProcessName))
                {
                    _pins.Unpin(p.Hwnd);
                    App.Current.ShowToast(p.ProcessName + " を除外リストに追加しました");
                }
            };
            actions.Children.Add(alwaysBtn);
            actions.Children.Add(excludeBtn);
            info.Children.Add(actions);
            Grid.SetColumn(info, 1);
            grid.Children.Add(info);

            var unpinBtn = Ui.Button("解除", "Surface2", "Text", 12,
                new Thickness(14, 7, 14, 7));
            unpinBtn.VerticalAlignment = VerticalAlignment.Top;
            unpinBtn.Click += (s, e) => _pins.Unpin(p.Hwnd);
            Grid.SetColumn(unpinBtn, 2);
            grid.Children.Add(unpinBtn);

            card.Child = grid;
            card.MouseLeftButtonUp += (s, e) =>
            {
                if (FindAncestor<Button>(e.OriginalSource as DependencyObject) == null)
                    _pins.BringToFront(p.Hwnd);
            };
            return card;
        }

        private static T FindAncestor<T>(DependencyObject obj) where T : DependencyObject
        {
            while (obj != null)
            {
                if (obj is T) return (T)obj;
                obj = VisualTreeHelper.GetParent(obj);
            }
            return null;
        }

        // ---- DWM サムネイル ----

        private void ClearThumbnails()
        {
            foreach (var t in _thumbs)
            {
                if (t.ThumbId != IntPtr.Zero)
                    Native.DwmUnregisterThumbnail(t.ThumbId);
            }
            _thumbs.Clear();
        }

        private void RegisterThumbnails()
        {
            var dest = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (dest == IntPtr.Zero) return;
            foreach (var t in _thumbs)
            {
                if (t.ThumbId == IntPtr.Zero && Native.IsWindow(t.Source))
                {
                    IntPtr id;
                    if (Native.DwmRegisterThumbnail(dest, t.Source, out id) == 0)
                        t.ThumbId = id;
                }
            }
            UpdateThumbnails();
        }

        private void UpdateThumbnails()
        {
            if (!IsVisible || WindowState == WindowState.Minimized)
            {
                SetThumbsVisible(false);
                return;
            }
            var dpi = VisualTreeHelper.GetDpi(this);
            foreach (var t in _thumbs)
            {
                if (t.ThumbId == IntPtr.Zero) continue;
                try
                {
                    var topLeft = t.Placeholder.TransformToAncestor(this)
                        .Transform(new Point(0, 0));
                    double w = t.Placeholder.ActualWidth;
                    double h = t.Placeholder.ActualHeight;

                    // スクロールで見切れているカードのサムネイルは隠す
                    var inScroll = t.Placeholder.TransformToAncestor(_scroll)
                        .Transform(new Point(0, 0));
                    bool fullyVisible = inScroll.Y >= -1 &&
                        inScroll.Y + h <= _scroll.ViewportHeight + 1;

                    Native.POINT src;
                    double destW = w, destH = h, offX = 0, offY = 0;
                    if (Native.DwmQueryThumbnailSourceSize(t.ThumbId, out src) == 0 &&
                        src.X > 0 && src.Y > 0)
                    {
                        double scale = Math.Min(w / src.X, h / src.Y);
                        destW = src.X * scale;
                        destH = src.Y * scale;
                        offX = (w - destW) / 2;
                        offY = (h - destH) / 2;
                    }

                    var props = new Native.DWM_THUMBNAIL_PROPERTIES
                    {
                        dwFlags = Native.DWM_TNP_RECTDESTINATION |
                                  Native.DWM_TNP_VISIBLE |
                                  Native.DWM_TNP_OPACITY |
                                  Native.DWM_TNP_SOURCECLIENTAREAONLY,
                        rcDestination = new Native.RECT
                        {
                            Left = (int)((topLeft.X + offX) * dpi.DpiScaleX),
                            Top = (int)((topLeft.Y + offY) * dpi.DpiScaleY),
                            Right = (int)((topLeft.X + offX + destW) * dpi.DpiScaleX),
                            Bottom = (int)((topLeft.Y + offY + destH) * dpi.DpiScaleY)
                        },
                        opacity = 255,
                        fVisible = fullyVisible,
                        fSourceClientAreaOnly = false
                    };
                    Native.DwmUpdateThumbnailProperties(t.ThumbId, ref props);
                }
                catch { }
            }
        }

        private void SetThumbsVisible(bool visible)
        {
            foreach (var t in _thumbs)
            {
                if (t.ThumbId == IntPtr.Zero) continue;
                var props = new Native.DWM_THUMBNAIL_PROPERTIES
                {
                    dwFlags = Native.DWM_TNP_VISIBLE,
                    fVisible = visible
                };
                Native.DwmUpdateThumbnailProperties(t.ThumbId, ref props);
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            // 閉じる = トレイへ。終了はトレイメニューから。
            if (!App.Current.IsExiting)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            ClearThumbnails();
            base.OnClosing(e);
        }
    }
}
