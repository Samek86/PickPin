using System;
using System.Drawing;
using System.IO;
using System.Media;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;
using Microsoft.Win32;
using Application = System.Windows.Application;

namespace PickPin
{
    internal class App : Application
    {
        public static new App Current { get { return (App)Application.Current; } }

        public bool IsExiting { get; private set; }
        public string PickHotkeyLabel { get; private set; } = "Win + Ctrl + P";

        private Settings _settings;
        private PinManager _pins;
        private BorderManager _borders;
        private Hotkeys _hotkeys;
        private MainWindow _main;
        private SettingsWindow _settingsWindow;
        private PickerWindow _picker;
        private NotifyIcon _tray;
        private Mutex _mutex;
        private EventWaitHandle _showEvent;
        private DispatcherTimer _themeTimer;

        [STAThread]
        public static void Main(string[] args)
        {
            bool created;
            var mutex = new Mutex(true, "PickPin.SingleInstance", out created);
            if (!created)
            {
                // 既に起動中: メイン画面を表示させて終了
                try
                {
                    using (var ev = EventWaitHandle.OpenExisting("PickPin.ShowMain"))
                        ev.Set();
                }
                catch { }
                return;
            }

            var app = new App();
            app._mutex = mutex;
            app.Run();
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            _settings = Settings.Load();
            Theme.Apply(_settings.ThemeModeValue);
            SetupThemeWatch();

            _pins = new PinManager(_settings);
            _pins.Pinned += info =>
            {
                PlaySound(true);
                ShowToast("固定しました：" + info.Title);
            };
            _pins.Unpinned += info =>
            {
                PlaySound(false);
                ShowToast("固定を解除しました：" + info.Title);
            };
            _pins.Start();

            _borders = new BorderManager(_pins, _settings);
            _borders.Sync();

            _main = new MainWindow(_pins, _settings);

            _hotkeys = new Hotkeys();
            _hotkeys.PickPressed += StartPicker;
            _hotkeys.TogglePressed += ToggleForeground;
            _hotkeys.Start();
            PickHotkeyLabel = _hotkeys.PickLabel;
            _main.SetPickHotkeyLabel(PickHotkeyLabel);
            if (!_hotkeys.PickRegistered || !_hotkeys.ToggleRegistered)
            {
                string failed = !_hotkeys.PickRegistered && !_hotkeys.ToggleRegistered
                    ? "Win + Ctrl + P / T"
                    : (!_hotkeys.PickRegistered ? "Win + Ctrl + P" : "Win + Ctrl + T");
                _main.SetHotkeyWarning(
                    "ショートカット " + failed +
                    " は他のアプリが使用中のため登録できませんでした。");
            }

            SetupTray();
            SetupSingleInstanceSignal();

            bool startInTray = _settings.StartInTray ||
                Array.IndexOf(e.Args, "--tray") >= 0;
            if (!startInTray) ShowMain();
        }

        /// <summary>実行中の Windows テーマ変更を検知する。
        /// 設定画面からの変更は UserPreferenceChanged で即時、
        /// レジストリだけ変わる経路も 1 秒間隔の確認で拾う。
        /// 枠の色は Theme.WindowsThemeChanged 経由で付け替わり、
        /// アプリテーマが Auto ならメイン UI も追従する。</summary>
        private void SetupThemeWatch()
        {
            Theme.WindowsThemeChanged += () =>
            {
                if (_settings.ThemeModeValue == ThemeMode.Auto)
                    Dispatcher.BeginInvoke(new Action(
                        () => Theme.Apply(ThemeMode.Auto)));
            };
            SystemEvents.UserPreferenceChanged += (s, e) =>
                Dispatcher.BeginInvoke(new Action(
                    () => Theme.RefreshWindowsTheme()));
            _themeTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _themeTimer.Tick += (s, e) => Theme.RefreshWindowsTheme();
            _themeTimer.Start();
        }

        private void SetupSingleInstanceSignal()
        {
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset,
                "PickPin.ShowMain");
            var thread = new Thread(() =>
            {
                while (true)
                {
                    _showEvent.WaitOne();
                    Dispatcher.BeginInvoke(new Action(ShowMain));
                }
            })
            { IsBackground = true };
            thread.Start();
        }

        private void SetupTray()
        {
            _tray = new NotifyIcon
            {
                Icon = LoadTrayIcon(),
                Text = "PickPin — ウィンドウを最前面に固定",
                Visible = true
            };
            var menu = new ContextMenuStrip();
            menu.Items.Add("ウィンドウを選んで固定", null, (s, e) => StartPicker());
            menu.Items.Add("メイン画面を開く", null, (s, e) => ShowMain());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("すべて解除", null, (s, e) => _pins.UnpinAll());
            menu.Items.Add("設定", null, (s, e) => OpenSettings(_main));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("終了", null, (s, e) => ExitApp());
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += (s, e) => ShowMain();
        }

        private static Icon LoadTrayIcon()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("PickPin.pickpin.ico"))
                {
                    if (stream != null) return new Icon(stream, 32, 32);
                }
            }
            catch { }
            return SystemIcons.Application;
        }

        public void ShowMain()
        {
            if (_main == null) return;
            _main.Show();
            if (_main.WindowState == WindowState.Minimized)
                _main.WindowState = WindowState.Normal;
            _main.Activate();
        }

        public void StartPicker()
        {
            if (_picker != null) return;
            bool mainWasVisible = _main != null && _main.IsVisible;
            if (mainWasVisible) _main.Hide();

            _picker = new PickerWindow(_pins, _settings);
            _picker.Closed2 += () =>
            {
                _picker = null;
                if (mainWasVisible) ShowMain();
            };
            _picker.Show();
        }

        private void ToggleForeground()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return;
            if (Native.GetProcessId(fg) == _pins.OwnPid) return;
            if (!Native.IsPinnable(fg, _pins.OwnPid) && !_pins.IsPinned(fg)) return;
            var result = _pins.Toggle(fg);
            if (result == ToggleResult.Excluded)
                ShowToast("除外リストのアプリのため固定できません", isError: true);
            else if (result == ToggleResult.Failed)
                ShowToast("固定できませんでした（管理者権限のウィンドウかもしれません）",
                    isError: true);
        }

        public void OpenSettings(Window owner)
        {
            if (_settingsWindow != null)
            {
                _settingsWindow.Activate();
                return;
            }
            _settingsWindow = new SettingsWindow(_settings);
            if (owner != null && owner.IsVisible)
                _settingsWindow.Owner = owner;
            else
                _settingsWindow.WindowStartupLocation =
                    WindowStartupLocation.CenterScreen;
            _settingsWindow.Closed += (s, e) => _settingsWindow = null;
            _settingsWindow.Show();
        }

        public void RefreshBorders()
        {
            if (_borders != null) _borders.Sync();
        }

        public void ShowToast(string message, bool isError = false)
        {
            if (!_settings.Toast && !isError) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                new ToastWindow(message, isError).Show();
            }));
        }

        private void PlaySound(bool pinned)
        {
            if (!_settings.Sound) return;
            try
            {
                if (pinned) SystemSounds.Asterisk.Play();
                else SystemSounds.Beep.Play();
            }
            catch { }
        }

        private void ExitApp()
        {
            IsExiting = true;
            _pins.UnpinAll(); // 終了時は全て通常の窓に戻す
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
            if (_hotkeys != null) _hotkeys.Dispose();
            if (_borders != null) _borders.Dispose();
            if (_pins != null) _pins.Dispose();
            Shutdown();
        }
    }
}
