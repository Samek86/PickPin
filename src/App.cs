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
        private DispatcherTimer _topmostTimer;
        private bool _trayMenuOpen;
        private bool _elevatedPromptShown;
        private bool _mainVisibleBeforePicker;

        [STAThread]
        public static void Main(string[] args)
        {
            bool elevatedRestart =
                Array.IndexOf(args, "--elevated-restart") >= 0;
            bool created;
            var mutex = new Mutex(false, "PickPin.SingleInstance", out created);
            bool acquired = false;
            if (created)
            {
                acquired = mutex.WaitOne(0);
            }
            else if (elevatedRestart)
            {
                // 昇格再起動: 旧インスタンスが終了してミューテックスを
                // 解放するまで待つ(単一インスタンスと衝突させない)。
                try { acquired = mutex.WaitOne(15000); }
                catch (AbandonedMutexException) { acquired = true; }
            }
            if (!acquired)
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

            // 昇格再起動に付いてきた「管理者自動開始の設定」指示を処理する。
            // タスクの登録/削除は管理者権限が要るので、昇格後の
            // このインスタンスで実行し、そのまま管理者モードで動き続ける。
            string setupToast = null;
            bool setupToastError = false;
            foreach (string arg in e.Args)
            {
                if (!arg.StartsWith("--setup-elevated-autostart=")) continue;
                bool enable = arg.EndsWith("=on");
                if (Elevation.IsElevated &&
                    Elevation.ApplyElevatedAutoStartTask(enable))
                {
                    _settings.ElevatedAutoStart = enable;
                    _settings.Save();
                    _settings.ApplyAutoStart();
                    setupToast = enable
                        ? "Windows起動時に管理者権限で自動開始するようにしました"
                        : "管理者権限での自動開始を無効にしました";
                }
                else
                {
                    setupToast = "管理者権限での自動開始を設定できませんでした";
                    setupToastError = true;
                }
            }
            if (setupToast == null && !_settings.ElevatedAutoStart &&
                Elevation.TaskExists())
            {
                // タスクが実在すれば設定にも反映し、二重起動を防ぐ
                _settings.ElevatedAutoStart = true;
                _settings.Save();
            }
            if (setupToast == null && _settings.ElevatedAutoStart)
            {
                // 管理者で起動したときはタスクの exe パスを追従させ、
                // Run キーとの二重起動を防ぐ。
                if (Elevation.IsElevated)
                    Elevation.ApplyElevatedAutoStartTask(true);
                _settings.ApplyAutoStart();
            }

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

            // 昇格再起動前の固定状態を引き継ぐ
            foreach (string arg in e.Args)
            {
                if (!arg.StartsWith("--restore-pins=")) continue;
                foreach (string part in
                    arg.Substring("--restore-pins=".Length).Split(','))
                {
                    long hwndValue;
                    if (long.TryParse(part, out hwndValue) && hwndValue != 0)
                        _pins.Pin(new IntPtr(hwndValue), silent: true);
                }
            }

            _borders = new BorderManager(_pins, _settings);
            _borders.Sync();

            _main = new MainWindow(_pins, _settings);
            SetupTopmostKeep();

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
            if (Array.IndexOf(e.Args, "--settings") >= 0)
                OpenSettings(_main);
            if (setupToast != null)
                ShowToast(setupToast, isError: setupToastError);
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

        /// <summary>メイン画面と設定画面を固定窓より上に出し続ける。
        /// 固定窓をクリックするとその窓が最前面バンドの最上位に来て
        /// Topmost=true だけでは覆われてしまうため、前面変更イベントと
        /// 400ms 間隔の確認で HWND_TOPMOST へ再挿入する。
        /// SWP_NOACTIVATE なのでフォーカスは奪わない(固定窓で入力中でも
        /// 中断されない)。選択モード中とトレイメニュー表示中は止める。
        /// 隠れている窓・最小化中の窓には触らない(勝手に表示しない)。</summary>
        private void SetupTopmostKeep()
        {
            _pins.ForegroundChanged += hwnd =>
                Dispatcher.BeginInvoke(new Action(RaiseOwnWindows));
            _topmostTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(400)
            };
            _topmostTimer.Tick += (s, e) => RaiseOwnWindows();
            _topmostTimer.Start();
        }

        private void RaiseOwnWindows()
        {
            if (_picker != null || _trayMenuOpen) return;
            RaiseWindowTopmost(_main);
            // 設定画面はメイン画面より上(後に再挿入した方が上になる)
            RaiseWindowTopmost(_settingsWindow);
        }

        private static void RaiseWindowTopmost(Window window)
        {
            if (window == null || !window.IsVisible ||
                window.WindowState == WindowState.Minimized) return;
            IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(window)
                .Handle;
            if (hwnd == IntPtr.Zero) return;
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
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
            if (!Elevation.IsElevated)
                menu.Items.Add("管理者権限で再起動", null,
                    (s, e) => RestartElevated());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("終了", null, (s, e) => ExitApp());
            // メニュー表示中は最前面への再挿入を止め、メニューを覆わない
            menu.Opening += (s, e) => _trayMenuOpen = true;
            menu.Closed += (s, e) => _trayMenuOpen = false;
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
            RaiseOwnWindows();
        }

        public void StartPicker()
        {
            if (_picker != null) return;
            _elevatedPromptShown = false;
            bool mainWasVisible = _main != null && _main.IsVisible;
            _mainVisibleBeforePicker = mainWasVisible;
            if (mainWasVisible) _main.Hide();

            _picker = new PickerWindow(_pins, _settings);
            _picker.Closed2 += () =>
            {
                _picker = null;
                if (mainWasVisible) ShowMain();
                else RaiseOwnWindows();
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
            else if (result == ToggleResult.Failed ||
                     result == ToggleResult.FailedElevated)
                OnPinFailed(result);
        }

        public void OpenSettings(Window owner)
        {
            if (_settingsWindow != null)
            {
                _settingsWindow.Activate();
                RaiseOwnWindows();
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
            RaiseOwnWindows();
        }

        public void RefreshBorders()
        {
            if (_borders != null) _borders.Sync();
        }

        /// <summary>固定に失敗したときの案内。対象が管理者権限の窓だと
        /// 判断できた場合だけ、管理者モードへの切り替えを確認する。
        /// Shift+クリックの連続選択中は一度だけ聞く。</summary>
        public void OnPinFailed(ToggleResult result)
        {
            if (result != ToggleResult.FailedElevated)
            {
                ShowToast("固定できませんでした", isError: true);
                return;
            }
            if (_picker != null && _elevatedPromptShown) return;
            _elevatedPromptShown = true;
            var prompt = new ElevationPromptWindow();
            prompt.ShowDialog();
            if (prompt.Confirmed)
                RestartElevated();
        }

        /// <summary>管理者権限で再起動する。メイン画面/トレイの状態、
        /// 設定画面、固定中の窓を引き継ぐ。UAC をキャンセルされたら
        /// そのまま通常権限で動き続ける。</summary>
        public void RestartElevated()
        {
            if (!RestartElevatedCore(null, false))
                ShowToast("管理者権限での再起動をキャンセルしました",
                    isError: true);
        }

        private bool RestartElevatedCore(string extraArg, bool forceSettings)
        {
            if (Elevation.IsElevated) return false;
            var args = new System.Collections.Generic.List<string>
            {
                "--elevated-restart"
            };
            bool mainVisible = _picker != null
                ? _mainVisibleBeforePicker
                : (_main != null && _main.IsVisible &&
                   _main.WindowState != WindowState.Minimized);
            if (!mainVisible) args.Add("--tray");
            if (forceSettings || _settingsWindow != null)
                args.Add("--settings");
            var pinned = _pins.PinnedWindows;
            if (pinned.Count > 0)
            {
                var hwnds = new System.Collections.Generic.List<string>();
                foreach (var p in pinned) hwnds.Add(p.Hwnd.ToInt64().ToString());
                args.Add("--restore-pins=" + string.Join(",", hwnds));
            }
            if (extraArg != null) args.Add(extraArg);

            if (!Elevation.RestartElevated(string.Join(" ", args)))
                return false;
            ExitForRestart();
            return true;
        }

        /// <summary>管理者自動開始のオン/オフ。タスク登録には管理者権限が
        /// 要るので、通常権限では昇格再起動してそちらで設定し、
        /// そのまま管理者モードで動き続ける。戻り値は「処理を引き受けたか」
        /// (UAC キャンセル時は false で、設定画面はトグルを戻す)。</summary>
        public bool SetElevatedAutoStart(bool enable)
        {
            if (Elevation.IsElevated)
            {
                if (!Elevation.ApplyElevatedAutoStartTask(enable))
                {
                    ShowToast("管理者権限での自動開始を設定できませんでした",
                        isError: true);
                    return false;
                }
                _settings.ElevatedAutoStart = enable;
                _settings.Save();
                _settings.ApplyAutoStart();
                ShowToast(enable
                    ? "Windows起動時に管理者権限で自動開始するようにしました"
                    : "管理者権限での自動開始を無効にしました");
                return true;
            }
            bool launched = RestartElevatedCore(
                "--setup-elevated-autostart=" + (enable ? "on" : "off"),
                forceSettings: true);
            if (!launched)
                ShowToast("管理者権限での再起動をキャンセルしました",
                    isError: true);
            return launched;
        }

        /// <summary>昇格再起動のための終了。固定は解除せず
        /// (新しいインスタンスが引き継ぐ)、トレイ等だけ片付ける。</summary>
        private void ExitForRestart()
        {
            IsExiting = true;
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
            if (_hotkeys != null) _hotkeys.Dispose();
            if (_borders != null) _borders.Dispose();
            if (_pins != null) _pins.Dispose();
            try { if (_mutex != null) _mutex.ReleaseMutex(); } catch { }
            Shutdown();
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
            try { if (_mutex != null) _mutex.ReleaseMutex(); } catch { }
            Shutdown();
        }
    }
}
