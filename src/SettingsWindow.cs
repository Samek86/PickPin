using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;

namespace PickPin
{
    internal class SettingsWindow : Window
    {
        private readonly Settings _settings;
        private readonly StackPanel _autoPinList;
        private readonly StackPanel _excludeList;

        public SettingsWindow(Settings settings)
        {
            _settings = settings;
            Title = "PickPin 設定";
            Width = 440;
            Height = 620;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            FontFamily = Ui.Font;
            // メイン画面と同様、固定窓より上に出続ける(App が再挿入)。
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;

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
                BorderThickness = new Thickness(1)
            };
            root.SetResourceReference(Border.BackgroundProperty, "Bg");
            root.SetResourceReference(Border.BorderBrushProperty, "Border");
            Content = root;

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(20, 14, 20, 16)
            };
            Ui.ApplyThinScrollBar(scroll);
            root.Child = scroll;
            var layout = new StackPanel();
            scroll.Content = layout;

            // ヘッダー
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Children.Add(Ui.Text("設定", 17, "Text", FontWeights.Bold));
            var closeBtn = Ui.TextButton("✕", "SubText", 13);
            closeBtn.Click += (s, e) => Close();
            Grid.SetColumn(closeBtn, 1);
            header.Children.Add(closeBtn);
            header.MouseLeftButtonDown += (s, e) => DragMove();
            layout.Children.Add(header);

            layout.Children.Add(SectionTitle("表示"));
            layout.Children.Add(ThemeRow());
            layout.Children.Add(CheckRow("固定中のウィンドウに枠を表示する",
                _settings.ShowBorder, v =>
                {
                    _settings.ShowBorder = v;
                    Save();
                    App.Current.RefreshBorders();
                }));

            layout.Children.Add(SectionTitle("通知"));
            layout.Children.Add(CheckRow("固定・解除のときに音を鳴らす",
                _settings.Sound, v => { _settings.Sound = v; Save(); }));
            layout.Children.Add(CheckRow("固定・解除のときに通知を表示する",
                _settings.Toast, v => { _settings.Toast = v; Save(); }));

            layout.Children.Add(SectionTitle("起動"));
            layout.Children.Add(CheckRow("Windows 起動時に自動で開始する",
                _settings.AutoStart, v =>
                {
                    _settings.AutoStart = v;
                    Save();
                    _settings.ApplyAutoStart();
                }));
            layout.Children.Add(CheckRow("起動時はタスクトレイに常駐する",
                _settings.StartInTray, v => { _settings.StartInTray = v; Save(); }));

            layout.Children.Add(SectionTitle("管理者権限"));
            AddAdminSection(layout);

            layout.Children.Add(SectionTitle("常に固定するアプリ"));
            layout.Children.Add(Hint(
                "ここにあるアプリの窓は、開いたときに自動で最前面に固定されます。" +
                "メイン画面の「このアプリを常に固定」からも追加できます。"));
            _autoPinList = new StackPanel();
            layout.Children.Add(_autoPinList);
            layout.Children.Add(AddRow("プロセス名（例: notepad）", name =>
            {
                if (_settings.AddAutoPin(name)) RefreshLists();
            }));

            layout.Children.Add(SectionTitle("除外するアプリ"));
            layout.Children.Add(Hint(
                "ここにあるアプリは選択モードやショートカットで固定できません。"));
            _excludeList = new StackPanel();
            layout.Children.Add(_excludeList);
            layout.Children.Add(AddRow("プロセス名（例: explorer）", name =>
            {
                if (_settings.AddExclude(name)) RefreshLists();
            }));

            layout.Children.Add(SectionTitle("ショートカット"));
            layout.Children.Add(Hint(
                App.Current.PickHotkeyLabel + "　ウィンドウを選んで固定\n" +
                "Win + Ctrl + T　活性ウィンドウの固定を切り替え\n" +
                "選択モード中は Shift+クリックで連続選択、Esc でキャンセルできます。"));

            var doneBtn = Ui.Button("閉じる", "AccentGradient", "OnAccent", 13,
                new Thickness(0, 9, 0, 9));
            // グラデーション背景では白文字に固定
            doneBtn.Foreground = Brushes.White;
            doneBtn.Margin = new Thickness(0, 22, 0, 0);
            doneBtn.Click += (s, e) => Close();
            layout.Children.Add(doneBtn);

