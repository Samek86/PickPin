using System;
using System.Windows.Interop;

namespace PickPin
{
    /// <summary>Win+Ctrl+P(選択モード)と Win+Ctrl+T(活性窓トグル)の全域ホットキー。</summary>
    internal class Hotkeys : IDisposable
    {
        private const int IdPick = 1;
        private const int IdToggle = 2;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_WIN = 0x0008;
        private const uint MOD_NOREPEAT = 0x4000;
        private const uint VK_P = 0x50;
        private const uint VK_T = 0x54;
        private const int WM_HOTKEY = 0x0312;

        private HwndSource _source;

        public event Action PickPressed;
        public event Action TogglePressed;
        public bool PickRegistered { get; private set; }
        public bool ToggleRegistered { get; private set; }
        public string PickLabel { get; private set; } = "Win + Ctrl + P";

        public void Start()
        {
            var parameters = new HwndSourceParameters("PickPinHotkeys")
            {
                Width = 0,
                Height = 0,
                WindowStyle = 0,
                ExtendedWindowStyle = Native.WS_EX_TOOLWINDOW
            };
            _source = new HwndSource(parameters);
            _source.AddHook(WndProc);
            uint mods = MOD_WIN | MOD_CONTROL | MOD_NOREPEAT;
            PickRegistered = Native.RegisterHotKey(_source.Handle, IdPick, mods, VK_P);
            if (!PickRegistered)
            {
                // Win+Ctrl+P が他アプリと競合する場合は Ctrl+Alt+P へフォールバック
                PickRegistered = Native.RegisterHotKey(_source.Handle, IdPick,
                    MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_P);
                if (PickRegistered) PickLabel = "Ctrl + Alt + P";
            }
            ToggleRegistered = Native.RegisterHotKey(_source.Handle, IdToggle, mods, VK_T);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam,
            ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == IdPick)
                {
                    var h = PickPressed;
                    if (h != null) h();
                    handled = true;
                }
                else if (id == IdToggle)
                {
                    var h = TogglePressed;
                    if (h != null) h();
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (_source != null)
            {
                Native.UnregisterHotKey(_source.Handle, IdPick);
                Native.UnregisterHotKey(_source.Handle, IdToggle);
                _source.Dispose();
                _source = null;
            }
        }
    }
}