            RefreshLists();
        }

        private void Save()
        {
            _settings.Save();
        }

        private bool _revertingElevatedToggle;

        /// <summary>現在の権限表示、管理者権限での再起動、
        /// 管理者自動開始(タスクスケジューラ)のトグル。</summary>
        private void AddAdminSection(StackPanel layout)
        {
            bool elevated = Elevation.IsElevated;

            var card = Ui.Card();
            card.Margin = new Thickness(0, 0, 0, 6);
            card.Padding = new Thickness(12, 9, 12, 9);
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = Ui.Text("現在の権限", 12.5, "Text");
            label.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(label);
            var badge = Ui.Badge(elevated ? "管理者" : "通常");
            badge.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(badge, 1);
            grid.Children.Add(badge);
            card.Child = grid;
            layout.Children.Add(card);

            if (!elevated)
            {
                layout.Children.Add(Hint(
                    "管理者権限で実行されているウィンドウは、通常権限では" +
                    "固定できません。管理者モードに切り替えると固定できます。"));
                var restartBtn = Ui.Button("管理者権限で再起動",
                    "AccentGradient", "OnAccent", 12.5,
                    new Thickness(0, 8, 0, 8));
                restartBtn.Foreground = Brushes.White;
                restartBtn.Margin = new Thickness(0, 0, 0, 6);
                restartBtn.Click += (s, e) => App.Current.RestartElevated();
                layout.Children.Add(restartBtn);
            }

            // 管理者自動開始トグル。初期値はタスクの実在で判定する。
            var toggleCard = Ui.Card();
            toggleCard.Margin = new Thickness(0, 0, 0, 6);
            toggleCard.Padding = new Thickness(12, 9, 12, 9);
            var toggleGrid = new Grid();
            toggleGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            toggleGrid.ColumnDefinitions.Add(
                new ColumnDefinition { Width = GridLength.Auto });
            var toggleLabel = Ui.Text(
                "Windows起動時に管理者権限で自動開始する", 12.5, "Text");
            toggleLabel.TextWrapping = TextWrapping.Wrap;
            toggleLabel.TextTrimming = TextTrimming.None;
            toggleLabel.VerticalAlignment = VerticalAlignment.Center;
            toggleGrid.Children.Add(toggleLabel);
            var check = new CheckBox
            {
                IsChecked = Elevation.TaskExists(),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand,
                Margin = new Thickness(10, 0, 0, 0)
            };
            check.Checked += (s, e) => OnElevatedToggle(check, true);
            check.Unchecked += (s, e) => OnElevatedToggle(check, false);
            Grid.SetColumn(check, 1);
            toggleGrid.Children.Add(check);
            toggleCard.Child = toggleGrid;
            toggleCard.MouseLeftButtonUp += (s, e) =>
            {
                if (!(e.OriginalSource is CheckBox))
                    check.IsChecked = !(check.IsChecked ?? false);
            };
            layout.Children.Add(toggleCard);
            layout.Children.Add(Hint(
                "一度だけ管理者権限が必要で、以降はUACなしで起動します。" +
                "通常の自動開始より優先されます。"));
        }

        private void OnElevatedToggle(CheckBox check, bool enable)
        {
            if (_revertingElevatedToggle) return;
            if (!App.Current.SetElevatedAutoStart(enable))
            {
                // UAC キャンセル等: トグルを元の状態に戻す
                _revertingElevatedToggle = true;
                check.IsChecked = !enable;
                _revertingElevatedToggle = false;
            }
        }

        private TextBlock SectionTitle(string text)
        {
            var tb = Ui.Text(text, 13, "Text", FontWeights.SemiBold);
            tb.Margin = new Thickness(0, 20, 0, 8);
            return tb;
        }

        private TextBlock Hint(string text)
        {
            var tb = Ui.Text(text, 11, "SubText");
            tb.TextWrapping = TextWrapping.Wrap;
            tb.TextTrimming = TextTrimming.None;
            tb.LineHeight = 17;
            tb.Margin = new Thickness(0, 0, 0, 8);
            return tb;
        }

        private Border CheckRow(string label, bool value, Action<bool> onChange)
        {
            var card = Ui.Card();
            card.Margin = new Thickness(0, 0, 0, 6);
            card.Padding = new Thickness(12, 9, 12, 9);
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tb = Ui.Text(label, 12.5, "Text");
            tb.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(tb);
            var check = new CheckBox
            {
                IsChecked = value,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            check.Checked += (s, e) => onChange(true);
            check.Unchecked += (s, e) => onChange(false);
            Grid.SetColumn(check, 1);
            grid.Children.Add(check);
            card.Child = grid;
            card.MouseLeftButtonUp += (s, e) =>
            {
                if (!(e.OriginalSource is CheckBox))
                    check.IsChecked = !(check.IsChecked ?? false);
            };
            return card;
        }

        private Border ThemeRow()
        {
            var card = Ui.Card();
            card.Margin = new Thickness(0, 0, 0, 6);
            card.Padding = new Thickness(12, 9, 12, 9);
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tb = Ui.Text("テーマ", 12.5, "Text");
            tb.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(tb);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var modes = new[]
            {
                new KeyValuePair<string, string>("Auto", "自動"),
                new KeyValuePair<string, string>("Light", "ライト"),
                new KeyValuePair<string, string>("Dark", "ダーク")
            };
            foreach (var mode in modes)
            {
                bool selected = _settings.Theme == mode.Key;
                var btn = Ui.Button(mode.Value,
                    selected ? "Accent" : "Surface2",
                    selected ? "OnAccent" : "Text", 11.5,
                    new Thickness(12, 5, 12, 5));
                btn.Margin = new Thickness(5, 0, 0, 0);
                string key = mode.Key;
                btn.Click += (s, e) =>
                {
                    _settings.Theme = key;
                    Save();
                    Theme.Apply(_settings.ThemeModeValue);
                    // 選択状態を描き直すため開き直す
                    var owner = Owner;
                    Close();
                    App.Current.OpenSettings(owner);
                };
                buttons.Children.Add(btn);
            }
            Grid.SetColumn(buttons, 1);
            grid.Children.Add(buttons);
            card.Child = grid;
            return card;
        }

        private Grid AddRow(string placeholder, Action<string> onAdd)
        {
            var grid = new Grid { Margin = new Thickness(0, 2, 0, 0) };
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var box = new TextBox
            {
                FontFamily = Ui.Font,
                FontSize = 12,
                Padding = new Thickness(9, 6, 9, 6),
                BorderThickness = new Thickness(1),
                ToolTip = placeholder
            };
            box.SetResourceReference(Control.BackgroundProperty, "Surface");
            box.SetResourceReference(Control.ForegroundProperty, "Text");
            box.SetResourceReference(Control.BorderBrushProperty, "Border");
            grid.Children.Add(box);
            var addBtn = Ui.Button("追加", "Surface2", "Text", 12,
                new Thickness(14, 6, 14, 6));
            addBtn.Margin = new Thickness(7, 0, 0, 0);
            addBtn.Click += (s, e) =>
            {
                string name = box.Text.Trim();
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    name = name.Substring(0, name.Length - 4);
                if (name.Length > 0)
                {
                    onAdd(name);
                    box.Text = "";
                }
            };
            Grid.SetColumn(addBtn, 1);
            grid.Children.Add(addBtn);
            return grid;
        }

        private void RefreshLists()
        {
            FillList(_autoPinList, _settings.AutoPinProcesses, name =>
            {
                _settings.AutoPinProcesses.Remove(name);
                Save();
                RefreshLists();
            });
            FillList(_excludeList, _settings.ExcludeProcesses, name =>
            {
                _settings.ExcludeProcesses.Remove(name);
                Save();
                RefreshLists();
            });
        }

        private void FillList(StackPanel panel, List<string> items, Action<string> onDelete)
        {
            panel.Children.Clear();
            if (items.Count == 0)
            {
                var empty = Ui.Text("（まだありません）", 11.5, "SubText");
                empty.Margin = new Thickness(2, 0, 0, 8);
                panel.Children.Add(empty);
                return;
            }
            foreach (var name in items)
            {
                var card = Ui.Card();
                card.Margin = new Thickness(0, 0, 0, 6);
                card.Padding = new Thickness(12, 8, 12, 8);
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = new GridLength(1, GridUnitType.Star)
                });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var tb = Ui.Text(name + ".exe", 12.5, "Text");
                tb.VerticalAlignment = VerticalAlignment.Center;
                grid.Children.Add(tb);
                var del = Ui.TextButton("削除", "Danger", 12);
                string captured = name;
                del.Click += (s, e) => onDelete(captured);
                Grid.SetColumn(del, 1);
                grid.Children.Add(del);
                card.Child = grid;
                panel.Children.Add(card);
            }
        }
    }
}
